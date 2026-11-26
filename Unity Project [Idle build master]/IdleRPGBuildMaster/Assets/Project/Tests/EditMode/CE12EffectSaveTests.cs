using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class CE12EffectSaveTests
    {
        CE12Fixture f;
        static ContentId Id(string s)=>CE12Fixture.Id(s);
        [SetUp] public void Setup()=>f=new CE12Fixture();
        CombatTimelineResult Advance(GameState s,SimTime to,int budget=50)=>CombatTimeline.Advance(s.Combat,s.Random,to,budget,f.Stats(s),new NearestCombatTargetPolicy(),f.Balance,0,1,HeroDownedAttackClockPolicy.PauseRemaining,effects:new EffectLifetimeController(f.Catalog,2),attackModifiers:new CatalogAttackModifierPolicy(f.Catalog,s.Run),hitTakenActions:new CatalogHitTakenActionPolicy(f.Catalog,s.Run));
        GameState With(GameState s,CombatTimelineResult r)=>new GameState(s.Account,s.Run,r.Combat,f.Versions,r.Random,s.Offline);
        [TestCase("P013",false)][TestCase("P016",true)][TestCase("P020",true)][TestCase("P021",false)]
        public void RealTimedEffectRoundtripsAndContinuesThroughExpiryWithoutReroll(string power,bool outgoing)
        {
            var s=f.State(2,power);CE06Fixture.Primary(s,PrimaryStatKind.Vitality,10000);s=f.Prepare(s);var actor=s.Combat.Actors[outgoing?0:1];
            s.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);var scheduler=SimulationScheduler.Restore(s.Combat.Time,s.Combat.NextScheduleSequence,s.Combat.PendingEvents);actor.NextAttackAt=s.Combat.Time;scheduler.Schedule(s.Combat.Time,0,ScheduledEventKind.Attack,new InstanceId(actor.InstanceId),actor.AttackClockRevision,actor.DefinitionId);s.Combat.PendingEvents.Clear();s.Combat.PendingEvents.AddRange(scheduler.CapturePending());CE12Fixture.Set(s.Combat,"NextScheduleSequence",scheduler.NextSequence);
            CombatTimelineResult selected=null;
            for(ulong seed=1;seed<8192;seed++){CE12Fixture.Set(s,"Random",SessionRandomState.Create(seed));var r=Advance(s,s.Combat.Time,1);if(r.Combat.Effects.Any(e=>e.DefinitionId.Value.StartsWith(power+".",StringComparison.Ordinal))){selected=r;break;}}
            Assert.That(selected,Is.Not.Null,"Bounded seed must produce the actual handler effect");s=With(s,selected);var loaded=f.Reload(s);Assert.That(loaded.Combat.Effects.Count,Is.EqualTo(s.Combat.Effects.Count));Assert.That(loaded.Combat.Effects.All(e=>e.OwnerActorId==(outgoing||power=="P021"?2UL:1UL)),Is.True);
            var end=s.Combat.Effects.Max(e=>e.ExpiresAt).Add(SimDuration.FromSeconds(.001));var a=With(s,Advance(s,end));var b=With(loaded,Advance(loaded,end));Assert.That(f.Encode(a),Is.EqualTo(f.Encode(b)));f.Reload(a);
            Assert.That(a.Account.CumulativeDamageTaken,Is.EqualTo(GameNumber.Zero),"Production ingestion remains CE13 opt-in");
        }
        [Test] public void AlreadyFormedStarterOfferSurvivesNewDepthUnlockAndReloadWithoutOwnership()
        {
            var s=f.State();s.Account.ResetUpgrades[Id("compression")]=9;s.Account.DefeatedBosses.Add(Id("location-02.boss"));var session=new GameSession(s,f.Catalog,f.Binding.ResetTuning);
            session.BeginEncounter(new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(s).Combat);session=new GameSession(f.Cleared(session.CaptureAtSafePoint()),f.Catalog);session.ResolveEncounterClear(f.Rewards);session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(f.Catalog,f.Balance));s=f.Reload(session.CaptureAtSafePoint());
            Assert.That(s.Run.PendingPowerOffer.Count,Is.EqualTo(3));
            Assert.That(s.Run.PendingPowerOffer.All(id=>new[]{"P001","P002","P003","P015"}.Contains(id.Value)),Is.True);
            var offer=s.Run.PendingPowerOffer.ToArray();var milestone=s.Run.ActivePowerOfferMilestoneId;var offersRng=s.Random.Offers.State;
            foreach(var id in f.Catalog.Locations[Id("location-01")].StageIds){var stage=f.Catalog.Stages[id];if(s.Run.CompletedStages.Add(id))s.Run.CompletedStageOrder.Add(id);if(!stage.IsBossStage){s.Run.StageRequiredClears[id]=1;s.Run.StageEncounterRequirements[id]=1;}}
            s.Account.DefeatedBosses.Add(Id("location-01.boss"));CE12Fixture.Set(s.Run,"SelectedStageId",Id("location-02.stage-02"));session=new GameSession(s,f.Catalog,f.Binding.ResetTuning);session.BeginEncounter(new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(s).Combat);session=new GameSession(f.Cleared(session.CaptureAtSafePoint()),f.Catalog,f.Binding.ResetTuning);session.ResolveEncounterClear(f.Rewards);s=f.Reload(session.CaptureAtSafePoint());
            Assert.That(s.Account.UnlockedPowers.Contains(Id("P011")),Is.True);Assert.That(s.Run.OwnedPowers,Is.Empty);Assert.That(s.Run.PendingPowerOffer,Is.EqualTo(offer));Assert.That(s.Run.ActivePowerOfferMilestoneId,Is.EqualTo(milestone));Assert.That(s.Random.Offers.State,Is.EqualTo(offersRng));var bytes=f.Encode(s);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
        }
    }
}
