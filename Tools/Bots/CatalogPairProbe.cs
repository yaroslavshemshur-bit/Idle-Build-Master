using System.Text.Json;
using IBM.Application;
using IBM.Domain;

namespace Bots;

internal static class CatalogPairProbe
{
    private sealed record Pair(string A, string B, double SheetDamagePerSecond, double Hp, double Evasion);
    internal static GameState Scenario(Engine engine, ulong seed, IEnumerable<string> powers, int location = 8, long purchases = 15_000_000)
    {
        var state = engine.Create(seed).CaptureAtSafePoint();
        var boss = new ContentId($"location-{location:00}.boss");
        state.Account.DiscoveredStages.Add(boss);
        state.Run.SelectedStageId = boss;
        state.Run.AutoPush = false;
        foreach (var stat in Enum.GetValues<PrimaryStatKind>())
            state.Run.PurchasedStats[PrimaryStatProgression.Id(stat)] = purchases;
        foreach (var id in powers) state.Run.OwnedPowers.Add(new ContentId(id));
        return state;
    }

    public static int Run(string root, bool controls = false)
    {
        var engine = new Engine(root);
        var ids = engine.Content.Powers.Keys.Select(x => x.Value).Order(StringComparer.Ordinal).ToArray();
        var provider = new CatalogHeroStatSnapshotProvider(engine.Content, engine.Balance);
        var pairs = new List<Pair>();
        for (int i = 0; i < ids.Length; i++)
        for (int j = i + 1; j < ids.Length; j++)
        {
            var stats = provider.Resolve(Scenario(engine, 1, new[] { ids[i], ids[j] }));
            double dps = (stats.MinDamage.ToBoundedDouble() + stats.MaxDamage.ToBoundedDouble()) * .5 * stats.AttacksPerSecond;
            pairs.Add(new Pair(ids[i], ids[j], dps, stats.MaxHp.ToBoundedDouble(), stats.Evasion.ToBoundedDouble()));
        }
        var ranked = pairs.OrderByDescending(p => p.SheetDamagePerSecond).ToArray();
        var saved = new HashSet<string> { "P001","P003","P004","P005","P008","P011","P012","P013","P014","P064","P081" };
        var selected = new HashSet<string> { "", "P013", "P002+P015", "P003+P017", "P017+P020",
            "P019+P025", "P022+P023", "P015+P024", "P013+P023", "P001+P008" };
        void Add(IEnumerable<Pair> group)
        {
            foreach (var pair in group.Take(3)) selected.Add(pair.A + "+" + pair.B);
        }
        Add(ranked);
        Add(ranked.Where(p => !saved.Contains(p.A) && !saved.Contains(p.B)));
        Add(ranked.Where(p => string.CompareOrdinal(p.A,"P026") >= 0));
        Add(pairs.OrderByDescending(p => p.Hp));
        Add(pairs.OrderByDescending(p => p.Evasion));
        var fights = new List<object>();
        if (controls) selected = new HashSet<string> { "", "P013", "P017", "P020", "P017+P020", "P001+P008" };
        RunFights(engine, selected, controls, fights);
        Console.WriteLine(JsonSerializer.Serialize(new { count = pairs.Count, ranked, fights }, Program.Json));
        return 0;
    }

    public static int Audit(string root, string catalog)
    {
        var engine = new Engine(root, catalog);
        var builds = new[] { "", "P013", "P033", "P013+P033", "P033+P048", "P020", "P037", "P020+P037", "P037+P052", "P017+P020", "P017+P037", "P018+P027" };
        var fights = new List<object>();
        RunFights(engine, builds, true, fights);
        Console.WriteLine(JsonSerializer.Serialize(fights, Program.Json));
        return 0;
    }

    public static int FourPowers(string root, string catalog)
    {
        var engine = new Engine(root, catalog == "base" ? null : catalog);
        var fights = new List<object>();
        foreach (var (location, first, second, budget) in new[] {
            (2,"P018","P033",1000L),(3,"P022","P052",5000L),(4,"P017","P067",20000L),(5,"P009","P093",100000L),
            (6,"P018","P033",500000L),(7,"P022","P052",1500000L),(8,"P067","P093",15000000L) })
            RunFights(engine, new[]{"",first,second,first+"+"+second}, true, fights, [location], [budget/4,budget,budget*4]);
        Console.WriteLine(JsonSerializer.Serialize(fights, Program.Compact));
        return 0;
    }

    // Fixed-wallet boss probe. With no reset stat upgrades, one flat point in
    // every primary is equivalent to one extra purchase each for combat.
    public static int ExpReserve(string root)
    {
        var engine=new Engine(root);
        var scenarios=new List<object>();
        var fights=new List<object>();
        var seen=new HashSet<(int,long)>();
        foreach (var (boss, owned, wallet) in new[]{(1,39L,1000000L),(1,199L,10000000L),
            (2,5799L,10000000000L),(2,6499L,1000000000L)})
        foreach (int reservePct in new[]{0,10,50,100})
        {
            var budget=GameNumber.FromInt64(wallet*(100-reservePct)/400);
            long bought=StatPurchaseQuote.Affordable(PrimaryStatKind.Strength,owned,budget,engine.Balance);
            var cost=StatPurchaseQuote.TotalCost(PrimaryStatKind.Strength,owned,bought,engine.Balance);
            double remaining=wallet-4*cost.ToBoundedDouble();
            double raw=2*Math.Pow(remaining,0.2);
            foreach(string variant in new[]{"control","raw","cap25"})
            {
                double bonus=variant=="control"?0:variant=="raw"?raw:Math.Min(raw,(1+owned+bought)*.25);
                long effective=owned+bought+(long)Math.Floor(bonus);
                scenarios.Add(new{boss,owned,wallet,reservePct,bought,remaining,variant,bonus,effective});
                if(seen.Add((boss,effective)))RunFights(engine,["P004"],true,fights,[boss],[effective]);
            }
        }
        Console.WriteLine(JsonSerializer.Serialize(new{scenarios,fights},Program.Compact));
        return 0;
    }

