using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class CE08TransitionTests
    {
        private CE08Fixture f;
        [SetUp] public void Setup()=>f=new CE08Fixture();
        [TearDown] public void Cleanup()=>f.Dispose();
        private byte[] Encode(GameState s)=>new UnityJsonSaveCodec().Encode(s,f.Catalog);
        private GameState Reload(GameState s){var b=Encode(s);var loaded=new UnityJsonSaveCodec().Decode(b,f.Catalog,f.Versions);Assert.That(Encode(loaded),Is.EqualTo(b));return loaded;}
        private GameState Downed()
        {
            var s=f.Stage8(4);var hero=s.Combat.Actors.Single(a=>a.IsHero);hero.Hp=GameNumber.Parse("1","-9");hero.RegenAnchorHp=hero.Hp;
            s.Combat.PendingEvents.Clear();var scheduler=SimulationScheduler.Restore(s.Combat.Time,s.Combat.NextScheduleSequence,s.Combat.PendingEvents);var enemy=s.Combat.Actors.First(a=>!a.IsHero);enemy.NextAttackAt=s.Combat.Time;
            scheduler.Schedule(s.Combat.Time,0,ScheduledEventKind.Attack,new InstanceId(enemy.InstanceId),enemy.AttackClockRevision,enemy.DefinitionId);s.Combat.PendingEvents.AddRange(scheduler.CapturePending());CE08Fixture.Set(s.Combat,"NextScheduleSequence",scheduler.NextSequence);
            var stats=new CatalogCombatStatsProvider(s.Run,f.Catalog,f.Balance,new CatalogEnemyStatsProvider(f.Catalog,f.Balance),s.Account);
            for(ulong seed=1;seed<=8192;seed++)
            {
                var r=CombatTimeline.Advance(s.Combat,SessionRandomState.Create(seed),s.Combat.Time,1,stats,new NearestCombatTargetPolicy(),f.Balance,0,1,HeroDownedAttackClockPolicy.PauseRemaining,effects:new EffectLifetimeController(f.Catalog,2));
                if(!r.HeroWasDowned)continue;CE08Fixture.Set(s,"Combat",r.Combat);CE08Fixture.Set(s,"Random",r.Random);return Reload(s);
            }
            throw new InvalidOperationException("No bounded fatal fixture seed");
        }
        [Test]
        public void ReviveOfferWaitsFiveSecondsForEachDeathAndDisappearsOnRecovery()
        {
            var state=Downed();
            var startedAt=state.Combat.DownedStartedAt.Microseconds;
            void SetTime(long elapsed)=>CE08Fixture.Set(state.Combat,"Time",new SimTime(startedAt+elapsed));
            SetTime(4_999_999);
            var early=new GameSession(state,f.Catalog);
            Assert.That(early.ReviveTarget,Is.Not.Null);
            Assert.That(early.ReviveOfferTarget,Is.Null);
            SetTime(5_000_000);
            var ready=new GameSession(state,f.Catalog);
            Assert.That(ready.ReviveOfferTarget,Is.EqualTo(early.ReviveTarget));

            var hero=state.Combat.Actors.Single(actor=>actor.IsHero);
            hero.Hp=hero.MaxHp;
            Assert.That(new GameSession(state,f.Catalog).ReviveOfferTarget,Is.Null);
            hero.Hp=GameNumber.Zero;
            CE08Fixture.Set(state.Combat,"DownedStartedAt",state.Combat.Time);
            var nextDeath=new GameSession(state,f.Catalog);
            Assert.That(nextDeath.ReviveTarget,Is.Not.EqualTo(early.ReviveTarget));
            Assert.That(nextDeath.ReviveOfferTarget,Is.Null);
        }
        [TestCase(AdvertisementOutcome.VerifiedSuccess,true)]
        [TestCase(AdvertisementOutcome.Cancelled,false)]
        [TestCase(AdvertisementOutcome.Failed,false)]
        public void ReviveAdUsesTheExistingRecoveryContinuation(AdvertisementOutcome outcome,bool full)
        {
            var state=Downed();
            var session=new GameSession(state,f.Catalog);
            var start=new StartAdvertisementCommand("watch",session.ReadView().Revision,state.Account.ProfileId,
                state.Run.RunId,session.ReviveTarget,0,"combat.revive");
            Assert.That(session.Execute(start).Status,Is.EqualTo(CommandStatus.Applied));
            string attempt=session.ReadAdvertisements().Attempt.Id;
            Assert.That(session.Execute(new AdvertisementCommand("provider",session.ReadView().Revision,attempt,
                AdvertisementAction.Resolve,outcome)).Status,Is.EqualTo(CommandStatus.Applied));
            var saved=Reload(session.CaptureAtSafePoint());
            var hero=saved.Combat.Actors.Single(a=>a.IsHero);
            var next=saved.Combat.PendingEvents.Single(e=>e.Kind==ScheduledEventKind.Revive);
            Assert.That(hero.Hp==hero.MaxHp,Is.EqualTo(full));
            Assert.That(next.Due.CompareTo(saved.Combat.Time)==0,Is.EqualTo(full));
            var replay=session.Execute(new AdvertisementCommand("late",session.ReadView().Revision,attempt,
                AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess));
            Assert.That(replay.Status,Is.EqualTo(CommandStatus.Rejected));
        }
        [TestCase("active",false)][TestCase("active",true)][TestCase("downed",false)][TestCase("downed",true)][TestCase("empty",false)][TestCase("empty",true)]
        public void SharedBuildTransitionPreservesActiveDownedAndEmptyLifecycle(string kind,bool collection)
        {
            const string collectionId="E1";
            const int collectionTier=1;
            var s=kind=="empty"?f.State():kind=="downed"?Downed():f.Stage8(4);
            if(kind=="active"){var h=s.Combat.Actors.Single(a=>a.IsHero);h.Hp=h.MaxHp.Divide(CE08Fixture.N(4));h.RegenAnchorHp=h.Hp;}
            if(collection)
            {
                var track=CollectionRules.Find(collectionId);
                Assert.That(track,Is.Not.Null);
                Assert.That(track.RewardAt(collectionTier).Bonus,Is.EqualTo(CollectionBonus.Vitality));
                s.Account.CollectionCounters[CE08Fixture.Id(collectionId)]=track.ThresholdAt(collectionTier);
            }
            else CE08Fixture.Pending(s,"warden-heart",1,260,"location-04");
            var session=new GameSession(s,f.Catalog);s=session.CaptureAtSafePoint();
            GameCommand command=collection
                ? new ClaimCollectionCommand("claim",s.Revision,collectionId,collectionTier)
                : CE08Fixture.Decide(session,1,false,"equip");
            if(kind!="empty")
            {
                var bytes=Encode(s);
                var rejected=session.Execute(command,purchaseBalance:f.Balance);
                Assert.That(rejected.Status,Is.EqualTo(CommandStatus.Rejected));
                Assert.That(rejected.Reason,Is.EqualTo(collection?"LiveStatPolicyRequired":"LiveEquipmentPolicyRequired"));
                Assert.That(Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            }
            var result=kind=="empty"?session.Execute(command,purchaseBalance:f.Balance):session.Execute(command,equipmentTransition:f.Transition,purchaseBalance:f.Balance,primaryStatTransition:f.Transition);
            Assert.That(result.Status,Is.EqualTo(CommandStatus.Applied),result.Reason);
            var after=Reload(session.CaptureAtSafePoint());
            if(collection)
            {
                Assert.That(CollectionRules.Claimed(after.Account,collectionId),Is.EqualTo(collectionTier));
                Assert.That(CollectionRules.FactorNumber(after.Account,CollectionBonus.Vitality),
                    Is.GreaterThan(CollectionRules.FactorNumber(s.Account,CollectionBonus.Vitality)));
            }
            Assert.That(after.Combat.Active,Is.EqualTo(s.Combat.Active));Assert.That(after.Combat.Time,Is.EqualTo(s.Combat.Time));Assert.That(after.Combat.Actors.Count,Is.EqualTo(s.Combat.Actors.Count));
            Assert.That(after.Random.Combat.State,Is.EqualTo(s.Random.Combat.State));Assert.That(after.Random.Loot.State,Is.EqualTo(s.Random.Loot.State));Assert.That(after.Combat.PausedEvents,Is.EqualTo(s.Combat.PausedEvents));
            if(kind=="empty"){Assert.That(after.Combat.PendingEvents,Is.Empty);Assert.That(after.Combat.NextScheduleSequence,Is.EqualTo(s.Combat.NextScheduleSequence));return;}
            var beforeHero=s.Combat.Actors.Single(a=>a.IsHero);var hero=after.Combat.Actors.Single(a=>a.IsHero);Assert.That(hero.Life,Is.EqualTo(beforeHero.Life));Assert.That(hero.MaxHp,Is.EqualTo(f.Hero.Resolve(after).MaxHp));Assert.That(hero.Hp,Is.EqualTo(CombatMath.RebaseCurrentHp(beforeHero.Hp,beforeHero.MaxHp,hero.MaxHp)));Assert.That(hero.RegenAnchorHp,Is.EqualTo(hero.Hp));Assert.That(hero.RegenAnchorAt,Is.EqualTo(after.Combat.Time));
            Assert.That(after.Combat.PendingEvents.Count(e=>e.Kind==ScheduledEventKind.Attack),Is.EqualTo(s.Combat.PendingEvents.Count(e=>e.Kind==ScheduledEventKind.Attack)));
            if(kind=="active"){Assert.That(after.Combat.PendingEvents,Is.EqualTo(s.Combat.PendingEvents));Assert.That(hero.NextAttackAt,Is.EqualTo(beforeHero.NextAttackAt));}
            else
            {
                Assert.That(hero.Hp,Is.EqualTo(GameNumber.Zero));var revive=after.Combat.PendingEvents.Single(e=>e.Kind==ScheduledEventKind.Revive);var rate=CombatMath.DeathRegenerationPerSecond(f.Hero.Resolve(after),f.Balance).Multiply(ResetRules.DeathFactor(after.Account)).Add(GameNumber.FromInt64(100));
                var elapsed=CE08Fixture.N(revive.Due.Microseconds-after.Combat.Time.Microseconds).Divide(CE08Fixture.N(1000000));Assert.That(rate.Multiply(elapsed).CompareTo(hero.MaxHp),Is.GreaterThanOrEqualTo(0));
                var prior=CE08Fixture.N(revive.Due.Microseconds-after.Combat.Time.Microseconds-1).Divide(CE08Fixture.N(1000000));Assert.That(rate.Multiply(prior).CompareTo(hero.MaxHp),Is.LessThan(0));
            }
        }
        [Test] public void CompletedActorSpeedChangeReconcilesWithoutReschedulingAttackClock()
        {
            var before=f.Cleared(4);var after=(GameState)typeof(GameState).GetMethod("Copy",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(before,null);
            after.Run.OwnedPowers.Add(CE08Fixture.Id("P002"));after.Account.UnlockedPowers.Add(CE08Fixture.Id("P002"));
            Assert.That(f.Hero.Resolve(after).AttacksPerSecond,Is.GreaterThan(f.Hero.Resolve(before).AttacksPerSecond));f.Transition.Apply(before,after,"test-build");after=Reload(after);
            Assert.That(after.Combat.Active,Is.False);Assert.That(after.Combat.PendingEvents,Is.EqualTo(before.Combat.PendingEvents));Assert.That(after.Combat.NextScheduleSequence,Is.EqualTo(before.Combat.NextScheduleSequence));
            Assert.That(after.Combat.Actors[0].NextAttackAt,Is.EqualTo(before.Combat.Actors[0].NextAttackAt));Assert.That(after.Combat.Actors[0].AttackClockRevision,Is.EqualTo(before.Combat.Actors[0].AttackClockRevision));Assert.That(after.Combat.Actors[0].Life,Is.EqualTo(ActorLifeState.Alive));
        }
    }
}
