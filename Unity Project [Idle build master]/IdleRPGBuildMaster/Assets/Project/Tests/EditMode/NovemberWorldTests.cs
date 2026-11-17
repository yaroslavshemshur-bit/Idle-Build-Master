using IBM.Application;
using IBM.Domain;
using NUnit.Framework;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using IBM.Authoring;
using IBM.Infrastructure;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class NovemberWorldTests
    {
        private sealed class CaptureStarterPool : IPowerOfferPolicy
        {
            public IReadOnlyList<ContentId> Eligible;
            public IReadOnlyList<ContentId> CreateOffer(ProgressMilestone milestone, IReadOnlyList<ContentId> eligiblePowers, IRandomStream random)
            {
                Eligible = eligiblePowers.ToArray();
                return eligiblePowers.Take(3).ToArray();
            }
        }

        [Test] public void StarterPoolAddsNewPowersOnlyAfterTheirUnlocks()
        {
            var fixture = new CE12Fixture();
            foreach (var resets in new long[] { 2, 3 })
            {
                var state = fixture.State();
                CE12Fixture.Set(state.Account, "CompletedRunCount", resets);
                var milestone = new ContentId("location-01.starter-choice");
                state.Run.TriggeredMilestones.Add(milestone);
                state.Run.PendingPowerChoiceMilestones.Add(milestone);
                var policy = new CaptureStarterPool();
                fixture.Binding.CreateSession(state).GenerateNextPowerOffer(policy);
                Assert.That(policy.Eligible.Select(x => x.Value), Does.Not.Contain("P013"));
                Assert.That(policy.Eligible.Select(x => x.Value).Contains("P101"), Is.EqualTo(resets == 3));
                Assert.That(policy.Eligible.Select(x => x.Value), Does.Not.Contain("N81"));
            }
            var endless = fixture.State();
            endless.Account.DefeatedBosses.Add(new ContentId("location-08.boss"));
            endless.Account.UnlockedPowers.Add(new ContentId("N81"));
            var starter = new ContentId("location-01.starter-choice");
            endless.Run.TriggeredMilestones.Add(starter);
            endless.Run.PendingPowerChoiceMilestones.Add(starter);
            var captured = new CaptureStarterPool();
            fixture.Binding.CreateSession(endless).GenerateNextPowerOffer(captured);
            Assert.That(captured.Eligible.Select(x => x.Value), Does.Contain("N81"));
        }

        [Test] public void CatalogHashReportForSaveTransition()
        {
            var fixture = new CE12Fixture();
            var priorContent = Object.Instantiate(fixture.Asset);
            priorContent.effects = priorContent.effects.Where(x => x.id != "P101.dex" && x.id != "P101.min").ToArray();
            priorContent.powers = priorContent.powers.Where(x => x.id != "P101").ToArray();
            var priorBalance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(CE12PublicationTests.BalancePath));
            var field = typeof(BalanceTuningAsset).GetField("parameters", BindingFlags.Instance | BindingFlags.NonPublic);
            var parameters = (List<BalanceParameter>)field.GetValue(priorBalance);
            parameters.RemoveAll(x => x.id == "power.offer.weight.P101");
            var priorCatalog = priorContent.Compile(new HashSet<EffectOperation>((EffectOperation[])System.Enum.GetValues(typeof(EffectOperation))), priorBalance.Compile());
            TestContext.Out.WriteLine("PRIOR_CATALOG_HASH=" + priorCatalog.MechanicalHash);
            TestContext.Out.WriteLine("NEW_CATALOG_HASH=" + fixture.Catalog.MechanicalHash);
            Assert.That(priorCatalog.MechanicalHash, Is.EqualTo("dc43257f119a72fff7a91da937c9d842248132e3ce787f6c949df95668ca337a"));
            Assert.That(fixture.Catalog.MechanicalHash, Is.EqualTo("ae045582171e29d8dbe6adf55749bf1b772f2b590490871e78c7a1596250e6db"));
            var previousState = fixture.State();
            var firstChoice = new ContentId("location-01.starter-choice");
            previousState.Run.TriggeredMilestones.Add(firstChoice);
            previousState.Run.PendingPowerChoiceMilestones.Add(firstChoice);
            previousState.Run.PendingPowerOffer.Add(new ContentId("P013"));
            CE12Fixture.Set(previousState.Run, "ActivePowerOfferMilestoneId", firstChoice);
            var saved = new UnityJsonSaveCodec(expectedResetTuningHash: fixture.Binding.ResetTuning.Hash).Encode(previousState, priorCatalog);
            var migrated = fixture.Binding.Codec.Decode(saved, fixture.Catalog, fixture.Versions);
            Assert.That(migrated.RequiresVerifiedMigration, Is.True);
            Assert.That(migrated.Run.PendingPowerOffer, Is.EqualTo(new[] { new ContentId("P013") }));
            var resaved = fixture.Binding.Codec.Encode(migrated, fixture.Catalog);
            Assert.That(fixture.Binding.Codec.Decode(resaved, fixture.Catalog, fixture.Versions).RequiresVerifiedMigration, Is.False);
            Object.DestroyImmediate(priorContent);
            Object.DestroyImmediate(priorBalance);
        }

        [TestCase(0, true)]
        [TestCase(2, true)]
        [TestCase(4, true)]
        [TestCase(5, false)]
        [TestCase(6, false)]
        public void GrandfatherPantsRequiresTwoEmptyEquipmentSlots(int equipped, bool active)
        {
            var fixture = new CE12Fixture();
            var state = fixture.State();
            var slots = new[] { "Weapon", "Head", "Chest", "Gloves", "Boots", "Accessory" };
            var definitions = new[] { "procedural-weapon", "procedural-head", "procedural-chest", "procedural-gloves", "procedural-boots", "procedural-accessory" };
            for (int i = 0; i < equipped; i++)
            {
                state.Run.Inventory.Add(new ItemInstanceState { InstanceId = (ulong)(i + 1), DefinitionId = new ContentId(definitions[i]),
                    ItemLevel = 1, Procedural = true, Rarity = ItemRarity.Common, AffixIds = System.Array.Empty<ContentId>(), SourceLocationId = new ContentId("location-01") });
                state.Run.EquippedItems[slots[i]] = (ulong)(i + 1);
            }
            var baseline = fixture.Hero.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Dexterity, state.Account);
            state.Run.OwnedPowers.Add(new ContentId("N81"));
            var actual = fixture.Hero.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Dexterity, state.Account);
            Assert.That(actual, Is.EqualTo(baseline.Multiply(GameNumber.FromInt64(active ? 3 : 1))));
        }

        [Test] public void BullseyeMultipliesDexterityAndFinalMinimumDamage()
        {
            var fixture = new CE12Fixture();
            var state = fixture.State();
            var dexterity = fixture.Hero.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Dexterity, state.Account);
            var minimum = fixture.Hero.Resolve(state).MinDamage;
            state.Run.OwnedPowers.Add(new ContentId("P101"));
            Assert.That(fixture.Hero.ResolvePrimary(state.Run, state.Combat, PrimaryStatKind.Dexterity, state.Account),
                Is.EqualTo(dexterity.Multiply(GameNumber.FromInt64(5))));
            Assert.That(fixture.Hero.Resolve(state).MinDamage,
                Is.EqualTo(minimum.Add(dexterity.Multiply(GameNumber.FromInt64(4))).Multiply(GameNumber.FromInt64(5))));
        }

        [Test] public void BullseyeUsesOneIconInChoiceAndPowersBrowser()
        {
            const string root = "Assets/Project/Content/Authoring/Presentation/";
            var choice = AssetDatabase.LoadAssetAtPath<PowerPresentationCatalog>(root + "PowerChoicePresentation.asset");
            var browser = AssetDatabase.LoadAssetAtPath<PowerPresentationCatalog>(root + "PowersBrowserPresentation.asset");
            var icon = choice.Find("P101").icon;
            Assert.That(icon, Is.Not.Null);
            Assert.That(browser.Find("P101").icon, Is.SameAs(icon));
        }
        [Test] public void RestoringAnOldDownedSnapshotReschedulesTheRemainingRecoveryWithTheFlatBonus()
        {
            var f=new CE12Fixture();
            var state=f.Prepare(f.State());
            var hero=state.Combat.Actors.Single(a=>a.IsHero);
            hero.Life=ActorLifeState.Downed;
            hero.Hp=hero.RegenAnchorHp=GameNumber.Zero;
            state.Combat.PendingEvents.Clear();
            var raw=CombatMath.DeathRegenerationPerSecond(f.Hero.Resolve(state),f.Balance);
            long legacyDue=(long)System.Math.Ceiling(hero.MaxHp.Divide(raw).ToBoundedDouble()*1000000);
            state.Combat.PendingEvents.Add(new ScheduledEvent(new SimTime(legacyDue),1,1,
                ScheduledEventKind.Revive,new InstanceId(hero.InstanceId),hero.AttackClockRevision,hero.DefinitionId));
            CE12Fixture.Set(state.Combat,"NextScheduleSequence",2UL);
            var dto=GameSnapshotDto.FromState(state,f.Catalog.MechanicalHash);
            dto.fixedDeathRecovery=false;
            var loaded=f.Binding.CreateSession(dto.ToState(f.Catalog,f.Versions));
            var restored=loaded.CaptureAtSafePoint();
            var revive=restored.Combat.PendingEvents.Single(e=>e.Kind==ScheduledEventKind.Revive);
            double expected=hero.MaxHp.Divide(raw.Add(CE12Fixture.N(100))).ToBoundedDouble();
            Assert.That(revive.Due.Microseconds/1000000d,Is.EqualTo(expected).Within(1e-6));
            Assert.That(revive.Due.Microseconds,Is.LessThan(legacyDue));
            Assert.That(f.Reload(restored).Combat.PendingEvents.Single(e=>e.Kind==ScheduledEventKind.Revive).Due,Is.EqualTo(revive.Due));
        }

        [TestCase(false,false,0,2)]
        [TestCase(true,true,0,1)]
        [TestCase(true,false,1,0)]
        public void FirstRunStageDropMinimumTopsUpOnlyTheLastProgressingBattle(bool earlierDrop,bool lastDrop,long completedRuns,int lastCount)
        {
            var f=new CE12Fixture();
            var state=f.State();
            var stage=state.Run.SelectedStageId;
            state.Run.StageRequiredClears[stage]=8;
            state.Run.StageEncounterRequirements[stage]=10;
            CE12Fixture.Set(state.Account,"CompletedRunCount",completedRuns);
            SessionRandomState RandomFor(bool drop)
            {
                for(ulong seed=1;;seed++)
                {
                    var random=SessionRandomState.Create(seed);
                    if((Pcg32.Restore(random.Loot.State,random.Loot.Increment).NextUnitDouble()<.05)==drop)return random;
                }
            }
            GameSession Clear(GameState before,bool drop)
            {
                CE12Fixture.Set(before,"Random",RandomFor(drop));
                return f.Binding.CreateSession(f.Cleared(f.Prepare(before)));
            }
            var session=Clear(state,earlierDrop);
            Assert.That(session.ResolveEncounterClear(f.Rewards).ItemsGranted.Count,Is.EqualTo(earlierDrop?1:0));
            session=Clear(f.Reload(session.CaptureAtSafePoint()),lastDrop);
            var result=session.ResolveEncounterClear(f.Rewards);
            Assert.That(result.ItemsGranted.Count,Is.EqualTo(lastCount));
            Assert.That(session.CaptureAtSafePoint().Run.CompletedStages,Does.Contain(stage));
            Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);
        }

        [TestCase(0, 2)]
        [TestCase(1, 3)]
        [TestCase(2, 3)]
        public void ReviveResumesEnemyRegenerationFromItsLastUnpausedAnchor(int anchorSeconds, int expectedSeconds)
        {
            var fixture = new CE12Fixture();
            var state = fixture.State();
            fixture.Prepare(state);
            var combat = state.Combat;
            var hero = combat.Actors.Single(a => a.IsHero);
            var enemy = combat.Actors.First(a => !a.IsHero);
            SimTime At(int seconds) => new SimTime(seconds * 1000000L);
            CE12Fixture.Set(combat, "Time", At(2));
            CE12Fixture.Set(combat, "DownedStartedAt", At(1));
            CE12Fixture.Set(combat, "DownedAttackPolicy", HeroDownedAttackClockPolicy.PauseRemaining);
            hero.Life = ActorLifeState.Downed;
            hero.Hp = hero.RegenAnchorHp = hero.MaxHp;
            hero.RegenAnchorAt = At(2);
            enemy.Hp = enemy.RegenAnchorHp = enemy.MaxHp.Divide(GameNumber.FromInt64(2));
            enemy.RegenAnchorAt = At(anchorSeconds);
            combat.PendingEvents.Clear();
            combat.PendingEvents.Add(new ScheduledEvent(At(3), 1, 99, ScheduledEventKind.Revive,
                new InstanceId(hero.InstanceId), hero.AttackClockRevision, hero.DefinitionId));
            CE12Fixture.Set(combat, "NextScheduleSequence", 100UL);
            var session = new GameSession(state, fixture.Catalog);
            var loop = fixture.Loop(session);
            loop.Advance(SimDuration.FromSeconds(1));
            var resumed = session.CaptureAtSafePoint().Combat;
            Assert.That(resumed.Actors.Single(a => a.IsHero).Life, Is.EqualTo(ActorLifeState.Alive));
            var resumedEnemy = resumed.Actors.Single(a => a.InstanceId == enemy.InstanceId);
            Assert.That(resumedEnemy.RegenAnchorAt, Is.EqualTo(At(expectedSeconds)));
            if (anchorSeconds >= 1) Assert.That(resumedEnemy.Hp, Is.EqualTo(enemy.RegenAnchorHp));
            Assert.DoesNotThrow(() => loop.Advance(new SimDuration(1)));
        }

        [Test] public void EnemyKillCreditsExpBeforeClearAndPersistsWithoutDuplicate()
        {
            var fixture=new CE12Fixture();
            var state=fixture.State();fixture.Strong(state);
            var session=new GameSession(state,fixture.Catalog);
            var loop=fixture.Loop(session);
            loop.Advance(SimDuration.FromSeconds(1));
            for(int i=0;i<15&&session.CaptureAtSafePoint().Combat.Active;i++)
                loop.Advance(SimDuration.FromSeconds(1));
            var killed=session.CaptureAtSafePoint();
            Assert.That(killed.Combat.ExpCreditedEnemies.Count,Is.EqualTo(1));
            Assert.That(killed.Run.Exp,Is.EqualTo(fixture.Catalog.Encounters[killed.Combat.EncounterId].ExpBudget));
            var restored=fixture.Reload(killed);
            session=new GameSession(restored,fixture.Catalog,fixture.Binding.ResetTuning);
            Assert.That(session.ResolveEncounterClear(fixture.Rewards).ExpGranted,Is.EqualTo(GameNumber.Zero));
            Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(killed.Run.Exp));
        }
        [Test] public void ProductionStarterOfferSamplesThreeOfFourWithoutEarlyUnlocks()
        {
            var fixture=new CE12Fixture();var state=fixture.State();
            var milestone=new ContentId("location-01.starter-choice");
            state.Run.TriggeredMilestones.Add(milestone);
            state.Run.PendingPowerChoiceMilestones.Add(milestone);
            var session=fixture.Binding.CreateSession(state);
            var offer=session.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(fixture.Catalog,fixture.Balance));
            Assert.That(offer.Options.Count,Is.EqualTo(3));
            Assert.That(offer.Options.All(id=>new[]{"P001","P002","P003","P015"}.Contains(id.Value)),Is.True);
            Assert.That(state.Account.UnlockedPowers.Contains(new ContentId("P013")),Is.False);
            Assert.That(state.Account.UnlockedPowers.Contains(new ContentId("P015")),Is.False);
            fixture.Reload(session.CaptureAtSafePoint());
        }
        [Test] public void PartialKillKeepsEarlierExpWhenMultiplierChanges()
        {
            var fixture=new CE12Fixture();var state=fixture.State();
            var stageId=new ContentId("location-01.stage-03");
            state.Run.CompletedStages.Add(stageId);
            state.Run.CompletedStageOrder.Add(stageId);
            state.Run.StageRequiredClears[stageId]=10;
            state.Run.StageEncounterRequirements[stageId]=10;
            CE12Fixture.Set(state.Run,"SelectedStageId",stageId);
            fixture.Cleared(fixture.Prepare(state));
            Assert.That(state.Combat.Actors.Count(a=>!a.IsHero),Is.EqualTo(2));
            var budget=fixture.Catalog.Encounters[state.Combat.EncounterId].ExpBudget;
            var earlier=budget.Divide(GameNumber.FromInt64(2));
            state.Combat.ExpCreditedEnemies.Add(state.Combat.Actors.First(a=>!a.IsHero).InstanceId);
            CE12Fixture.Set(state.Combat,"ExpGrantedForKills",earlier);
            CE12Fixture.Set(state.Run,"Exp",earlier);
            state.Run.OwnedPowers.Add(new ContentId("P009"));
            state.Account.UnlockedPowers.Add(new ContentId("P009"));
            var expectedLater=fixture.Rewards.Resolve(fixture.Catalog.Encounters[state.Combat.EncounterId],state,
                Pcg32.Restore(state.Random.Loot.State,state.Random.Loot.Increment)).ExpGranted.Divide(GameNumber.FromInt64(2));
            var session=new GameSession(state,fixture.Catalog);
            var clear=session.ResolveEncounterClear(fixture.Rewards);
            Assert.That(clear.ExpGranted,Is.EqualTo(expectedLater));
            Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(earlier.Add(expectedLater)));
        }
        [Test] public void AutoPushFromOlderFarmReturnsToAccessibleFrontier()
        {
            var fixture=new CE12Fixture();var state=fixture.BossReady(2,true);
            CE12Fixture.Set(state.Run,"SelectedStageId",new ContentId("location-01.stage-10"));
            fixture.Cleared(fixture.Prepare(state));
            var session=new GameSession(state,fixture.Catalog);
            session.ResolveEncounterClear(fixture.Rewards);
            Assert.That(session.CaptureAtSafePoint().Run.SelectedStageId,
                Is.EqualTo(new ContentId("location-02.boss")));
        }
        [Test] public void TravelingWhileDownedKeepsRecoveryThroughSaveAndStartsDestinationAfterRevive()
        {
            var fixture=new CE12Fixture();var state=fixture.State();
            var farm=new ContentId("location-01.stage-01");
            state.Run.CompletedStages.Add(farm);state.Run.CompletedStageOrder.Add(farm);
            state.Run.StageRequiredClears[farm]=10;state.Run.StageEncounterRequirements[farm]=10;
            CE12Fixture.Set(state.Run,"SelectedStageId",new ContentId("location-01.stage-02"));
            fixture.Prepare(state);
            var hero=state.Combat.Actors.First(a=>a.IsHero);
            hero.Hp=hero.MaxHp.Divide(GameNumber.FromInt64(2));hero.RegenAnchorHp=hero.Hp;
            hero.Life=ActorLifeState.Downed;
            CE12Fixture.Set(state.Combat,"DownedStartedAt",state.Combat.Time);
            CE12Fixture.Set(state.Combat,"DownedAttackPolicy",HeroDownedAttackClockPolicy.PauseRemaining);
            state.Combat.PendingEvents.Clear();
            var due=state.Combat.Time.Add(SimDuration.FromSeconds(10000));
            state.Combat.PendingEvents.Add(new ScheduledEvent(due,1,99,ScheduledEventKind.Revive,
                new InstanceId(hero.InstanceId),hero.AttackClockRevision,hero.DefinitionId));
            CE12Fixture.Set(state.Combat,"NextScheduleSequence",100UL);
            var session=new GameSession(state,fixture.Catalog);
            var result=session.Execute(new FarmStageCommand("downed-farm",state.Revision,state.Run.RunId,
                state.Run.SelectedStageId.Value,farm),purchaseBalance:fixture.Balance);
            Assert.That(result.Status,Is.EqualTo(CommandStatus.Applied));
            var moved=fixture.Reload(session.CaptureAtSafePoint());
            Assert.That(moved.Combat.Actors[0].Life,Is.EqualTo(ActorLifeState.Downed));
            Assert.That(moved.Combat.Actors[0].Hp,Is.EqualTo(hero.Hp));
            Assert.That(moved.Combat.PendingEvents.Single().Due,Is.EqualTo(due));
            session=new GameSession(moved,fixture.Catalog,fixture.Binding.ResetTuning);var loop=fixture.Loop(session);
            loop.Advance(SimDuration.FromSeconds(10000));
            var recovered=session.CaptureAtSafePoint();
            Assert.That(recovered.Combat.Actors[0].Life,Is.EqualTo(ActorLifeState.Alive));
            Assert.That(recovered.Combat.Actors[0].Hp,Is.EqualTo(recovered.Combat.Actors[0].MaxHp));
            loop.Advance(SimDuration.FromSeconds(0));
            Assert.That(session.CaptureAtSafePoint().Combat.Active,Is.True);
            Assert.That(session.CaptureAtSafePoint().Run.SelectedStageId,Is.EqualTo(farm));
        }
        [Test] public void EnemyStatusExpiresWhileHeroIsDowned()
        {
            var fixture=new CE12Fixture();var state=fixture.Prepare(fixture.State());
            var effectController=new EffectLifetimeController(fixture.Catalog,2);
            CE12Fixture.Set(state,"Combat",effectController.Apply(state.Combat,
                new ContentId("P021.as"),1,2));
            var hero=state.Combat.Actors[0];
            hero.Life=ActorLifeState.Downed;
            hero.Hp=hero.MaxHp.Divide(GameNumber.FromInt64(2));hero.RegenAnchorHp=hero.Hp;
            CE12Fixture.Set(state.Combat,"DownedStartedAt",state.Combat.Time);
            CE12Fixture.Set(state.Combat,"DownedAttackPolicy",HeroDownedAttackClockPolicy.PauseRemaining);
            state.Combat.PendingEvents.RemoveAll(e=>e.Kind==ScheduledEventKind.Attack);
            var scheduler=SimulationScheduler.Restore(state.Combat.Time,state.Combat.NextScheduleSequence,
                state.Combat.PendingEvents);
            scheduler.Schedule(state.Combat.Time.Add(SimDuration.FromSeconds(10000)),1,
                ScheduledEventKind.Revive,new InstanceId(1),hero.AttackClockRevision,hero.DefinitionId);
            state.Combat.PendingEvents.Clear();state.Combat.PendingEvents.AddRange(scheduler.CapturePending());
            CE12Fixture.Set(state.Combat,"NextScheduleSequence",scheduler.NextSequence);
            var session=new GameSession(state,fixture.Catalog);
            fixture.Loop(session).Advance(SimDuration.FromSeconds(2));
            var after=session.CaptureAtSafePoint();
            Assert.That(after.Combat.Actors[0].Life,Is.EqualTo(ActorLifeState.Downed));
            Assert.That(after.Combat.Effects,Is.Empty);
        }
        [TestCase(5,35)][TestCase(6,42)][TestCase(7,49)][TestCase(8,56)]
        public void NewBossDepthAndProgressAwardsSurviveCurrentVersionSave(int location,int tier)
        {
            var fixture=new CE12Fixture();
            var state=fixture.Cleared(fixture.Prepare(fixture.BossReady(location,false)));
            var session=fixture.Binding.CreateSession(state);
            var clear=session.ResolveEncounterClear(fixture.Rewards);
            Assert.That(clear.Applied,Is.True);
            var saved=fixture.Encode(session.CaptureAtSafePoint());
            var restored=fixture.Binding.Codec.Decode(saved,fixture.Catalog,fixture.Versions);
            Assert.That(fixture.Encode(restored),Is.EqualTo(saved));
            Assert.That(restored.Run.HighestResetDepth,Is.EqualTo(location*70));
            Assert.That(restored.Account.ProgressExpTier,Is.EqualTo(tier));
            Assert.That(restored.Run.CompletedStages.Contains(new ContentId("location-0"+location+".boss")),Is.True);
            Assert.That(fixture.Binding.CreateSession(restored).ResolveEncounterClear(fixture.Rewards).Applied,Is.False);
        }
    }
}