    public static int SchoolWall(string root,string catalog,bool starters=false,bool stackCheck=false)
    {
        var engine=new Engine(root,catalog);
        var rows=new List<object>();
        var scenarios = starters ? new[] {
            (2,"P004","P033",new[]{4000,8000}),(3,"P004","P052",new[]{40000,80000}),
            (6,"P018","P033",new[]{4000000,8000000}) } : new[] {
            (2,"P018","P033",new[]{4000,8000}), (3,"P022","P052",new[]{40000,80000,160000}),
            (4,"P017","P067",new[]{160000,320000,640000}), (5,"P009","P093",new[]{800000,1600000,3200000}),
            (7,"P022","P052",new[]{6000000}), (8,"P067","P093",new[]{30000000,60000000}) };
        if (stackCheck) scenarios = [
            (3,"P039","P052",new[]{40000}),(3,"P039+P054","P052",new[]{40000}),
            (5,"P017","P093",new[]{800000,1600000}) ];
        foreach (var (boss,first,second,budgets) in scenarios)
        foreach (int budget in budgets)
        foreach (var build in new[]{first,second,first+"+"+second})
        foreach (ulong seed in new ulong[]{1,2,3})
        {
            var state=Scenario(engine,seed,build.Split('+'),boss,budget);
            state.Account.ResetUnlocked=true;
            state.Run.HighestResetDepth=70*boss-1;
            var target=state.Run.SelectedStageId;
            state.Account.UnlockedPowers.UnionWith(state.Run.OwnedPowers);
            var session=engine.Restore(state);
            var c=new Config{ Seed=seed,VirtualSeconds=195, ResetOnStallSeconds=180, ResetIntervalSeconds=86400, BuyMax=true };
            bool Finished()
            {
                var current=session.CaptureAtSafePoint();
                return current.Run.CompletedStages.Contains(target) || current.Account.CompletedRunCount>0;
            }
            var result=Program.Simulate(engine,c,System.Diagnostics.Stopwatch.StartNew(),Finished,session);
            bool won=session.CaptureAtSafePoint().Run.CompletedStages.Contains(target);
            rows.Add(new{boss,budget,build,seed,won,result.Resets,result.Rejected,result.Stop,result.Error,seconds=result.VirtualMicroseconds/1e6});
        }
        Console.WriteLine(JsonSerializer.Serialize(rows,Program.Compact));
        return 0;
    }

    private static void RunFights(Engine engine, IEnumerable<string> selected, bool controls, List<object> fights, int[] locations=null, long[] budgets=null)
    {
        foreach (int location in locations ?? (controls ? new[] { 7, 8 } : new[] { 8 }))
        foreach (long purchases in budgets ?? (controls ? new[] { 1_500_000L, 15_000_000L } : new[] { 15_000_000L }))
        foreach (var combo in selected.Order(StringComparer.Ordinal))
        foreach (ulong seed in new ulong[] { 1, 2, 3 })
        {
            var state = Scenario(engine, seed, combo.Split('+', StringSplitOptions.RemoveEmptyEntries), location, purchases);
            var session = engine.Restore(state);
            var loop = engine.Loop(session, 1000);
            int seconds = 0, downs = 0, heroAttempts = 0, heroHits = 0;
            double? firstHitChance = null;
            var sheet = new CatalogHeroStatSnapshotProvider(engine.Content, engine.Balance).Resolve(state);
            bool won = false;
            string error = null;
            while (seconds < 120 && !won)
            {
                try
                {
                    var slice = loop.Advance(SimDuration.FromSeconds(1));
                    if (slice?.HeroWasDowned == true) downs++;
                    if (slice != null)
                    {
                        var hero = slice.Combat.Actors.First(a => a.IsHero);
                        foreach (var attack in slice.Attacks.Where(a => a.AttackerId == hero.InstanceId))
                        {
                            firstHitChance ??= attack.Result.HitChance;
                            heroAttempts++;
                            if (attack.Result.Hit) heroHits++;
                        }
                    }
                }
                catch (InvalidOperationException ex)
                {
                    error = ex.Message;
                    break;
                }
                seconds++;
                won = session.CaptureAtSafePoint().Run.CompletedStages.Contains(state.Run.SelectedStageId);
            }
            fights.Add(new { combo, seed, location, purchases, seconds, won, downs, error, firstHitChance, heroAttempts, heroHits,
                accuracy = sheet.Accuracy.ToBoundedDouble(), aps = sheet.AttacksPerSecond });
        }
    }
}
