using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed partial class PowerChoiceIntegrationTests
    {
        [TestCase("N68", "P003")]
        [TestCase("N68", "P017")]
        [TestCase("N68", "N04")]
        [TestCase("N68", "N10")]
        [TestCase("N69", "P017")]
        [TestCase("N69", "N04")]
        [TestCase("N69", "N10")]
        [TestCase("N68", "N69")]
        public void MinimumDamageUsesTheActivePowerRule(string power, string partner)
        {
            var state = State();
            state.Run.OwnedPowers.Add(new ContentId(power));
            state.Run.OwnedPowers.Add(new ContentId(partner));
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Dexterity)] = 599;
            var provider = new CatalogHeroStatSnapshotProvider(content, balance);
            var dex = provider.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Dexterity, state.Account);
            var actual = provider.Resolve(state);
            var agility = provider.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Agility, state.Account);
            var expected = GameNumber.FromInt64(20).Add(dex).Add(agility.Multiply(GameNumber.Create(1,-1)));
            if (power == "N69" || partner == "N69") expected = expected.Add(actual.Accuracy);
            if (partner == "P017") expected = expected.Add(actual.Accuracy.Multiply(GameNumber.Create(2,-1)));
            if (partner == "N04") expected = expected.Add(actual.RegenPerSecond.Multiply(GameNumber.FromInt64(20)));
            Assert.That(actual.MinDamage, Is.EqualTo(expected));
            Assert.That(actual.MaxDamage.CompareTo(actual.MinDamage), Is.GreaterThanOrEqualTo(0));
            Assert.That(new GameSession(state, content).ReadHeroScreen(balance, 1).Derived.MinDamage, Is.EqualTo(expected));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(5)]
        [TestCase(10)]
        public void FuryStacksAddTheirBonusesAndCoexistWithPain(int charges)
        {
            var state = State();
            state.Run.OwnedPowers.UnionWith(new[]{new ContentId("N67"), new ContentId("P013")});
            var provider = new CatalogHeroStatSnapshotProvider(content, balance);
            var baseline = provider.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength,state.Account);
            state.Combat.Actors.Add(new ActorState{InstanceId=1,DefinitionId=new ContentId("hero"),IsHero=true,Life=ActorLifeState.Alive});
            for(int i=0;i<charges;i++)
                state.Combat.Effects.Add(new EffectInstanceState{InstanceId=(ulong)i+1,OwnerActorId=1,SourceActorId=1,
                    DefinitionId=new ContentId("N67.fury"),Stacks=1,CreatedAt=new SimTime(0),ExpiresAt=new SimTime(4000000),Revision=1});
            var actual = provider.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength,state.Account);
            Assert.That(actual, Is.EqualTo(baseline.Multiply(GameNumber.One.Add(GameNumber.Create(charges,-1)))));
            state.Combat.Effects.Add(new EffectInstanceState{InstanceId=50,OwnerActorId=1,SourceActorId=1,
                DefinitionId=new ContentId("P013.str"),Stacks=1,ExpiresAt=new SimTime(5000000),Revision=1});
            Assert.That(provider.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength,state.Account),
                Is.EqualTo(actual.Multiply(GameNumber.Create(11,-1))));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AccuracyAndOtherConversionsAreAddedBeforeTheMinimumDamageMultiplier(bool withDeftHand)
        {
            var state = State();
            state.Run.OwnedPowers.UnionWith(new[]{new ContentId("P017"),new ContentId("N04"),new ContentId("N69"),new ContentId("P022")});
            if (withDeftHand) state.Run.OwnedPowers.Add(new ContentId("N68"));
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)]=100000;
            var provider = new CatalogHeroStatSnapshotProvider(content,balance);
            var stats=provider.Resolve(state);
            var dex=provider.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Dexterity,state.Account);
            var agility=provider.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Agility,state.Account);
            var expected=GameNumber.FromInt64(20).Add(dex).Add(agility.Multiply(GameNumber.Create(1,-1)))
                .Add(stats.RegenPerSecond.Multiply(GameNumber.FromInt64(20)))
                .Add(stats.Accuracy).Add(stats.Accuracy.Multiply(GameNumber.Create(2,-1)))
                .Multiply(GameNumber.Create(5,-1));
            Assert.That(stats.MinDamage,Is.EqualTo(expected));
        }
        [Test]
        public void FuryIsEarnedByActualOrdinaryAttacksAndItsIndependentChargesExpire()
        {
            var state=State();
            state.Account.UnlockedPowers.Clear();
            state.Run.OwnedPowers.Add(new ContentId("N67"));
            state.Account.UnlockedPowers.Add(new ContentId("N67"));
            state.Run.PendingPowerOffer.Clear();
            state.Run.PendingPowerChoiceMilestones.Clear();
            Set(state.Run,"ActivePowerOfferMilestoneId",default(ContentId));
            Set(state.Run,"SelectedStageId",new ContentId("location-03.boss"));
            state.Account.DiscoveredStages.Add(new ContentId("location-03.boss"));
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)]=1000000000;
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Agility)]=1000000;
            var session=new GameSession(state,content);
            var loop=new CatalogGameplayLoop(session,content,balance,new NearestCombatTargetPolicy(),new WeightedPowerOfferPolicy(content,balance),
                new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance)),
                HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,0,1,2,3,1000);
            for(int i=0;i<100;i++)loop.Advance(SimDuration.FromSeconds(.05));
            var snapshot=session.CaptureAtSafePoint();
            Assert.That(snapshot.Combat.Active,Is.True);
            Assert.That(snapshot.Combat.FuryEligibleAttacks,Is.EqualTo(20));
            Assert.That(snapshot.Combat.Effects.Count(e=>e.DefinitionId.Value=="N67.fury"),Is.EqualTo(10));
            var charges=session.ReadHeroScreen(balance,1).Actors.Single(a=>a.Hero).Effects.Single(e=>e.Id=="N67.fury");
            Assert.That(charges.Stacks,Is.EqualTo(10));
            snapshot.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack && e.Owner.Value==1);
            session=new GameSession(snapshot,content);
            loop=new CatalogGameplayLoop(session,content,balance,new NearestCombatTargetPolicy(),new WeightedPowerOfferPolicy(content,balance),
                new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance)),
                HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,0,1,2,3,1000);
            loop.Advance(SimDuration.FromSeconds(4.01));
            Assert.That(session.CaptureAtSafePoint().Combat.Effects.Any(e=>e.DefinitionId.Value=="N67.fury"),Is.False);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void PrecisionAndOverseerGatesAreRememberedInEitherOrder(bool accuracyFirst)
        {
            var state=State();
            state.Account.UnlockedPowers.Clear();
            var policy=new StatAchievementUnlockPolicy(content,balance,true);
            if(!accuracyFirst)state.Account.DefeatedBosses.Add(new ContentId("location-02.boss"));
            state.Run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Dexterity)]=10000;
            var session=new GameSession(state,content);
            session.ObserveStatAchievements(policy);
            state=session.CaptureAtSafePoint();
            Assert.That(state.Account.UnlockedPowers,Does.Contain(new ContentId("N68")));
            Assert.That(state.Run.OwnedPowers.Contains(new ContentId("N68")),Is.False);
            if(accuracyFirst)
            {
                Assert.That(state.Account.UnlockedPowers.Contains(new ContentId("N69")),Is.False);
                state.Run.PurchasedStats.Clear();
                state.Account.DefeatedBosses.Add(new ContentId("location-02.boss"));
                session=new GameSession(state,content);
                session.ObserveStatAchievements(policy);
            }
            Assert.That(session.CaptureAtSafePoint().Account.UnlockedPowers,Does.Contain(new ContentId("N69")));
            Assert.That(session.CaptureAtSafePoint().Run.OwnedPowers.Contains(new ContentId("N69")),Is.False);
        }
    }
}
