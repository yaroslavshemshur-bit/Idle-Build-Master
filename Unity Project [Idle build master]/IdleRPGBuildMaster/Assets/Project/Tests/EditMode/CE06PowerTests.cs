using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class CE06PowerTests
    {
        private CE06Fixture f;
        private static ContentId Id(string id)=>CE06Fixture.Id(id);
        private static GameNumber N(long n)=>GameNumber.FromInt64(n);
        [SetUp] public void Setup()=>f=new CE06Fixture();
        [TearDown] public void Cleanup()=>f.Dispose();
        private byte[] Encode(GameState state)=>new UnityJsonSaveCodec().Encode(state,f.Catalog);
        private GameState Reload(GameState state)
        {var bytes=Encode(state);var loaded=new UnityJsonSaveCodec().Decode(bytes,f.Catalog,f.Versions);Assert.That(Encode(loaded),Is.EqualTo(bytes));return loaded;}
        private sealed class Rolls : IRandomStream
        {
            private readonly Queue<double> rolls;public int Count;
            public Rolls(params double[] values){rolls=new Queue<double>(values);}
            public double NextUnitDouble(){Count++;return rolls.Dequeue();}
            public uint NextUInt32()=>throw new InvalidOperationException("Unexpected damage draw");
            public uint NextBounded(uint bound)=>throw new InvalidOperationException("Unexpected bounded draw");
        }
        [TestCase("P014")][TestCase("P015")][TestCase("P016")][TestCase("P017")][TestCase("P018")][TestCase("P019")]
        public void DeliveredDefinitionCompilesWithApprovedGateLabelsAndNoOwnershipGrant(string id)
        {
            var fragment=f.Fragments.Single(p=>p.contentId==id);var rule=PowerStatAchievementRules.Ce06.Single(r=>r.PowerId==Id(id));
            Assert.That(fragment.sourceContract,Is.EqualTo("Docs/Content/Powers.md"));Assert.That(fragment.section,Is.EqualTo(id));
            Assert.That(fragment.power.id,Is.EqualTo(id));Assert.That(f.Catalog.Powers[Id(id)].EffectIds.Select(e=>e.Value),Is.EqualTo(fragment.power.effectIds));
            Assert.That(CE05Fixture.EnumValue<CombatStat>(fragment.achievement.stat),Is.EqualTo(rule.Stat));Assert.That(fragment.achievement.threshold.Compile(),Is.EqualTo(rule.Threshold));
            Assert.That(fragment.achievement.permanent,Is.True);Assert.That(fragment.achievement.grantsOwnership,Is.False);Assert.That(fragment.achievement.mutatesExistingOffer,Is.False);
            Assert.That(fragment.achievement.labels.ru,Is.Not.Empty);Assert.That(fragment.achievement.labels.en,Is.Not.Empty);
            Assert.That(fragment.localization.ru.name,Is.Not.Empty);Assert.That(fragment.localization.en.name,Is.Not.Empty);
            Assert.That(fragment.localization.ru.description.Length,Is.GreaterThan(30));Assert.That(fragment.localization.en.description.Length,Is.GreaterThan(30));
            foreach(var effect in fragment.effects)EffectCapabilities.Validate(f.Catalog.Effects[Id(effect.id)]);
            var state=f.State();state.Account.UnlockedPowers.Add(Id(id));
            Assert.That(f.Hero.Resolve(state).MaxDamage,Is.EqualTo(f.Hero.Resolve(f.State()).MaxDamage));Assert.That(state.Run.OwnedPowers,Is.Empty);
        }
        [Test] public void P014RecomputesCommittedHpMaxHpAndNearestLivingTargetWithoutAccumulation()
        {
            var state=f.Battle("P014");CE06Fixture.Primary(state,PrimaryStatKind.Strength,100);
            var target=state.Combat.Actors[1];Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength),Is.EqualTo(N(100)));
            target.Hp=target.MaxHp.Divide(N(2));
            Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength),Is.EqualTo(N(1100)));
            Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength),Is.EqualTo(N(1100)));
            target.MaxHp=target.MaxHp.Multiply(N(2));
            Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength),Is.EqualTo(N(1600)));
            // Restore authored MaxHP before validating the saved snapshot.
            target.MaxHp=f.Stats(state).Resolve(target,state.Combat).MaxHp;target.Hp=target.MaxHp.Divide(N(2));target.RegenAnchorHp=target.Hp;
            state=Reload(state);Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength),Is.EqualTo(N(1100)));
            state.Combat.Actors.Single(a=>a.InstanceId==2).Life=ActorLifeState.Dead;
            Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength),Is.EqualTo(N(100)));
            foreach(var actor in state.Combat.Actors)if(!actor.IsHero)actor.Life=ActorLifeState.Dead;
            Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength),Is.EqualTo(N(100)));Assert.That(state.Combat.Effects,Is.Empty);
        }
        [Test] public void P014EqualDistanceUsesLowerActorIdRatherThanListOrder()
        {
            var state=f.Battle("P014");state.Combat.Actors[2].DistanceFromHero=state.Combat.Actors[1].DistanceFromHero;
            state.Combat.Actors[1].Hp=state.Combat.Actors[1].MaxHp.Divide(N(2));state.Combat.Actors.Reverse();
            Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength),Is.EqualTo(N(11)));
        }
        [Test] public void P014NextAttackUsesNewTargetHpButDoesNotRecalculateCommittedDamage()
        {
            var state=f.Battle("P014");CE06Fixture.Primary(state,PrimaryStatKind.Strength,200);
            double chance=CombatMath.HitChance(f.Stats(state).Resolve(state.Combat.Actors[0],state.Combat),f.Stats(state).Resolve(state.Combat.Actors[1],state.Combat),f.Balance);
            state=f.Randomize(state,f.Seed(state,1,p=>p.NextUnitDouble()<chance));f.Schedule(state.Combat,state.Combat.Time,1);
            var initialStats=f.Stats(state).Resolve(state.Combat.Actors[0],state.Combat);var recipient=f.Stats(state).Resolve(state.Combat.Actors[1],state.Combat);
            var rng=Pcg32.Restore(state.Random.Combat.State,state.Random.Combat.Increment);rng.NextUnitDouble();
            var expected=CombatMath.ApplyBlock(CombatMath.RollDamage(initialStats,rng),recipient.Block,f.Balance);
            var first=f.Advance(state,state.Combat.Time,1);Assert.That(first.Attacks[0].Result.Damage.ResolvedDamage,Is.EqualTo(expected));
            state=f.WithCombat(state,first);var nextStats=f.Stats(state).Resolve(state.Combat.Actors[0],state.Combat);
            Assert.That(nextStats.MaxDamage.CompareTo(initialStats.MaxDamage),Is.GreaterThan(0));
            rng=Pcg32.Restore(state.Random.Combat.State,state.Random.Combat.Increment);rng.NextUnitDouble();
            var nextExpected=CombatMath.ApplyBlock(CombatMath.RollDamage(nextStats,rng),recipient.Block,f.Balance);
            f.Schedule(state.Combat,state.Combat.Time,1);var second=f.Advance(state,state.Combat.Time,1);
            Assert.That(second.Attacks[0].Result.Damage.ResolvedDamage,Is.EqualTo(nextExpected));Assert.That(first.Attacks[0].Result.Damage.ResolvedDamage,Is.EqualTo(expected));
        }
        [Test] public void P015ResolvesAgilityBeforeRateAndMaxDamageMultiplier()
        {
            var state=f.State("P015");var stats=f.Hero.Resolve(state);
            Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Agility),Is.EqualTo(N(5)));
            Assert.That(stats.Evasion,Is.EqualTo(N(105)));Assert.That(stats.MaxDamage,Is.EqualTo(GameNumber.Parse("375","-1")));
            Assert.That(stats.AttacksPerSecond,Is.EqualTo(Math.Log(2.1,2)).Within(1e-12));
        }
        [Test] public void P018UsesPrimaryAndDerivedLayersAndRatingBeforeLog()
        {
            var state=f.State("P018");CE06Fixture.Primary(state,PrimaryStatKind.Strength,10);var stats=f.Hero.Resolve(state);
            var plain=f.State();CE06Fixture.Primary(plain,PrimaryStatKind.Strength,10);var baseline=f.Hero.Resolve(plain);
            Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength),Is.EqualTo(N(20)));
            Assert.That(stats.Block,Is.EqualTo(GameNumber.Parse("125","-1")));Assert.That(stats.MaxDamage,Is.EqualTo(GameNumber.Parse("455","-1")));
            Assert.That(stats.Evasion,Is.EqualTo(baseline.Evasion.Multiply(GameNumber.Parse("5","-1"))));Assert.That(stats.RegenPerSecond,Is.EqualTo(baseline.RegenPerSecond.Multiply(GameNumber.Parse("25","-2"))));
            Assert.That(stats.AttacksPerSecond,Is.EqualTo(Math.Log(1.01,2)).Within(1e-12));Assert.That(stats.AttacksPerSecond,Is.GreaterThan(0));
        }
        [TestCase(.05,.9,"P016.as")][TestCase(.9,.05,"P016.ev")][TestCase(.05,.05,"P016.as,P016.ev")][TestCase(.9,.9,"")]
        public void P016TakesTwoIndependentDrawsInAuthoredOrder(double first,double second,string expected)
        {
            var state=f.State("P016");var random=new Rolls(first,second);var selected=new CatalogHitTakenActionPolicy(f.Catalog,state.Run).Select(EffectTrigger.OnHit,random);
            Assert.That(string.Join(",",selected.Select(e=>e.Id.Value)),Is.EqualTo(expected));Assert.That(random.Count,Is.EqualTo(2));
            Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Agility),Is.EqualTo(N(3)));
        }
        [Test] public void P016RealEnemyInstancesRescaleClockAndRoundtripThenExpireIndependently()
        {
            var state=f.Battle("P016");state=f.Randomize(state,f.Seed(state,1,p=>p.NextUnitDouble()<.1&&p.NextUnitDouble()<.1));f.Schedule(state.Combat,state.Combat.Time,1);
            var before=f.Stats(state).Resolve(state.Combat.Actors[1],state.Combat);var oldDue=state.Combat.Actors[1].NextAttackAt.Microseconds;
            var rng=Pcg32.Restore(state.Random.Combat.State,state.Random.Combat.Increment);rng.NextUnitDouble();rng.NextUInt32();rng.NextUnitDouble();rng.NextUnitDouble();
            var result=f.Advance(state,state.Combat.Time,1);Assert.That(result.Random.Combat.State,Is.EqualTo(rng.State));state=f.WithCombat(state,result);
            Assert.That(state.Combat.Effects.Select(e=>e.DefinitionId.Value),Is.EqualTo(new[]{"P016.as","P016.ev"}));
            Assert.That(state.Combat.Effects.All(e=>e.SourceActorId==1&&e.OwnerActorId==2&&e.Stacks==1&&e.ExpiresAt.Microseconds==1000000),Is.True);
            var after=f.Stats(state).Resolve(state.Combat.Actors[1],state.Combat);
            Assert.That(after.Evasion,Is.EqualTo(before.Evasion.Multiply(GameNumber.Parse("5","-1"))));Assert.That(after.AttacksPerSecond,Is.LessThan(before.AttacksPerSecond));
            Assert.That(state.Combat.Actors[1].NextAttackAt.Microseconds,Is.EqualTo((long)Math.Round(oldDue*before.AttacksPerSecond/after.AttacksPerSecond,MidpointRounding.AwayFromZero)));
            state=Reload(state);f.Schedule(state.Combat,new SimTime(100000000),state.Combat.Actors.Select(a=>a.InstanceId).ToArray());
            var direct=f.WithCombat(state,f.Advance(state,new SimTime(1000000)));var loaded=Reload(state);loaded=f.WithCombat(loaded,f.Advance(loaded,new SimTime(1000000)));
            Assert.That(direct.Combat.Effects,Is.Empty);Assert.That(Encode(loaded),Is.EqualTo(Encode(direct)));
            Assert.That(f.Stats(direct).Resolve(direct.Combat.Actors[1],direct.Combat).Evasion,Is.EqualTo(before.Evasion));
        }
        [Test] public void P016SeparateHitRollsKeepDifferentExpiriesAcrossReload()
        {
            var state=f.Battle("P016");
            double chance=CombatMath.HitChance(f.Stats(state).Resolve(state.Combat.Actors[0],state.Combat),f.Stats(state).Resolve(state.Combat.Actors[1],state.Combat),f.Balance);
            state=f.Randomize(state,f.Seed(state,1,p=>{
                double as1=p.NextUnitDouble(),ev1=p.NextUnitDouble(),hit2=p.NextUnitDouble();p.NextUInt32();
                double as2=p.NextUnitDouble(),ev2=p.NextUnitDouble();
                return as1<.1&&ev1>=.1&&hit2<chance&&as2>=.1&&ev2<.1;
            }));
            f.Schedule(state.Combat,state.Combat.Time,1);state=f.WithCombat(state,f.Advance(state,state.Combat.Time,1));
            Assert.That(state.Combat.Effects.Single().DefinitionId,Is.EqualTo(Id("P016.as")));
            f.Schedule(state.Combat,new SimTime(500000),1);state=f.WithCombat(state,f.Advance(state,new SimTime(500000),1));
            Assert.That(state.Combat.Effects.Select(e=>e.DefinitionId.Value),Is.EqualTo(new[]{"P016.as","P016.ev"}));
            Assert.That(state.Combat.Effects.Select(e=>e.ExpiresAt.Microseconds),Is.EqualTo(new long[]{1000000,1500000}));
            state=Reload(state);f.Schedule(state.Combat,new SimTime(100000000),state.Combat.Actors.Select(a=>a.InstanceId).ToArray());
            var atOne=f.WithCombat(state,f.Advance(state,new SimTime(1000000)));
            Assert.That(atOne.Combat.Effects.Single().DefinitionId,Is.EqualTo(Id("P016.ev")));
            var completed=f.WithCombat(atOne,f.Advance(atOne,new SimTime(1500000)));
            var uninterrupted=f.WithCombat(state,f.Advance(state,new SimTime(1500000)));
            Assert.That(completed.Combat.Effects,Is.Empty);Assert.That(Encode(completed),Is.EqualTo(Encode(uninterrupted)));
        }
        [Test] public void P016FatalConnectedHitConsumesBothDrawsWithoutDebuffingNextEnemy()
        {
            var state=f.Battle("P016");state.Combat.Actors[1].Hp=GameNumber.Parse("1","-9");state.Combat.Actors[1].RegenAnchorHp=state.Combat.Actors[1].Hp;
            state=f.Randomize(state,f.Seed(state,1));f.Schedule(state.Combat,state.Combat.Time,1);
            var rng=Pcg32.Restore(state.Random.Combat.State,state.Random.Combat.Increment);rng.NextUnitDouble();rng.NextUInt32();rng.NextUnitDouble();rng.NextUnitDouble();
            var result=f.Advance(state,state.Combat.Time,1);Assert.That(result.Combat.Actors[1].Life,Is.EqualTo(ActorLifeState.Dead));Assert.That(result.Combat.Effects,Is.Empty);Assert.That(result.Random.Combat.State,Is.EqualTo(rng.State));
        }
        [Test] public void P016MissConsumesOnlyOrdinaryHitDraw()
        {
            var state=f.Battle("P016");double chance=CombatMath.HitChance(f.Stats(state).Resolve(state.Combat.Actors[0],state.Combat),f.Stats(state).Resolve(state.Combat.Actors[1],state.Combat),f.Balance);
            for(ulong seed=1;seed<1024;seed++)
            {
                var rng=SessionRandomState.Create(seed);var p=Pcg32.Restore(rng.Combat.State,rng.Combat.Increment);if(p.NextUnitDouble()<chance)continue;
                state=f.Randomize(state,rng);f.Schedule(state.Combat,state.Combat.Time,1);var result=f.Advance(state,state.Combat.Time,1);
                Assert.That(result.Attacks[0].Result.Hit,Is.False);Assert.That(result.Combat.Effects,Is.Empty);Assert.That(result.Random.Combat.State,Is.EqualTo(p.State));return;
            }
            Assert.Fail("No bounded miss seed");
        }
        [TestCase(false)][TestCase(true)]
        public void P017ReadsFullyResolvedAccuracyBeforeReceivingMinDamageMultiplier(bool extraAccuracy)
        {
            f.Dispose();f=new CE06Fixture(receivingMultiplier:true);
            var state=extraAccuracy?f.State("P017","P009",f.SyntheticPower):f.State("P017",f.SyntheticPower);var stats=f.Hero.Resolve(state);
            Assert.That(stats.Accuracy,Is.EqualTo(N(extraAccuracy?2525:505)));
            Assert.That(stats.MinDamage,Is.EqualTo(GameNumber.Parse(extraAccuracy?"25525":"5325","-2")));
            Assert.That(stats.MaxDamage,Is.EqualTo(GameNumber.Parse(extraAccuracy?"25725":"5525","-2")));
        }
        [Test] public void P017CycleIsRejectedByActualStatGraph()
        {
            f.Asset.effects.Single(e=>e.id=="P017.min").sourceStat=CombatStat.MaxDamage;var broken=f.Compile(f.Balance);
            Assert.Throws<InvalidOperationException>(()=>new CatalogHeroStatSnapshotProvider(broken,f.Balance).Resolve(f.State("P017")));
        }
        [TestCase(.499999,1)][TestCase(.5,0)]
        public void P019ProcBoundaryUsesResolvedDamageNotHpLost(double roll,int count)
        {
            var state=f.Battle("P019");var random=new Rolls(roll);var damage=new DamageResolution(N(100),GameNumber.Zero,GameNumber.Zero,GameNumber.One,false);
            var actions=new CatalogHitTakenActionPolicy(f.Catalog,state.Run).Resolve(state.Combat.Actors[2],state.Combat.Actors[0],damage,random);
            Assert.That(actions.Count,Is.EqualTo(count));Assert.That(random.Count,Is.EqualTo(1));
            if(count!=0){Assert.That(actions[0].Damage,Is.EqualTo(N(50)));Assert.That(actions[0].TargetActorId,Is.EqualTo(3));}
        }
        [TestCase(false)][TestCase(true)]
        public void P019RealPacketMitigatesIncomingSourceOnceAndDoesNotRecurse(bool fatal)
        {
            var state=f.Battle("P019");if(fatal){state.Combat.Actors[0].Hp=GameNumber.Parse("1","-9");state.Combat.Actors[0].RegenAnchorHp=state.Combat.Actors[0].Hp;}
            state=f.Randomize(state,f.Seed(state,3,p=>p.NextUnitDouble()<.5));f.Schedule(state.Combat,state.Combat.Time,3);
            var recipient=f.Stats(state).Resolve(state.Combat.Actors[2],state.Combat);var result=f.Advance(state,state.Combat.Time,1);
            var resolved=result.Attacks.Single().Result.Damage.ResolvedDamage;var expected=CombatMath.ApplyBlock(resolved.Multiply(GameNumber.Parse("5","-1")),recipient.Block,f.Balance);
            Assert.That(result.Reactions.Count,Is.EqualTo(1));Assert.That(result.Reactions[0].TargetActorId,Is.EqualTo(3));Assert.That(result.Reactions[0].Damage,Is.EqualTo(expected));
            Assert.That(result.Combat.Actors[1].Hp,Is.EqualTo(state.Combat.Actors[1].Hp));Assert.That(result.Attacks.Count,Is.EqualTo(1));
            Assert.That(result.Combat.Actors[2].Hp,Is.EqualTo(state.Combat.Actors[2].Hp.Subtract(expected)));
            if(fatal)Assert.That(resolved.CompareTo(result.Attacks[0].Result.Damage.ActualHpLost),Is.GreaterThan(0));
            Reload(f.WithCombat(state,result));
        }
        [Test] public void P019CoexistsWithUnchangedP007DirectSubtractSemantics()
        {
            var state=f.Battle("P007","P019");state=f.Randomize(state,f.Seed(state,3,p=>p.NextUnitDouble()<.5));f.Schedule(state.Combat,state.Combat.Time,3);
            var result=f.Advance(state,state.Combat.Time,1);var damage=result.Attacks.Single().Result.Damage.ResolvedDamage;
            Assert.That(result.Reactions.Select(r=>r.EffectId.Value),Is.EqualTo(new[]{"P007.reflect","P019.reflect"}));
            Assert.That(result.Reactions[0].Damage,Is.EqualTo(damage.Multiply(GameNumber.Parse("2","-1"))));
            Assert.That(result.Reactions[1].Damage,Is.EqualTo(CombatMath.ApplyBlock(damage.Multiply(GameNumber.Parse("5","-1")),f.Stats(state).Resolve(state.Combat.Actors[2],state.Combat).Block,f.Balance)));
        }
        [Test] public void CompiledStagingRecordsRealMechanicalHashAndApprovedCe04Dependency()
        {
            Assert.That(f.Compile(f.Balance).MechanicalHash,Is.EqualTo(f.Catalog.MechanicalHash));
            var folder=Path.Combine(CE05Fixture.Repository,"Docs/ContentExpansion/Evidence/CE06");Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"compiled-fixture.json"),JsonUtility.ToJson(new Evidence {mechanicalHash=f.Catalog.MechanicalHash,
                balanceHash=f.Balance.MechanicalHash,ce04Feature="97f25db1dc7b9b0d969605a2cf01cb852092e34b",ce04Merge="a8116cb567e2261e31acbdfb175b1c0009e677bb",
                powers=f.Catalog.Powers.Count,effects=f.Catalog.Effects.Count,locations=f.Catalog.Locations.Count,enemies=f.Catalog.Enemies.Count},true));
        }
        [Serializable] public sealed class Evidence {public string mechanicalHash,balanceHash,ce04Feature,ce04Merge;public int powers,effects,locations,enemies;}
    }
}
