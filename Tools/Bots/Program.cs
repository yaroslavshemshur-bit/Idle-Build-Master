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
    public bool PreferPrimaryAffixes { get; init; }
    public bool BuyMax { get; init; }
    public int PurchaseIntervalSeconds { get; init; } = 1;
    public int ResetIntervalSeconds { get; init; } = 600;
    public int ResetOnStallSeconds { get; init; }
    public bool MeasureStallByDepth { get; init; }
    public bool PreferPowerPairs { get; init; }
    public bool ProbeSchoolPairs { get; init; }
    public string AvoidOfferedPower { get; init; } = "";
    public int ReserveMultiple { get; init; } = 1;
    public string[] PowerPriority { get; init; } = [];
    public string CampaignGoal { get; init; } = "first_world_complete";
    public string PostWorldAction { get; init; } = "farm_reset";
    public string TimeService { get; init; } = "unavailable";
    public string AdService { get; init; } = "unavailable";
    public bool DailyClaims { get; init; }
    public int CarrySlots { get; init; }
    public bool UseCarryAd { get; init; }
    public bool UseOfflineAd { get; init; }
    public bool ResetOnlyAfterWorld { get; init; }
    public string FarmStage { get; init; } = "";
    public string[] ShopPriority { get; init; } = [];
    public string[] ResetUpgradePriority { get; init; } = [];
    public int StalledFarmAfterSeconds { get; init; }
    public int StalledFarmSeconds { get; init; } = 600;
    public void Validate()
    {
        if (!new[] { "balanced", "specialist", "saver", "hybrid" }.Contains(Strategy) || !new[] { "continuous", "periodic", "offline" }.Contains(Activity)
            || !Enum.GetNames<PrimaryStatKind>().Contains(Specialty) || ActiveSeconds <= 0 || CycleSeconds < ActiveSeconds
            || VirtualSeconds <= 0 || VirtualSeconds > 31536000 || MaxActions <= 0 || MaxEvents <= 0 || MaxSteps <= 0
            || !double.IsFinite(WallSeconds) || WallSeconds <= 0 || WallSeconds > 3600 || LogLimit < 0 || LogLimit > 100000
            || PurchaseIntervalSeconds < 0 || ResetIntervalSeconds <= 0 || ResetOnStallSeconds < 0 || ReserveMultiple < 1 || StalledFarmAfterSeconds<0 || StalledFarmSeconds<=0)
            throw new ArgumentException("Invalid configuration (wall limit must be >0 and <=3600 seconds).");
        if (!new[] { "first_world_complete", "account_lifecycle" }.Contains(CampaignGoal)
            || !new[] { "farm_reset", "wait" }.Contains(PostWorldAction)
            || !new[] { "unavailable", "verified_stub" }.Contains(TimeService)
            || !new[] { "unavailable", "verified_stub" }.Contains(AdService)
            || CarrySlots < 0 || CarrySlots > 2 || (UseCarryAd||UseOfflineAd) && AdService != "verified_stub"
            || PowerPriority == null || ShopPriority == null || ResetUpgradePriority == null || FarmStage == null
            || PowerPriority.Any(string.IsNullOrWhiteSpace)
            || ShopPriority.Any(x => !ShopCatalog.Products.Contains(x))
            || ResetUpgradePriority.Any(x => ResetRules.Find(x) == null))
            throw new ArgumentException("Invalid CE17 policy/service configuration");
    }
}
internal record Row(long Microseconds, string Kind, string Detail);
internal sealed class RunResult
{
    public bool MetricsObserved { get; set; }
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
    public List<object> WallReturns { get; } = new();
    public int OrdinaryKept { get; set; }
    public int OrdinaryLost { get; set; }
    public int CompletedFights { get; set; }
    public string CompletedFightsMetric { get; set; } = "Observed combat completion boundaries; lower bound when one slice chains multiple Overkill clears";
    public int ShopPurchases { get; set; }
    public int ResetUpgradePurchases { get; set; }
    public int FarmCommands { get; set; }
    public int GuaranteedSelected { get; set; }
    public int ProgressTiersApplied { get; set; }
    public SortedDictionary<string,int> BossClearCounts { get; set; } = new(StringComparer.Ordinal);
    public SortedDictionary<string,int> NamedAcquisitions { get; set; } = new(StringComparer.Ordinal);
    public long IdleMicroseconds { get; set; }
    public object Services { get; set; }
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
    public List<object> CombatSamples { get; set; } = [];
    public List<object> RouteSamples { get; set; } = [];
    public List<object> EconomyChanges { get; set; } = [];
    public List<object> PayoutSamples { get; set; } = [];
    public List<object> StageSamples { get; set; } = [];
    public SortedDictionary<string,int> BossDowns { get; set; } = new(StringComparer.Ordinal);
    public object FarmObservation { get; set; }
    public int ItemsGenerated { get; set; }
    public GameSnapshotDto FinalSnapshot { get; set; }
    public string DecisionDigest { get; set; }
    public string StateDigest { get; set; }
    public List<Row> Journal { get; set; } = [];
    public int OmittedRows { get; set; }
    public SortedDictionary<string, long> Milestones { get; set; } = new(StringComparer.Ordinal);
    public List<long> CompletedFightMicroseconds { get; set; } = [];
    public List<long> CompletedRunMicroseconds { get; set; } = [];
    public object Unsupported { get; set; } = new { productionProviders = (string)null, iap = (string)null, fileDurability = (string)null };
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
            VerifyBuildSources(root);
            if (args.Length == 2 && args[0] == "owner-latest") return OwnerLatestProbe.Run(root, args[1]);
            if (args.Length == 2 && args[0] == "owner-latest-extra") return OwnerLatestProbe.Run(root, args[1], true);
            if (args.Length == 2 && args[0] == "owner-latest-items") return OwnerLatestProbe.Run(root, args[1], items: true);
            if (args.Length == 2 && args[0] == "probe-subsets") return SavedBuildProbe.Run(root, args[1], subsets: true);
            if (args.Length == 2 && args[0] == "probe-exp-budget") return SavedBuildProbe.Run(root, args[1], expBudgets: true);
            if (args.Length == 2 && args[0] == "probe-build") return SavedBuildProbe.Run(root, args[1]);
            if (args.Length == 1 && args[0] == "trace-powers") return PowerTrace.Run(root);
            if (args.Length == 2 && args[0] == "audit-powers") return CatalogPairProbe.Audit(root, args[1]);
            if (args.Length == 2 && args[0] == "four-powers") return CatalogPairProbe.FourPowers(root, args[1]);
            if (args.Length == 2 && args[0] == "school-wall") return CatalogPairProbe.SchoolWall(root,args[1]);
            if (args.Length == 1 && args[0] == "exp-reserve") return CatalogPairProbe.ExpReserve(root);
            if (args.Length == 2 && args[0] == "school-starters") return CatalogPairProbe.SchoolWall(root,args[1],true);
            if (args.Length == 2 && args[0] == "school-stacks") return CatalogPairProbe.SchoolWall(root,args[1],stackCheck:true);
            if (args.Length == 1 && args[0] == "approved-unlocks") return ApprovedUnlockProbe.Run(root);
            if (args.Length == 1 && args[0] == "approved-trials") return CatalogPairProbe.ApprovedTrials(root);
            if (args.Length == 1 && args[0] == "approved-sweep") return CatalogPairProbe.ApprovedSweep(root);
            if (args.Length == 2 && args[0] == "approved-starters") return CatalogPairProbe.ApprovedStarters(root, args[1]);
            if (args.Length == 1 && args[0] == "approved-passives") return CatalogPairProbe.ApprovedPassives(root);
            if (args.Length == 1 && args[0] == "probe-controls") return CatalogPairProbe.Run(root, controls: true);
            if (args.Length == 1 && args[0] == "probe-catalog") return CatalogPairProbe.Run(root);
            if (args.Length > 0 && args[0] == "probe-late") return LateWorldProbe.Run(root);
            if (args.Length == 1 && args[0] == "check-collections") return CollectionChecks.Run(root);
            if (args.Length > 0 && args[0] == "check") return Checks.Run(root);
            if (args.Length > 0 && args[0] == "summarize") return Summarize(args.Skip(1).ToArray());
            var options = new Dictionary<string, string>();
            for (int i = 0; i < args.Length; i += 2)
            {
                if (i + 1 == args.Length || !args[i].StartsWith("--") || !options.TryAdd(args[i], args[i + 1])) throw new ArgumentException("Use --config file --out new-directory");
            }
            if (options.Keys.Any(x => !new[]{"--config","--out","--expect-source","--expect-content","--expect-balance","--catalog","--initial"}.Contains(x))) throw new ArgumentException("Unknown argument");
            var config = options.TryGetValue("--config", out var file) ? ReadConfig(File.ReadAllText(file)) : new Config();
            config.Validate();
            if(options.TryGetValue("--expect-source",out var expectedSource)&&!StringComparer.OrdinalIgnoreCase.Equals(expectedSource,SourceHash(root)))throw new ArgumentException("Source hash mismatch; replay refused");
            string output = options.GetValueOrDefault("--out", Path.Combine(root, "Tools/Bots/results", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")));
            // An atomic reservation also prevents two processes from sharing a new directory.
            if (Directory.Exists(output) || File.Exists(output)) throw new IOException("Output already exists; choose a fresh directory.");
            Directory.CreateDirectory(output);
            using var reservation = new FileStream(Path.Combine(output, ".reservation"), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            var watch = Stopwatch.StartNew();
            var provenance = new { commit = Git(root, "rev-parse", "HEAD"), dirty = Git(root, "status", "--porcelain"),
                sourceHash = SourceHash(root), runtime = Environment.Version.ToString(), labServices = $"isolated memory lab; time={config.TimeService}; ads={config.AdService}; no network/payment/player profile" };
            File.WriteAllText(Path.Combine(output, "config.json"), JsonSerializer.Serialize(config, Json));
            int finished = 0;
            string dataProvenance = "null";
            using var watchdog = new Timer(_ =>
            {
                if (Interlocked.CompareExchange(ref finished, 1, 0) != 0) return;
                // Separate immutable checkpoint, never enumerate the worker's mutable state.
                File.WriteAllText(Path.Combine(output, "report.json"), "{\"labFormat\":2,\"config\":" + JsonSerializer.Serialize(config, Json) + ",\"provenance\":" + JsonSerializer.Serialize(provenance, Json) + ",\"partialDataProvenance\":" + Volatile.Read(ref dataProvenance) + ",\"result\":" + Volatile.Read(ref progressJson) + "}");
                File.WriteAllText(Path.Combine(output, "report.md"), "# R22 partial report\n\nStop: wall_limit. Watchdog terminated the process; last completed iteration only. Final state/digest and unrecorded metrics are unavailable. No balance conclusions.\n");
                File.WriteAllText(Path.Combine(output, "events.csv"), "virtual_microseconds,kind,detail\n");
                Environment.Exit(2);
            }, null, TimeSpan.FromSeconds(Math.Max(.001, config.WallSeconds - watch.Elapsed.TotalSeconds)), Timeout.InfiniteTimeSpan);
            RunResult result; Engine engine = null;
            try
            {
                engine = new Engine(root,options.GetValueOrDefault("--catalog"));
                Volatile.Write(ref dataProvenance, JsonSerializer.Serialize(new { engine.Versions, engine.Hashes, contentHash = engine.Content.MechanicalHash, balanceHash = engine.Balance.MechanicalHash,
                    collectionRules = CollectionRules.Version, resetTuningHash = engine.Reset.Hash, shopSignature = engine.Shop.Signature, shopSignatureHash=Hash(engine.Shop.Signature), catalogTargets=engine.Targets }, Compact));
                if(options.TryGetValue("--expect-content",out var expectedContent)&&!StringComparer.OrdinalIgnoreCase.Equals(expectedContent,engine.Content.MechanicalHash))throw new ArgumentException("Content hash mismatch; replay refused");
                if(options.TryGetValue("--expect-balance",out var expectedBalance)&&!StringComparer.OrdinalIgnoreCase.Equals(expectedBalance,engine.Balance.MechanicalHash))throw new ArgumentException("Balance hash mismatch; replay refused");
                var initial=options.TryGetValue("--initial",out var initialPath)?JsonSerializer.Deserialize<GameSnapshotDto>(File.ReadAllText(initialPath),Json).ToState(engine.Content,engine.Versions):null;
                result = Simulate(engine, config, watch, () => cancelled,initial==null?null:engine.Restore(initial), progress=>File.WriteAllText(Path.Combine(output,"progress.json"),progress));
            }
            catch (Exception ex) { result = new RunResult { Stop = "error", Error = ex.ToString() }; }
            if (Interlocked.CompareExchange(ref finished, 1, 0) != 0) { Thread.Sleep(100); return 2; }
            var report = new { labFormat = 2, config, provenance, versions = engine?.Versions, dataHashes = engine?.Hashes,
                collectionRules = CollectionRules.Version, resetTuningHash = engine?.Reset.Hash, shopSignature = engine?.Shop.Signature,
                shopSignatureHash=engine==null?null:Hash(engine.Shop.Signature),
                catalogTargets=engine?.Targets,
                authoredDefaults = AssetReader.AuthoredDefaults,
                contentHash = engine?.Content.MechanicalHash, balanceHash = engine?.Balance.MechanicalHash,
                machineSeconds = watch.Elapsed.TotalSeconds, startedUtc = DateTime.UtcNow.Subtract(watch.Elapsed),
                deterministicDigest = Hash(JsonSerializer.Serialize(result, Compact)), result };
            File.WriteAllText(Path.Combine(output, "report.json"), JsonSerializer.Serialize(report, Json));
            File.WriteAllText(Path.Combine(output, "report.md"), $"# R22 laboratory run\n\nStrategy: {config.Strategy}; seed: {config.Seed}. Real authored assets, shared game engine.\n\nStop: {result.Stop}; virtual seconds: {result.VirtualMicroseconds / 1e6}; machine seconds: {watch.Elapsed.TotalSeconds:F3}.\nActions: {result.Actions}; events: {result.Events}; rejections: {result.Rejected}; resets: {result.Resets}.\n\nDigest: `{report.deterministicDigest}`\n\n{result.Error}\n\nGoal: {config.CampaignGoal}; activity: {config.Activity}; time: {config.TimeService}; ads: {config.AdService}. Unavailable metrics are null; exercised zeroes remain zero. In-memory transactions do not test disk durability. Unreached declared targets are censored. Isolated stubs are not production providers. This bounded run is not balance/audience/performance acceptance.\n");
            File.WriteAllLines(Path.Combine(output, "events.csv"), new[] { "virtual_microseconds,kind,detail" }.Concat(result.Journal.Select(x => $"{x.Microseconds},{Csv(x.Kind)},{Csv(x.Detail)}")));
            File.WriteAllLines(Path.Combine(output, "milestones.csv"), new[] { "milestone,virtual_microseconds" }.Concat(result.Milestones.Select(x => $"{Csv(x.Key)},{x.Value}")));
            Console.WriteLine($"{result.Stop}: {Path.GetFullPath(output)}\n{report.deterministicDigest}");
            return result.Stop is "error" or "cancelled" or "wall_limit" or "command_rejected" or "scheduler_fault" or "cannot_advance" ? 2 : 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }
    internal static RunResult Simulate(Engine engine, Config c, Stopwatch watch, Func<bool> cancel, GameSession initial = null, Action<string> progressSink=null)
    {
        c.Validate();
        foreach (string id in c.PowerPriority)
            if (!engine.Content.Powers.ContainsKey(new ContentId(id))) throw new ArgumentException("Unknown Power priority: " + id);
        if (c.FarmStage.Length > 0 && (!engine.Content.Stages.TryGetValue(new ContentId(c.FarmStage), out var farm) || farm.IsBossStage)) throw new ArgumentException("Unknown or Boss farm target");
        var r = new RunResult{MetricsObserved=true}; var session = initial ?? engine.Create(c.Seed); var policy = new Policy(c.MeasureStallByDepth ? c with { ResetOnStallSeconds = 0 } : c); var transition = engine.Transition();
        foreach(var stage in engine.Content.Stages.Values.Where(x=>x.IsBossStage))r.BossClearCounts[stage.Id.Value]=0;
        foreach(var item in engine.Content.Items.Keys.Where(x=>!x.Value.StartsWith("procedural-",StringComparison.Ordinal)))r.NamedAcquisitions[item.Value]=0;
        long now = 0, lastPurchase = -c.PurchaseIntervalSeconds * 1_000_000L, lastReset = 0, lastProgress = 0, fightStart = 0;
        bool inFight = false;
        string sampledEncounter = ""; long sampleStart = 0, firstKill = -1; int sampleKills = 0;
        GameNumber sampleDamage = GameNumber.Zero;
        var bossEntries = new HashSet<string>();
        int firstResetDepth=-1;bool returned=false;
        string progressRun = "";
        int bestDepth = -1;
        long lastDepthAdvance = 0;
        int previousWall = -1;
        long resetActiveTime = 0;
        bool reachedWall = false;
        string[] previousBuild = Array.Empty<string>();
        long farmStart=-1;GameNumber farmExpStart=GameNumber.Zero;int farmItemsStart=0;
        var equippedSince = new Dictionary<ulong, long>();
        var earned = GameNumber.Zero; var spent = GameNumber.Zero; var discarded = GameNumber.Zero; var resetEarned = GameNumber.Zero;
        long crystalEarned = 0, crystalSpent = 0;
        var resetSpent = GameNumber.Zero;
        var gameplay=engine.Loop(session,c.MaxEvents);
        double lastProgressWall=-30;
        using var decisions = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Log(string kind, string detail)
        {
            var row = new Row(now, kind, detail);
            decisions.AppendData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(row, Compact) + "\n"));
            if (r.Journal.Count < c.LogLimit) r.Journal.Add(row); else r.OmittedRows++;
        }
        void Observe(GameState before, GameState after, bool reset, bool advance=false)
        {
            string key = after.Run.RunId + ":" + after.Combat.EncounterId.Value + ":" + after.Combat.NextActorSequence;
            if ((after.Combat.Active && key != sampledEncounter) || (advance&&!before.Combat.Active&&after.Combat.Actors.Count>0))
            {
                sampledEncounter = key; sampleStart = now-(advance?after.Combat.Time.Microseconds-before.Combat.Time.Microseconds:0); firstKill = -1; sampleKills = 0; sampleDamage = GameNumber.Zero;
                if (engine.Content.Stages[after.Run.SelectedStageId].IsBossStage && bossEntries.Add(after.Run.RunId+":"+after.Run.SelectedStageId.Value))
                    r.RouteSamples.Add(new { kind="boss-entry", time=now, snapshot=GameSnapshotDto.FromState(after,engine.Content.MechanicalHash) });
            }
            if (advance)
            {
                int kills = after.Combat.Actors.Count(x=>!x.IsHero && x.Life==ActorLifeState.Dead);
                if(kills>sampleKills && firstKill<0) firstKill=now-sampleStart;
                sampleKills=kills;
                sampleDamage=sampleDamage.Add(after.Account.CumulativeDamageTaken.Subtract(before.Account.CumulativeDamageTaken));
                if(!after.Combat.Active && r.CombatSamples.Count<c.LogLimit)
                    r.CombatSamples.Add(new { stage=before.Run.SelectedStageId.Value, encounter=before.Combat.EncounterId.Value, start=sampleStart, duration=now-sampleStart, firstKill, kills=sampleKills, damage=Number(sampleDamage), exp=Number(after.Run.Exp.Subtract(before.Run.Exp)), inventoryAdded=after.Run.Inventory.Count(x=>!before.Run.Inventory.Any(y=>y.InstanceId==x.InstanceId)) });
            }
            if(reset || after.Run.CompletedStages.Except(before.Run.CompletedStages).Any(x=>engine.Content.Stages[x].IsBossStage))
                r.RouteSamples.Add(new { kind=reset?"reset":"boss-win", time=now, snapshot=GameSnapshotDto.FromState(reset?before:after,engine.Content.MechanicalHash) });
            var delta = after.Run.Exp.Subtract(before.Run.Exp);
            int newItems=after.Run.Inventory.Count(x=>!before.Run.Inventory.Any(y=>y.InstanceId==x.InstanceId));
            r.ItemsGenerated+=newItems;
            if(!reset&&!before.Combat.Active&&!before.Combat.EncounterRewardClaimed&&!string.IsNullOrEmpty(before.Combat.EncounterId.Value)&&delta.CompareTo(GameNumber.Zero)>0)
                r.PayoutSamples.Add(new{time=now,run=before.Run.RunId,stage=before.Run.SelectedStageId.Value,encounter=before.Combat.EncounterId.Value,exp=Number(delta),items=newItems,farm=!before.Run.AutoPush});
            if (reset)
            {
                previousWall = before.Run.HighestResetDepth;
                previousBuild = before.Run.OwnedPowers.Select(x => x.Value).Order(StringComparer.Ordinal).ToArray();
                resetActiveTime = now - r.IdleMicroseconds;
                reachedWall = false;
            }
            else if (previousWall >= 0 && after.Run.HighestResetDepth >= previousWall)
            {
                bool surpassed = after.Run.HighestResetDepth > previousWall;
                if (!reachedWall || surpassed)
                    r.WallReturns.Add(new { run = after.Run.RunId, previousWall, depth = after.Run.HighestResetDepth, surpassed,
                        activeSeconds = (now - r.IdleMicroseconds - resetActiveTime) / 1e6, previousBuild,
                        build = after.Run.OwnedPowers.Select(x => x.Value).Order(StringComparer.Ordinal).ToArray() });
                reachedWall = true;
                if (surpassed) previousWall = -1;
            }
            if(reset&&firstResetDepth<0)firstResetDepth=before.Run.HighestResetDepth;
            if(firstResetDepth>=0&&!returned&&!reset&&after.Run.HighestResetDepth>=firstResetDepth)
            {returned=true;r.RouteSamples.Add(new{kind="return-depth",time=now,snapshot=GameSnapshotDto.FromState(after,engine.Content.MechanicalHash)});}
            if (reset) discarded = discarded.Add(before.Run.Exp);
            else if (delta.CompareTo(GameNumber.Zero) > 0) earned = earned.Add(delta);
            else spent = spent.Add(GameNumber.Zero.Subtract(delta));
            var points = after.Account.ResetPoints.Subtract(before.Account.ResetPoints);
            if(points.CompareTo(GameNumber.Zero)>=0)resetEarned=resetEarned.Add(points);else resetSpent=resetSpent.Add(GameNumber.Zero.Subtract(points));
            long crystals = after.Account.Rewards.Balance - before.Account.Rewards.Balance;
            if(crystals>=0)crystalEarned=checked(crystalEarned+crystals);else crystalSpent=checked(crystalSpent-crystals);
            r.ProgressTiersApplied+=Math.Max(0,after.Account.ProgressExpTier-before.Account.ProgressExpTier);
            foreach(var id in after.Run.CompletedStages.Except(before.Run.CompletedStages).Where(x=>engine.Content.Stages[x].IsBossStage))r.BossClearCounts[id.Value]++;
            foreach(var item in after.Run.Inventory.Where(x=>!before.Run.Inventory.Any(y=>y.InstanceId==x.InstanceId)))
                if(r.NamedAcquisitions.ContainsKey(item.DefinitionId.Value))r.NamedAcquisitions[item.DefinitionId.Value]++;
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
            foreach(var stage in after.Run.CompletedStages.Except(before.Run.CompletedStages))
                r.StageSamples.Add(new{time=now,run=after.Run.RunId,stage=stage.Value,expEarned=Number(earned),items=r.ItemsGenerated,deaths=r.Deaths,completedFights=r.CompletedFights,highestDepth=after.Run.HighestResetDepth});
            var marks = after.Run.CompletedStages.Select(x => "stage:" + x.Value)
                .Concat(after.Run.TriggeredMilestones.Select(x => "unlock:" + x.Value))
                .Concat(after.Account.UnlockedPowers.Select(x => "power-eligible:" + x.Value))
                .Concat(after.Run.PendingPowerOffer.Select(x => "power-offered:" + x.Value))
                .Concat(after.Run.OwnedPowers.Select(x => "power-owned:" + x.Value))
                .Concat(after.Account.CollectionCounters.Where(x=>x.Value>0).Select(x=>"collection:"+x.Key.Value))
                .Concat(Enumerable.Range(1,after.Account.ProgressExpTier).Select(x=>"progress:D"+(x*10)));
            foreach(var gate in after.Account.ResetTuning.Upgrades.Where(x=>ResetRules.Accessible(after.Account,x)))marks=marks.Append("gate:"+gate.Id);
            if (after.Account.ResetUnlocked) marks = marks.Append("feature:reset");
            if (CollectionRules.PortableEquipUnlocked(after.Account)) marks = marks.Append("feature:C002/3");
            foreach (var mark in marks.Order(StringComparer.Ordinal))
                if (r.Milestones.TryAdd(mark, now)) { Log("milestone", mark); r.LongestNoProgressMicroseconds = Math.Max(r.LongestNoProgressMicroseconds, now - lastProgress); lastProgress = now; }
            if (!after.Combat.Active && inFight)
            { r.CompletedFights++; if (r.CompletedFightMicroseconds.Count < c.LogLimit) r.CompletedFightMicroseconds.Add(now - fightStart); inFight = false; }
        }
        CommandResult ServiceCommand(GameCommand cmd)
        {
            if(r.Actions>=c.MaxActions)throw new LabActionLimit();
            var before=session.CaptureAtSafePoint();r.Actions++;
            var result=session.ExecutePersisted(cmd,_=>{},engine.Balance,transition,transition);
            Log("service-command",cmd.GetType().Name+":"+result.Status+":"+result.Reason);
            if(result.Status==CommandStatus.Rejected)throw new InvalidOperationException("Lab service command rejected: "+result.Reason);
            Observe(before,session.CaptureAtSafePoint(),false);return result;
        }
        var services=new LabServices(session,engine,c,ServiceCommand);
        try
        {
            while (true)
            {
                if(r.Steps%250==0){
                    var progress=JsonSerializer.Serialize(new { Stop = "wall_limit", MetricsObserved=true, VirtualMicroseconds = now, r.Actions, r.Events, r.Steps,
                        r.Resets, r.Rejected, r.Deaths,stage=session.ReadView().SelectedStageId.Value, Milestones = new SortedDictionary<string, long>(r.Milestones), Final = (string)null, StateDigest = (string)null }, Compact);
                    Volatile.Write(ref progressJson,progress);
                    if(watch.Elapsed.TotalSeconds-lastProgressWall>=30){progressSink?.Invoke(progress);lastProgressWall=watch.Elapsed.TotalSeconds;}
                }
                if (cancel()) { r.Stop = "cancelled"; break; }
                if (watch.Elapsed.TotalSeconds >= Math.Max(c.WallSeconds*.95,c.WallSeconds-5)) { r.Stop = "wall_limit"; break; }
                if (now >= c.VirtualSeconds * 1_000_000L) { r.Stop = "virtual_limit"; break; }
                if (r.Actions >= c.MaxActions) { r.Stop = "action_limit"; break; }
                if (r.Events >= c.MaxEvents) { r.Stop = "event_limit"; break; }
                if (r.Steps++ >= c.MaxSteps) { r.Stop = "step_limit"; break; }
                var before = session.CaptureAtSafePoint();
                if (session.IsAuthoredWorldCompleted() && c.CampaignGoal == "first_world_complete")
                { Observe(before,before,false); r.Stop="authored_world_complete"; break; }
                bool active = c.Activity == "continuous" || now / 1_000_000 % c.CycleSeconds < c.ActiveSeconds;
                if(c.Activity=="offline"&&!active)
                {
                    if(!before.Offline.Suspended){services.Tick(now,false);services.Depart(now);Log("offline-departure",LabServices.Utc(now).ToString("O"));}
                    long wait=Math.Min((c.CycleSeconds-now/1_000_000%c.CycleSeconds)*1_000_000L,c.VirtualSeconds*1_000_000L-now);
                    now+=wait;r.IdleMicroseconds+=wait;
                    var frozen=session.CaptureAtSafePoint();var settlement=services.Return(now);
                    if(c.UseOfflineAd && settlement.ExpGranted.CompareTo(GameNumber.Zero)>0) services.VerifiedAd(now,"offline.exp");
                    services.ClaimPendingOffline(now);
                    Observe(frozen,session.CaptureAtSafePoint(),false);
                    Log("offline-return",settlement.VirtualClears.ToString());continue;
                }
                services.Tick(now,active);
                if(r.Actions>=c.MaxActions){r.Stop="action_limit";break;}
                before=session.CaptureAtSafePoint();
                if (active)
                {
                    var o = new Observation(session.ReadHeroScreen(engine.Balance, 1), session.ReadPendingEquipment(engine.Balance), session.ReadResetPreparation(engine.Balance), session.ReadCollections(),
                        ShopCatalog.Products.Select(session.QuoteShop).ToArray(),session.ReadResetScreen(),session.ReadWorldScreen(),session.IsAuthoredWorldCompleted());
                    long activeTime = now - r.IdleMicroseconds;
                    if (progressRun != before.Run.RunId || before.Run.HighestResetDepth > bestDepth)
                    {
                        progressRun = before.Run.RunId; bestDepth = before.Run.HighestResetDepth; lastDepthAdvance = activeTime;
                    }
                    var intent = policy.Decide(o, now, lastPurchase, lastReset, activeTime);
                    if (c.MeasureStallByDepth && c.ResetOnStallSeconds > 0 && o.Reset.CanReset && o.Hero.PowerOffer.Count == 0 &&
                        !o.WorldComplete && !c.ResetOnlyAfterWorld && activeTime-lastDepthAdvance >= c.ResetOnStallSeconds*1000000L)
                        intent = new Intent("reset","depth-stall");

                    if (intent != null)
                    {
                        if(intent.Kind=="carry-ad"){if(!services.CarryAd(now))throw new InvalidOperationException("Authorized lab ad unavailable");continue;}
                        long rev = session.ReadView().Revision;
                        string op = "bot-" + rev + "-" + r.Actions++;
                        BuyStatUpgradeCommand StatCommand()
                        {
                            var stat = Enum.Parse<PrimaryStatKind>(intent.Target);
                            long owned = before.Run.PurchasedStats.GetValueOrDefault(PrimaryStatProgression.Id(stat));
                            long count = c.BuyMax ? StatPurchaseQuote.Affordable(stat, owned, o.Hero.Exp, engine.Balance) : 1;
                            return new BuyStatUpgradeCommand(op, rev, stat, count);
                        }
                        GameCommand cmd = intent.Kind switch
                        {
                            "power" => new ChoosePowerCommand(op, rev, new ContentId(intent.Target), o.Hero.PowerOfferContext),
                            "equip" or "sell" => new ResolveEquipmentCommand(op, rev, o.Hero.RunId, ulong.Parse(intent.Target), intent.Kind == "sell"),
                            "collection" => new ClaimCollectionCommand(op, rev),
                            "stat" => StatCommand(),
                            "shop" => new PurchaseShopCommand(op,rev,o.Shop.Single(x=>x.Product==intent.Target)),
                            "reset-upgrade" => new PurchaseResetUpgradeCommand(op,rev,o.Hero.RunId,intent.Target,1,o.Upgrades.Upgrades.Single(x=>x.Definition.Id==intent.Target).Level),
                            "carry-select" => new CarrySelectionCommand(op,rev,o.Hero.RunId,ulong.Parse(intent.Target),true),
                            "farm" => new FarmStageCommand(op,rev,o.World.RunId,o.World.CurrentStageId,new ContentId(intent.Target)),
                            "autopush" => new SetAutoPushCommand(op,rev,true),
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
                        if (intent.Kind == "shop") r.ShopPurchases++;
                        if (intent.Kind == "reset-upgrade") r.ResetUpgradePurchases++;
                        if (intent.Kind == "carry-select") r.GuaranteedSelected++;
                        if (intent.Kind == "farm") {r.FarmCommands++;inFight=false;if(farmStart<0){farmStart=now;farmExpStart=earned;farmItemsStart=r.ItemsGenerated;}}
                        if(intent.Kind is "farm" or "autopush")r.RouteSamples.Add(new{kind=intent.Kind=="farm"?"farm-start":"farm-end",time=now,snapshot=GameSnapshotDto.FromState(before,engine.Content.MechanicalHash)});
                        if (intent.Kind == "reset")
                        {
                            r.Resets++; if (r.CompletedRunMicroseconds.Count < c.LogLimit) r.CompletedRunMicroseconds.Add(now - lastReset);
                            lastReset = now; inFight = false;
                            var receipt = session.CaptureAtSafePoint().Account.LastReset;
                            foreach (var item in receipt.Equipment) { if (item.Kept) r.OrdinaryKept++; else r.OrdinaryLost++; Log("ordinary_carry", item.Slot + ":" + item.Kept); }
                        }
                        if (intent.Kind == "reset" || intent.Kind == "reset-upgrade" && intent.Target == "exp")
                        {
                            var account = session.CaptureAtSafePoint().Account;
                            r.EconomyChanges.Add(new { time = now, resets = r.Resets, action = intent.Kind,
                                expLevel = ResetRules.Level(account,"exp"), tier = account.ProgressExpTier,
                                resetFactor = Number(ResetRules.ExpFactor(account)), depthFactor = Number(ProgressExpRules.Factor(account)),
                                wallet = Number(account.ResetPoints),
                                cost = intent.Kind == "reset-upgrade" ? Number(before.Account.ResetPoints.Subtract(account.ResetPoints)) : null,
                                runDepth = before.Run.HighestResetDepth,
                                resetReason = intent.Kind == "reset" ? intent.Target : null,
                                powers = before.Run.OwnedPowers.Select(p=>p.Value).Order(StringComparer.Ordinal).ToArray(),
                                purchases = before.Run.PurchasedStats.ToDictionary(x=>x.Key.ToString(),x=>x.Value),
                                expEarned = Number(earned), expSpent = Number(spent),
                                reward = intent.Kind == "reset" ? Number(account.LastReset.Reward) : null });
                        }
                        Observe(before, session.CaptureAtSafePoint(), intent.Kind == "reset");
                        continue;
                    }
                }
                var loop=c.MaxEvents-r.Events>=engine.Integer("gameplay.max_events_per_frame")?gameplay:engine.Loop(session,c.MaxEvents-r.Events);
                var step = loop.Advance(new SimDuration(Math.Min(1_000_000, c.VirtualSeconds * 1_000_000L - now)));
                var after = session.CaptureAtSafePoint();
                if(step!=null&&!inFight){fightStart=now;inFight=true;}
                if (step == null)
                {
                    Observe(before, after, false);
                    if(c.CampaignGoal=="account_lifecycle"&&session.IsAuthoredWorldCompleted())
                    {long wait=Math.Min(1_000_000,c.VirtualSeconds*1_000_000L-now);now+=wait;r.IdleMicroseconds+=wait;Log("idle","retained_world_complete_wait");continue;}
                    r.Stop = session.IsAuthoredWorldCompleted()?"authored_world_complete":"cannot_advance";break;
                }
                long elapsed = after.Combat.Time.Microseconds - before.Combat.Time.Microseconds;
                if (elapsed < 0) throw new InvalidOperationException("Combat clock moved backwards");
                now += elapsed; r.Events += step.Advance.ProcessedEvents;
                if (step.HeroWasDowned) { r.Deaths++; Log("death", after.Run.SelectedStageId.Value);if(engine.Content.Stages[after.Run.SelectedStageId].IsBossStage)r.BossDowns[after.Run.SelectedStageId.Value]=r.BossDowns.GetValueOrDefault(after.Run.SelectedStageId.Value)+1; }
                Observe(before, after, false,true);
                if (step.Advance.Status == AdvanceStatus.Faulted) { r.Stop = "scheduler_fault"; r.Error = step.Advance.Diagnostic; break; }
                if (elapsed == 0 && step.Advance.ProcessedEvents == 0 && before.Revision == after.Revision) { r.Stop = "cannot_advance"; break; }
            }
            if(r.Stop=="virtual_limit"&&r.Actions<c.MaxActions)services.Tick(now,false);
        }
        catch (LabActionLimit) { r.Stop="action_limit"; }
        catch (Exception ex) { r.Stop = "error"; r.Error = ex.ToString(); }
        r.VirtualMicroseconds = now; r.LongestNoProgressMicroseconds = Math.Max(r.LongestNoProgressMicroseconds, now - lastProgress);
        foreach (var pair in equippedSince.OrderBy(x => x.Key))
            if (r.ItemLifetimes.Count < c.LogLimit) r.ItemLifetimes.Add(new Row(now, "right_censored", pair.Key + ":" + (now - pair.Value)));
        r.ExpEarned = Number(earned); r.ExpSpent = Number(spent); r.ExpDiscardedAtReset = Number(discarded); r.ResetPointsEarned = Number(resetEarned); r.CrystalsEarned = crystalEarned.ToString();
        r.ResetPointsSpent=Number(resetSpent);r.CrystalsSpent=crystalSpent.ToString();
        r.Services=new {offlineSettlements=c.Activity=="offline"?(int?)services.OfflineSettlements:null,offlineClears=c.Activity=="offline"?(long?)services.OfflineClears:null,
            dailyClaims=c.TimeService=="verified_stub"?(int?)services.DailyClaims:null,timeCommands=c.TimeService=="verified_stub"?(int?)services.TimeCommands:null,
            verifiedLabAds=c.AdService=="verified_stub"?(int?)services.AdGrants:null};
        var final = session.CaptureAtSafePoint();
        r.FinalSnapshot=GameSnapshotDto.FromState(final,engine.Content.MechanicalHash);
        if(farmStart>=0)r.FarmObservation=new{start=farmStart,duration=now-farmStart,exp=Number(earned.Subtract(farmExpStart)),items=r.ItemsGenerated-farmItemsStart};
        r.Final = new { exp = Number(final.Run.Exp), resetPoints = Number(final.Account.ResetPoints), crystals = final.Account.Rewards.Balance.ToString(), stage = final.Run.SelectedStageId.Value,
            progressExpTier=final.Account.ProgressExpTier,progressExpFactor=Number(ProgressExpRules.Factor(final.Account)),cumulativeDamageTaken=Number(final.Account.CumulativeDamageTaken),
            eligiblePowers=final.Account.UnlockedPowers.Order().Select(x=>x.Value).ToArray(),ownedPowers=final.Run.OwnedPowers.Order().Select(x=>x.Value).ToArray(),
            collections=CollectionRules.All.ToDictionary(x=>x.Id,x=>CollectionRules.Counter(final.Account,x.Id)),claims=CollectionRules.All.ToDictionary(x=>x.Id,x=>CollectionRules.Claimed(final.Account,x.Id)),
            shop=ShopCatalog.Products.ToDictionary(x=>x,x=>final.Account.Shop.Level(x)),resetUpgrades=final.Account.ResetTuning.Upgrades.ToDictionary(x=>x.Id,x=>ResetRules.Level(final.Account,x.Id)),
            gates=final.Account.ResetTuning.Upgrades.ToDictionary(x=>x.Id,x=>ResetRules.Accessible(final.Account,x)),
            rewardActiveTicks=final.Account.Rewards.ActiveTicks.ToString(),activeDays=final.Account.Rewards.ActiveDays,worldCompleted=session.IsAuthoredWorldCompleted(),
            purchases = final.Run.PurchasedStats.OrderBy(x => x.Key).ToDictionary(x => x.Key.Value, x => x.Value.ToString()) };
        r.DecisionDigest = Convert.ToHexString(decisions.GetHashAndReset());
        r.StateDigest = Hash(JsonSerializer.Serialize(GameSnapshotDto.FromState(final, engine.Content.MechanicalHash), Compact));
        return r;
    }
    static string Csv(string s) => "\"" + s.Replace("\"", "\"\"") + "\"";
    sealed class LabActionLimit:Exception { }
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
    internal static string SourceHash(string root)
    {
        var paths = new[] { "Domain", "Application", "Authoring" }.SelectMany(x => Directory.GetFiles(Path.Combine(root, Engine.Assets, "Scripts", x), "*.cs",SearchOption.AllDirectories))
            .Concat(Directory.GetFiles(Path.Combine(root, "Tools/Bots"), "*.cs"))
            .Append(Path.Combine(root, "Tools/Bots/Bots.csproj"));
        return Hash(string.Join("\n", paths.Order(StringComparer.Ordinal).Select(x => Path.GetRelativePath(root, x).Replace('\\', '/') + ":" + Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(x))))));
    }
    internal static void VerifyBuildSources(string root)
    {
        using var stream=typeof(Program).Assembly.GetManifestResourceStream("Bots.BuildSources")??throw new IOException("Missing build provenance; rebuild Bots.csproj");
        using var reader=new StreamReader(stream);int checkedFiles=0;
        while(reader.ReadLine() is string line)
        {
            if(line.Length==0)continue;var pair=line.Split('|');
            if(pair.Length!=2||!Path.GetFullPath(pair[0]).StartsWith(Path.GetFullPath(root)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)
                ||!File.Exists(pair[0])||!StringComparer.OrdinalIgnoreCase.Equals(pair[1],Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(pair[0])))))
                throw new IOException("Executable/source mismatch; rebuild Bots.csproj before verification or replay");
            checkedFiles++;
        }
        if(checkedFiles==0)throw new IOException("Empty build provenance");
    }
    internal static Config ReadConfig(string json)
    {
        using var document=JsonDocument.Parse(json);ReportSummary.RejectDuplicates(document.RootElement);
        var config=JsonSerializer.Deserialize<Config>(json,new JsonSerializerOptions(Json){UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow});
        if(config==null)throw new ArgumentException("Missing config");config.Validate();return config;
    }
    static int Summarize(string[] files)
    {
        Console.Write(ReportSummary.Render(files));
        return 0;
    }
}
