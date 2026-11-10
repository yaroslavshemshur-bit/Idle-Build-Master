using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using NUnit.Framework;
using UnityEditor;

namespace IBM.Tests.EditMode
{
    public sealed class ApprovedPowerEngineTests
    {
        CE12Fixture f;
        static ContentId Id(string s)=>new ContentId(s);
        static GameNumber N(long n)=>GameNumber.FromInt64(n);
        [SetUp] public void Setup()=>f=new CE12Fixture();
        public static IEnumerable Cards()
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameContentAsset>(CE12PublicationTests.AssetPath);
            foreach(var power in asset.powers) yield return new TestCaseData(power.id).SetName("Replay_"+power.id);
        }
        [TestCaseSource(nameof(Cards))]
        public void EveryPowerReplaysTheSameCombatAcrossRepeatedSaveLoads(string power)
        {
            var state=f.State(2,power);
            CE06Fixture.Primary(state,PrimaryStatKind.Vitality,500);
            CE06Fixture.Primary(state,PrimaryStatKind.Strength,50);
            CE06Fixture.Primary(state,PrimaryStatKind.Agility,100);
            CE06Fixture.Primary(state,PrimaryStatKind.Dexterity,100);
            var session=f.Binding.CreateSession(state);
            var loop=f.Loop(session);
            for(int i=0;i<16;i++)loop.Advance(SimDuration.FromSeconds(.25));
            var checkpoint=session.CaptureAtSafePoint();
            var restored=f.Reload(f.Reload(checkpoint));
            var branch=f.Binding.CreateSession(restored);
            var branchLoop=f.Loop(branch);
            for(int i=0;i<32;i++)
            {
                loop.Advance(SimDuration.FromSeconds(.25));
                branchLoop.Advance(SimDuration.FromSeconds(.25));
            }
            Assert.That(f.Encode(branch.CaptureAtSafePoint()),Is.EqualTo(f.Encode(session.CaptureAtSafePoint())),power);
            Assert.That(branch.CaptureAtSafePoint().Run.OwnedPowers.Contains(Id(power)),Is.True);
        }
        [TestCase("N06")][TestCase("N13")][TestCase("N17")][TestCase("N21")]
        [TestCase("N25")][TestCase("N30")][TestCase("N37")][TestCase("N48")]
        [TestCase("N57")][TestCase("N58")][TestCase("N61")][TestCase("N63")]
        public void VictoryAchievementsDoNotRequireTheirRewardPower(string power)
        {
            var state=f.Prepare(f.BossReady(3,false));
            var hero=state.Combat.Actors.Single(a=>a.IsHero);
            var enemy=state.Combat.Actors.First(a=>!a.IsHero);
            switch(power)
            {
                case "N06": hero.Hp=hero.MaxHp.Multiply(GameNumber.Create(2,-1));hero.RegenAnchorHp=hero.Hp;break;
                case "N13": CE12Fixture.Set(state.Combat,"Revived",true);break;
                case "N17": CE12Fixture.Set(state.Combat,"RevivedWeakened",true);break;
                case "N21": CE12Fixture.Set(state.Combat,"LowHealthWindow",true);break;
                case "N25": CE12Fixture.Set(state.Combat,"EnemyDebuffExpired",true);CE12Fixture.Set(state.Account,"CleanVictories",2);break;
                case "N30": CE12Fixture.Set(enemy,"DebuffedHero",true);CE12Fixture.Set(state.Account,"DebuffVictories",9);break;
                case "N37": CE12Fixture.Set(state.Combat,"HeroStunned",true);break;
                case "N48": CE12Fixture.Set(state.Combat,"SurvivedBelowHalf",true);break;
                case "N57": CE12Fixture.Set(enemy,"HitThree",true);break;
                case "N58": CE12Fixture.Set(state.Combat,"ReflectedSurvived",true);break;
                case "N61": CE12Fixture.Set(state.Combat,"Revived",true);CE12Fixture.Set(state.Combat,"LastRevive",state.Combat.Time);break;
                case "N63": CE12Fixture.Set(enemy,"ConnectedHits",10);break;
            }
            f.Cleared(state);
            var session=f.Binding.CreateSession(state);
            Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.True);
            var result=f.Reload(f.Reload(session.CaptureAtSafePoint()));
            Assert.That(result.Account.UnlockedPowers.Contains(Id(power)),Is.True,power);
            Assert.That(result.Run.OwnedPowers.Contains(Id(power)),Is.False);
        }

        [TestCase("N03")][TestCase("N07")][TestCase("N08")][TestCase("N11")]
        [TestCase("N12")][TestCase("N16")][TestCase("N18")][TestCase("N20")]
        [TestCase("N28")][TestCase("N40")][TestCase("N44")][TestCase("N47")]
        [TestCase("N49")][TestCase("N54")][TestCase("N55")][TestCase("N60")]
        [TestCase("N64")][TestCase("N67")][TestCase("A02")]
        public void CombatAchievementsObserveFactsWithoutOwningTheirReward(string power)
        {
            var state=f.Prepare(f.BossReady(3,false));
            var enemy=state.Combat.Actors.First(a=>!a.IsHero);
            switch(power)
            {
                case "N03":CE12Fixture.Set(state.Combat,"SurvivedHeavyHit",true);break;
                case "N07":CE12Fixture.Set(state.Combat,"BestHitStreak",12);break;
                case "N08":state.Account.StunnedBosses.UnionWith(new[]{Id("location-01.boss"),Id("location-02.boss"),Id("location-03.boss")});break;
                case "N11":CE12Fixture.Set(state.Combat,"Overheal",state.Combat.StartHp);break;
                case "N12":CE12Fixture.Set(enemy,"DodgedThree",true);break;
                case "N16":case "N54":CE12Fixture.Set(state.Combat,"BuffTrio",true);break;
                case "N18":CE12Fixture.Set(state.Combat,"MarkedDeaths",2);break;
                case "N20":CE12Fixture.Set(state.Run,"HealedBars",N(10));break;
                case "N28":CE12Fixture.Set(state.Run,"LowHealthKills",5);break;
                case "N40":CE12Fixture.Set(state.Run,"BlockedStrikes",10);break;
                case "N44":case "N60":state.Account.AccuracyBosses.UnionWith(new[]{Id("location-01.boss"),Id("location-02.boss"),Id("location-03.boss")});break;
                case "N47":CE12Fixture.Set(state.Account,"TotalHpLost",N(100000));break;
                case "N49":CE12Fixture.Set(state.Account,"DoubleHitEncounters",20);break;
                case "N55":state.Account.InterruptedEnemies.UnionWith(f.Catalog.Enemies.Keys.Take(2));break;
                case "N64":state.Run.RecentKills.AddRange(Enumerable.Repeat(0L,10));break;
                case "N67":CE12Fixture.Set(state.Combat,"FuryEligibleAttacks",20);break;
                case "A02":CE12Fixture.Set(state.Combat,"OpeningAttacks",6);break;
            }
            var session=f.Binding.CreateSession(state);
            f.Loop(session).Advance(SimDuration.FromSeconds(0));
            var result=f.Reload(f.Reload(session.CaptureAtSafePoint()));
            Assert.That(result.Account.UnlockedPowers.Contains(Id(power)),Is.True,power);
            Assert.That(result.Run.OwnedPowers.Contains(Id(power)),Is.False);
        }

        [TestCase("N68")][TestCase("N69")]
        public void EquippingDexterityImmediatelyRecomputesTheDamageRange(string power)
        {
            var state=f.State(3,power);
            CE08Fixture.Pending(state,"procedural-weapon",1,100,"location-03");
            var item=state.Run.Inventory.Single();
            item.Procedural=true;item.Rarity=ItemRarity.Common;item.AffixIds=new[]{Id("affix.dexterity")};
            var session=f.Binding.CreateSession(state);var before=f.Hero.Resolve(state).MinDamage;
            Assert.That(session.Execute(new ResolveEquipmentCommand("new-dex-item",state.Revision,state.Run.RunId,1,false),
                purchaseBalance:f.Balance,equipmentTransition:f.Transition).Status,Is.EqualTo(CommandStatus.Applied));
            var loaded=f.Reload(session.CaptureAtSafePoint());var stats=f.Hero.Resolve(loaded);
            var dex=f.Hero.ResolvePrimary(loaded.Run,loaded.Combat,PrimaryStatKind.Dexterity,loaded.Account);
            var agility=f.Hero.ResolvePrimary(loaded.Run,loaded.Combat,PrimaryStatKind.Agility,loaded.Account);
            var source=N(20).Add(dex).Add(agility.Multiply(GameNumber.Create(1,-1)));
            if(power=="N69")source=source.Add(stats.Accuracy);
            Assert.That(stats.MinDamage,Is.EqualTo(source));
            Assert.That(stats.MinDamage.CompareTo(before),Is.GreaterThan(0));
            Assert.That(session.ReadHeroScreen(f.Balance,1).Derived.MinDamage,Is.EqualTo(source));
        }

        [Test]
        public void TemporaryFinalDexterityPeakPermanentlyUnlocksHandWithoutOwningIt()
        {
            var asset=UnityEngine.Object.Instantiate(f.Asset);
            try
            {
                // A scoped temporary DEX buff exercises the common achievement pipeline.
                asset.effects.Single(e=>e.id=="P013.str").statTarget=CombatStat.Dexterity;
                var catalog=asset.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),f.Balance);
                var state=f.Prepare(f.State(3));CE06Fixture.Primary(state,PrimaryStatKind.Dexterity,2273);
                state.Combat.Effects.Add(new EffectInstanceState{InstanceId=1,OwnerActorId=1,SourceActorId=1,
                    DefinitionId=Id("P013.str"),Stacks=1,CreatedAt=new SimTime(0),ExpiresAt=new SimTime(5000000),Revision=1});
                var session=new GameSession(state,catalog);
                session.ObserveStatAchievements(new StatAchievementUnlockPolicy(catalog,f.Balance,true));
                var snapshot=session.CaptureAtSafePoint();
                Assert.That(snapshot.Account.UnlockedPowers.Contains(Id("N68")),Is.True);
                Assert.That(snapshot.Run.OwnedPowers.Contains(Id("N68")),Is.False);
                snapshot.Combat.Effects.Clear();
                session=new GameSession(snapshot,catalog);
                Assert.That(new CatalogHeroStatSnapshotProvider(catalog,f.Balance).ResolvePrimary(snapshot.Run,snapshot.Combat,PrimaryStatKind.Dexterity,snapshot.Account),Is.EqualTo(N(2273)));
                Assert.That(session.CaptureAtSafePoint().Account.UnlockedPowers.Contains(Id("N68")),Is.True);
            }
            finally{UnityEngine.Object.DestroyImmediate(asset);}
        }

        GameState Battle(params string[] cards)
        {
            var state=f.State(3,cards);
            CE06Fixture.Primary(state,PrimaryStatKind.Vitality,1000000000);
            CE06Fixture.Primary(state,PrimaryStatKind.Agility,100);
            return f.Prepare(state);
        }

        GameState EndlessRecoveryBattle()
        {
            var state = f.State(9);
            state.Account.DiscoveredStages.Remove(state.Run.SelectedStageId);
            CE12Fixture.Set(state.Run, "SelectedStageId", EndlessContent.StageId);
            state.Account.DiscoveredStages.Add(EndlessContent.StageId);
            CE06Fixture.Primary(state, PrimaryStatKind.Vitality, 1000000000);
            f.Prepare(state);
            var enemy = state.Combat.Actors.Single(actor => !actor.IsHero);
            CE12Fixture.Set(enemy, "ExtraPowers", new[] { Id("N32"), Id("N49") });
            enemy.MaxHp = enemy.Hp = enemy.RegenAnchorHp = f.Stats(state).Resolve(enemy, state.Combat).MaxHp;
            var hero = state.Combat.Actors.Single(actor => actor.IsHero);
            hero.Hp = hero.RegenAnchorHp = GameNumber.One;
            return state;
        }
        void Schedule(GameState state,ulong actorId,long at)
        {
            state.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);
            var actor=state.Combat.Actors.Single(a=>a.InstanceId==actorId);
            actor.AttackClockRevision++;
            actor.NextAttackAt=new SimTime(at);
            var scheduler=SimulationScheduler.Restore(state.Combat.Time,state.Combat.NextScheduleSequence,state.Combat.PendingEvents);
            scheduler.Schedule(actor.NextAttackAt,0,ScheduledEventKind.Attack,new InstanceId(actorId),actor.AttackClockRevision,actor.DefinitionId);
            state.Combat.PendingEvents.Clear();state.Combat.PendingEvents.AddRange(scheduler.CapturePending());
            CE12Fixture.Set(state.Combat,"NextScheduleSequence",scheduler.NextSequence);
        }
        void Force(GameState state,ulong attacker,bool hit,ulong firstSeed=1)
        {
            var actor=state.Combat.Actors.Single(a=>a.InstanceId==attacker);
            var target=state.Combat.Actors.First(a=>a.IsHero!=actor.IsHero);
            var stats=f.Stats(state);
            double chance=CombatMath.HitChance(stats.Resolve(actor,state.Combat),stats.Resolve(target,state.Combat),f.Balance);
            for(ulong seed=firstSeed;seed<firstSeed+10000;seed++)
            {
                var random=SessionRandomState.Create(seed);
                var draw=Pcg32.Restore(random.Combat.State,random.Combat.Increment).NextUnitDouble();
                if((draw<chance)!=hit)continue;
                CE12Fixture.Set(state,"Random",random);return;
            }
            Assert.Fail("No deterministic draw for "+hit);
        }
        CombatTimelineResult Step(GameState state,long at)
        {
            var result=CombatTimeline.Advance(state.Combat,state.Random,new SimTime(at),1000,f.Stats(state),
                new NearestCombatTargetPolicy(),f.Balance,0,1,HeroDownedAttackClockPolicy.PauseRemaining,
                effects:new EffectLifetimeController(f.Catalog,2),
                attackModifiers:new CatalogAttackModifierPolicy(f.Catalog,state.Run),
                hitTakenActions:new CatalogHitTakenActionPolicy(f.Catalog,state.Run),
                onHitControl:new CatalogOnHitStunPolicy(f.Catalog,state.Run),account:state.Account,ordinaryEncounter:true);
            CE12Fixture.Set(state,"Combat",result.Combat);CE12Fixture.Set(state,"Random",result.Random);
            return result;
        }

        [Test]
        public void LowStartChangesFrequencyAndStrengthAtExactlyThreeSeconds()
        {
            var state = Battle("N85");
            var heroId = state.Combat.Actors.Single(actor => actor.IsHero).InstanceId;
            Schedule(state, heroId, 7000000);
            Step(state, 2999999);
            var before = f.Hero.Resolve(state).AttacksPerSecond;
            var strength = f.Hero.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Strength, state.Account);
            Step(state, 3000000);
            Assert.That(f.Hero.Resolve(state).AttacksPerSecond, Is.EqualTo(before * 2).Within(1e-8));
            Assert.That(f.Hero.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Strength, state.Account), Is.EqualTo(strength.Multiply(N(2))));
            Assert.That(state.Combat.Actors.Single(actor => actor.IsHero).NextAttackAt.Microseconds, Is.LessThan(7000000));
        }

        [Test]
        public void AgileDefenseCarriesStreakAndRespectsBothBarrierCaps()
        {
            var state = Battle("N86");
            var hero = state.Combat.Actors.Single(actor => actor.IsHero);
            var hp = hero.MaxHp;
            hero.PowerCounters["N86.streak"] = 19;
            hero.PowerAmounts["N86.barrier"] = hp.Multiply(GameNumber.Create(49, -2));
            var previous = f.Cleared(state).Combat;
            var next = new CatalogEncounterFactory(f.Catalog, f.Balance, 0, 3).Prepare(state).Combat;
            CE12Fixture.Set(state, "Combat", new EffectLifetimeController(f.Catalog, 2).CarryHeroEffects(previous, next, state.Run, state.Account));
            var enemy = state.Combat.Actors.First(actor => !actor.IsHero).InstanceId;
            CE12Fixture.Set(state.Combat, "GuardBarrier", hp.Multiply(GameNumber.Create(5, -1)));
            Schedule(state, enemy, state.Combat.Time.Microseconds);
            Force(state, enemy, false);
            Step(state, state.Combat.Time.Microseconds);
            hero = state.Combat.Actors.Single(actor => actor.IsHero);
            Assert.That(hero.PowerCounters["N86.streak"], Is.Zero);
            Assert.That(hero.PowerAmounts["N86.barrier"], Is.EqualTo(hp.Multiply(GameNumber.Create(5, -1))));
            var session = f.Binding.CreateSession(state);
            Assert.That(session.ReadHeroHud(f.Balance, 1).Actors.Single(actor => actor.Hero).Barrier, Is.EqualTo(hp));
            hero.PowerCounters["N86.streak"] = 19;
            Schedule(state, enemy, state.Combat.Time.Microseconds);
            Force(state, enemy, true);
            Step(state, state.Combat.Time.Microseconds);
            hero = state.Combat.Actors.Single(actor => actor.IsHero);
            Assert.That(hero.Hp, Is.EqualTo(hp));
            Assert.That(hero.PowerCounters["N86.streak"], Is.Zero);
        }

        [Test]
        public void ElusiveRhythmResetsOnHpLossAndRearmsAfterThreeSeconds()
        {
            var state = Battle("N87");
            var heroId = state.Combat.Actors.Single(actor => actor.IsHero).InstanceId;
            var enemy = state.Combat.Actors.First(actor => !actor.IsHero).InstanceId;
            Schedule(state, heroId, 8000000);
            Step(state, 2999999);
            var rate = f.Hero.Resolve(state).AttacksPerSecond;
            Step(state, 3000000);
            Assert.That(f.Hero.Resolve(state).AttacksPerSecond, Is.EqualTo(rate * 1.2).Within(1e-8));
            Schedule(state, enemy, 3000001);
            Force(state, enemy, true);
            Step(state, 3000001);
            Assert.That(f.Hero.Resolve(state).AttacksPerSecond, Is.EqualTo(rate).Within(1e-8));
            Schedule(state, heroId, 8000000);
            Step(state, 6000000);
            Assert.That(f.Hero.Resolve(state).AttacksPerSecond, Is.EqualTo(rate).Within(1e-8));
            Step(state, 6000001);
            Assert.That(f.Hero.Resolve(state).AttacksPerSecond, Is.EqualTo(rate * 1.2).Within(1e-8));
        }

        [Test]
        public void AgilityUnlocksUseAttackFrequencyAndCarriedBattleProgress()
        {
            var state = Battle();
            var hero = state.Combat.Actors.Single(actor => actor.IsHero);
            hero.PowerCounters["N86.streak"] = 39;
            hero.PowerCounters["N87.quiet"] = 9900000;
            var previous = f.Cleared(state).Combat;
            var next = new CatalogEncounterFactory(f.Catalog, f.Balance, 0, 3).Prepare(state).Combat;
            CE12Fixture.Set(state, "Combat", new EffectLifetimeController(f.Catalog, 2).CarryHeroEffects(previous, next, state.Run, state.Account));
            var enemy = state.Combat.Actors.First(actor => !actor.IsHero).InstanceId;
            Schedule(state, enemy, 100000);
            Force(state, enemy, false);
            var session = f.Binding.CreateSession(state);
            f.Loop(session).Advance(new SimDuration(100000));
            var earned = f.Reload(session.CaptureAtSafePoint());
            Assert.That(earned.Account.UnlockedPowers.Contains(Id("N86")), Is.True);
            Assert.That(earned.Account.UnlockedPowers.Contains(Id("N87")), Is.True);
            Assert.That(earned.Run.OwnedPowers.Contains(Id("N86")), Is.False);
            var fast = f.State(3);
            CE06Fixture.Primary(fast, PrimaryStatKind.Agility, 100000);
            Assert.That(f.Hero.Resolve(fast).AttacksPerSecond, Is.GreaterThanOrEqualTo(10));
            Assert.That(new StatAchievementUnlockPolicy(f.Catalog, f.Balance, true).NewlyEligible(fast), Does.Contain(Id("N85")));
        }

        [TestCase("P019")]
        [TestCase("P025")]
        public void ProductionReflectionReturnsFullResolvedDamageWithoutEnemyBlock(string power)
        {
            var state = Battle(power);
            var hero = state.Combat.Actors.Single(actor => actor.IsHero);
            var enemy = state.Combat.Actors.First(actor => !actor.IsHero);
            var stats = f.Stats(state);
            double hitChance = CombatMath.HitChance(stats.Resolve(enemy,state.Combat),
                stats.Resolve(hero,state.Combat),f.Balance);
            var effect = f.Catalog.Effects[Id(power + ".reflect")];
            SessionRandomState chosen = null;
            for (ulong seed = 1; seed < 10000; seed++)
            {
                var candidate = SessionRandomState.Create(seed);
                var random = Pcg32.Restore(candidate.Combat.State,candidate.Combat.Increment);
                if (random.NextUnitDouble() >= hitChance) continue;
                random.NextUInt32();
                if (effect.Probability < 1 && random.NextUnitDouble() >= effect.Probability) continue;
                chosen = candidate;
                break;
            }
            Assert.That(chosen,Is.Not.Null);
            var originalHp = enemy.Hp;
            Schedule(state,enemy.InstanceId,0);
            CE12Fixture.Set(state,"Random",chosen);
            var result = Step(state,0);
            var incoming = result.Attacks.Single().Result.Damage.ResolvedDamage;
            Assert.That(incoming,Is.GreaterThan(GameNumber.Zero));
            var reflected = result.Reactions.Single(reaction => reaction.EffectId == effect.Id);
            Assert.That(reflected.Damage,Is.EqualTo(incoming));
            Assert.That(result.Combat.Actors.Single(actor => actor.InstanceId == enemy.InstanceId).Hp,
                Is.EqualTo(GameNumber.Max(GameNumber.Zero,originalHp.Subtract(incoming))));
            Assert.That(CombatMath.ApplyBlock(incoming,stats.Resolve(enemy,state.Combat).Block,f.Balance),
                Is.LessThan(incoming));
        }
        [Test]
        public void HeroRecoversOnceAfterALethalHit()
        {
            var state = Battle();
            var hero = state.Combat.Actors.Single(a => a.IsHero);
            var enemy = state.Combat.Actors.First(a => !a.IsHero);
            hero.Hp = hero.RegenAnchorHp = GameNumber.One;
            Schedule(state, enemy.InstanceId, 0);
            Force(state, enemy.InstanceId, true);

            Step(state, 0);
            Assert.That(state.Combat.Actors.Single(a => a.IsHero).Life, Is.EqualTo(ActorLifeState.Downed));
            var deadline = state.Combat.PendingEvents.Single(e => e.Kind == ScheduledEventKind.Revive).Due;

            Step(state, 250000);
            Step(state, 750000);
            Assert.That(state.Combat.PendingEvents.Single(e => e.Kind == ScheduledEventKind.Revive).Due, Is.EqualTo(deadline));
            Assert.That(state.Combat.Actors.Single(a => a.IsHero).Hp, Is.GreaterThan(GameNumber.Zero));
            state = f.Reload(state);

            var revived = Step(state, deadline.Microseconds);
            var lifeFact = revived.LifeFacts.Single();
            Assert.That(lifeFact.Down, Is.False);
            Assert.That(lifeFact.Hp, Is.EqualTo(lifeFact.MaxHp));
        }

        [Test]
        public void EndlessEnemyBuffExpiryKeepsAttackPausedUntilHeroRevives()
        {
            var state = EndlessRecoveryBattle();
            ulong enemyId = state.Combat.Actors.Single(actor => !actor.IsHero).InstanceId;
            var effects = new EffectLifetimeController(f.Catalog, 2);
            CE12Fixture.Set(state, "Combat", effects.Apply(state.Combat, Id("N49.tempo"), enemyId, enemyId));
            Schedule(state, enemyId, 0);
            Force(state, enemyId, true);
            Step(state, 0);
            var paused = state.Combat.PausedEvents.Single(entry => entry.Kind == ScheduledEventKind.Attack);
            var reviveAt = state.Combat.PendingEvents.Single(entry => entry.Kind == ScheduledEventKind.Revive).Due;
            var expiryAt = state.Combat.Effects.Single(effect => effect.DefinitionId == Id("N49.tempo")).ExpiresAt;
            Assert.That(expiryAt.CompareTo(reviveAt), Is.LessThan(0));

            Step(state, expiryAt.Microseconds);
            Assert.That(state.Combat.PendingEvents.Any(entry => entry.Kind == ScheduledEventKind.Attack), Is.False);
            Assert.That(state.Combat.PausedEvents.Single(entry => entry.Kind == ScheduledEventKind.Attack).Sequence, Is.EqualTo(paused.Sequence));
            Assert.That(state.Combat.Effects.Any(effect => effect.DefinitionId == Id("N49.tempo")), Is.False);
            Step(state, reviveAt.Microseconds);
            Assert.That(state.Combat.Actors.Single(actor => actor.IsHero).Life, Is.EqualTo(ActorLifeState.Alive));
            Assert.That(state.Combat.PendingEvents.Count(entry => entry.Kind == ScheduledEventKind.Attack), Is.EqualTo(1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LoadedEndlessBattleRepairsLeakedAttackAndResumesItOnce(bool dueBeforeRevive)
        {
            var state = EndlessRecoveryBattle();
            ulong enemyId = state.Combat.Actors.Single(actor => !actor.IsHero).InstanceId;
            Schedule(state, enemyId, 0);
            Force(state, enemyId, true);
            Step(state, 0);
            var reviveAt = state.Combat.PendingEvents.Single(entry => entry.Kind == ScheduledEventKind.Revive).Due;
            var old = state.Combat.PausedEvents.Single(entry => entry.Kind == ScheduledEventKind.Attack);
            var enemy = state.Combat.Actors.Single(actor => !actor.IsHero);
            enemy.NextAttackAt = new SimTime(dueBeforeRevive ? 1 : reviveAt.Microseconds + 1);
            enemy.AttackClockRevision++;
            var scheduler = SimulationScheduler.Restore(state.Combat.Time, state.Combat.NextScheduleSequence, state.Combat.PendingEvents);
            var leaked = scheduler.Schedule(enemy.NextAttackAt, 0, ScheduledEventKind.Attack,
                new InstanceId(enemyId), enemy.AttackClockRevision, enemy.DefinitionId);
            state.Combat.PendingEvents.Clear();
            state.Combat.PendingEvents.AddRange(scheduler.CapturePending());
            CE12Fixture.Set(state.Combat, "NextScheduleSequence", scheduler.NextSequence);
            state = f.Binding.Codec.Decode(f.Encode(state), f.Catalog, f.Versions);

            var paused = Step(state, reviveAt.Microseconds - 1);
            Assert.That(paused.Attacks, Is.Empty);
            Assert.That(paused.DeferredAttackDuringRecovery?.Sequence, Is.EqualTo(leaked.Sequence));
            Assert.That(state.Combat.PausedEvents.Any(entry => entry.Sequence == old.Sequence), Is.False);
            Assert.That(state.Combat.PendingEvents.Any(entry => entry.Kind == ScheduledEventKind.Attack), Is.False);
            state = f.Reload(state);
            Step(state, reviveAt.Microseconds);
            var resumed = state.Combat.PendingEvents.Single(entry => entry.Kind == ScheduledEventKind.Attack);
            Assert.That(resumed.Sequence, Is.EqualTo(leaked.Sequence));
            Assert.That(resumed.Due.Microseconds, Is.EqualTo(leaked.Due.Microseconds + reviveAt.Microseconds));
            Assert.That(Step(state, resumed.Due.Microseconds).Attacks.Count, Is.EqualTo(1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void KineticStrikeStacksMissesWithOneTimerAndRestartsAfterExpiry(bool heroAttacks)
        {
            var state = heroAttacks ? Battle("N52") : Battle();
            var attacker = state.Combat.Actors.First(a => a.IsHero == heroAttacks);
            if (!heroAttacks) CE12Fixture.Set(attacker, "ExtraPowers", new[] { Id("N52") });
            var id = attacker.InstanceId;
            var baseMinimum = f.Stats(state).Resolve(attacker, state.Combat).MinDamage;
            var effectId = Id(EffectDefinition.KineticStrikeBuff);
            EffectInstanceState Buff() => state.Combat.Effects.Single(e => e.DefinitionId == effectId);

            for (int i = 0; i < 27; i++)
            {
                long at = i * 50000;
                Schedule(state, id, at); Force(state, id, false);
                Assert.That(Step(state, at).Attacks.Single().Result.Hit, Is.False);
                Assert.That(Buff().Stacks, Is.EqualTo(Math.Min(i + 1, 25)));
                Assert.That(Buff().ExpiresAt.Microseconds, Is.EqualTo(2000000));
                if (i == 1) state = f.Reload(state);
            }

            var live = state.Combat.Actors.Single(a => a.InstanceId == id);
            Assert.That(f.Stats(state).Resolve(live, state.Combat).MinDamage, Is.EqualTo(baseMinimum.Multiply(N(3))));
            state.Combat.PendingEvents.RemoveAll(e => e.Kind == ScheduledEventKind.Attack);
            Step(state, 2000000);
            Assert.That(state.Combat.Effects.Any(e => e.DefinitionId == effectId), Is.False);
            Schedule(state, id, 2000000); Force(state, id, false);
            Step(state, 2000000);
            Assert.That(Buff().Stacks, Is.EqualTo(1));
            Assert.That(Buff().ExpiresAt.Microseconds, Is.EqualTo(4000000));
        }

        [Test]
        public void KineticStrikeStartsEvenWhenACounterattackMisses()
        {
            var state = Battle("N52", "P006");
            var hero = state.Combat.Actors.Single(a => a.IsHero);
            var enemy = state.Combat.Actors.First(a => !a.IsHero);
            var stats = f.Stats(state);
            var heroStats = stats.Resolve(hero, state.Combat);
            var enemyStats = stats.Resolve(enemy, state.Combat);
            double incomingChance = CombatMath.HitChance(enemyStats, heroStats, f.Balance);
            double counterChance = CombatMath.HitChance(heroStats, enemyStats, f.Balance);
            var counter = f.Catalog.Effects[Id("P006.counter")];
            SessionRandomState seed = null;
            for (ulong i = 1; i < 10000; i++)
            {
                var candidate = SessionRandomState.Create(i);
                var random = Pcg32.Restore(candidate.Combat.State, candidate.Combat.Increment);
                if (random.NextUnitDouble() >= incomingChance) continue;
                random.NextUInt32();
                if (random.NextUnitDouble() < counter.Probability && random.NextUnitDouble() >= counterChance)
                {
                    seed = candidate;
                    break;
                }
            }
            Assert.That(seed, Is.Not.Null);
            Schedule(state, enemy.InstanceId, 0);
            CE12Fixture.Set(state, "Random", seed);
            var result = Step(state, 0);

            Assert.That(result.Attacks.Single(a => a.AttackerId == hero.InstanceId).Result.Hit, Is.False);
            var buff = result.Combat.Effects.Single(e => e.DefinitionId.Value == EffectDefinition.KineticStrikeBuff);
            Assert.That(buff.OwnerActorId, Is.EqualTo(hero.InstanceId));
            Assert.That(buff.Stacks, Is.EqualTo(1));
            Assert.That(buff.ExpiresAt.Microseconds, Is.EqualTo(2000000));
        }

        [Test]
        public void DeftHandStacksOnHitsAndAMissRemovesOnlyTheSoonestExpiry()
        {
            var state = Battle("N68", "N56");
            var dex = f.Hero.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Dexterity, state.Account);
            var multiplier = GameNumber.Create(11, -1);
            var focus = Id("N68.focus");
            long[] Deadlines() => state.Combat.Effects.Where(e => e.DefinitionId == focus)
                .Select(e => e.ExpiresAt.Microseconds).OrderBy(t => t).ToArray();

            Schedule(state, 1, 0); Force(state, 1, true);
            Assert.That(Step(state, 0).Attacks.Single().Result.Hit, Is.True);
            Schedule(state, 1, 200000); Force(state, 1, true);
            Assert.That(Step(state, 200000).Attacks.Single().Result.Hit, Is.True);
            Assert.That(Deadlines(), Is.EqualTo(new long[] { 3000000, 3200000 }));
            Assert.That(f.Hero.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Dexterity, state.Account),
                Is.EqualTo(dex.Multiply(GameNumber.Create(12, -1))));

            var enemy = state.Combat.Actors.First(a => !a.IsHero);
            Schedule(state, enemy.InstanceId, 300000); Force(state, enemy.InstanceId, false);
            Assert.That(Step(state, 300000).Reactions.Any(r => r.EffectId == Id("N56.dodge")), Is.True);
            Assert.That(Deadlines(), Is.EqualTo(new long[] { 3000000, 3200000 }));

            Schedule(state, 1, 400000); Force(state, 1, false);
            Assert.That(Step(state, 400000).Attacks.Single().Result.Hit, Is.False);
            Assert.That(Deadlines(), Is.EqualTo(new long[] { 3200000 }));
            Assert.That(state.Combat.PendingEvents.Where(e => e.DefinitionId == focus).Select(e => e.Due.Microseconds),
                Is.EqualTo(new long[] { 3200000 }));
            Assert.That(f.Hero.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Dexterity, state.Account),
                Is.EqualTo(dex.Multiply(multiplier)));

            state.Combat.PendingEvents.RemoveAll(e => e.Kind == ScheduledEventKind.Attack);
            Step(state, 3199999);
            Assert.That(Deadlines(), Is.EqualTo(new long[] { 3200000 }));
            Step(state, 3200000);
            Assert.That(Deadlines(), Is.Empty);
            Assert.That(f.Hero.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Dexterity, state.Account), Is.EqualTo(dex));
        }

        [Test]
        public void FuryIsPostAttackCapsByReplacingOldestAndExpiresOneChargeAtATime()
        {
            var state=Battle("N67");
            var initial=f.Hero.Resolve(state);
            for(int i=0;i<11;i++)
            {
                Schedule(state,1,i*100000);Force(state,1,i==0);
                var result=Step(state,i*100000);
                if(i==0)
                {
                    Assert.That(result.Attacks.Single().Result.Hit,Is.True);
                    Assert.That(result.Attacks.Single().Result.RolledDamage.CompareTo(initial.MaxDamage),Is.LessThanOrEqualTo(0));
                }
                else Assert.That(result.Attacks.Single().Result.Hit,Is.False,"A miss must still charge Fury.");
            }
            var charges=state.Combat.Effects.Where(e=>e.DefinitionId==Id("N67.fury")).ToArray();
            Assert.That(charges.Length,Is.EqualTo(10));
            Assert.That(charges.Min(e=>e.CreatedAt.Microseconds),Is.EqualTo(100000));
            Assert.That(f.Hero.ResolvePrimary(state.Run,state.Combat,PrimaryStatKind.Strength,state.Account),Is.EqualTo(N(3)));
            state.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);
            Step(state,4050000);
            Assert.That(state.Combat.Effects.Count(e=>e.DefinitionId==Id("N67.fury")),Is.EqualTo(10));
            Step(state,4110000);
            Assert.That(state.Combat.Effects.Count(e=>e.DefinitionId==Id("N67.fury")),Is.EqualTo(9));
        }
        [TestCase(true)][TestCase(false)]
        public void FuryClearsOnDeathAndCarriesBetweenEncounters(bool death)
        {
            var state=Battle("N67");
            Schedule(state,1,0);Force(state,1,false);Step(state,0);
            Assert.That(state.Combat.Effects.Any(e=>e.DefinitionId==Id("N67.fury")),Is.True);
            var target=state.Combat.Actors.First(a=>a.IsHero==death);
            if(death){CE06Fixture.Primary(state,PrimaryStatKind.Vitality,1);target.MaxHp=f.Hero.Resolve(state).MaxHp;}
            target.Hp=GameNumber.One;target.RegenAnchorHp=target.Hp;
            if(!death)CE06Fixture.Primary(state,PrimaryStatKind.Strength,1000000);
            if(!death)foreach(var other in state.Combat.Actors.Where(a=>!a.IsHero && a.InstanceId!=target.InstanceId)){other.Hp=GameNumber.Zero;other.RegenAnchorHp=GameNumber.Zero;other.Life=ActorLifeState.Dead;}
            ulong attacker=death?2UL:1UL;
            Schedule(state,attacker,1);Force(state,attacker,true);Step(state,1);
            if(!death)Assert.That(state.Combat.Actors.Single(a=>a.InstanceId==target.InstanceId).Life,Is.EqualTo(ActorLifeState.Dead));
            Assert.That(state.Combat.Effects.Any(e=>e.DefinitionId==Id("N67.fury")),Is.EqualTo(!death));
            if(death)
            {
                Assert.That(target.IsHero,Is.True);
                Assert.That(state.Combat.Actors.Single(a=>a.IsHero).Life,Is.EqualTo(ActorLifeState.Downed));
                Assert.That(state.Combat.FuryLifeBroken,Is.True);
                Assert.That(state.Combat.FuryEligibleAttacks,Is.Zero);
            }
            else
            {
                Assert.That(state.Combat.Active,Is.False);
                var deadlines = state.Combat.Effects.Where(e=>e.DefinitionId==Id("N67.fury"))
                    .Select(e=>e.ExpiresAt).ToArray();
                CE12Fixture.Set(state.Combat,"EncounterRewardClaimed",true);
                var session = new GameSession(state,f.Catalog);
                var prepared = new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(state);
                session.BeginEncounter(prepared.Combat,new EffectLifetimeController(f.Catalog,2),prepared.GenerationRandom);
                Assert.That(session.CaptureAtSafePoint().Combat.Effects.Where(e=>e.DefinitionId==Id("N67.fury"))
                    .Select(e=>e.ExpiresAt),Is.EqualTo(deadlines));
            }
        }
        [Test]
        public void TwentyOrdinaryAttemptsUnlockFuryWithoutOwningItAndPersistTheFact()
        {
            var state=f.BossReady(3,false);
            CE06Fixture.Primary(state,PrimaryStatKind.Vitality,1000000000);
            CE06Fixture.Primary(state,PrimaryStatKind.Agility,1000000);
            var session=f.Binding.CreateSession(state);var loop=f.Loop(session);int misses=0;
            for(int i=0;i<100;i++)
            {
                var result=loop.Advance(SimDuration.FromSeconds(.05));
                if(result!=null)misses+=result.Attacks.Count(a=>a.AttackerId==1 && !a.Result.Hit);
            }
            var next=f.Reload(f.Reload(session.CaptureAtSafePoint()));
            Assert.That(misses,Is.GreaterThan(0));
            Assert.That(next.Combat.FuryEligibleAttacks,Is.EqualTo(20));
            Assert.That(next.Account.UnlockedPowers.Contains(Id("N67")),Is.True);
            Assert.That(next.Run.OwnedPowers.Contains(Id("N67")),Is.False);
            Assert.That(next.Combat.Effects.Any(e=>e.DefinitionId==Id("N67.fury")),Is.False);
        }
        [TestCase("P006")][TestCase("P019")][TestCase("N48")]
        public void ReactiveAndPeriodicDamageNeverGeneratesFuryCharges(string partner)
        {
            var state=Battle("N67",partner);
            var hero=state.Combat.Actors.Single(a=>a.IsHero);
            hero.Hp=hero.MaxHp.Divide(N(2));hero.RegenAnchorHp=hero.Hp;
            int reactions=0;
            for(int i=0;i<20;i++)
            {
                Schedule(state,2,0);Force(state,2,true,(ulong)i+1);
                var result=Step(state,0);
                reactions+=result.HitTakenActions.Count(a=>a.Operation==EffectOperation.RepeatAttack)+result.Reactions.Count;
            }
            state.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);
            var periodic=Step(state,2000000);
            reactions+=periodic.Reactions.Count;
            Assert.That(reactions,Is.GreaterThan(0),"The partner must actually trigger.");
            Assert.That(state.Combat.FuryEligibleAttacks,Is.Zero);
            Assert.That(state.Combat.Effects.Any(e=>e.DefinitionId==Id("N67.fury")),Is.False);
        }

        [TestCase("N68")][TestCase("N69")][TestCase("N68,N69")][TestCase("N69,P017")]
        [TestCase("N68,N10")][TestCase("N69,N04")]
        public void WhirlwindConsumesExactlyTheEffectiveMinimum(string cards)
        {
            var state=Battle(cards.Split(',').Concat(new[]{"N56"}).ToArray());
            var hero=state.Combat.Actors.Single(a=>a.IsHero);
            var enemy=state.Combat.Actors.First(a=>!a.IsHero);
            var minimum=f.Hero.Resolve(state).MinDamage;
            var damage=minimum.Multiply(GameNumber.Create(15,-1));
            var expected=CombatMath.ApplyBlock(damage,f.Stats(state).Resolve(enemy,state.Combat).Block,f.Balance);
            Schedule(state,enemy.InstanceId,0);Force(state,enemy.InstanceId,false);
            var result=Step(state,0);
            Assert.That(result.Reactions.Single(a=>a.EffectId==Id("N56.dodge")).Damage,Is.EqualTo(expected));
        }
    }
}
