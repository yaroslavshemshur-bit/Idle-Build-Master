using System;
using System.IO;
using IBM.Infrastructure;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class CE18AEffectFileTests
    {
        CE12Fixture f;
        static ContentId Id(string s)=>CE12Fixture.Id(s);
        string directory; int generation;
        [SetUp] public void Setup(){f=new CE12Fixture(); directory=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"ibm-ce18a-effects-"+Guid.NewGuid().ToString("N")));generation=0;}
        [TearDown] public void Cleanup(){if(Directory.Exists(directory)&&Path.GetFileName(directory).StartsWith("ibm-ce18a-effects-",StringComparison.Ordinal))Directory.Delete(directory,true);}
        GameState Reload(GameState s)
        {
            var store=new FileSaveStore(Path.Combine(directory,(generation++).ToString()));
            f.Binding.CreateSaves(store).SaveSnapshot(s);
            var restored=f.Binding.CreateSaves(store).RestoreOrThrow();
            Assert.That(f.Encode(restored),Is.EqualTo(f.Encode(s)));
            Assert.That(restored.RequiresVerifiedMigration,Is.False);
            return restored;
        }
        CombatTimelineResult Advance(GameState s,SimTime to,int budget=50)=>CombatTimeline.Advance(s.Combat,s.Random,to,budget,f.Stats(s),new NearestCombatTargetPolicy(),f.Balance,0,1,HeroDownedAttackClockPolicy.PauseRemaining,effects:new EffectLifetimeController(f.Catalog,2),attackModifiers:new CatalogAttackModifierPolicy(f.Catalog,s.Run),hitTakenActions:new CatalogHitTakenActionPolicy(f.Catalog,s.Run));
        GameState With(GameState s,CombatTimelineResult r)=>new GameState(s.Account,s.Run,r.Combat,f.Versions,r.Random,s.Offline);
        [TestCase("P013",false)][TestCase("P016",true)][TestCase("P020",true)][TestCase("P021",false)]
        public void RealTimedEffectRoundtripsAndContinuesThroughExpiryWithoutReroll(string power,bool outgoing)
        {
            var s=f.State(2,power);CE06Fixture.Primary(s,PrimaryStatKind.Vitality,10000);s=f.Prepare(s);var actor=s.Combat.Actors[outgoing?0:1];
            s.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);var scheduler=SimulationScheduler.Restore(s.Combat.Time,s.Combat.NextScheduleSequence,s.Combat.PendingEvents);actor.NextAttackAt=s.Combat.Time;scheduler.Schedule(s.Combat.Time,0,ScheduledEventKind.Attack,new InstanceId(actor.InstanceId),actor.AttackClockRevision,actor.DefinitionId);s.Combat.PendingEvents.Clear();s.Combat.PendingEvents.AddRange(scheduler.CapturePending());CE12Fixture.Set(s.Combat,"NextScheduleSequence",scheduler.NextSequence);
            CombatTimelineResult selected=null;
            for(ulong seed=1;seed<8192;seed++){CE12Fixture.Set(s,"Random",SessionRandomState.Create(seed));var r=Advance(s,s.Combat.Time,1);if(r.Combat.Effects.Any(e=>e.DefinitionId.Value.StartsWith(power+".",StringComparison.Ordinal))){selected=r;break;}}
            Assert.That(selected,Is.Not.Null,"Bounded seed must produce the actual handler effect");s=With(s,selected);var loaded=Reload(s);Assert.That(loaded.Combat.Effects.Count,Is.EqualTo(s.Combat.Effects.Count));Assert.That(loaded.Combat.Effects.All(e=>e.OwnerActorId==(outgoing||power=="P021"?2UL:1UL)),Is.True);
            var end=s.Combat.Effects.Max(e=>e.ExpiresAt).Add(SimDuration.FromSeconds(.001));var a=With(s,Advance(s,end));var b=With(loaded,Advance(loaded,end));Assert.That(f.Encode(a),Is.EqualTo(f.Encode(b)));Reload(a);
            Assert.That(a.Account.CumulativeDamageTaken,Is.EqualTo(GameNumber.Zero),"This low-level timeline fixture has no GameSession ingestion; CE13AchievementTests covers production ingestion");
        }
        [Test] public void AlreadyFormedStarterOfferSurvivesNewDepthUnlockAndReloadWithoutOwnership()
        {
            var s=f.State();s.Account.ResetUpgrades[Id("compression")]=9;s.Account.DefeatedBosses.Add(Id("location-02.boss"));var session=new GameSession(s,f.Catalog);
            session.BeginEncounter(new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(s).Combat);session=new GameSession(f.Cleared(session.CaptureAtSafePoint()),f.Catalog);session.ResolveEncounterClear(f.Rewards);session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(f.Catalog,f.Balance));s=Reload(session.CaptureAtSafePoint());
            Assert.That(s.Run.PendingPowerOffer.Select(x=>x.Value),Is.EquivalentTo(new[]{"P001","P002","P003"}));var offer=s.Run.PendingPowerOffer.ToArray();var milestone=s.Run.ActivePowerOfferMilestoneId;var offersRng=s.Random.Offers.State;
            foreach(var id in f.Catalog.Locations[Id("location-01")].StageIds){var stage=f.Catalog.Stages[id];if(s.Run.CompletedStages.Add(id))s.Run.CompletedStageOrder.Add(id);if(!stage.IsBossStage){s.Run.StageRequiredClears[id]=1;s.Run.StageEncounterRequirements[id]=1;}}
            s.Account.DefeatedBosses.Add(Id("location-01.boss"));CE12Fixture.Set(s.Run,"SelectedStageId",Id("location-02.stage-02"));session=new GameSession(s,f.Catalog);session.BeginEncounter(new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(s).Combat);session=new GameSession(f.Cleared(session.CaptureAtSafePoint()),f.Catalog);session.ResolveEncounterClear(f.Rewards);s=Reload(session.CaptureAtSafePoint());
            Assert.That(s.Account.UnlockedPowers.Contains(Id("P011")),Is.True);Assert.That(s.Run.OwnedPowers,Is.Empty);Assert.That(s.Run.PendingPowerOffer,Is.EqualTo(offer));Assert.That(s.Run.ActivePowerOfferMilestoneId,Is.EqualTo(milestone));Assert.That(s.Random.Offers.State,Is.EqualTo(offersRng));var bytes=f.Encode(s);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
        }
        [TestCase(false)][TestCase(true)]
        public void CompletedEncounterEquipOrClaimRetainsAbsoluteHpAndRoundtripsIntoNextEncounter(bool collection)
        {
            var s=f.State(4);var stage=Id("location-04.stage-03");CE12Fixture.Set(s.Run,"SelectedStageId",stage);s.Run.StageRequiredClears[stage]=9;s.Run.StageEncounterRequirements[stage]=10;s=f.Cleared(f.Prepare(s));
            for(ulong seed=1;seed<8192;seed++){var random=SessionRandomState.Create(seed);var plan=f.Rewards.Resolve(f.Catalog.Encounters[s.Combat.EncounterId],s,Pcg32.Restore(random.Loot.State,random.Loot.Increment));if(plan.Items.Count==2){CE12Fixture.Set(s,"Random",random);break;}}
            var hero=s.Combat.Actors.Single(a=>a.IsHero);hero.Hp=hero.MaxHp.Divide(CE12Fixture.N(4));hero.RegenAnchorHp=hero.Hp;var session=new GameSession(s,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).ItemsGranted.Count,Is.EqualTo(2));
            var before=Reload(session.CaptureAtSafePoint());var item=before.Run.Inventory.Single(i=>i.DefinitionId==Id("warden-heart"));
            if(!collection&&before.Run.PendingEquipment[0]!=item.InstanceId){var first=before.Run.PendingEquipment[0];Assert.That(session.Execute(new ResolveEquipmentCommand("resolve-first",before.Revision,before.Run.RunId,first,true),purchaseBalance:f.Balance,equipmentTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));before=Reload(session.CaptureAtSafePoint());}
            GameCommand command=collection?(GameCommand)new ClaimCollectionCommand("claim",before.Revision,"C008",1):new ResolveEquipmentCommand("equip",before.Revision,before.Run.RunId,item.InstanceId,false);
            var decision=session.Execute(command,purchaseBalance:f.Balance,equipmentTransition:f.Transition,primaryStatTransition:f.Transition);Assert.That(decision.Status,Is.EqualTo(CommandStatus.Applied),decision.Reason);var after=Reload(session.CaptureAtSafePoint());hero=after.Combat.Actors.Single(a=>a.IsHero);
            Assert.That(after.Combat.Active,Is.False);Assert.That(after.Combat.EncounterRewardClaimed,Is.True);Assert.That(after.Combat.Actors.Count,Is.EqualTo(before.Combat.Actors.Count));Assert.That(hero.MaxHp,Is.EqualTo(f.Hero.Resolve(after).MaxHp));Assert.That(hero.Hp,Is.EqualTo(before.Combat.Actors[0].Hp));Assert.That(hero.MaxHp.CompareTo(before.Combat.Actors[0].MaxHp),Is.GreaterThan(0));
            Assert.That(after.Combat.NextScheduleSequence,Is.EqualTo(before.Combat.NextScheduleSequence));Assert.That(after.Combat.PendingEvents,Is.EqualTo(before.Combat.PendingEvents));Assert.That(after.Combat.PausedEvents,Is.EqualTo(before.Combat.PausedEvents));Assert.That(after.Random.Combat.State,Is.EqualTo(before.Random.Combat.State));
            session=new GameSession(after,f.Catalog);var bytes=f.Encode(after);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(session.Execute(command,purchaseBalance:f.Balance,equipmentTransition:f.Transition,primaryStatTransition:f.Transition).Status,Is.EqualTo(CommandStatus.AlreadyApplied));Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            session.BeginEncounter(new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(after).Combat);var next=Reload(session.CaptureAtSafePoint());Assert.That(next.Combat.Active,Is.True);Assert.That(next.Combat.Actors.Single(a=>a.IsHero).Hp,Is.EqualTo(hero.Hp));Assert.That(next.Run.NextItemSequence,Is.EqualTo(after.Run.NextItemSequence));
        }
        [TestCase("quarry-sigil",2)][TestCase("scout-charm",3)][TestCase("warden-heart",4)]
        public void NamedItemQueueEquipSelectionAndCarryRoundtripOnProductionFiles(string item,int location)
        {
            var s=f.State(location);CE08Fixture.Pending(s,item,1,120,"location-0"+location);
            CE12Fixture.Set(s.Account,"ResetUnlocked",true);CE12Fixture.Set(s.Run,"HighestResetDepth",150);
            s.Account.Shop.Carry=1;s=Reload(s);
            Assert.That(s.Run.PendingEquipment,Is.EqualTo(new ulong[]{1}));
            var session=f.Binding.CreateSession(s);
            var equip=new ResolveEquipmentCommand("equip-named",s.Revision,s.Run.RunId,1,false);
            Assert.That(session.Execute(equip,purchaseBalance:f.Balance,equipmentTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));
            s=Reload(session.CaptureAtSafePoint());session=f.Binding.CreateSession(s);
            Assert.That(session.Execute(new CarrySelectionCommand("carry-named",s.Revision,s.Run.RunId,1,true)).Status,Is.EqualTo(CommandStatus.Applied));
            s=Reload(session.CaptureAtSafePoint());session=f.Binding.CreateSession(s);
            var reset=f.Reset(session);Assert.That(session.Execute(reset,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));
            s=Reload(session.CaptureAtSafePoint());
            Assert.That(s.Run.Inventory.Count,Is.EqualTo(1));Assert.That(s.Run.Inventory[0].DefinitionId,Is.EqualTo(Id(item)));
            Assert.That(s.Run.Inventory[0].InstanceId,Is.EqualTo(1));Assert.That(s.Run.PendingEquipment,Is.Empty);
            session=f.Binding.CreateSession(s);var before=f.Encode(s);
            Assert.That(session.Execute(reset,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(before));
        }
    }
}
