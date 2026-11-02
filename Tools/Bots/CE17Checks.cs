using System.Diagnostics;
using System.Text.Json;
using IBM.Application;
using IBM.Domain;

namespace Bots;

// Controlled adapter/oracle inputs, never selected by a CLI config or fed to a policy.
internal static class CE17Checks
{
    static ContentId Id(string id)=>new(id);
    static string Snapshot(Engine e,GameSession s)=>Program.Hash(JsonSerializer.Serialize(GameSnapshotDto.FromState(s.CaptureAtSafePoint(),e.Content.MechanicalHash),Program.Compact));
    internal static GameSession Boss4Ready(Engine e)
    {
        var s=e.Create(17).CaptureAtSafePoint();
        foreach(var loc in e.Content.Locations.Values)foreach(var id in loc.StageIds)
        {
            var stage=e.Content.Stages[id];if(id==Id("location-04.boss"))continue;
            s.Run.CompletedStages.Add(id);s.Run.CompletedStageOrder.Add(id);
            if(stage.IsBossStage)s.Account.DefeatedBosses.Add(id);
            else{s.Run.StageRequiredClears[id]=1;s.Run.StageEncounterRequirements[id]=1;}
        }
        s.Run.SelectedStageId=Id("location-04.boss");s.Account.DiscoveredStages.Add(s.Run.SelectedStageId);
        s.Account.ResetUpgrades[Id("compression")]=9;s.Account.ResetUpgrades[Id("powers")]=4;
        foreach(string stat in new[]{"str","vit","agi","dex"})s.Account.ResetUpgrades[Id(stat)]=1000000000;
        s.Account.CompletedRunCount=1;s.Account.ResetPoints=GameNumber.Parse("1","30");
        foreach(var stat in Enum.GetValues<PrimaryStatKind>())s.Run.PurchasedStats[PrimaryStatProgression.Id(stat)]=1000000000;
        foreach(string power in new[]{"P001","P002","P003","P004"}){s.Run.OwnedPowers.Add(Id(power));s.Account.UnlockedPowers.Add(Id(power));}
        s.Account.ProgressExpTier=28;
        return e.Restore(s);
    }
    public static int Run(string root,Engine e,Action<string,bool> check)
    {
        int count=0;void Check(string name,bool passed){check("CE17 "+name,passed);count++;}
        using(var production=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"Docs/ContentExpansion/Evidence/CE12/Compiled-Catalog-100.json"))))
        {
            Check("compiled hashes match Unity production evidence",e.Content.MechanicalHash==production.RootElement.GetProperty("mechanicalHash").GetString()&&e.Balance.MechanicalHash==production.RootElement.GetProperty("balanceHash").GetString());
        }
        Check("production graph and stamp",e.Content.Locations.Count==4&&e.Content.Stages.Count==44&&e.Content.Encounters.Count==404&&e.Content.Powers.Count==100&&e.Content.Items.Count==10&&e.Versions.Equals(new VersionStamp(7,4,2,1,"content-expansion-v1")));
        Check("strict reader no omissions",AssetReader.AuthoredDefaults.Count==0);
        foreach(string id in new[]{"P005.block-bypass","P007.block-bypass"})Check(id+" real operation",e.Content.Effects[Id(id)].Operation==EffectOperation.IgnoreBlock);
        Check("P009 real Accuracy selector",e.Content.Effects[Id("P009.accuracy")].StatTarget==CombatStat.Accuracy);
        Check("source hash reproducible",Program.SourceHash(root)==Program.SourceHash(root)&&Program.SourceHash(root).Length==64);
        var bad=new[]{new Config{CampaignGoal="other"},new Config{TimeService="local_clock"},new Config{CarrySlots=3},new Config{UseCarryAd=true},new Config{ShopPriority=["missing"]},new Config{PowerPriority=["P101"]},new Config{Specialty="4"}};
        foreach(var c in bad){bool rejected=false;try{c.Validate();}catch(ArgumentException){rejected=true;}Check("invalid config rejected "+count,rejected);}
        foreach(var json in new[]{"{\"Seed\":1,\"Seed\":2}","{\"Unknown\":1}","{\"Specialty\":\"0\"}"})
        {bool rejected=false;try{Program.ReadConfig(json);}catch(Exception x)when(x is FormatException or ArgumentException or JsonException){rejected=true;}Check("strict config JSON "+count,rejected);}

        var session=e.Create(17);var transition=e.Transition();
        CommandResult Execute(GameCommand cmd)=>session.ExecutePersisted(cmd,_=>{},e.Balance,transition,transition);
        // Same production P013 effect, applied and expired within one batch; no probe catalog.
        var peak=e.Create(17).CaptureAtSafePoint();peak.Run.OwnedPowers.Add(Id("P013"));peak.Account.UnlockedPowers.Add(Id("P013"));
        peak.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Strength)]=998;peak.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)]=999999;
        peak.Account.CumulativeDamageTaken=GameNumber.Parse("9999999999","-6");
        var credit=Id("location-01.normal-choice");peak.Run.TriggeredMilestones.Add(credit);peak.Run.PendingPowerChoiceMilestones.Add(credit);
        session=e.Restore(peak);session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(e.Content,e.Balance));peak=session.CaptureAtSafePoint();
        session.BeginEncounter(new CatalogEncounterFactory(e.Content,e.Balance,0,3).Prepare(peak).Combat);peak=session.CaptureAtSafePoint();
        peak.Combat.PendingEvents.Clear();var scheduler=new SimulationScheduler(peak.Combat.Time,peak.Combat.NextScheduleSequence);
        foreach(var actor in peak.Combat.Actors){actor.AttackClockRevision++;actor.NextAttackAt=new SimTime(actor.IsHero?1:0);scheduler.Schedule(actor.NextAttackAt,0,ScheduledEventKind.Attack,new InstanceId(actor.InstanceId),actor.AttackClockRevision,actor.DefinitionId);}
        peak.Combat.NextScheduleSequence=scheduler.NextSequence;peak.Combat.PendingEvents.AddRange(scheduler.CapturePending());
        var whole=e.Restore(peak);var split=e.Restore(peak);e.Loop(whole,1000).Advance(SimDuration.FromSeconds(5));e.Loop(split,1000).Advance(SimDuration.FromSeconds(0));
        Check("committed temporary peak seen before expiry",split.CaptureAtSafePoint().Account.UnlockedPowers.Contains(Id("P014"))&&split.CaptureAtSafePoint().Combat.Effects.Any(x=>x.DefinitionId==Id("P013.str")));
        split=e.Restore(GameSnapshotDto.FromState(split.CaptureAtSafePoint(),e.Content.MechanicalHash).ToState(e.Content,e.Versions));e.Loop(split,1000).Advance(SimDuration.FromSeconds(5));
        var w=whole.CaptureAtSafePoint();var p=split.CaptureAtSafePoint();
        Check("long batch equals split account damage peaks and RNG",w.Combat.Effects.Count==0&&p.Combat.Effects.Count==0&&w.Account.UnlockedPowers.SetEquals(p.Account.UnlockedPowers)&&w.Account.CumulativeDamageTaken==p.Account.CumulativeDamageTaken&&w.Random.Combat.State==p.Random.Combat.State);
        Check("damage gate bound and saved offer unchanged",w.Account.UnlockedPowers.Contains(Id("P025"))&&w.Run.PendingPowerOffer.SequenceEqual(peak.Run.PendingPowerOffer)&&w.Random.Offers.State==peak.Random.Offers.State);
        var changed=w.Copy();changed.Account.ProgressExpTier=1;Check("digest contains Progress",Snapshot(e,whole)!=Snapshot(e,e.Restore(changed)));
        changed=w.Copy();changed.Account.CumulativeDamageTaken=changed.Account.CumulativeDamageTaken.Add(GameNumber.One);Check("digest contains cumulative damage",Snapshot(e,whole)!=Snapshot(e,e.Restore(changed)));
        var snapshot=GameSnapshotDto.FromState(w,e.Content.MechanicalHash);snapshot.progressExpTier=null;bool rejectedMarker=false;try{snapshot.ToState(e.Content,e.Versions);}catch(IncompatibleSaveException){rejectedMarker=true;}Check("strict missing Progress marker",rejectedMarker);
        session=e.Create(17);
        var none=new LabServices(session,e,new Config{DailyClaims=true},Execute);string before=Snapshot(e,session);
        Check("no daily or active credit without HTTPS stub",!none.Tick(0,true)&&!none.Tick(900_000_000,true)&&Snapshot(e,session)==before);
        var services=new LabServices(session,e,new Config{TimeService="verified_stub",DailyClaims=true,AdService="verified_stub"},Execute);
        Check("fresh proof login claim",services.Tick(0,true)&&session.ReadRewards().Balance==5);
        services.Tick(900_000_000,true);Check("active daily uses actual commands",session.ReadRewards().ActiveDays==1&&session.ReadRewards().Balance==20&&services.DailyClaims==2);
        before=Snapshot(e,session);services.Tick(900_000_000,true);Check("daily retry no duplicate",Snapshot(e,session)==before);
        services.Tick(900_000_000,false);
        services.Tick(86400_000_000,false);Check("missed day does not earn active day",session.ReadRewards().ActiveDays==1&&!session.ReadRewards().ActiveCompleted);
        var dto=GameSnapshotDto.FromState(session.CaptureAtSafePoint(),e.Content.MechanicalHash);var restored=dto.ToState(e.Content,e.Versions);session=e.Restore(restored);
        Check("strict DTO roundtrip CE13 marker and wallet",Snapshot(e,session)==Program.Hash(JsonSerializer.Serialize(dto,Program.Compact)));
        before=Snapshot(e,session);var noProof=new RewardTimeCommand("no-proof",session.ReadView().Revision,LabServices.Utc(86400_000_000).Ticks,LabServices.Utc(86400_000_000).Ticks,true,claim:1);
        Check("engine rejects claim without fresh proof",Execute(noProof).Reason=="FreshTimeRequired"&&Snapshot(e,session)==before);

        // Already-completed ordinary farm; a frozen battle must remain byte-identical.
        var input=e.Create(17).CaptureAtSafePoint();var first=e.Content.Stages[e.Content.StartingStageId];input.Run.CompletedStages.Add(first.Id);input.Run.CompletedStageOrder.Add(first.Id);input.Run.StageRequiredClears[first.Id]=10;input.Run.StageEncounterRequirements[first.Id]=10;
        input.Run.OfflineTargetStageId=first.Id;input.Account.ProgressExpTier=7;input.Account.CumulativeDamageTaken=GameNumber.FromInt64(12345);
        session=e.Restore(input);session.BeginEncounter(new CatalogEncounterFactory(e.Content,e.Balance,0,3).Prepare(input).Combat);
        var frozen=session.CaptureAtSafePoint();services=new LabServices(session,e,new Config{AdService="verified_stub"},Execute);services.Depart(0);var offline=services.Return(3600_000_000);var after=session.CaptureAtSafePoint();
        Check("offline actual settlement frozen combat",offline.VirtualClears>0&&after.Combat.Time.Equals(frozen.Combat.Time)&&after.Random.Combat.State==frozen.Random.Combat.State&&after.Account.CumulativeDamageTaken==frozen.Account.CumulativeDamageTaken&&after.Account.ProgressExpTier==7);
        before=Snapshot(e,session);Check("offline repeat once",!services.Return(3600_000_000).Applied&&before==Snapshot(e,session));
        var exp=after.Run.Exp;Check("verified offline ad uses same grant command",services.VerifiedAd(3600_000_000,"offline.exp")&&session.CaptureAtSafePoint().Run.Exp==exp.Add(offline.ExpGranted));
        before=Snapshot(e,session);Check("paid offline target closed",!services.VerifiedAd(3600_000_000,"offline.exp")&&Snapshot(e,session)==before);

        // Earned rights/finite funds are controlled test inputs, never a runner wallet grant.
        input=e.Create(17).CaptureAtSafePoint();input.Account.ResetUnlocked=true;input.Account.Rewards.Balance=3000;input.Account.CollectionCounters[Id("C002")]=100;
        session=e.Restore(input);Check("carry paid-right locked before manual claim",!session.QuoteShop("carry").Unlocked);
        var early=e.Restore(input);var earlyAd=new LabServices(early,e,new Config{AdService="verified_stub"},cmd=>early.ExecutePersisted(cmd,_=>{},e.Balance,transition,transition));
        Check("0 plus ad without paid-right unlock",earlyAd.CarryAd(0)&&early.ReadResetPreparation(e.Balance).CarryCapacity==1&&!early.QuoteShop("carry").Unlocked);
        Execute(new ClaimCollectionCommand("unlock-equip",session.ReadView().Revision));
        for(int slots=0;slots<=2;slots++)
        {
            Check("real permanent slots "+slots,session.ReadShop().Carry==slots);
            var branch=e.Restore(session.CaptureAtSafePoint());var branchAd=new LabServices(branch,e,new Config{AdService="verified_stub"},cmd=>branch.ExecutePersisted(cmd,_=>{},e.Balance,transition,transition));
            Check("permanent slots plus actual ad "+slots,branchAd.CarryAd(0)&&branch.ReadResetPreparation(e.Balance).CarryCapacity==slots+1);
            if(slots<2){var q=session.QuoteShop("carry");var cmd=new PurchaseShopCommand("slot-"+slots,session.ReadView().Revision,q);Check("shop debit and monotonic duplicate "+slots,Execute(cmd).Status==CommandStatus.Applied&&Execute(cmd).Status==CommandStatus.AlreadyApplied);}
        }
        // Use actual item slots from the compiled definitions rather than a copied slot table.
        input=session.CaptureAtSafePoint();foreach(var id in e.Content.Items.Keys.Where(x=>x.Value.StartsWith("procedural-",StringComparison.Ordinal)).Take(3))
        {
            var item=new ItemInstanceState{InstanceId=input.Run.NextItemSequence++,DefinitionId=id,ItemLevel=1,SourceLocationId=e.Content.Locations.Keys.Order().First()};
            input.Run.Inventory.Add(item);input.Run.EquippedItems[e.Content.Items[id].Slot]=item.InstanceId;
        }
        session=e.Restore(input);services=new LabServices(session,e,new Config{AdService="verified_stub"},Execute);
        Check("authorized +ad right",services.CarryAd(0)&&session.ReadResetPreparation(e.Balance).CarryCapacity==3);
        before=Snapshot(e,session);Check("ad right cannot repeat",!services.CarryAd(0)&&before==Snapshot(e,session));
        var selected=session.ReadResetPreparation(e.Balance).Equipment.Select(x=>x.InstanceId).ToArray();
        foreach(var id in selected)Execute(new CarrySelectionCommand("select-"+id,session.ReadView().Revision,session.ReadResetPreparation(e.Balance).RunId,id,true));
        var prep=session.ReadResetPreparation(e.Balance);var reset=new ConfirmResetCommand("carry-reset",session.ReadView().Revision,prep.RunId,prep.ContextId,[],"carry-next",18,Engine.Epoch);
        Check("selected items survive actual reset",Execute(reset).Status==CommandStatus.Applied&&selected.All(id=>session.CaptureAtSafePoint().Run.Inventory.Any(x=>x.InstanceId==id)));
        Check("temporary right consumed once",session.ReadShop().Carry==2&&!session.CaptureAtSafePoint().Run.TemporaryCarry&&Execute(reset).Status==CommandStatus.AlreadyApplied);

        // Controlled completed-combat inputs exercise all production clear commands, not a campaign.
        var route=e.Create(17).CaptureAtSafePoint();route.Account.DefeatedBosses.Add(Id("location-02.boss"));route.Account.ResetUpgrades[Id("compression")]=9;session=e.Restore(route);
        int clears=0;bool firstTierPayout=false;
        foreach(var loc in e.Content.Locations.Values.OrderBy(x=>x.Id))foreach(var id in loc.StageIds)
        {
            var old=session.CaptureAtSafePoint();var prepared=new CatalogEncounterFactory(e.Content,e.Balance,0,3).Prepare(old).Combat;
            session.BeginEncounter(prepared);var cleared=session.CaptureAtSafePoint();foreach(var enemy in cleared.Combat.Actors.Where(x=>!x.IsHero)){enemy.Hp=GameNumber.Zero;enemy.RegenAnchorHp=GameNumber.Zero;enemy.Life=ActorLifeState.Dead;}cleared.Combat.Active=false;session=e.Restore(cleared);
            var payout=session.ResolveEncounterClear(e.Rewards);clears++;var current=session.CaptureAtSafePoint();
            if(old.Account.ProgressExpTier==0&&current.Account.ProgressExpTier==1)firstTierPayout=payout.ExpGranted==e.Content.Encounters[cleared.Combat.EncounterId].ExpBudget;
            if(session.ResolveEncounterClear(e.Rewards).Applied)throw new Exception("Duplicate route clear paid");
        }
        Check("all 28 Progress tiers through standalone production clear",clears==44&&session.CaptureAtSafePoint().Account.ProgressExpTier==28&&firstTierPayout);
        var policy=new Policy(new Config{Strategy="specialist",Specialty="Dexterity",PowerPriority=["P003","P001","P002"]});
        var preference=e.Create(17).CaptureAtSafePoint();preference.Run.Exp=GameNumber.FromInt64(100);session=e.Restore(preference);
        Observation Read()=>new(session.ReadHeroScreen(e.Balance,1),session.ReadPendingEquipment(e.Balance),session.ReadResetPreparation(e.Balance),session.ReadCollections(),ShopCatalog.Products.Select(session.QuoteShop).ToArray(),session.ReadResetScreen(),session.ReadWorldScreen(),session.IsAuthoredWorldCompleted());
        Check("declared alternate stat preference uses projection",policy.Decide(Read(),0,-1_000_000,0)?.Target=="Dexterity");
        preference=e.Create(17).CaptureAtSafePoint();preference.Run.OwnedPowers.UnionWith(new[]{Id("P001"),Id("P002"),Id("P003")});preference.Account.UnlockedPowers.Add(Id("P025"));
        preference.Run.TriggeredMilestones.Add(credit);preference.Run.PendingPowerChoiceMilestones.Add(credit);session=e.Restore(preference);session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(e.Content,e.Balance));
        var powerPolicy=new Policy(new Config{PowerPriority=["P025","P003"]});var intent=powerPolicy.Decide(Read(),0,0,0);
        Check("new build preference respects actual offer and command",intent?.Kind=="power"&&intent.Target=="P025"&&Execute(new ChoosePowerCommand("choose-radiation",session.ReadView().Revision,Id(intent.Target))).Status==CommandStatus.Applied);

        var config=new Config{CampaignGoal="first_world_complete",VirtualSeconds=30,WallSeconds=60,ResetIntervalSeconds=1,ResetOnlyAfterWorld=true};session=Boss4Ready(e);
        var firstWorld=Program.Simulate(e,config,Stopwatch.StartNew(),()=>false,session);
        Console.WriteLine($"CE17 terminal fixture: {firstWorld.Stop}, time={firstWorld.VirtualMicroseconds}, actions={firstWorld.Actions}, error={firstWorld.Error}");
        Check("first world stops on actual Boss4",firstWorld.Stop=="authored_world_complete"&&firstWorld.Resets==0&&firstWorld.Milestones.ContainsKey("stage:location-04.boss"));
        var terminal=session.CaptureAtSafePoint();before=Snapshot(e,session);Check("Boss4 reward cannot repeat",!session.ResolveEncounterClear(e.Rewards).Applied&&Snapshot(e,session)==before);
        var wait=Program.Simulate(e,config with{CampaignGoal="account_lifecycle",PostWorldAction="wait",VirtualSeconds=4},Stopwatch.StartNew(),()=>false,e.Restore(terminal));
        Check("terminal idle advances lab time without busy loop",wait.Stop=="virtual_limit"&&wait.VirtualMicroseconds==4_000_000&&wait.Actions==0&&wait.Steps<=6&&wait.IdleMicroseconds==4_000_000&&wait.CompletedFights==0&&wait.ExpEarned=="0e0");
        var inactive=Program.Simulate(e,config with{CampaignGoal="account_lifecycle",Activity="periodic",ActiveSeconds=1,CycleSeconds=5,VirtualSeconds=4},Stopwatch.StartNew(),()=>false,Boss4Ready(e));
        Check("post-Boss4 waits for next decision window",inactive.Stop=="virtual_limit"&&inactive.FarmCommands==0&&inactive.IdleMicroseconds>0&&inactive.Milestones.ContainsKey("stage:location-04.boss"));
        var lifecycleConfig=config with{CampaignGoal="account_lifecycle",ResetOnlyAfterWorld=true,ResetIntervalSeconds=3,VirtualSeconds=180,MaxActions=10000,MaxEvents=100000,ResetUpgradePriority=["amp.str"],PowerPriority=["P001","P002","P003","P004"]};
        var lifecycle=Program.Simulate(e,lifecycleConfig,Stopwatch.StartNew(),()=>false,e.Restore(terminal));
        Console.WriteLine($"CE17 lifecycle fixture: {lifecycle.Stop}, time={lifecycle.VirtualMicroseconds}, resets={lifecycle.Resets}, farm={lifecycle.FarmCommands}, Boss4={lifecycle.BossClearCounts["location-04.boss"]}, error={lifecycle.Error}");
        Check("Boss4 farm reset repeat passage bounded",lifecycle.Stop=="virtual_limit"&&lifecycle.FarmCommands>0&&lifecycle.Resets>=2&&lifecycle.ResetUpgradePurchases>0&&lifecycle.Rejected==0&&lifecycle.BossClearCounts["location-04.boss"]>=1&&lifecycle.ProgressTiersApplied==0);
        Check("post-world keeps Progress and amplifier access",lifecycle.Milestones.ContainsKey("gate:amp.str")&&JsonSerializer.Serialize(lifecycle.Final,Program.Compact).Contains("\"progressExpTier\":28"));
        var repeat=Program.Simulate(e,lifecycleConfig,Stopwatch.StartNew(),()=>false,e.Restore(terminal));
        Check("lifecycle deterministic digest and metrics",JsonSerializer.Serialize(lifecycle,Program.Compact)==JsonSerializer.Serialize(repeat,Program.Compact));
        return count;
    }
}
