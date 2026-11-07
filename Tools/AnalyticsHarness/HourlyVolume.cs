using System.Text;
using System.Text.Json;
using System.Runtime.ExceptionServices;
using IBM.Application;
using IBM.Domain;

static partial class Harness
{
    public static int RunHourlyVolume()
    {
        var boss = Engine.Content.Stages.Values.Where(x => x.IsBossStage)
            .OrderBy(x => x.Id.Value, StringComparer.Ordinal).First();
        var endless = EndlessState(0);
        foreach (var stat in Enum.GetValues<PrimaryStatKind>())
            endless.Run.PurchasedStats[PrimaryStatProgression.Id(stat)] = 100_000;
        var pushEndless = EndlessState(0);
        PrepareEndlessPush(pushEndless);

        var results = new[]
        {
            MeasureHour("campaign", Session(), true, true),
            MeasureHour("boss", Session(state =>
            {
                state.Run.SelectedStageId = boss.Id;
                state.Account.DiscoveredStages.Add(boss.Id);
                state.Run.AutoPush = false;
            }), false, false),
            MeasureHour("endless-stall", Engine.Restore(endless), false, true),
            MeasureHour("endless-push", Engine.Restore(pushEndless), false, true)
        };
        string path = Path.Combine(Output(), "hourly-volume.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            scope = "Local .NET game loop, seed 7301, step 250 ms, memory recording provider, P1 off",
            results
        }, new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine(path);
        return 0;
    }

    static void PrepareEndlessPush(GameState state)
    {
        var factory = new CatalogEncounterFactory(Engine.Content, Engine.Balance,
            Engine.Integer("gameplay.priority.attack"), Engine.Integer("gameplay.priority.boss"));
        var enemyStats = new CatalogEnemyStatsProvider(Engine.Content, Engine.Balance);
        var heroStats = new CatalogHeroStatSnapshotProvider(Engine.Content, Engine.Balance);
        var encounter = factory.Prepare(state);
        var target = enemyStats.Resolve(encounter.Combat.Actors.First(x => !x.IsHero), encounter.Combat);
        long low = 100_000, high = 100_000;
        while (!CanFight(high))
        {
            low = high;
            high = checked(high * 2);
        }
        while (high - low > 1)
        {
            long mid = low + (high - low) / 2;
            if (CanFight(mid)) high = mid;
            else low = mid;
        }
        CanFight(high);

        bool CanFight(long count)
        {
            foreach (var stat in Enum.GetValues<PrimaryStatKind>())
                state.Run.PurchasedStats[PrimaryStatProgression.Id(stat)] = count;
            var hero = heroStats.Resolve(state);
            return hero.MaxDamage.Multiply(GameNumber.FromInt64(10)).CompareTo(target.MaxHp) >= 0 &&
                hero.MaxHp.CompareTo(target.MaxDamage.Multiply(GameNumber.FromInt64(3))) >= 0 &&
                hero.Accuracy.CompareTo(target.Evasion) >= 0;
        }
    }

    static object MeasureHour(string scenario, GameSession session, bool newProfile, bool decisions)
    {
        var errors = new Dictionary<string, int>(StringComparer.Ordinal);
        AppDomain.CurrentDomain.FirstChanceException += RecordError;
        try { return MeasureHourCore(scenario, session, newProfile, decisions, errors); }
        finally { AppDomain.CurrentDomain.FirstChanceException -= RecordError; }

        void RecordError(object sender, FirstChanceExceptionEventArgs args)
        {
            var error = args.Exception;
            if (error.StackTrace?.Contains("IBM.Analytics.", StringComparison.Ordinal) != true) return;
            string key = error.GetType().Name + ": " + error.Message;
            errors[key] = errors.GetValueOrDefault(key) + 1;
        }
    }

