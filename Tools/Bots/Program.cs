using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using IBM.Application;
using IBM.Domain;

namespace Bots;
internal sealed record Config
{
    public string Strategy { get; init; } = "balanced";
    public ulong Seed { get; init; } = 1;
    public string Activity { get; init; } = "continuous";
    public int ActiveSeconds { get; init; } = 60;
    public int CycleSeconds { get; init; } = 300;
    public long VirtualSeconds { get; init; } = 600;
    public int MaxActions { get; init; } = 10000;
    public int MaxEvents { get; init; } = 100000;
    public int MaxSteps { get; init; } = 100000;
    public double WallSeconds { get; init; } = 30;
    public int LogLimit { get; init; } = 1000;
    public string Specialty { get; init; } = "Strength";
    public int PurchaseIntervalSeconds { get; init; } = 1;
    public int ResetIntervalSeconds { get; init; } = 600;
    public int ReserveMultiple { get; init; } = 1;
    public string[] PowerPriority { get; init; } = [];
    public void Validate()
    {
        if (!new[] { "balanced", "specialist", "saver" }.Contains(Strategy) || !new[] { "continuous", "periodic" }.Contains(Activity)
            || !Enum.TryParse<PrimaryStatKind>(Specialty, out _) || ActiveSeconds <= 0 || CycleSeconds < ActiveSeconds
            || VirtualSeconds <= 0 || VirtualSeconds > 31536000 || MaxActions <= 0 || MaxEvents <= 0 || MaxSteps <= 0
            || !double.IsFinite(WallSeconds) || WallSeconds <= 0 || WallSeconds > 60 || LogLimit < 0 || LogLimit > 100000
            || PurchaseIntervalSeconds < 0 || ResetIntervalSeconds <= 0 || ReserveMultiple < 1)
            throw new ArgumentException("Invalid configuration (wall limit must be >0 and <=60 seconds).");
    }
}
internal record Row(long Microseconds, string Kind, string Detail);
internal sealed class RunResult
{
    public string Stop { get; set; } = "starting";
    public string Error { get; set; }
    public long VirtualMicroseconds { get; set; }
    public int Actions { get; set; }
    public int Events { get; set; }
    public int Steps { get; set; }
    public int Rejected { get; set; }
    public int Deaths { get; set; }
    public string DeathMetric { get; set; } = "Slices containing a downing; lower bound if multiple downings occur within one slice";
    public int Resets { get; set; }
    public int OrdinaryKept { get; set; }
    public int OrdinaryLost { get; set; }
    public int CompletedFights { get; set; }
    public List<Row> ItemLifetimes { get; set; } = [];
    public long LongestNoProgressMicroseconds { get; set; }
    public string ExpEarned { get; set; } = "0e0";
    public string ExpSpent { get; set; } = "0e0";
    public string ExpDiscardedAtReset { get; set; } = "0e0";
    public string ResetPointsEarned { get; set; } = "0e0";
    public string ResetPointsSpent { get; set; } = "0e0";
    public string CrystalsEarned { get; set; } = "0";
    public string CrystalsSpent { get; set; } = "0";
    public object Final { get; set; }
    public string DecisionDigest { get; set; }
    public string StateDigest { get; set; }
    public List<Row> Journal { get; set; } = [];
    public int OmittedRows { get; set; }
    public SortedDictionary<string, long> Milestones { get; set; } = new(StringComparer.Ordinal);
    public List<long> CompletedFightMicroseconds { get; set; } = [];
    public List<long> CompletedRunMicroseconds { get; set; } = [];
    public object Unsupported { get; set; } = new { offline = (string)null, dailyRewards = (string)null,
        guaranteedCarry = (string)null, resetUpgradePurchases = (string)null, shopPurchases = (string)null };
}
internal static class Program
{
    internal static readonly JsonSerializerOptions Json = new() { WriteIndented = true, IncludeFields = true };
    internal static readonly JsonSerializerOptions Compact = new() { IncludeFields = true };
    internal static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    internal static string Number(GameNumber n) => n.Coefficient.ToString(CultureInfo.InvariantCulture) + "e" + n.Exponent.ToString(CultureInfo.InvariantCulture);
    static bool cancelled;
    static string progressJson = "{\"Stop\":\"wall_limit\",\"phase\":\"loading\"}";
    public static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancelled = true; };
        try
        {
            string root = FindRoot();
            if (args.Length > 0 && args[0] == "check") return Checks.Run(root);
            if (args.Length > 0 && args[0] == "summarize") return Summarize(args.Skip(1).ToArray());
            var options = new Dictionary<string, string>();
            for (int i = 0; i < args.Length; i += 2)
            {
                if (i + 1 == args.Length || !args[i].StartsWith("--") || !options.TryAdd(args[i], args[i + 1])) throw new ArgumentException("Use --config file --out new-directory");
            }
            if (options.Keys.Any(x => x != "--config" && x != "--out")) throw new ArgumentException("Unknown argument");
            var config = options.TryGetValue("--config", out var file) ? JsonSerializer.Deserialize<Config>(File.ReadAllText(file), new JsonSerializerOptions(Json) { UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow }) : new Config();
            config.Validate();
            string output = options.GetValueOrDefault("--out", Path.Combine(root, "Tools/Bots/results", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")));
            // An atomic reservation also prevents two processes from sharing a new directory.
            if (Directory.Exists(output) || File.Exists(output)) throw new IOException("Output already exists; choose a fresh directory.");
            Directory.CreateDirectory(output);
            using var reservation = new FileStream(Path.Combine(output, ".reservation"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            var watch = Stopwatch.StartNew();
            var provenance = new { commit = Git(root, "rev-parse", "HEAD"), dirty = Git(root, "status", "--porcelain"),
                sourceHash = SourceHash(root), runtime = Environment.Version.ToString(), labServices = "memory only; fixed epoch; no network/ad/payment/profile services" };
            File.WriteAllText(Path.Combine(output, "config.json"), JsonSerializer.Serialize(config, Json));
            int finished = 0;
            string dataProvenance = "null";
            using var watchdog = new Timer(_ =>
            {
                if (Interlocked.CompareExchange(ref finished, 1, 0) != 0) return;
                // Separate immutable checkpoint, never enumerate the worker's mutable state.
                File.WriteAllText(Path.Combine(output, "report.json"), "{\"config\":" + JsonSerializer.Serialize(config, Json) + ",\"provenance\":" + JsonSerializer.Serialize(provenance, Json) + ",\"partialDataProvenance\":" + Volatile.Read(ref dataProvenance) + ",\"result\":" + Volatile.Read(ref progressJson) + "}");
                File.WriteAllText(Path.Combine(output, "report.md"), "# R22 partial report\n\nStop: wall_limit. Watchdog terminated the process; last completed iteration only. Final state/digest and unrecorded metrics are unavailable. No balance conclusions.\n");
                File.WriteAllText(Path.Combine(output, "events.csv"), "virtual_microseconds,kind,detail\n");
                Environment.Exit(2);
            }, null, TimeSpan.FromSeconds(Math.Max(.001, config.WallSeconds - watch.Elapsed.TotalSeconds)), Timeout.InfiniteTimeSpan);
            RunResult result; Engine engine = null;
            try
            {
                engine = new Engine(root);
                Volatile.Write(ref dataProvenance, JsonSerializer.Serialize(new { engine.Versions, engine.Hashes, contentHash = engine.Content.MechanicalHash, balanceHash = engine.Balance.MechanicalHash }, Compact));
                result = Simulate(engine, config, watch, () => cancelled);
            }
            catch (Exception ex) { result = new RunResult { Stop = "error", Error = ex.ToString() }; }
            if (Interlocked.CompareExchange(ref finished, 1, 0) != 0) { Thread.Sleep(100); return 2; }
            var report = new { config, provenance, versions = engine?.Versions, dataHashes = engine?.Hashes,
                authoredDefaults = AssetReader.AuthoredDefaults,
                contentHash = engine?.Content.MechanicalHash, balanceHash = engine?.Balance.MechanicalHash,
                machineSeconds = watch.Elapsed.TotalSeconds, startedUtc = DateTime.UtcNow.Subtract(watch.Elapsed),
                deterministicDigest = Hash(JsonSerializer.Serialize(result, Compact)), result };
            File.WriteAllText(Path.Combine(output, "report.json"), JsonSerializer.Serialize(report, Json));
            File.WriteAllText(Path.Combine(output, "report.md"), $"# R22 laboratory run\n\nStrategy: {config.Strategy}; seed: {config.Seed}. Real authored assets, shared game engine.\n\nStop: {result.Stop}; virtual seconds: {result.VirtualMicroseconds / 1e6}; machine seconds: {watch.Elapsed.TotalSeconds:F3}.\nActions: {result.Actions}; events: {result.Events}; rejections: {result.Rejected}; resets: {result.Resets}.\n\nDigest: `{report.deterministicDigest}`\n\n{result.Error}\n\nExperimental policy; this small run is not balance/audience/performance acceptance. Periodic activity means unattended online combat, not offline settlement. No daily rewards, shop/reset-upgrade purchases or guaranteed carry. Missing metrics are null, not zero. In-memory transactions do not test disk durability. Timed-out targets are censored; only observed milestones have times.\n");
            File.WriteAllLines(Path.Combine(output, "events.csv"), new[] { "virtual_microseconds,kind,detail" }.Concat(result.Journal.Select(x => $"{x.Microseconds},{Csv(x.Kind)},{Csv(x.Detail)}")));
            File.WriteAllLines(Path.Combine(output, "milestones.csv"), new[] { "milestone,virtual_microseconds" }.Concat(result.Milestones.Select(x => $"{Csv(x.Key)},{x.Value}")));
            Console.WriteLine($"{result.Stop}: {Path.GetFullPath(output)}\n{report.deterministicDigest}");
            return result.Stop is "error" or "cancelled" or "wall_limit" or "command_rejected" or "scheduler_fault" or "cannot_advance" ? 2 : 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
    internal static RunResult Simulate(Engine engine, Config c, Stopwatch watch, Func<bool> cancel)
    {
        var r = new RunResult(); var session = engine.Create(c.Seed); var policy = new Policy(c); var transition = engine.Transition();
        long now = 0, lastPurchase = -c.PurchaseIntervalSeconds * 1_000_000L, lastReset = 0, lastProgress = 0, fightStart = 0;
        bool inFight = false;
        var equippedSince = new Dictionary<ulong, long>();
        var earned = GameNumber.Zero; var spent = GameNumber.Zero; var discarded = GameNumber.Zero; var resetEarned = GameNumber.Zero;
        long crystalEarned = 0;
        using var decisions = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Log(string kind, string detail)
        {
            var row = new Row(now, kind, detail);
            decisions.AppendData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(row, Compact) + "\n"));
            if (r.Journal.Count < c.LogLimit) r.Journal.Add(row); else r.OmittedRows++;
        }
        void Observe(GameState before, GameState after, bool reset)
        {
            var delta = after.Run.Exp.Subtract(before.Run.Exp);
            if (reset) discarded = discarded.Add(before.Run.Exp);
            else if (delta.CompareTo(GameNumber.Zero) > 0) earned = earned.Add(delta);
            else spent = spent.Add(GameNumber.Zero.Subtract(delta));
            resetEarned = resetEarned.Add(after.Account.ResetPoints.Subtract(before.Account.ResetPoints));
            crystalEarned += after.Account.Rewards.Balance - before.Account.Rewards.Balance;
            foreach (ulong id in before.Run.EquippedItems.Values.Except(after.Run.EquippedItems.Values))
            {
                if (equippedSince.Remove(id, out long start))
                {
                    var row = new Row(now, "ended", id + ":" + (now - start));
                    if (r.ItemLifetimes.Count < c.LogLimit) r.ItemLifetimes.Add(row);
                    Log("item_lifetime", row.Detail);
                }
            }
            foreach (ulong id in after.Run.EquippedItems.Values) equippedSince.TryAdd(id, now);
            var marks = after.Run.CompletedStages.Select(x => "stage:" + x.Value)
                .Concat(after.Run.TriggeredMilestones.Select(x => "unlock:" + x.Value));
            if (after.Account.ResetUnlocked) marks = marks.Append("feature:reset");
            if (CollectionRules.PortableEquipUnlocked(after.Account)) marks = marks.Append("feature:C002/3");
            foreach (var mark in marks.Order(StringComparer.Ordinal))
                if (r.Milestones.TryAdd(mark, now)) { Log("milestone", mark); r.LongestNoProgressMicroseconds = Math.Max(r.LongestNoProgressMicroseconds, now - lastProgress); lastProgress = now; }
            if (!after.Combat.Active && inFight)
            { r.CompletedFights++; if (r.CompletedFightMicroseconds.Count < c.LogLimit) r.CompletedFightMicroseconds.Add(now - fightStart); inFight = false; }
        }
        try
        {
            while (true)
            {
                Volatile.Write(ref progressJson, JsonSerializer.Serialize(new { Stop = "wall_limit", VirtualMicroseconds = now, r.Actions, r.Events, r.Steps,
                    r.Resets, r.Rejected, r.Deaths, Milestones = new SortedDictionary<string, long>(r.Milestones), Final = (string)null, StateDigest = (string)null }, Compact));
                if (cancel()) { r.Stop = "cancelled"; break; }
                if (watch.Elapsed.TotalSeconds >= c.WallSeconds) { r.Stop = "wall_limit"; break; }
                if (now >= c.VirtualSeconds * 1_000_000L) { r.Stop = "virtual_limit"; break; }
                if (r.Actions >= c.MaxActions) { r.Stop = "action_limit"; break; }
                if (r.Events >= c.MaxEvents) { r.Stop = "event_limit"; break; }
                if (r.Steps++ >= c.MaxSteps) { r.Stop = "step_limit"; break; }
                var before = session.CaptureAtSafePoint();
                bool active = c.Activity == "continuous" || now / 1_000_000 % c.CycleSeconds < c.ActiveSeconds;
                if (active)
                {
                    var o = new Observation(session.ReadHeroScreen(engine.Balance, 1), session.ReadPendingEquipment(engine.Balance), session.ReadResetPreparation(engine.Balance), session.ReadCollections());
                    var intent = policy.Decide(o, now, lastPurchase, lastReset);
                    if (intent != null)
                    {
                        string op = "bot-" + r.Actions++; long rev = session.ReadView().Revision;
                        GameCommand cmd = intent.Kind switch
                        {
                            "power" => new ChoosePowerCommand(op, rev, new ContentId(intent.Target), o.Hero.PowerOfferContext),
                            "equip" or "sell" => new ResolveEquipmentCommand(op, rev, o.Hero.RunId, ulong.Parse(intent.Target), intent.Kind == "sell"),
                            "collection" => new ClaimCollectionCommand(op, rev),
                            "stat" => new BuyStatUpgradeCommand(op, rev, Enum.Parse<PrimaryStatKind>(intent.Target)),
                            "reset" => new ConfirmResetCommand(op, rev, o.Reset.RunId, o.Reset.ContextId,
                                o.Reset.Powers.OrderBy(x => Array.IndexOf(c.PowerPriority, x.Id) < 0 ? int.MaxValue : Array.IndexOf(c.PowerPriority, x.Id)).ThenBy(x => x.Id, StringComparer.Ordinal).Take(o.Reset.Capacity).Select(x => new ContentId(x.Id)),
                                "run-" + (r.Resets + 1), unchecked(c.Seed + (ulong)r.Resets + 1), Engine.Epoch.AddTicks(now * 10)),
                            _ => throw new InvalidOperationException("Unknown policy intent")
                        };
                        // Laboratory commit sink: no disk saves or production ports are linked.
                        var outcome = session.ExecutePersisted(cmd, _ => { }, engine.Balance, transition, transition);
                        Log("command", intent.Kind + ":" + intent.Target + ":" + outcome.Status + ":" + outcome.Reason);
                        if (outcome.Status != CommandStatus.Applied) { r.Rejected++; r.Stop = "command_rejected"; break; }
                        if (intent.Kind == "stat") lastPurchase = now;
                        if (intent.Kind == "reset")
                        {
                            r.Resets++; if (r.CompletedRunMicroseconds.Count < c.LogLimit) r.CompletedRunMicroseconds.Add(now - lastReset);
                            lastReset = now; inFight = false;
                            var receipt = session.CaptureAtSafePoint().Account.LastReset;
                            foreach (var item in receipt.Equipment) { if (item.Kept) r.OrdinaryKept++; else r.OrdinaryLost++; Log("ordinary_carry", item.Slot + ":" + item.Kept); }
                        }
                        Observe(before, session.CaptureAtSafePoint(), intent.Kind == "reset");
                        continue;
                    }
                }
                if (session.IsAuthoredWorldCompleted()) { r.Stop = "authored_world_complete"; break; }
                if (!inFight) { fightStart = now; inFight = true; }
                var step = engine.Loop(session, c.MaxEvents - r.Events).Advance(new SimDuration(Math.Min(1_000_000, c.VirtualSeconds * 1_000_000L - now)));
                var after = session.CaptureAtSafePoint();
                if (step == null)
                {
                    Observe(before, after, false);
                    r.Stop = session.IsAuthoredWorldCompleted() ? "authored_world_complete" : "cannot_advance";
                    break;
                }
                long elapsed = after.Combat.Time.Microseconds - before.Combat.Time.Microseconds;
                if (elapsed < 0) throw new InvalidOperationException("Combat clock moved backwards");
                now += elapsed; r.Events += step.Advance.ProcessedEvents;
                if (step.HeroWasDowned) { r.Deaths++; Log("death", after.Run.SelectedStageId.Value); }
                Observe(before, after, false);
                if (step.Advance.Status == AdvanceStatus.Faulted) { r.Stop = "scheduler_fault"; r.Error = step.Advance.Diagnostic; break; }
                if (elapsed == 0 && step.Advance.ProcessedEvents == 0 && before.Revision == after.Revision) { r.Stop = "cannot_advance"; break; }
            }
        }
        catch (Exception ex) { r.Stop = "error"; r.Error = ex.ToString(); }
        r.VirtualMicroseconds = now; r.LongestNoProgressMicroseconds = Math.Max(r.LongestNoProgressMicroseconds, now - lastProgress);
        foreach (var pair in equippedSince.OrderBy(x => x.Key))
            if (r.ItemLifetimes.Count < c.LogLimit) r.ItemLifetimes.Add(new Row(now, "right_censored", pair.Key + ":" + (now - pair.Value)));
        r.ExpEarned = Number(earned); r.ExpSpent = Number(spent); r.ExpDiscardedAtReset = Number(discarded); r.ResetPointsEarned = Number(resetEarned); r.CrystalsEarned = crystalEarned.ToString();
        var final = session.CaptureAtSafePoint();
        r.Final = new { exp = Number(final.Run.Exp), resetPoints = Number(final.Account.ResetPoints), crystals = final.Account.Rewards.Balance.ToString(), stage = final.Run.SelectedStageId.Value,
            purchases = final.Run.PurchasedStats.OrderBy(x => x.Key).ToDictionary(x => x.Key.Value, x => x.Value.ToString()) };
        r.DecisionDigest = Convert.ToHexString(decisions.GetHashAndReset());
        r.StateDigest = Hash(JsonSerializer.Serialize(GameSnapshotDto.FromState(final, engine.Content.MechanicalHash), Compact));
        return r;
    }
    static string Csv(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
    internal static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null) { if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "Tools/Bots"))) return dir.FullName; dir = dir.Parent; }
        throw new IOException("Run CLI inside its repository checkout");
    }
    static string Git(string root, params string[] args)
    {
        var info = new ProcessStartInfo("git") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
        foreach (var a in args) info.ArgumentList.Add(a);
        using var process = Process.Start(info); string output = process.StandardOutput.ReadToEnd();
        if (!process.WaitForExit(5000) || process.ExitCode != 0) throw new IOException("Git provenance failed"); return output.Trim();
    }
    static string SourceHash(string root)
    {
        var paths = new[] { "Domain", "Application", "Authoring" }.SelectMany(x => Directory.GetFiles(Path.Combine(root, Engine.Assets, "Scripts", x), "*.cs"))
            .Concat(Directory.GetFiles(Path.Combine(root, "Tools/Bots"), "*.cs"))
            .Append(Path.Combine(root, "Tools/Bots/Bots.csproj"));
        return Hash(string.Join("\n", paths.Order(StringComparer.Ordinal).Select(x => Path.GetRelativePath(root, x).Replace('\\', '/') + ":" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(x))))));
    }
    static int Summarize(string[] files)
    {
        if (files.Length == 0) throw new ArgumentException("summarize report.json ...");
        var runs = files.Select(x => JsonDocument.Parse(File.ReadAllText(x)).RootElement.Clone()).ToArray();
        // Never pool incompatible configurations, data, or engine revisions as one experiment.
        var groups = runs.GroupBy(x =>
        {
            var config = JsonSerializer.Deserialize<Config>(x.GetProperty("config").GetRawText(), Json) with { Seed = 0 };
            string signature = JsonSerializer.Serialize(config, Compact) + x.GetProperty("provenance").GetProperty("sourceHash").GetString();
            foreach (string key in new[] { "dataHashes", "versions", "contentHash", "balanceHash" })
                signature += x.TryGetProperty(key, out var value) ? value.GetRawText() : "unavailable";
            return config.Strategy + "/" + Hash(signature)[..12];
        });
        foreach (var group in groups)
        {
            var targets = group.SelectMany(x => x.GetProperty("result").GetProperty("Milestones").EnumerateObject().Select(p => p.Name)).Distinct().Order();
            Console.WriteLine($"{group.Key}: total={group.Count()}, completedHorizonOrWorld={group.Count(x => x.GetProperty("result").GetProperty("Stop").GetString() is "authored_world_complete" or "virtual_limit")}, interrupted={group.Count(x => x.GetProperty("result").GetProperty("Stop").GetString() is not ("authored_world_complete" or "virtual_limit"))}");
            foreach (string target in targets)
            {
                var values = group.Where(x => x.GetProperty("result").GetProperty("Milestones").TryGetProperty(target, out _)).Select(x => x.GetProperty("result").GetProperty("Milestones").GetProperty(target).GetInt64() / 1e6).Order().ToArray();
                double median = (values[(values.Length - 1) / 2] + values[values.Length / 2]) / 2;
                Console.WriteLine($"  {target}: reached={values.Length}/{group.Count()}, conditional median={median}, range=[{values[0]},{values[^1]}] seconds; missing targets excluded");
            }
        }
        return 0;
    }
}
