using System.Diagnostics;
using System.Text.Json;
using IBM.Application;
using IBM.Domain;

namespace Bots;
internal static class Checks
{
    public static int Run(string root)
    {
        int count = 0;
        void Check(string name, bool condition) { if (!condition) throw new Exception("FAIL " + name); count++; Console.WriteLine("PASS " + name); }
        var e = new Engine(root);
        Check("real authored data compiled", e.Content.Stages.Count > 1 && e.Hashes.Count == 4);
        var c = new Config { VirtualSeconds = 30, WallSeconds = 60 };
        RunResult Run(Config config) => Program.Simulate(e, config, Stopwatch.StartNew(), () => false);
        var a = Run(c); var b = Run(c);
        Check("smoke reaches virtual limit", a.Stop == "virtual_limit");
        Check("same inputs reproduce full result", JsonSerializer.Serialize(a, Program.Compact) == JsonSerializer.Serialize(b, Program.Compact));
        var other = Run(c with { Seed = 2 });
        Check("seeds produce separate RNG states", a.StateDigest != other.StateDigest);
        Check("interleaved runs stay isolated", Run(c).StateDigest == a.StateDigest);
        Check("event budget", Run(c with { MaxEvents = 1 }).Stop == "event_limit");
        Check("step budget", Run(c with { MaxSteps = 1 }).Stop == "step_limit");
        Check("action budget", Run(c with { VirtualSeconds = 300, MaxActions = 1 }).Stop == "action_limit");
        Check("wall timeout", Run(c with { WallSeconds = double.Epsilon }).Stop == "wall_limit");
        Check("cancellation partial result", Program.Simulate(e, c, Stopwatch.StartNew(), () => true).Stop == "cancelled");
        var s = e.Create(1); string before = Snapshot(s);
        var denied = s.ExecutePersisted(new BuyStatUpgradeCommand("unfunded", s.ReadView().Revision, PrimaryStatKind.Strength), _ => { }, e.Balance);
        Check("unfunded purchase rejected without mutation", denied.Status == CommandStatus.Rejected && before == Snapshot(s));
        var locked = s.QuoteShop("carry");
        Check("carry access gate", !locked.Unlocked && s.ExecutePersisted(new PurchaseShopCommand("locked", s.ReadView().Revision, locked), _ => { }, e.Balance).Status == CommandStatus.Rejected);
        Check("exact independent integer oracle", GameNumber.Parse("9007199254740993", "0").Add(GameNumber.One).CompareTo(GameNumber.Parse("9007199254740994", "0")) == 0);
        Check("bounded journal retains digest", Run(c with { LogLimit = 0 }).DecisionDigest == a.DecisionDigest);
        Check("periodic activity reproducible", Run(c with { Activity = "periodic", ActiveSeconds = 2, CycleSeconds = 10 }).StateDigest == Run(c with { Activity = "periodic", ActiveSeconds = 2, CycleSeconds = 10 }).StateDigest);
        var error = Program.Simulate(e, c, Stopwatch.StartNew(), () => throw new IOException("injected laboratory failure"));
        Check("unexpected failure retains partial state", error.Stop == "error" && error.StateDigest != null && error.Error.Contains("injected laboratory failure"));
        var tx = e.Create(1); string original = Snapshot(tx);
        try { tx.ExecutePersisted(new SetAutoPushCommand("failed-write", tx.ReadView().Revision, false), _ => throw new IOException("test sink"), e.Balance); }
        catch (IOException) { }
        Check("failed lab commit rolls back", Snapshot(tx) == original);
        foreach (var stat in Enum.GetValues<PrimaryStatKind>())
        {
            string suffix = stat.ToString().ToLowerInvariant();
            var scale = e.Balance.Require(new ContentId("primary.upgrade.cost.scale." + suffix), BalanceValueKind.Integer).Number;
            int exponent = (int)e.Balance.Require(new ContentId("primary.upgrade.cost.power"), BalanceValueKind.Integer).Number.ToBoundedDouble();
            var integerScale = scale.Coefficient * System.Numerics.BigInteger.Pow(10, checked((int)scale.Exponent));
            foreach (long n in new long[] { 1, 2, 10 })
            {
                var oracle = integerScale;
                for (int power = 0; power < exponent; power++) oracle *= n;
                Check($"independent cost oracle {stat}/{n}", PrimaryStatProgression.Cost(stat, n, e.Balance).CompareTo(GameNumber.Parse(oracle.ToString(), "0")) == 0);
            }
        }
        string fixtureDir = Path.Combine(root, "Tools/Bots/results/check-fixtures-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixtureDir);
        string authored = File.ReadAllText(Path.Combine(root, Engine.Assets, "Content/Authoring/GameContent.asset"));
        void InvalidAsset(string name, string input)
        {
            string path = Path.Combine(fixtureDir, name + ".asset"); File.WriteAllText(path, input);
            bool rejected = false;
            try { AssetReader.Load<IBM.Authoring.GameContentAsset>(path); } catch (FormatException) { rejected = true; }
            Check("loader rejects " + name, rejected);
        }
        InvalidAsset("unknown-field", authored + "\n  unexpectedGameplayField: 7\n");
        InvalidAsset("duplicate-field", authored + "\n  schemaVersion: 1\n");
        InvalidAsset("missing-field", authored.Replace("  schemaVersion: 1", ""));
        InvalidAsset("unknown-enum", authored.Replace("    operation: 0", "    operation: 999"));
        InvalidAsset("missing-effect-field", authored.Replace("    recipient: 0", ""));
        InvalidAsset("unknown-metadata", authored + "\n  m_unexpectedGameplayField: 7\n");
        Check("Unity packed int array decoded; only legacy flat affix flag may be omitted", e.Shop != null && AssetReader.AuthoredDefaults.IsSubsetOf(new[] { "AffixRecord.multiplier" }));
        foreach (string strategy in new[] { "balanced", "specialist", "saver" })
        {
            var r = Run(c with { Strategy = strategy, ReserveMultiple = strategy == "saver" ? 5 : 1, PurchaseIntervalSeconds = strategy == "saver" ? 60 : 1 });
            Check(strategy + " smoke no rejected commands", r.Stop == "virtual_limit" && r.Rejected == 0);
        }
        CE17Checks.Run(root,e,Check);
        Console.WriteLine($"{count}/{count} passed; standalone .NET checks, no Unity.");
        return 0;
        string Snapshot(GameSession session) => JsonSerializer.Serialize(GameSnapshotDto.FromState(session.CaptureAtSafePoint(), e.Content.MechanicalHash), Program.Compact);
    }
}
