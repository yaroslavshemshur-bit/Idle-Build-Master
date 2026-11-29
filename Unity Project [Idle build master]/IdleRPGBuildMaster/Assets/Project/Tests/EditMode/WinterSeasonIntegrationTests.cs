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
        const string SeasonId = "event.winter.2026";
        static readonly DateTime Opens = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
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
            Assert.That(view.Rewards.Select(x => (x.RequiredDepth,x.TargetId.Value)), Is.EqualTo(new[]
            {
                (40,"skin.snowman"), (80,"skin.christmas_defender")
            }));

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
                Assert.That(route.Length, Is.EqualTo(9));
                Assert.That(route.All(stage => stage.Required == 1), Is.True);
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
                var beforeBoss = StartedAt(location.StageIds[8], 1492);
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
                Assert.That(season.ProcessedRewards.Count, Is.EqualTo(n == 8 ? 2 : n == 4 ? 1 : 0));
                Assert.That(session.ReadSkinContent().Single(x => x.Id.Value == "skin.snowman").Owned, Is.EqualTo(n >= 4));
                Assert.That(session.ReadSkinContent().Single(x => x.Id.Value == "skin.christmas_defender").Owned, Is.EqualTo(n == 8));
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
            foreach (string hash in new[] { campaign.Catalog.MechanicalHash, StoreHash }.Distinct())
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
            Assert.That(markers.Where(x => x.Threshold != 40 && x.Threshold != 80).All(x => x.Rewards.Count == 0), Is.True);
        }

        GameSession Ready()
        {
            var state = campaign.State();
            CE12Fixture.Set(state.Account, "ResetUnlocked", true);
            CE12Fixture.Set(state.Account, "CompletedRunCount", 1L);
            return winter.CreateSession(state, confirmedUtc: () => clock);
        }

        GameSession StartedAt(ContentId stage, ulong seed)
        {
            clock = Opens;
            var session = Ready();
            var applied = session.ExecutePersisted(Reset(session, "start", seed), _ => { }, winter.Balance);
            Assert.That(applied.Status, Is.EqualTo(CommandStatus.Applied), applied.Reason);
            var state = session.CaptureAtSafePoint();
            CE12Fixture.Set(state.Run, "SelectedStageId", stage);
            return winter.CreateSession(state, confirmedUtc: () => clock);
        }

        ConfirmResetCommand Reset(GameSession session, string op, ulong seed)
        {
            var ready = session.ReadResetPreparation(winter.Balance);
            return new ConfirmResetCommand(op, session.ReadView().Revision, ready.RunId, ready.ContextId,
                Array.Empty<ContentId>(), "winter-next", seed, Opens.AddDays(-30), "run." + SeasonId, "2");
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