    static object MeasureHourCore(string scenario, GameSession session, bool newProfile, bool decisions,
        Dictionary<string, int> errors)
    {
        using var rig = new Rig(session, newProfile: newProfile);
        var loop = Engine.Loop(session, 128);
        var transition = Engine.Transition();
        var initial = session.CaptureAtSafePoint();
        var step = SimDuration.FromSeconds(0.25);
        int operation = 0, bossSteps = 0, ordinarySteps = 0, endlessSteps = 0;
        int purchases = 0, choices = 0, equipmentDecisions = 0, claims = 0;
        int peakQueue = 0;
        rig.Drain();
        int startupEvents = rig.Good.Events.Count;

        for (int i = 0; i < 14_400; i++)
        {
            var state = session.CaptureAtSafePoint();
            if (decisions)
            {
                if (state.Run.PendingPowerOffer.Count > 0)
                {
                    Apply(new ChoosePowerCommand(Id(), state.Revision, state.Run.PendingPowerOffer[0]));
                    choices++;
                    state = session.CaptureAtSafePoint();
                }
                if (state.Run.PendingEquipment.Count > 0)
                {
                    var candidate = state.Run.Inventory.Single(item => item.InstanceId == state.Run.PendingEquipment[0]);
                    var slot = Engine.Content.Items[candidate.DefinitionId].Slot;
                    ulong currentId = state.Run.EquippedItems.GetValueOrDefault(slot);
                    bool sell = currentId != 0 && state.Run.Inventory.Single(item => item.InstanceId == currentId).ItemLevel >= candidate.ItemLevel;
                    Apply(new ResolveEquipmentCommand(Id(), state.Revision, state.Run.RunId, candidate.InstanceId, sell));
                    equipmentDecisions++;
                    state = session.CaptureAtSafePoint();
                }
                if (i % 60 == 0)
                {
                    var share = state.Run.Exp.Divide(GameNumber.FromInt64(4));
                    foreach (var stat in Enum.GetValues<PrimaryStatKind>())
                    {
                        long owned = state.Run.PurchasedStats.GetValueOrDefault(PrimaryStatProgression.Id(stat));
                        long count = StatPurchaseQuote.Affordable(stat, owned, GameNumber.Min(share, state.Run.Exp), Engine.Balance);
                        if (count == 0) continue;
                        Apply(new BuyStatUpgradeCommand(Id(), state.Revision, stat, count));
                        purchases++;
                        state = session.CaptureAtSafePoint();
                    }
                }
                if (i % 240 == 0 && session.ReadCollections().Available > 0)
                {
                    Apply(new ClaimCollectionCommand(Id(), state.Revision));
                    claims++;
                    state = session.CaptureAtSafePoint();
                }
            }

            if (EndlessContent.IsStage(state.Run.SelectedStageId)) endlessSteps++;
            else if (Engine.Content.Stages[state.Run.SelectedStageId].IsBossStage) bossSteps++;
            else ordinarySteps++;
            rig.Clock.Advance(0.25);
            loop.Advance(step);
            peakQueue = Math.Max(peakQueue, rig.Manager.Router.Count);
            rig.Manager.Pump();
            rig.Drain();
        }

        rig.Manager.SetPaused(true);
        rig.Drain();
        var events = rig.Good.Events;
        var diagnostics = rig.Manager.Diagnostics;
        Check(rig.Manager.AccountActiveSeconds == 3600, scenario + " active time");
        Check(rig.Manager.Router.Count == 0 && events.Count == diagnostics.Emitted,
            scenario + " recording provider did not drain every emitted event");

        var final = session.CaptureAtSafePoint();
        var types = events.GroupBy(x => x.Name)
            .Select(g => new { name = g.Key, count = g.Count(), bytes = g.Sum(e => Encoding.UTF8.GetByteCount(e.Json)) })
            .OrderByDescending(x => x.bytes).ThenBy(x => x.name, StringComparer.Ordinal).ToArray();
        int payloadBytes = types.Sum(x => x.bytes);
        long Sum(IEnumerable<IBM.Analytics.AnalyticsEnvelope> rows,string key)=>rows.Sum(e=>(long)e.Values[key]);
        var walls=events.Where(e=>e.Name=="wall_slice"&&(string)e.Values["attempt_id"]!="none").ToArray();
        var endless=events.Where(e=>e.Name=="endless_slice").ToArray();
        var detailedDowns=events.Where(e=>e.Name=="hero_down").ToArray();
        var detailedRevives=events.Where(e=>e.Name=="hero_revive").ToArray();
        long bossDowns=Sum(walls,"downs"),bossRevives=Sum(walls,"revives"),endlessDowns=Sum(endless,"downs");
        long campaignDowns=detailedDowns.Count(e=>(string)e.Values["attempt_id"]=="none");
        long campaignRevives=detailedRevives.Count(e=>(string)e.Values["attempt_id"]=="none");
        double recoveryTotal=walls.Sum(e=>(double)e.Values["recovery_total_s"]);
        double recoveryMax=walls.Select(e=>(double)e.Values["recovery_max_s"]).DefaultIfEmpty().Max();
        Check(bossDowns==rig.Oracle.BossDowns&&bossRevives==rig.Oracle.BossRevives&&
            Math.Abs(recoveryTotal-rig.Oracle.BossRecoveryTotal)<1e-7&&Math.Abs(recoveryMax-rig.Oracle.BossRecoveryMax)<1e-7,
            scenario+" boss wall totals versus committed life facts");
        Check(campaignDowns==rig.Oracle.CampaignDowns&&campaignRevives==rig.Oracle.CampaignRevives&&
            endlessDowns==rig.Oracle.EndlessDowns&&Sum(endless,"clears")==rig.Oracle.EndlessClears,
            scenario+" ordinary and Endless totals versus committed facts");
        Check(Math.Abs(endless.Sum(e=>(double)e.Values["active_s"])-endlessSteps/4d)<1e-6,scenario+" exact Endless active time");
        Check(detailedDowns.Concat(detailedRevives).Where(e=>(string)e.Values["attempt_id"]!="none")
            .GroupBy(e=>(e.Name,e.Values["attempt_id"])).All(g=>g.Count()==1),scenario+" at most one detailed pair per attempt");
        Check(session.TelemetryErrors==0&&diagnostics.Invalid==0&&diagnostics.DroppedCore==0&&diagnostics.IncompleteWindows==0,scenario+" telemetry completeness");
        File.WriteAllLines(Path.Combine(Output(),"hourly-"+scenario+".jsonl"),events.Select(e=>e.Json));
        Console.WriteLine($"{scenario}: {events.Count} events, {payloadBytes} bytes, D{final.Run.HighestResetDepth}, E{final.Run.EndlessCleared}, boss seconds {bossSteps / 4.0}");
        Console.WriteLine($"  Diagnostics: source errors={session.TelemetryErrors}, invalid={diagnostics.Invalid}, dropped={diagnostics.DroppedCore}, incomplete={diagnostics.IncompleteWindows}");
        foreach (var error in errors) Console.WriteLine($"  {error.Value} x {error.Key}");
        return new
        {
            scenario,
            activeSeconds = rig.Manager.AccountActiveSeconds,
            modeSeconds = new { campaign = ordinarySteps / 4.0, boss = bossSteps / 4.0, endless = endlessSteps / 4.0 },
            initialStage = initial.Run.SelectedStageId.Value,
            initialStats = initial.Run.PurchasedStats.ToDictionary(x => x.Key.Value, x => x.Value),
            finalStage = final.Run.SelectedStageId.Value,
            finalDepth = final.Run.HighestResetDepth,
            endlessCleared = final.Run.EndlessCleared,
            simSeconds = final.Combat.Time.Microseconds / 1_000_000.0,
            bossWins = events.Count(x => x.Name == "boss_exit" && (string)x.Values["result"] == "win"),
            downs = campaignDowns+bossDowns+endlessDowns,
            downsByMode = new { campaignDowns,bossDowns,endlessDowns },
            revives = new { campaignRevives,bossRevives },
            bossRecovery = new { recoveryTotal,recoveryMax },
            detailedDowns = detailedDowns.Length,
            detailedRevives = detailedRevives.Length,
            decisions = new { purchases, choices, equipmentDecisions, claims },
            events = events.Count,
            startupEvents,
            payloadBytes,
            peakQueue,
            drops = diagnostics.DroppedCore,
            sourceErrors = session.TelemetryErrors,
            invalid = diagnostics.Invalid,
            incomplete = diagnostics.IncompleteWindows,
            errors,
            checkpoints = events.Count(x => x.Name == "build_header"),
            buildRows = types.Where(x => x.name.StartsWith("build_", StringComparison.Ordinal)).Sum(x => x.count),
            buildBytes = types.Where(x => x.name.StartsWith("build_", StringComparison.Ordinal)).Sum(x => x.bytes),
            types
        };

        string Id() => "hour-" + ++operation;
        void Apply(GameCommand command) =>
            Applied(session.ExecutePersisted(command, _ => { }, Engine.Balance, transition, transition));
    }
}
