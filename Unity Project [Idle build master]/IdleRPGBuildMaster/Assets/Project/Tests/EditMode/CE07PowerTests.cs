using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEngine;
namespace IBM.Tests.EditMode
{
    public sealed class CE07PowerTests
    {
        private CE07Fixture f;
        private static GameNumber N(long n)=>CE07Fixture.N(n);
        private static ContentId Id(string s)=>CE07Fixture.Id(s);
        [SetUp] public void Setup()=>f=new CE07Fixture();
        [TearDown] public void Cleanup()=>f.Dispose();
        private GameState Reload(GameState s){var codec=new UnityJsonSaveCodec();var bytes=codec.Encode(s,f.Catalog);var loaded=codec.Decode(bytes,f.Catalog,f.Versions);Assert.That(codec.Encode(loaded,f.Catalog),Is.EqualTo(bytes));return loaded;}
        private sealed class Rolls:IRandomStream
        {
            private readonly double[] values;public int Count;
            public Rolls(params double[] v){values=v;}
            public double NextUnitDouble()=>values[Count++];
            public uint NextUInt32()=>throw new InvalidOperationException("Unexpected damage draw");
            public uint NextBounded(uint b)=>throw new InvalidOperationException("Unexpected bounded draw");
        }
        [TestCase("P020")][TestCase("P021")][TestCase("P022")][TestCase("P023")][TestCase("P024")][TestCase("P025")]
        public void DeliveredFragmentCompilesAndUnlockHasNoEffects(string id)
        {
            var frag=f.Fragments.Single(x=>x.contentId==id);
            Assert.That(frag.power.id,Is.EqualTo(id));Assert.That(f.Catalog.Powers[Id(id)].EffectIds.Select(x=>x.Value),Is.EqualTo(frag.power.effectIds));
            Assert.That(frag.sourceContract,Is.EqualTo("Docs/Content/Powers.md"));Assert.That(frag.achievement.threshold.Compile(),Is.EqualTo(N(CE07Fixture.Threshold(id))));
            Assert.That(frag.achievement.grantsOwnership,Is.False);Assert.That(frag.achievement.permanent,Is.True);Assert.That(frag.achievement.mutatesExistingOffer,Is.False);
            Assert.That(frag.localization.ru.name,Is.Not.Empty);Assert.That(frag.localization.en.name,Is.Not.Empty);
            Assert.That(frag.localization.ru.description.Length,Is.GreaterThan(30));Assert.That(frag.localization.en.description.Length,Is.GreaterThan(30));
            Assert.That(frag.achievement.labels.ru,Is.Not.Empty);Assert.That(frag.achievement.labels.en,Is.Not.Empty);
            foreach(var effect in f.Catalog.Powers[Id(id)].EffectIds)EffectCapabilities.Validate(f.Catalog.Effects[effect]);
            var state=f.State();var before=f.Hero.Resolve(state);state.Account.UnlockedPowers.Add(Id(id));
            Assert.That(f.Hero.Resolve(state).MaxDamage,Is.EqualTo(before.MaxDamage));Assert.That(state.Run.OwnedPowers,Is.Empty);
        }
        [TestCase(false)][TestCase(true)]
        public void P020KeepsAbsoluteHpWithoutHealingFactAndRestoresOnExpiry(bool wounded)
        {
            var state=f.Battle("P020");CE07Fixture.Primary(state,PrimaryStatKind.Vitality,10000);state=f.BattleFrom(state);
            if(wounded)
            {
                var enemy=state.Combat.Actors[1];
                enemy.Hp=enemy.RegenAnchorHp=enemy.MaxHp.Divide(N(2));
            }
            state=f.Seeded(state,1,r=>r.Combat.Effects.Count==1);var old=state.Combat.Actors[1];var r=f.Advance(state,state.Combat.Time,1);var target=r.Combat.Actors[1];
            var hpAfterHit=r.Attacks[0].Result.Damage.FinalHp;
            Assert.That(hpAfterHit.CompareTo(target.MaxHp),wounded?Is.LessThan(0):Is.GreaterThan(0));
            Assert.That(target.Hp,Is.EqualTo(wounded?hpAfterHit:target.MaxHp));
            Assert.That(target.MaxHp.CompareTo(old.MaxHp),Is.LessThan(0));Assert.That(r.Vitals.Count,Is.EqualTo(1));Assert.That(r.Vitals[0].Healing,Is.False);
            var loaded=Reload(f.WithCombat(state,r));f.Schedule(loaded.Combat,new SimTime(100000000));
            var expired=f.Advance(loaded,new SimTime(3000000));Assert.That(expired.Combat.Effects,Is.Empty);Assert.That(expired.Combat.Actors[1].MaxHp,Is.EqualTo(old.MaxHp));
            // Regen is continuous between actions; expiry itself adds no healing event.
            var continuous=GameNumber.Min(target.MaxHp,target.Hp.Add(f.Stats(loaded).Resolve(target,loaded.Combat).RegenPerSecond.Multiply(N(3))));
            Assert.That(expired.Combat.Actors[1].Hp,Is.EqualTo(continuous));
            Assert.That(expired.Vitals.Where(v=>v.ActorId==2&&v.Origin==CombatEventOrigin.StateTransition),Is.Empty);
            Assert.That(expired.Combat.Actors[1].Hp.CompareTo(old.MaxHp),Is.LessThan(0));Reload(f.WithCombat(loaded,expired));
        }
        [Test] public void P020StacksHaveSeparateSavedThreeSecondExpiries()
        {
            var s=f.Battle("P020");s=f.Seeded(s,1,r=>r.Combat.Effects.Count==1);s=f.WithCombat(s,f.Advance(s,s.Combat.Time,1));
            f.Schedule(s.Combat,new SimTime(100000000));s=f.WithCombat(s,f.Advance(s,new SimTime(500000)));
            // Advance to .5 without executing; then find an independent successful second hit.
            s=f.Seeded(s,1,r=>r.Combat.Effects.Count==2);var r=f.Advance(s,s.Combat.Time,1);s=Reload(f.WithCombat(s,r));
            Assert.That(s.Combat.Effects.Select(e=>e.ExpiresAt.Microseconds).OrderBy(x=>x),Is.EqualTo(new long[]{3000000,3500000}));
            f.Schedule(s.Combat,new SimTime(100000000));s=f.WithCombat(s,f.Advance(s,new SimTime(3000000)));Assert.That(s.Combat.Effects.Count,Is.EqualTo(1));
            s=f.WithCombat(s,f.Advance(s,new SimTime(3500000)));Assert.That(s.Combat.Effects,Is.Empty);Reload(s);
        }
        [TestCase("P020",.499999,1)][TestCase("P020",.5,0)][TestCase("P021",.499999,1)][TestCase("P021",.5,0)][TestCase("P023",.249999,1)][TestCase("P023",.25,0)]
        public void ProcBoundariesDoNotInventCooldowns(string id,double roll,int count)
        {
            var s=f.Battle(id);var policy=new CatalogHitTakenActionPolicy(f.Catalog,s.Run);var rng=new Rolls(roll);
            int actual=id=="P021"?policy.Resolve(s.Combat.Actors[2],s.Combat.Actors[0],new DamageResolution(N(100),GameNumber.Zero,GameNumber.Zero,GameNumber.One,false),rng).Count:policy.Select(EffectTrigger.OnHit,rng).Count;
            Assert.That(actual,Is.EqualTo(count));Assert.That(rng.Count,Is.EqualTo(1));
            foreach(var effect in f.Catalog.Powers[Id(id)].EffectIds)Assert.That(f.Catalog.Effects[effect].Cooldown.Microseconds,Is.Zero);
        }
        [Test] public void P021SlowsIncomingActorThreeAndKeepsPrimaryUntouched()
        {
            var s=f.Battle("P021");CE07Fixture.Primary(s,PrimaryStatKind.Vitality,10000);s=f.BattleFrom(s);s=f.Seeded(s,3,r=>r.Combat.Effects.Count==1);var before=f.Stats(s).Resolve(s.Combat.Actors[2],s.Combat);
            var r=f.Advance(s,s.Combat.Time,1);Assert.That(r.Combat.Effects[0].OwnerActorId,Is.EqualTo(3));Assert.That(r.Combat.Effects[0].SourceActorId,Is.EqualTo(1));
            var after=f.Stats(s).Resolve(r.Combat.Actors[2],r.Combat);Assert.That(after.AttacksPerSecond,Is.LessThan(before.AttacksPerSecond));
            Assert.That(r.Combat.Actors[2].NextAttackAt,Is.EqualTo(r.Combat.Time.Add(CombatMath.AttackInterval(after))));
            Assert.That(r.Combat.Actors[1].Hp,Is.EqualTo(s.Combat.Actors[1].Hp));
            s=Reload(f.WithCombat(s,r));f.Schedule(s.Combat,new SimTime(100000000));var exp=f.Advance(s,new SimTime(1000000));Assert.That(exp.Combat.Effects,Is.Empty);Reload(f.WithCombat(s,exp));
        }
        [Test] public void P022AppliesPrimaryRegenAndDamageTradeoffsInRealGraph()
        {
            var s=f.State("P022");var stats=f.Hero.Resolve(s);
            Assert.That(f.Hero.ResolvePrimary(s.Run,s.Combat,PrimaryStatKind.Vitality),Is.EqualTo(N(5)));
            Assert.That(stats.MaxHp,Is.EqualTo(N(520)));Assert.That(stats.RegenPerSecond,Is.EqualTo(N(15)));
            Assert.That(stats.MinDamage,Is.EqualTo(GameNumber.Parse("275","-2")));Assert.That(stats.MaxDamage,Is.EqualTo(GameNumber.Parse("2375","-3")));
        }
        [TestCase(false)][TestCase(true)] public void P023UsesResolvedNotHpLostAndCapsMissingHp(bool cap)
        {
            var s=f.Battle("P023");CE07Fixture.Primary(s,PrimaryStatKind.Dexterity,100000);s=f.BattleFrom(s);var hero=s.Combat.Actors[0];hero.Hp=cap?hero.MaxHp.Subtract(GameNumber.One):hero.MaxHp.Divide(N(2));hero.RegenAnchorHp=hero.Hp;
            s.Combat.Actors[1].Hp=GameNumber.Parse("1","-6");s.Combat.Actors[1].RegenAnchorHp=s.Combat.Actors[1].Hp;
            s=f.Seeded(s,1,r=>r.Vitals.Any(v=>v.Healing));var r=f.Advance(s,s.Combat.Time,1);var d=r.Attacks[0].Result.Damage;
            Assert.That(d.ResolvedDamage.CompareTo(d.ActualHpLost),Is.GreaterThan(0));var expected=GameNumber.Min(hero.MaxHp.Subtract(hero.Hp),d.ResolvedDamage.Multiply(GameNumber.Parse("1","-1")));
            Assert.That(r.Combat.Actors[0].Hp,Is.EqualTo(hero.Hp.Add(expected)));Assert.That(r.Vitals.Single(v=>v.Healing).Amount,Is.EqualTo(expected));Assert.That(r.Reactions,Is.Empty);Reload(f.WithCombat(s,r));
        }
        [Test] public void P023CannotReviveDownedHeroOrProcOnMiss()
        {
            var s=f.Battle("P023");var h=s.Combat.Actors[0];h.Hp=GameNumber.Zero;h.RegenAnchorHp=GameNumber.Zero;h.Life=ActorLifeState.Downed;
            f.Schedule(s.Combat,s.Combat.Time,1);var r=f.Advance(s,s.Combat.Time,1);Assert.That(r.Combat.Actors[0].Life,Is.EqualTo(ActorLifeState.Downed));Assert.That(r.Vitals.Any(v=>v.Healing),Is.False);
            s=f.Battle("P023");f.Schedule(s.Combat,s.Combat.Time,1);
            for(ulong seed=1;seed<=8192;seed++){var candidate=f.Randomize(s,SessionRandomState.Create(seed));r=f.Advance(candidate,candidate.Combat.Time,1);if(r.Attacks[0].Result.Hit)continue;Assert.That(r.Vitals.Any(v=>v.Healing),Is.False);return;}Assert.Fail("No bounded miss seed");
        }
        [TestCase(0,1)][TestCase(1,2)][TestCase(2,3)][TestCase(3,3)] public void P024RedirectComposesByIdAndStopsAtFirstSuccess(int winner,int draws)
        {
            var s=f.Battle("P024","P012","P010");var rolls=new[]{.5,.5,.5};if(winner<3)rolls[winner]=0;var rng=new Rolls(rolls);
            var target=new CatalogAttackModifierPolicy(f.Catalog,s.Run).ReplaceTarget(s.Combat.Actors[2],1,rng);
            Assert.That(target,Is.EqualTo(winner<3?3UL:1UL));Assert.That(rng.Count,Is.EqualTo(draws));
        }
        [Test] public void P024RealSelfHitDoesNotStartTakenOrHealChain()
        {
            var s=f.Battle("P024","P021","P023","P025");s=f.Seeded(s,3,r=>r.Attacks[0].TargetId==3);var r=f.Advance(s,s.Combat.Time,1);
            Assert.That(r.Attacks.Count,Is.EqualTo(1));Assert.That(r.Reactions,Is.Empty);Assert.That(r.HitTakenActions,Is.Empty);Assert.That(r.Combat.Effects,Is.Empty);Assert.That(r.Combat.Actors[0].Hp,Is.EqualTo(s.Combat.Actors[0].Hp));Reload(f.WithCombat(s,r));
        }
        [Test] public void P025AlwaysReflectsWithRecipientMitigationAndComposesBypassWithoutDraw()
        {
            var s=f.Battle("P025","P007");CE07Fixture.Primary(s,PrimaryStatKind.Vitality,10000);s=f.BattleFrom(s);s=f.Seeded(s,3);var r=f.Advance(s,s.Combat.Time,1);var d=r.Attacks[0].Result.Damage.ResolvedDamage;
            Assert.That(r.Reactions.Select(x=>x.EffectId.Value),Is.EqualTo(new[]{"P007.reflect","P025.reflect"}));
            Assert.That(r.Reactions[1].Damage,Is.EqualTo(CombatMath.ApplyBlock(d.Multiply(GameNumber.Parse("5","-1")),f.Stats(s).Resolve(s.Combat.Actors[2],s.Combat).Block,f.Balance)));
            var rng=new Rolls();Assert.That(new CatalogAttackModifierPolicy(f.Catalog,s.Run).ModifyBlock(s.Combat.Actors[0],s.Combat.Actors[1],N(100),rng),Is.EqualTo(N(40)));Assert.That(rng.Count,Is.Zero);
            Assert.That(f.Hero.Resolve(f.State("P025")).RegenPerSecond,Is.EqualTo(GameNumber.Parse("22","-2")));Reload(f.WithCombat(s,r));
        }
        [Test] public void NonfatalIncomingCannotFireDeathPacketAndFullHeroCannotOverheal()
        {
            var s=f.State("P025");CE07Fixture.Primary(s,PrimaryStatKind.Vitality,10000);s=f.BattleFrom(s);s=f.Seeded(s,2);var r=f.Advance(s,s.Combat.Time,1);
            Assert.That(r.Combat.Actors[0].Life,Is.EqualTo(ActorLifeState.Alive));Assert.That(r.Reactions.Any(x=>x.EffectId==Id("P025.death")),Is.False);
            s=f.Battle("P023");s=f.Seeded(s,1);r=f.Advance(s,s.Combat.Time,1);Assert.That(r.Combat.Actors[0].Hp,Is.EqualTo(r.Combat.Actors[0].MaxHp));Assert.That(r.Vitals.Any(v=>v.Healing),Is.False);
        }
        [Test] public void P025FatalPacketCapturesBuffBeforeCleanupTargetsPrimaryOnceWithoutChain()
        {
            var s=f.Battle("P025","P013","P023");s.Combat.Actors[0].Hp=GameNumber.Parse("1","-9");s.Combat.Actors[0].RegenAnchorHp=s.Combat.Actors[0].Hp;
            s=f.Seeded(s,3);var r=f.Advance(s,s.Combat.Time,1);Assert.That(r.Combat.Actors[0].Life,Is.EqualTo(ActorLifeState.Downed));
            var buffed=new EffectLifetimeController(f.Catalog,2).Apply(s.Combat,Id("P013.str"),1,1);var captured=f.Stats(s).Resolve(buffed.Actors[0],buffed).MaxDamage.Multiply(N(2));
            var expected=CombatMath.ApplyBlock(captured,f.Stats(s).Resolve(s.Combat.Actors[1],s.Combat).Block.Multiply(GameNumber.Parse("5","-1")),f.Balance);
            var death=r.Reactions.Single(x=>x.EffectId==Id("P025.death"));Assert.That(death.TargetActorId,Is.EqualTo(2));Assert.That(death.Damage,Is.EqualTo(expected));
            Assert.That(r.Reactions.Count,Is.EqualTo(2));Assert.That(r.Attacks.Count,Is.EqualTo(1));Assert.That(r.Combat.Effects.Any(x=>x.OwnerActorId==1),Is.False);Assert.That(r.OverkillPacket,Is.EqualTo(GameNumber.Zero));
            s=Reload(f.WithCombat(s,r));f.Schedule(s.Combat,new SimTime(100000000));var next=f.Advance(s,s.Combat.Time,1);Assert.That(next.Reactions,Is.Empty);
        }
        [Test] public void P025DeathPacketHasNoDamageCapAndUsesNormalClearRewardOnce()
        {
            var s=f.Battle("P025");CE07Fixture.Primary(s,PrimaryStatKind.Strength,1000000000000);s=f.BattleFrom(s);s.Combat.Actors[0].Hp=GameNumber.Parse("1","-9");s.Combat.Actors[0].RegenAnchorHp=s.Combat.Actors[0].Hp;
            // Leave one living primary; packet must kill it without spilling into dead actors.
            foreach(var a in s.Combat.Actors.Skip(2)){a.Life=ActorLifeState.Dead;a.Hp=GameNumber.Zero;a.RegenAnchorHp=GameNumber.Zero;}
            s=f.Seeded(s,2);var session=new GameSession(s,f.Catalog);var r=f.Advance(session,s.Combat.Time,1);
            Assert.That(r.Reactions.Single(x=>x.EffectId==Id("P025.death")).Damage.CompareTo(N(1000000000)),Is.GreaterThan(0));Assert.That(r.Combat.Active,Is.False);
            var reward=new CatalogEncounterRewardPolicy(f.Catalog);var clear=session.ResolveEncounterClear(reward);Assert.That(clear.Applied,Is.True);Assert.That(session.ResolveEncounterClear(reward).Applied,Is.False);
        }
        [Test] public void CompiledFixtureRecordsActualHashesAndDependencies()
        {
            Assert.That(f.Catalog.Powers.Count,Is.EqualTo(25));Assert.That(f.Catalog.Effects.Count,Is.EqualTo(50));
            var folder=Path.Combine(CE05Fixture.Repository,"Docs/ContentExpansion/Evidence/CE07");Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"compiled-fixture.json"),JsonUtility.ToJson(new Evidence{mechanicalHash=f.Catalog.MechanicalHash,balanceHash=f.Balance.MechanicalHash,ce04Feature="97f25db1dc7b9b0d969605a2cf01cb852092e34b",ce06Feature="8bfd24bd19a1160da573af636bf7e08151aeb81f",powers=f.Catalog.Powers.Count,effects=f.Catalog.Effects.Count},true));
        }
        [Serializable] public sealed class Evidence{public string mechanicalHash,balanceHash,ce04Feature,ce06Feature;public int powers,effects;}
    }
}
