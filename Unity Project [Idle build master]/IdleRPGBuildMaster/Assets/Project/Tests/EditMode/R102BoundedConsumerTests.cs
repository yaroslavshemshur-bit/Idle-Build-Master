using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class R102BoundedConsumerTests
    {
        [TestCase(true)] [TestCase(false)]
        public void HitChanceClampsEvenWhenRatioCannotBeRepresented(bool high)
        {
            var a=GameNumber.Create(1,high?long.MaxValue:long.MinValue);
            var b=GameNumber.Create(1,high?long.MinValue:long.MaxValue);
            Assert.That(CombatMath.HitChance(R10Fixture.Stats(a,GameNumber.One),R10Fixture.Stats(GameNumber.One,b),R10Fixture.Balance()),
                Is.EqualTo(high?.95:.05));
        }
        [TestCase(0,1,.05)] [TestCase(-1,1,.05)] [TestCase(5,100,.05)]
        [TestCase(95,100,.95)] [TestCase(1,2,.5)] [TestCase(1,1,.95)]
        public void HitChancePreservesAuthoredBounds(long a,long b,double expected) =>
            Assert.That(CombatMath.HitChance(R10Fixture.Stats(GameNumber.FromInt64(a),GameNumber.One),
                R10Fixture.Stats(GameNumber.One,GameNumber.FromInt64(b)),R10Fixture.Balance()),Is.EqualTo(expected));
        [TestCase(0,0d)] [TestCase(100,.5)] [TestCase(300,.75)]
        public void BlockPreviewSmallExactCases(long block,double expected) =>
            Assert.That(CombatMath.PreviewBlockReduction(GameNumber.FromInt64(block),R10Fixture.Balance()),Is.EqualTo(expected));
        [Test] public void ExtremeBlockAlwaysLeavesFivePercentDamage()
        {
            var balance=R10Fixture.Balance();
            var block=GameNumber.FromInt64(24900);
            Assert.That(CombatMath.PreviewBlockReduction(block,balance),Is.EqualTo(.95d));
            Assert.That(CombatMath.ApplyBlock(GameNumber.FromInt64(1000),block,balance),Is.EqualTo(GameNumber.FromInt64(50)));
        }
        [Test] public void BlockPreviewAllowsExtremeMagnitudesWithoutChangingDamageApi()
        {
            var balance=R10Fixture.Balance();
            Assert.That(CombatMath.PreviewBlockReduction(GameNumber.Create(1,long.MaxValue),balance),Is.EqualTo(.95d));
            Assert.That(CombatMath.PreviewBlockReduction(GameNumber.Create(1,long.MinValue),balance),Is.Zero);
            Assert.Throws<OverflowException>(()=>GameNumber.Create(1,-1000).ToBoundedDouble());
        }
        [Test] public void ZeroLowerBoundAllowsExplicitProbabilityUnderflow()
        {
            var bounds=new BalanceCatalog("r102-unit",new[]{
                new KeyValuePair<ContentId,BalanceValue>(new ContentId("combat.hit.min"),new BalanceValue(BalanceValueKind.Number,GameNumber.Zero)),
                new KeyValuePair<ContentId,BalanceValue>(new ContentId("combat.hit.max"),new BalanceValue(BalanceValueKind.Number,GameNumber.One))});
            Assert.That(CombatMath.HitChance(R10Fixture.Stats(GameNumber.Create(1,long.MinValue),GameNumber.One),
                R10Fixture.Stats(GameNumber.One,GameNumber.Create(1,long.MaxValue)),bounds),Is.EqualTo(.05d));
            Assert.That(CombatMath.HitChance(R10Fixture.Stats(GameNumber.Create(5,-324),GameNumber.One),
                R10Fixture.Stats(GameNumber.One,GameNumber.One),bounds),Is.EqualTo(.05d));
        }
        [Test] public void BlockPreviewDoesNotMaterializeOverflowingSum()
        {
            var top=GameNumber.Create(9,long.MaxValue);
            var b=new BalanceCatalog("r102-block",new[]{new KeyValuePair<ContentId,BalanceValue>(
                new ContentId("combat.block.reference"),new BalanceValue(BalanceValueKind.Number,top))});
            Assert.Throws<OverflowException>(()=>top.Add(top));
            Assert.That(CombatMath.PreviewBlockReduction(top,b),Is.EqualTo(.5));
        }
        [Test] public void RealParticipantProjectionHandlesHugeEnemyAndPreservesState()
        {
            var balance=R10Fixture.Balance();var original=R10Fixture.Content(balance);
            var primary=new PrimaryAttributes(GameNumber.Create(1,1000),GameNumber.Create(1,1000),
                GameNumber.Create(1,1000),GameNumber.Create(1,1000));
            var enemies=original.Enemies.Values.Select(e=>new EnemyDefinition(e.Id,e.MaxHp,e.MinDamage,e.MaxDamage,
                e.AttackInterval,e.Tags,e.BehaviorId,primary,e.DistanceFromHero,e.StunDurationMultiplier));
            var content=new ContentCatalog(original.Locations.Values,original.Stages.Values,original.Encounters.Values,enemies,
                original.Effects.Values,original.Powers.Values,original.Items.Values,original.LootTables.Values,
                original.StartingStageId,balance,original.BossCycles.Values,original.RewardProfiles.Values,
                original.PowerExpModifiers.Values,original.Affixes.Values,original.AffixRepeatPolicy);
            var start=R10Fixture.State(content,GameNumber.Zero);
            var prepared=new CatalogEncounterFactory(content,balance,0,1).Prepare(start).Combat;
            var state=new GameState(start.Account,start.Run,prepared,start.Versions,start.Random,start.Offline);
            var session=new GameSession(state,content);var codec=new UnityJsonSaveCodec();
            // Session initialization binds tuning metadata; compare the session immediately around the query.
            var before=codec.Encode(session.CaptureAtSafePoint(),content);
            var model=session.ReadHeroScreen(balance,1);
            var enemy=model.Actors.First(a=>!a.Hero);var hero=model.Actors.First(a=>a.Hero);
            Assert.That(enemy.Participant.Stats.Block,Is.EqualTo(GameNumber.Create(6,999)),"Authored .1 STR + .5 VIT");
            Assert.That(enemy.Participant.Comparison.OrdinaryReduction,Is.EqualTo(.95d));
            Assert.That(enemy.Participant.Comparison.EffectiveReduction,Is.EqualTo(.95d));
            Assert.That(hero.Participant.Comparison.HeroHitChance,Is.EqualTo(.05));
            Assert.That(hero.Participant.Comparison.EnemyHitChance,Is.EqualTo(.95));
            Assert.That(codec.Encode(session.CaptureAtSafePoint(),content),Is.EqualTo(before),"Projection must not mutate state or RNG");
        }
    }
}
