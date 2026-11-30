using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Presentation;
using IBM.Presentation.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class WinterSeasonIntegrationTests
    {
        const string StoreHash = "dc43257f119a72fff7a91da937c9d842248132e3ce787f6c949df95668ca337a";
        const string BeforeWinterRewardsHash = "c70a507ad559b63838928e25502aea3c2cc061db44d81045a16950943ac28c57";
        const string SeasonId = "event.winter.2026";
        static readonly DateTime Opens = new DateTime(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc);
        static readonly DateTime Closes = new DateTime(2027, 1, 11, 0, 0, 0, DateTimeKind.Utc);
        CE12Fixture campaign;
        ProductionCatalogBinding winter;
        DateTime? clock;
        ContentCatalog Content => winter.Content;

        [OneTimeSetUp]
        public void Bind()
        {
            campaign = new CE12Fixture();
            var skins = Resources.Load<SkinCatalogAsset>("SkinCatalog");
            var seasons = Resources.Load<SeasonCatalogAsset>("SeasonCatalog");
            Assert.That(skins, Is.Not.Null);
            Assert.That(seasons, Is.Not.Null);
            winter = new ProductionCatalogBinding(campaign.Asset,
                AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(CE12PublicationTests.BalancePath),
                campaign.Binding.ResetTuning, skins, seasons);
        }

        [Test]
        public void UtcWindowAndCommandUseTheConfirmedClock()
        {
            var session = Ready();
            foreach (var unavailable in new DateTime?[] { null, Opens.AddTicks(-1), Closes })
            {
                clock = unavailable;
                Assert.That(session.ReadSeasonContent().Single().Entry.Available, Is.False);
                Assert.That(session.ExecutePersisted(Reset(session, "closed", 123), _ => Assert.Fail(), winter.Balance).Status,
                    Is.EqualTo(CommandStatus.Rejected));
            }

            clock = Opens;
            var view = session.ReadSeasonContent().Single();
            Assert.That(view.Entry.Available, Is.True);
            Assert.That(view.ClosesUtc, Is.EqualTo(Closes));
            Assert.That(view.LocationCount, Is.EqualTo(8));
            Assert.That(view.GoalDepth, Is.EqualTo(80));
            Assert.That(view.StageMilestones, Is.EqualTo(Enumerable.Range(1,8).Select(n => n * 10)));
            Assert.That(view.Rewards.Select(x => x.RequiredDepth), Is.EqualTo(new[] { 10, 30, 40, 50, 70, 80 }));
            Assert.That(view.Rewards.Where(x => x.Kind == SeasonRewardKind.Crystals).Select(x => x.Amount),
                Is.EqualTo(new long[] { 100, 200 }));
            Assert.That(view.Rewards.Where(x => x.Kind == SeasonRewardKind.Skin).Select(x => x.DuplicateSkinCrystals),
                Is.EqualTo(new long[] { 200, 400 }));

            var result = session.ExecutePersisted(Reset(session, "go", 123), _ => { }, winter.Balance);
            Assert.That(result.Status, Is.EqualTo(CommandStatus.Applied), result.Reason);
            var state = session.CaptureAtSafePoint();
            Assert.That(state.Run.SeasonId, Is.EqualTo(SeasonId));
            Assert.That(state.Run.SelectedStageId, Is.EqualTo(view.RouteStageIds[0]));
            Assert.That(state.Offline.AccountedThroughUtc, Is.EqualTo(Opens.ToString("O")));
            var locations = session.ReadWorldScreen().Locations;
            Assert.That(locations.Count, Is.EqualTo(8));
            foreach (var location in locations)
            {
                var route = location.Stages.TakeWhile(stage => !stage.Boss).ToArray();
                Assert.That(route.Length, Is.EqualTo(10));
                Assert.That(route.All(stage => stage.Required == 10), Is.True);
                var boss = location.Stages.Single(stage => stage.Boss);
                Assert.That(boss.Required, Is.EqualTo(1));
                Assert.That(boss.RequiredStageId, Is.EqualTo(route.Last().Id));
            }
            Assert.That(session.ReadSeasonContent().Single().CurrentStage, Is.EqualTo(1));
            Assert.That(session.ReadSkinContent().Count, Is.EqualTo(5));

            clock = Closes;
            view = session.ReadSeasonContent().Single();
            Assert.That(view.CurrentRun, Is.True);
            Assert.That(view.Entry.Available, Is.False);
        }

        [TestCase(0)]
        [TestCase(7)]
        [TestCase(9)]
        public void WinterStagesUseTheSameCompressionAndEncounterSlotsAsCampaign(int compression)
        {
            clock = Opens;
            var session = Ready(compression);
            var command = Reset(session, "compression", 123);
            Assert.That(session.ExecutePersisted(command, _ => { }, winter.Balance).Status, Is.EqualTo(CommandStatus.Applied));
            var state = session.CaptureAtSafePoint();
            var winterStage = Content.Stages[state.Run.SelectedStageId];
            var standardStage = Content.Stages[Content.StartingStageId];
            int required = StageTraversal.Required(state.Run, standardStage, state.Account);
            Assert.That(required, Is.EqualTo(10 - compression));
            Assert.That(state.Run.StageEncounterRequirements[winterStage.Id], Is.EqualTo(required));

            var rewards = new CatalogEncounterRewardPolicy(Content, new ProceduralGearGenerator(Content, winter.Balance));
            for (int cleared = 0; cleared < required; cleared++)
            {
                var prepared = Prepare(session);
                int expectedSlot = StageTraversal.SourceIndex(standardStage, required, cleared);
                Assert.That(prepared.Combat.EncounterId, Is.EqualTo(winterStage.EncounterIds[expectedSlot]));
                session.BeginEncounter(prepared.Combat, generationRandom: prepared.GenerationRandom);
                var won = campaign.Cleared(session.CaptureAtSafePoint());
                session = winter.CreateSession(won, confirmedUtc: () => clock);
                var clear = session.ResolveEncounterClear(rewards);
                Assert.That(clear.StageCompleted, Is.EqualTo(cleared + 1 == required));
            }

            var saved = RoundTrip(session.CaptureAtSafePoint());
            var next = Content.Stages[saved.Run.SelectedStageId];
            Assert.That(next.Id, Is.EqualTo(Content.Locations[winterStage.LocationId].StageIds[1]));
            Assert.That(StageTraversal.Required(saved.Run, next, saved.Account), Is.EqualTo(required));
        }

        [Test]
        public void EnemyCombatStatsUseCampaignReferencesAndSeasonMultipliers()
        {
            Assert.That(Content.CampaignLocations.Select(x => x.Id), Is.EqualTo(campaign.Catalog.Locations.Keys));
            var normal = new CatalogEnemyStatsProvider(campaign.Catalog, winter.Balance);
            var seasonal = new CatalogEnemyStatsProvider(Content, winter.Balance);
            for (int n = 1; n <= 8; n++)
            {
                var location = Content.Locations[new ContentId(WinterCampaign.LocationId(n))];
                Assert.That(location.StageIds.Count(id => Content.Stages[id].IsBossStage), Is.EqualTo(1));
                foreach (var stageId in location.StageIds.Take(1).Concat(location.StageIds.Where(id => Content.Stages[id].IsBossStage)))
                {
                    var stage = Content.Stages[stageId];
                    var enemy = Content.Enemies[Content.Encounters[stage.EncounterIds[0]].EnemyIds[0]];
                    Assert.That(enemy.CombatMultiplier, Is.EqualTo(n <= 4 ? 2 : 4));
                    var oldActor = new ActorState { DefinitionId = enemy.SeasonalSource };
                    var newActor = new ActorState { DefinitionId = enemy.Id };
                    var before = normal.Resolve(oldActor);
                    var after = seasonal.Resolve(newActor);
                    var factor = GameNumber.FromInt64(enemy.CombatMultiplier);
                    Assert.That(new[] { after.MaxHp, after.MinDamage, after.MaxDamage, after.Block, after.Accuracy, after.Evasion, after.RegenPerSecond },
                        Is.EqualTo(new[] { before.MaxHp, before.MinDamage, before.MaxDamage, before.Block, before.Accuracy, before.Evasion, before.RegenPerSecond }
                            .Select(stat => stat.Multiply(factor)).ToArray()), enemy.Id.Value);
                    Assert.That(after.AttacksPerSecond, Is.EqualTo(before.AttacksPerSecond * enemy.CombatMultiplier).Within(1e-9));
                    Assert.That(seasonal.ResolvePrimary(newActor, null)?.Strength,
                        Is.EqualTo(normal.ResolvePrimary(oldActor, null)?.Strength.Multiply(factor)));
                }
            }
        }

        [Test]
        public void BossPowersAreRolledPerRunAndSurviveReload()
        {
            for (int n = 1; n <= 8; n++)
            {
                var location = Content.Locations[new ContentId(WinterCampaign.LocationId(n))];
                var boss = location.StageIds.Single(id => Content.Stages[id].IsBossStage);
                var first = StartedAt(boss, 1201);
                var other = StartedAt(boss, 4829);
                var fight = Prepare(first);
                var enemy = fight.Combat.Actors.Single(x => !x.IsHero);
                var newRoll = Prepare(other).Combat.Actors.Single(x => !x.IsHero).ExtraPowers;
                Assert.That(enemy.ExtraPowers.Length, Is.EqualTo(n == 8 ? 5 : 3));
                Assert.That(enemy.ExtraPowers.Distinct().Count(), Is.EqualTo(enemy.ExtraPowers.Length));
                Assert.That(newRoll.OrderBy(x => x).ToArray(), Is.Not.EqualTo(enemy.ExtraPowers.OrderBy(x => x).ToArray()));
                first.BeginEncounter(fight.Combat, generationRandom: fight.GenerationRandom);
                var saved = RoundTrip(first.CaptureAtSafePoint());
                Assert.That(saved.Run.BossPowerRolls[enemy.DefinitionId], Is.EqualTo(enemy.ExtraPowers));
                var restored = winter.CreateSession(saved, confirmedUtc: () => clock);
                Assert.That(Prepare(restored).Combat.Actors.Single(x => !x.IsHero).ExtraPowers, Is.EqualTo(enemy.ExtraPowers));
            }
        }

        [Test]
        public void SeasonalClearDoesNotUseCampaignProgressAndFinalBossUnlocksFarm()
        {
            foreach (int n in new[] { 1, 4, 8 })
            {
                var location = Content.Locations[new ContentId(WinterCampaign.LocationId(n))];
                var boss = location.StageIds.Single(id => Content.Stages[id].IsBossStage);
                var lastStage = location.StageIds.Last(id => !Content.Stages[id].IsBossStage && !id.Value.EndsWith(".farm"));
                var beforeBoss = StartedAt(lastStage, 1492, state => state.Run.StageRequiredClears[lastStage] = 9);
                var preceding = Prepare(beforeBoss);
                beforeBoss.BeginEncounter(preceding.Combat, generationRandom: preceding.GenerationRandom);
                var preBossState = campaign.Cleared(beforeBoss.CaptureAtSafePoint());
                beforeBoss = winter.CreateSession(preBossState, confirmedUtc: () => clock);
                var rewards = new CatalogEncounterRewardPolicy(Content, new ProceduralGearGenerator(Content, winter.Balance));
                beforeBoss.ResolveEncounterClear(rewards);
                Assert.That(beforeBoss.ReadSeasonContent().Single().HighestOnlineDepth, Is.EqualTo(n * 10 - 1));
                Assert.That(beforeBoss.ReadSkinContent().Any(x => x.Id.Value == (n == 8 ? "skin.christmas_defender" : "skin.snowman") && x.Owned), Is.False);

                var session = StartedAt(boss, 1492);
                var prepared = Prepare(session);
                session.BeginEncounter(prepared.Combat, generationRandom: prepared.GenerationRandom);
                var state = campaign.Cleared(session.CaptureAtSafePoint());
                session = winter.CreateSession(state, confirmedUtc: () => clock);
                var clear = session.ResolveEncounterClear(rewards);
                Assert.That(clear.StageCompleted, Is.True);
                var after = session.CaptureAtSafePoint();
                var expected = n == 8 ? location.StageIds.Last() :
                    Content.Locations[new ContentId(WinterCampaign.LocationId(n + 1))].StageIds[0];
                Assert.That(after.Run.SelectedStageId, Is.EqualTo(expected));
                Assert.That(after.Account.DefeatedBosses.Contains(boss), Is.False);
                Assert.That(after.Account.HighestResetDepth, Is.Zero);
                var season = session.ReadSeasonContent().Single();
                Assert.That(season.HighestOnlineDepth, Is.EqualTo(n * 10));
                Assert.That(season.ProcessedRewards.Count, Is.EqualTo(n == 8 ? 6 : n == 4 ? 3 : 1));
                Assert.That(session.ReadSkinContent().Single(x => x.Id.Value == "skin.snowman").Owned, Is.EqualTo(n >= 4));
                Assert.That(session.ReadSkinContent().Single(x => x.Id.Value == "skin.christmas_defender").Owned, Is.EqualTo(n == 8));
                Assert.That(after.Account.UnlockedPowers.Contains(new ContentId(ReviewPowers.IceShield)), Is.EqualTo(n >= 4));
                Assert.That(after.Account.UnlockedPowers.Contains(new ContentId(ReviewPowers.ScorchingBarrier)), Is.EqualTo(n == 8));
                Assert.That(after.Run.OwnedPowers.Any(id => id.Value.StartsWith("event.winter.power.")), Is.False);
                var restored = winter.CreateSession(RoundTrip(after), confirmedUtc: () => clock);
                Assert.That(restored.ReadSeasonContent().Single().ProcessedRewards.Count, Is.EqualTo(season.ProcessedRewards.Count));
            }
        }

        [Test]
        public void PreviousAndStoreCatalogSavesRestoreAndResave()
        {
            var state = campaign.Prepare(campaign.State());
            Assert.That(campaign.Binding.CreateSession(state).ReadWorldScreen().Locations.Count,
                Is.EqualTo(Content.CampaignLocations.Count));
            TestContext.WriteLine($"campaign={campaign.Catalog.MechanicalHash} winter={Content.MechanicalHash} skins={winter.Skins.MechanicalHash}");
            foreach (string hash in new[] { campaign.Catalog.MechanicalHash, StoreHash, BeforeWinterRewardsHash }.Distinct())
            {
                var old = Envelope(state, hash);
                var migrated = winter.Codec.Decode(old, Content, winter.Versions);
                Assert.That(migrated.RequiresVerifiedMigration, Is.True);
                Assert.That(migrated.Run.SelectedStageId, Is.EqualTo(state.Run.SelectedStageId));
                Assert.That(migrated.Combat.EncounterId, Is.EqualTo(state.Combat.EncounterId));
                var session = winter.CreateSession(migrated, confirmedUtc: () => clock);
                GameState updated = null;
                Assert.That(session.MigrateLegacySkinsPersisted(s => updated = s), Is.True);
                var restored = RoundTrip(updated);
                Assert.That(restored.RequiresVerifiedMigration, Is.False);
                Assert.That(restored.Account.SkinCatalogHash, Is.EqualTo(winter.Skins.MechanicalHash));
            }
        }

        [Test]
        public void IceShieldSlowsAnAttackerOnBarrierDamageAndRefreshesWithoutStacking()
        {
            var state = CombatWith(ReviewPowers.IceShield, "N42");
            var before = state.Combat.Actors.Single(a => a.IsHero).Hp;
            var stats = new CatalogEnemyStatsProvider(Content, winter.Balance);
            var enemy = state.Combat.Actors.First(a => !a.IsHero);
            var baseFrequency = stats.Resolve(enemy,state.Combat).AttacksPerSecond;

            var first = FindProc(state, 0, c => c.Effects.Any(x => x.DefinitionId.Value == ReviewPowers.IceSlow));
            var hero = first.Combat.Actors.Single(a => a.IsHero);
            Assert.That(hero.Hp, Is.EqualTo(before));
            Assert.That(first.Combat.GuardBarrier.CompareTo(state.Combat.GuardBarrier), Is.LessThan(0));
            enemy = first.Combat.Actors.First(a => !a.IsHero);
            Assert.That(stats.Resolve(enemy,first.Combat).AttacksPerSecond, Is.EqualTo(baseFrequency*.5).Within(1e-9));
            CE12Fixture.Set(state, "Combat", first.Combat);
            state = RoundTrip(state);
            var second = FindProc(state, 100000, c => c.Effects.Any(x =>
                x.DefinitionId.Value == ReviewPowers.IceSlow && x.ExpiresAt.Microseconds == 3100000));
            Assert.That(second.Combat.Effects.Count(x => x.DefinitionId.Value == ReviewPowers.IceSlow), Is.EqualTo(1));
        }

        [Test]
        public void ScorchingBarrierLocksDifferentAbilitiesAndRefreshesEarliestWhenAllAreLocked()
        {
            var state = CombatWith(ReviewPowers.ScorchingBarrier);
            var actor = state.Combat.Actors.First(a => !a.IsHero);
            actor.ExtraPowers = new[] { new ContentId("N30"), new ContentId("N55"), new ContentId("P001") };
            string prefix = ReviewPowers.ScorchingBarrier + ".lock.";
            long[] Deadlines(CombatState combat) => combat.Actors.First(a => !a.IsHero).PowerCounters
                .Where(x => x.Key.StartsWith(prefix,StringComparison.Ordinal)).Select(x => x.Value).OrderBy(x => x).ToArray();
            Assert.That(hitWithoutBarrier(), Is.Empty);
            foreach (long time in new[] { 0L, 100000L, 200000L })
            {
                var hit = FindProc(state, time, c => Deadlines(c).Contains(time + 3000000));
                CE12Fixture.Set(state, "Combat", hit.Combat);
            }
            actor = state.Combat.Actors.First(a => !a.IsHero);
            Assert.That(actor.PowerCounters.Keys.Where(key => key.StartsWith(prefix,StringComparison.Ordinal)),
                Is.EquivalentTo(new[] { prefix + "N30", prefix + "N55" }));
            Assert.That(Deadlines(state.Combat), Is.EqualTo(new long[] { 3100000, 3200000 }));

            long[] hitWithoutBarrier()
            {
                var trial = CombatWith(ReviewPowers.ScorchingBarrier);
                trial.Combat.Actors.First(a => !a.IsHero).ExtraPowers = actor.ExtraPowers;
                CE12Fixture.Set(trial.Combat,"GuardBarrier",GameNumber.Zero);
                return Enumerable.Range(1,50).SelectMany(seed => Deadlines(AttackAt(trial,0,(ulong)seed).Combat)).ToArray();
            }
        }

        GameState CombatWith(params string[] powers)
        {
            var session = winter.CreateSession(campaign.State(1,powers));
            var state = session.CaptureAtSafePoint();
            CE12Fixture.Set(state,"Combat",Prepare(session).Combat);
            CE12Fixture.Set(state.Combat,"GuardBarrier",state.Combat.Actors.Single(a => a.IsHero).MaxHp);
            return state;
        }

        CombatTimelineResult FindProc(GameState state,long micros,Func<CombatState,bool> predicate)
        {
            for (ulong seed = 1; seed < 150; seed++)
            {
                var result = AttackAt(state,micros,seed);
                if (predicate(result.Combat)) return result;
            }
            throw new InvalidOperationException("Expected a proc in the deterministic seed range.");
        }

        CombatTimelineResult AttackAt(GameState state,long micros,ulong seed)
        {
            var combat = state.Combat.Copy();
            var enemy = combat.Actors.First(a => !a.IsHero);
            var due = new SimTime(micros);
            combat.PendingEvents.RemoveAll(e => e.Kind == ScheduledEventKind.Attack);
            var scheduler = SimulationScheduler.Restore(combat.Time,combat.NextScheduleSequence,combat.PendingEvents);
            foreach (var actor in combat.Actors.Where(a => a.Life == ActorLifeState.Alive))
            {
                var next = actor == enemy ? due : due.Add(SimDuration.FromSeconds(5));
                CE12Fixture.Set(actor,"NextAttackAt",next);
                scheduler.Schedule(next,0,ScheduledEventKind.Attack,new InstanceId(actor.InstanceId),actor.AttackClockRevision,actor.DefinitionId);
            }
            CE12Fixture.Set(combat,"NextScheduleSequence",scheduler.NextSequence);
            combat.PendingEvents.Clear();
            combat.PendingEvents.AddRange(scheduler.CapturePending());
            var stats = new CatalogCombatStatsProvider(state.Run,Content,winter.Balance,
                new CatalogEnemyStatsProvider(Content,winter.Balance),state.Account);
            return CombatTimeline.Advance(combat,SessionRandomState.Create(seed),due,20,stats,new NearestCombatTargetPolicy(),
                winter.Balance,0,1,HeroDownedAttackClockPolicy.PauseRemaining,
                effects:new EffectLifetimeController(Content,0),attackModifiers:new CatalogAttackModifierPolicy(Content,state.Run),
                account:state.Account);
        }

        [Test]
        public void DuplicateSkinsPayCompensationOnceAndKnownPowersPayNothing()
        {
            var boss = new ContentId(WinterCampaign.LocationId(8) + ".boss");
            var session = StartedAt(boss, 1921, s =>
            {
                s.Account.Skins.GrantGameplay(new ContentId("skin.snowman"));
                s.Account.Skins.GrantGameplay(new ContentId("skin.christmas_defender"));
                s.Account.UnlockedPowers.Add(new ContentId(ReviewPowers.IceShield));
                s.Account.UnlockedPowers.Add(new ContentId(ReviewPowers.ScorchingBarrier));
            });
            GameSession Win(GameSession current)
            {
                var prepared = Prepare(current);
                current.BeginEncounter(prepared.Combat, generationRandom: prepared.GenerationRandom);
                var won = campaign.Cleared(current.CaptureAtSafePoint());
                current = winter.CreateSession(won, confirmedUtc: () => clock);
                current.ResolveEncounterClear(new CatalogEncounterRewardPolicy(Content,
                    new ProceduralGearGenerator(Content, winter.Balance)));
                return current;
            }
            var alreadyProcessed = session.CaptureAtSafePoint();
            var priorLedger = alreadyProcessed.Account.Seasons[SeasonId];
            foreach (var reward in session.ReadSeasonContent().Single().Rewards)
                priorLedger.RecordReward(reward.MilestoneId, reward.RewardId, reward.Kind switch
                {
                    SeasonRewardKind.Skin => SeasonRewardOutcome.SkinCompensated,
                    SeasonRewardKind.Power => SeasonRewardOutcome.PowerAlreadyUnlocked,
                    _ => SeasonRewardOutcome.CrystalsCredited
                });
            long baseline = Win(winter.CreateSession(alreadyProcessed, confirmedUtc: () => clock))
                .CaptureAtSafePoint().Account.Rewards.Balance;
            session = Win(session);
            var first = session.CaptureAtSafePoint();
            Assert.That(first.Account.Rewards.Balance - baseline, Is.EqualTo(900));
            var outcomes = session.ReadSeasonContent().Single().ProcessedRewards.Values;
            Assert.That(outcomes.Count(x => x == SeasonRewardOutcome.SkinCompensated), Is.EqualTo(2));
            Assert.That(outcomes.Count(x => x == SeasonRewardOutcome.PowerAlreadyUnlocked), Is.EqualTo(2));
            session = winter.CreateSession(RoundTrip(first), confirmedUtc: () => clock);
            var reset = session.ExecutePersisted(Reset(session, "repeat", 2001), _ => { }, winter.Balance);
            Assert.That(reset.Status, Is.EqualTo(CommandStatus.Applied), reset.Reason);
            var next = session.CaptureAtSafePoint();
            CE12Fixture.Set(next.Run, "SelectedStageId", boss);
            long afterReset = next.Account.Rewards.Balance;
            session = Win(winter.CreateSession(next, confirmedUtc: () => clock));
            Assert.That(session.CaptureAtSafePoint().Account.Rewards.Balance, Is.EqualTo(afterReset));
            Assert.That(session.ReadSeasonContent().Single().ProcessedRewards.Count, Is.EqualTo(6));
        }

        [Test]
        public void PriorWinterRunRevisionIsNotActivatedWithTheNewRoute()
        {
            const string oldRulesHash = "fd44db5181172d2b67eec4f7ac75e473b8532507d293470684cb5c8d61093442";
            var session = StartedAt(new ContentId(WinterCampaign.LocationId(4) + ".boss"), 1492);
            var source = session.CaptureAtSafePoint();
            CE12Fixture.Set(source.Run, "RulesetRevision", "3");
            CE12Fixture.Set(source.Run, "RulesetHash", oldRulesHash);
            source.Account.Seasons[SeasonId] = new SeasonProgressState(SeasonId, "3");
            var restored = RoundTrip(source);
            Assert.Throws<IncompatibleSaveException>(() => winter.CreateSession(restored, confirmedUtc: () => clock));
        }

        [Test]
        public void AuthoredArtResolvesForAllWinterEncountersAndTheHud()
        {
            var hero = AssetDatabase.LoadAssetAtPath<HeroScreenCatalog>("Assets/Project/Content/Authoring/Presentation/HeroScreenCatalog.asset");
            var world = AssetDatabase.LoadAssetAtPath<WorldScreenCatalog>("Assets/Project/Content/Authoring/Presentation/WorldScreenCatalog.asset");
            var theme = Resources.Load<SeasonEventPresentationCatalog>("SeasonEventPresentations").themes.Single(x => x.eventId == "event.winter");
            Assert.That(theme.hudEntryIcon, Is.Not.Null);
            Assert.That(theme.window, Is.Not.Null);
            foreach (var location in Content.Locations.Values.Where(x => x.SeasonOnly))
            {
                Assert.That(hero.Backdrop(location.Id.Value), Is.Not.EqualTo(hero.backdrop));
                Assert.That(hero.Sprite("stage-sign." + location.Id.Value), Is.Not.Null);
            }
            foreach (var enemy in Content.Enemies.Values.Where(x => x.CombatMultiplier > 1))
            {
                Assert.That(hero.Sprite(enemy.Id.Value), Is.Not.Null, enemy.Id.Value);
                Assert.That(world.EnemyPortrait(enemy.Id.Value), Is.Not.Null, enemy.Id.Value);
            }
            foreach (var skin in winter.Skins.All) Assert.That(hero.Sprite(skin.Id.Value), Is.Not.Null);
            var season = Ready().ReadSeasonContent().Single();
            var markers = SeasonEventPresenter.BuildMilestones(theme, season, 0);
            Assert.That(markers.Count, Is.EqualTo(8));
            Assert.That(markers.Single(x => x.Threshold == 40).Rewards.Single().Icon, Is.EqualTo(hero.Sprite("skin.snowman")));
            Assert.That(markers.Single(x => x.Threshold == 80).Rewards.Single().Icon, Is.EqualTo(hero.Sprite("skin.christmas_defender")));
            Assert.That(markers.Where(x => x.Threshold is 20 or 60).All(x => x.Rewards.Count == 0), Is.True);
        }

        GameSession Ready(int compression = 0)
        {
            var state = campaign.State();
            CE12Fixture.Set(state.Account, "ResetUnlocked", true);
            CE12Fixture.Set(state.Account, "CompletedRunCount", 1L);
            if (compression > 0) state.Account.ResetUpgrades[new ContentId("compression")] = compression;
            return winter.CreateSession(state, confirmedUtc: () => clock);
        }

        GameSession StartedAt(ContentId stage, ulong seed, Action<GameState> initialize = null)
        {
            clock = Opens;
            var session = Ready();
            var applied = session.ExecutePersisted(Reset(session, "start", seed), _ => { }, winter.Balance);
            Assert.That(applied.Status, Is.EqualTo(CommandStatus.Applied), applied.Reason);
            var state = session.CaptureAtSafePoint();
            CE12Fixture.Set(state.Run, "SelectedStageId", stage);
            initialize?.Invoke(state);
            return winter.CreateSession(state, confirmedUtc: () => clock);
        }

        ConfirmResetCommand Reset(GameSession session, string op, ulong seed)
        {
            var ready = session.ReadResetPreparation(winter.Balance);
            return new ConfirmResetCommand(op, session.ReadView().Revision, ready.RunId, ready.ContextId,
                Array.Empty<ContentId>(), "winter-" + op, seed, Opens.AddDays(-30), "run." + SeasonId, "4");
        }

        PreparedCatalogEncounter Prepare(GameSession session) =>
            new CatalogEncounterFactory(Content, winter.Balance, 0, 3).Prepare(session.CaptureAtSafePoint());

        GameState RoundTrip(GameState state) =>
            winter.Codec.Decode(winter.Codec.Encode(state, Content), Content, winter.Versions);

        [Serializable]
        sealed class SaveEnvelope
        {
            public string formatId, payloadChecksum, payloadJson;
            public int schemaVersion;
        }

        static byte[] Envelope(GameState state, string mechanicalHash)
        {
            var dto = GameSnapshotDto.FromState(state, mechanicalHash);
            var payload = JsonUtility.ToJson(dto);
            using var sha = SHA256.Create();
            var checksum = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(payload))).Replace("-", "");
            return Encoding.UTF8.GetBytes(JsonUtility.ToJson(new SaveEnvelope
            {
                formatId = "IBM.LocalSave.JSON.v1", schemaVersion = dto.schemaVersion,
                payloadChecksum = checksum, payloadJson = payload
            }));
        }
    }
}
