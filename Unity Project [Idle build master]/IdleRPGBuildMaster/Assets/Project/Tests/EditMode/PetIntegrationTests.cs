using System;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace IBM.Tests.EditMode
{
    public sealed class PetIntegrationTests
    {
        private CE12Fixture fixture;
        private ProductionCatalogBinding binding;
        private readonly DateTime now = new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc);

        [OneTimeSetUp]
        public void LoadCatalog()
        {
            fixture = new CE12Fixture();
            binding = new ProductionCatalogBinding(fixture.Asset,
                AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(CE12PublicationTests.BalancePath), fixture.Binding.ResetTuning,
                pets: Resources.Load<TextAsset>("PetCatalog"));
        }

        [Test]
        public void CriticalChanceKeepsZeroDrawAndDivineUsesFractionalLevels()
        {
            var random = new FixedRandom(.2);
            Assert.That(CriticalRules.Roll(GameNumber.Zero, random, false), Is.Zero);
            Assert.That(CriticalRules.Roll(GameNumber.FromInt64(3), random, false), Is.EqualTo(1));
            Assert.That(random.Draws, Is.Zero);
            Assert.That(CriticalRules.Roll(GameNumber.Create(225, -2), random, true), Is.EqualTo(3));
            Assert.That(CriticalRules.Roll(GameNumber.Create(205, -2), random, true), Is.EqualTo(2));
            Assert.That(random.Draws, Is.EqualTo(2));
            Assert.That(CriticalRules.Factor(GameNumber.Create(25, -1), GameNumber.FromInt64(3)),
                Is.EqualTo(GameNumber.Create(55, -1)));
        }

        [Test]
        public void EquippedPetChangesLiveMaximumWithoutHealingAndRoundTrips()
        {
            var state = WithPet(fixture.State(), "pet_bear_cub", null, false);
            var session = binding.CreateSession(state);
            var prepared = Prepare(session);
            var old = session.CaptureAtSafePoint().Combat.Actors.Single(actor => actor.IsHero);
            var result = session.Execute(new PetCommand("equip-bear", session.ReadView().Revision, PetAction.Equip, targetId: 1));
            Assert.That(result.Status, Is.EqualTo(CommandStatus.Applied), result.Reason);
            var hud = session.ReadHeroHud(binding.Balance, 1);
            Assert.That(hud.RearPet.Species.Value, Is.EqualTo("pet_bear_cub"));
            Assert.That(hud.RearPet.InstanceId, Is.EqualTo(1UL));
            Assert.That(hud.FrontPet.InstanceId, Is.Zero);
            var after = RoundTrip(session.CaptureAtSafePoint()).Combat.Actors.Single(actor => actor.IsHero);
            Assert.That(after.Hp, Is.EqualTo(old.Hp));
            Assert.That(after.MaxHp, Is.EqualTo(old.MaxHp.Multiply(GameNumber.Create(105, -2))));
            Assert.That(prepared.Combat.EncounterId, Is.EqualTo(session.CaptureAtSafePoint().Combat.EncounterId));
        }

        [Test]
        public void BossTwoGrantsCommonExactlyOnceAtCommittedClear()
        {
            var source = fixture.Cleared(fixture.Prepare(fixture.BossReady(2)));
            var session = binding.CreateSession(Version(source));
            Assert.That(session.ReadPets().EggCount(PetRarity.Common), Is.Zero);
            Assert.That(session.ResolveEncounterClear(fixture.Rewards).Applied, Is.True);
            long common = session.ReadPets().EggCount(PetRarity.Common);
            Assert.That(common, Is.GreaterThanOrEqualTo(1));
            session = binding.CreateSession(RoundTrip(session.CaptureAtSafePoint()));
            Assert.That(session.ResolveEncounterClear(fixture.Rewards).Applied, Is.False);
            Assert.That(session.ReadPets().EggCount(PetRarity.Common), Is.EqualTo(common));
        }

        [TestCase("111d0bffbac5bbbcf5b815162b26ed84d85a92d4c438855c4618b477323bdc2a")]
        [TestCase("a23ff4bed73864117282c8fe0205061fc78dc42bbe17b1e837ce5d0cdafc8e0c")]
        public void LegacyPhoenixRestoresAsKirinWithTheSameInstanceAndCombatState(string oldHash)
        {
            var state = WithPet(fixture.State(2), "pet_celestial_kirin", "temporal_surge", true, "swift", "healing");
            var session = binding.CreateSession(state);
            Prepare(session, delayOrdinaryAttacks: true);
            var canonical = session.CaptureAtSafePoint();
            var dto = GameSnapshotDto.FromState(canonical, binding.Content.MechanicalHash, binding.Pets);
            dto.pets.catalogHash = oldHash;
            dto.pets.instances.Single().species = "pet_eternal_phoenix";

            var restored = dto.ToState(binding.Content, binding.Versions, petCatalog: binding.Pets);
            var pet = restored.Account.Pets.Instances[1];
            Assert.That(pet.DefinitionId.Value, Is.EqualTo("pet_celestial_kirin"));
            Assert.That(pet.Traits.Select(trait => trait.Value), Is.EqualTo(new[] { "swift", "healing" }));
            Assert.That(pet.AbilityId.Value, Is.EqualTo("temporal_surge"));
            Assert.That(restored.Account.Pets.EquippedAt(0), Is.EqualTo(1));
            Assert.That(restored.Account.Pets.LifetimeObtained, Is.EqualTo(1));
            var rewritten = binding.Codec.Encode(restored, binding.Content);
            Assert.That(rewritten, Is.EqualTo(binding.Codec.Encode(canonical, binding.Content)));
            Assert.That(binding.Codec.Decode(rewritten, binding.Content, binding.Versions).Account.Pets.Instances[1].DefinitionId,
                Is.EqualTo(pet.DefinitionId));
        }

        [Test]
        public void NewEncounterRestoresMaxHpWithoutHealingAfterEnemyVitalityDebuff()
        {
            var state = Version(fixture.State(2));
            state = binding.CreateSession(state).CaptureAtSafePoint();
            var factory = new CatalogEncounterFactory(binding.Content, binding.Balance, 0, 3);
            var provider = new CatalogHeroStatSnapshotProvider(binding.Content, binding.Balance);
            var baseline = provider.Resolve(state).MaxHp;

            var previous = factory.Prepare(state).Combat;
            previous = new EffectLifetimeController(binding.Content, 2).Apply(previous, new ContentId("P020.debuff"), 2, 1);
            CE12Fixture.Set(state, "Combat", previous);
            var hero = previous.Actors.Single(actor => actor.IsHero);
            hero.Hp = hero.MaxHp = provider.Resolve(state).MaxHp;
            fixture.Cleared(state);

            var next = factory.Prepare(state).Combat;
            var nextHero = next.Actors.Single(actor => actor.IsHero);
            Assert.That(hero.MaxHp, Is.LessThan(baseline));
            Assert.That(nextHero.MaxHp, Is.EqualTo(baseline));
            Assert.That(nextHero.Hp, Is.EqualTo(hero.Hp));
            Assert.That(next.Effects, Is.Empty);
        }

        [Test]
        public void OverchargeUsesFourOrdinaryAttacksAndDoesNotRestartHeroClock()
        {
            var session = binding.CreateSession(WithPet(fixture.State(2), "pet_thunder_sprite", "overcharge", true));
            var prepared = Prepare(session, delayOrdinaryAttacks: true);
            var results = Advance(session, 2_100_000);
            Assert.That(results.PetAbilityActivations, Is.EqualTo(new[] { 1UL }));
            Assert.That(results.Attacks.Count, Is.EqualTo(4));
            Assert.That(results.Attacks.All(hit => hit.Origin == CombatEventOrigin.PetExtraAttack && hit.PetInstanceId == 1), Is.True);
            var restored = RoundTrip(session.CaptureAtSafePoint());
            Assert.That(restored.Combat.Actors.Single(actor => actor.IsHero).NextAttackAt,
                Is.EqualTo(prepared.Combat.Actors.Single(actor => actor.IsHero).NextAttackAt));
            var dto = GameSnapshotDto.FromState(restored, binding.Content.MechanicalHash, binding.Pets);
            Assert.That(dto.petBattle.abilities.Single().ready, Is.EqualTo("4000000"));
        }

        [Test]
        public void DivineCriticalCarriesTheCriticalLevelToTheDamageNumberEvent()
        {
            var source = fixture.State(2);
            CE06Fixture.Primary(source, PrimaryStatKind.Vitality, 100_000);
            CE06Fixture.Primary(source, PrimaryStatKind.Dexterity, 100);
            var session = binding.CreateSession(WithPet(source, "pet_celestial_dragon", "divine_critical", true, "lethal", "brutal"));
            Prepare(session, delayOrdinaryAttacks: true, firstOrdinaryAttack: 35_100_000);
            var result = Advance(session, 36_000_000);

            var attacks = result.Attacks.Where(hit => hit.AttackerId == 1 && hit.Result.CriticalLevel > 0).ToArray();
            Assert.That(attacks, Is.Not.Empty);
            foreach (var hit in attacks)
                Assert.That(result.Vitals.Any(fact => fact.ActorId == hit.TargetId && !fact.Healing &&
                    fact.CriticalLevel == hit.Result.CriticalLevel && fact.Amount == hit.Result.Damage.ActualHpLost), Is.True);
        }

        [Test]
        public void WinterAddsOnlyTheTwoNewBossMilestones()
        {
            var winter = new ProductionCatalogBinding(fixture.Asset,
                AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(CE12PublicationTests.BalancePath), fixture.Binding.ResetTuning,
                Resources.Load<SkinCatalogAsset>("SkinCatalog"), Resources.Load<SeasonCatalogAsset>("SeasonCatalog"),
                Resources.Load<TextAsset>("PetCatalog"));
            var rewards = winter.SeasonRewards.Single().Rewards;
            Assert.That(winter.RunRulesets.All.Single(rules => rules.SeasonId != null).Pets.Enabled,
                Is.EqualTo(PetModeFeatures.All));
            Assert.That(rewards.Where(reward => reward.Kind == SeasonRewardKind.Egg).Select(reward => reward.RequiredDepth),
                Is.EqualTo(new[] { 20, 60 }));
            Assert.That(rewards.Where(reward => reward.Kind == SeasonRewardKind.Egg).Select(reward => reward.TargetId.Value),
                Is.EqualTo(new[] { "Uncommon", "Epic" }));
            Assert.That(rewards.Count(reward => reward.Kind == SeasonRewardKind.Skin), Is.EqualTo(2));
            Assert.That(rewards.Count(reward => reward.Kind == SeasonRewardKind.Power), Is.EqualTo(2));
        }

        [Test]
        public void BossEggCollectionClaimsOnceAndPersistsTheStockBadge()
        {
            var source = Version(fixture.BossReady(8, false));
            source.Account.DefeatedBosses.Add(EndlessContent.GateId);
            var session = binding.CreateSession(source);
            var row = session.ReadCollections().Rows.Single(x => x.Definition.Id == CollectionRules.BossEggTrackId);
            Assert.That(row.Available, Is.EqualTo(5));

            for (int tier = 1; tier <= 5; tier++)
            {
                var claim = session.Execute(new ClaimCollectionCommand("boss-egg-" + tier, session.ReadView().Revision, row.Definition.Id, tier));
                Assert.That(claim.Status, Is.EqualTo(CommandStatus.Applied), claim.Reason);
            }
            session = binding.CreateSession(RoundTrip(session.CaptureAtSafePoint()));
            Assert.That(session.ReadPets().TotalEggCount, Is.EqualTo(5m));
            Assert.That(session.ReadPets().EggCount(PetRarity.Epic), Is.EqualTo(2));
            Assert.That(session.ReadPets().HasUnseenEggs, Is.True);
            var duplicate = session.Execute(new ClaimCollectionCommand("duplicate-boss-egg", session.ReadView().Revision, row.Definition.Id, 5));
            Assert.That(duplicate.Status, Is.EqualTo(CommandStatus.Rejected));

            var visited = session.Execute(new PetCommand("view-eggs", session.ReadView().Revision, PetAction.AcknowledgeEggs));
            Assert.That(visited.Status, Is.EqualTo(CommandStatus.Applied), visited.Reason);
            Assert.That(RoundTrip(session.CaptureAtSafePoint()).Account.Pets.HasUnseenEggs, Is.False);
        }

        [Test]
        public void PreviousWinterEggSaveRetainsItsActiveRunAndResavesWithCurrentHashes()
        {
            var winter = new ProductionCatalogBinding(fixture.Asset,
                AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(CE12PublicationTests.BalancePath), fixture.Binding.ResetTuning,
                Resources.Load<SkinCatalogAsset>("SkinCatalog"), Resources.Load<SeasonCatalogAsset>("SeasonCatalog"),
                Resources.Load<TextAsset>("PetCatalog"));
            var source = GameSession.CreateFreshState(winter.Content, winter.Versions, "winter-egg-save", 12, now);
            var session = winter.CreateSession(source, confirmedUtc: () => now);
            var rules = winter.RunRulesets.All.Single(r => r.SeasonId != null);
            var draft = session.CaptureAtSafePoint();
            CE12Fixture.Set(draft.Account, "ResetUnlocked", true);
            CE12Fixture.Set(draft.Account, "CompletedRunCount", 1L);
            session = winter.CreateSession(draft, confirmedUtc: () => now);
            var preparation = session.ReadResetPreparation(winter.Balance);
            var reset = new ConfirmResetCommand("enter-winter", session.ReadView().Revision, preparation.RunId, preparation.ContextId,
                Array.Empty<ContentId>(), "winter-egg-run", 13, now, rules.Id, rules.Revision);
            var entered = session.Execute(reset, purchaseBalance: winter.Balance);
            Assert.That(entered.Status, Is.EqualTo(CommandStatus.Applied), entered.Reason);

            var previous = GameSnapshotDto.FromState(session.CaptureAtSafePoint(), winter.Content.MechanicalHash, winter.Pets);
            previous.pets.catalogHash = "a23ff4bed73864117282c8fe0205061fc78dc42bbe17b1e837ce5d0cdafc8e0c";
            previous.runRulesetHash = "b007f411f9b21aa7af6dae0cfacd9f19a55cce313de49a62735211b438f0d038";
            previous.collectionTuningSignature = previous.collectionTuningSignature.Split(new[] { ";boss-eggs:" }, StringSplitOptions.None)[0];
            previous.pets.eggs[0] = "2";
            previous.pets.unlocked = previous.pets.nests[0].unlocked = true;
            var restored = winter.CreateSession(previous.ToState(winter.Content, winter.Versions, winter.Skins, winter.Pets, winter.RunRulesets));
            Assert.That(restored.ReadPets().TotalEggCount, Is.EqualTo(2m));
            var resaved = GameSnapshotDto.FromState(restored.CaptureAtSafePoint(), winter.Content.MechanicalHash, winter.Pets);
            Assert.That(resaved.runRulesetHash, Is.EqualTo(rules.MechanicalHash));
            Assert.That(resaved.pets.catalogHash, Is.EqualTo(winter.Pets.MechanicalHash));
            Assert.That(resaved.collectionTuningSignature, Is.EqualTo(CollectionRules.Signature));
        }

        [Test]
        public void StoneShieldUsesSavedSourceAndUnequipRemovesIt()
        {
            var session = binding.CreateSession(WithPet(fixture.State(2), "pet_stone_golem", "stone_shield", true));
            Prepare(session, delayOrdinaryAttacks: true, firstOrdinaryAttack: 50_000_000);
            Advance(session, 15_100_000);
            var saved = RoundTrip(session.CaptureAtSafePoint());
            var fight = GameSnapshotDto.FromState(saved, binding.Content.MechanicalHash, binding.Pets);
            var hero = saved.Combat.Actors.Single(actor => actor.IsHero);
            var barrier = fight.petBattle.abilities.Single().barrier;
            Assert.That(GameNumber.ParseCanonical(barrier.coefficient, barrier.exponent),
                Is.EqualTo(hero.MaxHp.Multiply(GameNumber.Create(3, -1))));
            session = binding.CreateSession(saved);
            var command = new PetCommand("remove-shield", session.ReadView().Revision, PetAction.Unequip, targetId: 1);
            Assert.That(session.Execute(command).Status, Is.EqualTo(CommandStatus.Applied));
            Assert.That(GameSnapshotDto.FromState(RoundTrip(session.CaptureAtSafePoint()),
                binding.Content.MechanicalHash, binding.Pets).petBattle.abilities, Is.Empty);
        }

        [Test]
        public void OfflineUsesOrdinaryKillsAndNeverSettlesTheSameAbsenceTwice()
        {
            var asset = Resources.Load<TextAsset>("PetCatalog");
            var guaranteed = new TextAsset(System.Text.RegularExpressions.Regex.Replace(
                asset.text, "\"ordinaryChancePpm\"\\s*:\\s*\\[[^\\]]*\\]", "\"ordinaryChancePpm\":[1000000,1000000]"));
            try
            {
                var forced = new ProductionCatalogBinding(fixture.Asset,
                    AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(CE12PublicationTests.BalancePath),
                    fixture.Binding.ResetTuning, pets: guaranteed);
                var farm = fixture.State(2);
                CE12Fixture.Set(farm.Run, "AutoPush", false);
                var session = forced.CreateSession(Version(farm));
                session.MarkOfflineDeparture(now);
                var first = session.SettleOfflineReturn(now.AddMinutes(2), forced.Balance, fixture.Rewards);
                long eggs = TotalEggs(session);
                Assert.That(eggs, Is.GreaterThan(0));
                Assert.That(eggs, Is.LessThanOrEqualTo(first.VirtualClears * 3));
                session.SettleOfflineReturn(now.AddMinutes(2), forced.Balance, fixture.Rewards);
                Assert.That(TotalEggs(session), Is.EqualTo(eggs));

                var endless = fixture.BossReady(8, false);
                endless.Run.CompletedStages.Add(EndlessContent.GateId);
                endless.Account.DefeatedBosses.Add(EndlessContent.GateId);
                CE12Fixture.Set(endless.Run, "SelectedStageId", EndlessContent.StageId);
                CE12Fixture.Set(endless.Run, "EndlessLevel", 100);
                CE12Fixture.Set(endless.Run, "EndlessCleared", 100);
                CE12Fixture.Set(endless.Account, "EndlessBest", 100);
                session = forced.CreateSession(Version(endless));
                session.MarkOfflineDeparture(now);
                session.SettleOfflineReturn(now.AddMinutes(2), forced.Balance, fixture.Rewards);
                Assert.That(TotalEggs(session), Is.Zero);
            }
            finally { UnityEngine.Object.DestroyImmediate(guaranteed); }
        }

        private static long TotalEggs(GameSession session) => Enumerable.Range(1, 5)
            .Sum(rarity => session.ReadPets().EggCount((PetRarity)rarity));

        [Test]
        public void ExhaustedCommonWeightNormalizesRemainingEggTiers()
        {
            var roller = typeof(GameSession).Assembly.GetType("IBM.Application.PetEggRewards")
                .GetMethod("RollRarity", BindingFlags.Static | BindingFlags.NonPublic);
            PetRarity Roll(double draw) => (PetRarity)roller.Invoke(null,
                new object[] { binding.Pets.EggDrop, 8, 3d, new FixedRandom(draw) });
            Assert.That(Roll(0), Is.EqualTo(PetRarity.Uncommon));
            Assert.That(Roll(.559999), Is.EqualTo(PetRarity.Uncommon));
            Assert.That(Roll(.560001), Is.EqualTo(PetRarity.Rare));
            Assert.That(Roll(.840001), Is.EqualTo(PetRarity.Epic));
            Assert.That(Roll(.960001), Is.EqualTo(PetRarity.Legendary));
            Assert.That(Roll(.999999), Is.EqualTo(PetRarity.Legendary));
        }

        [Test]
        public void TreasureHunterAndMasterCraftsmanBothIgnoreSecondaryOrigin()
        {
            var dto = GameSnapshotDto.FromState(Version(fixture.State()), binding.Content.MechanicalHash, binding.Pets);
            dto.pets.unlocked = dto.pets.nests[0].unlocked = true;
            dto.pets.lifetime = "20";
            dto.pets.nextInstanceId = "21";
            dto.pets.equipped = new[] { "1", "2" };
            dto.pets.instances = new[]
            {
                new GameSnapshotDto.PetDto { id = "1", species = "pet_crystal_crab", ability = "treasure_hunter",
                    traits = Array.Empty<string>() },
                new GameSnapshotDto.PetDto { id = "2", species = "pet_astral_djinn", ability = "master_craftsman",
                    traits = new[] { "collector", "collector" } }
            };
            dto.petBattle = new GameSnapshotDto.AbilityBattleDto
            {
                runKills = "0",
                abilities = new[] { Active("1"), Active("2") }
            };
            var state = dto.ToState(binding.Content, binding.Versions, petCatalog: binding.Pets);
            var assembly = typeof(GameSession).Assembly;
            var lootType = assembly.GetType("IBM.Application.PetEquipmentLoot");
            var origins = assembly.GetType("IBM.Application.PetEquipmentOrigin");
            var loot = Activator.CreateInstance(lootType, BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { state }, null);
            var extra = lootType.GetMethod("ExtraItems", BindingFlags.Instance | BindingFlags.NonPublic);
            var upgrade = lootType.GetMethod("Upgrade", BindingFlags.Instance | BindingFlags.NonPublic);
            var standard = Enum.Parse(origins, "Standard");
            var secondary = Enum.Parse(origins, "Ability");
            bool standardExtra = false, standardUpgraded = false;
            for (int i = 0; i < 100; i++)
            {
                standardExtra |= (int)extra.Invoke(loot, new[] { standard }) == 1;
                standardUpgraded |= (ItemRarity)upgrade.Invoke(loot, new[] { (object)ItemRarity.Common, standard }) == ItemRarity.Uncommon;
                Assert.That(extra.Invoke(loot, new[] { secondary }), Is.EqualTo(0));
                Assert.That(upgrade.Invoke(loot, new[] { (object)ItemRarity.Common, secondary }), Is.EqualTo(ItemRarity.Common));
            }
            Assert.That(standardExtra && standardUpgraded, Is.True);

            GameSnapshotDto.AbilityDto Active(string id) => new GameSnapshotDto.AbilityDto
            {
                id = id, ready = "1000000", until = "2000000", target = "0",
                reserve = new NumberDto { coefficient = "0", exponent = "0" },
                barrier = new NumberDto { coefficient = "0", exponent = "0" }
            };
        }

        private CombatTimelineResult Advance(GameSession session, long target)
        {
            var state = session.CaptureAtSafePoint();
            return session.AdvanceCombat(new SimTime(target), 100,
                fixture.Stats(state), new NearestCombatTargetPolicy(), binding.Balance, 0, 1,
                HeroDownedAttackClockPolicy.PauseRemaining, effects: new EffectLifetimeController(binding.Content, 2),
                attackModifiers: new CatalogAttackModifierPolicy(binding.Content, state.Run));
        }

        private GameState Version(GameState source) =>
            new GameState(source.Account, source.Run, source.Combat, binding.Versions,
                source.Random, new OfflineAccountingState { AccountedThroughUtc = now.ToString("O") });

        private GameState WithPet(GameState source, string species, string ability, bool equipped, params string[] traits)
        {
            var dto = GameSnapshotDto.FromState(Version(source), binding.Content.MechanicalHash, binding.Pets);
            dto.pets.unlocked = true;
            dto.pets.nests[0].unlocked = true;
            dto.pets.lifetime = "1";
            dto.pets.nextInstanceId = "2";
            dto.pets.hatchRandom = new RngDto { state = "1", increment = "3" };
            dto.pets.instances = new[] { new GameSnapshotDto.PetDto { id = "1", species = species,
                ability = ability, traits = traits } };
            if (equipped) dto.pets.equipped[0] = "1";
            return dto.ToState(binding.Content, binding.Versions, petCatalog: binding.Pets);
        }

        private PreparedCatalogEncounter Prepare(GameSession session, bool delayOrdinaryAttacks = false,
            long firstOrdinaryAttack = 10_000_000)
        {
            var prepared = new CatalogEncounterFactory(binding.Content, binding.Balance, 0, 3)
                .Prepare(session.CaptureAtSafePoint());
            if (delayOrdinaryAttacks)
            {
                var time = new SimTime(firstOrdinaryAttack);
                foreach (var actor in prepared.Combat.Actors) actor.NextAttackAt = time;
                var pending = prepared.Combat.PendingEvents;
                for (int i = 0; i < pending.Count; i++)
                {
                    var entry = pending[i];
                    if (entry.Kind == ScheduledEventKind.Attack)
                        pending[i] = new ScheduledEvent(time, entry.PhasePriority, entry.Sequence, entry.Kind,
                            entry.Owner, entry.OwnerRevision, entry.DefinitionId);
                }
            }
            session.BeginEncounter(prepared.Combat, new EffectLifetimeController(binding.Content, 2), prepared.GenerationRandom);
            return prepared;
        }

        private GameState RoundTrip(GameState state) =>
            binding.Codec.Decode(binding.Codec.Encode(state, binding.Content), binding.Content, binding.Versions);

        private sealed class FixedRandom : IRandomStream
        {
            private readonly double value;
            public int Draws { get; private set; }
            public FixedRandom(double value) => this.value = value;
            public uint NextUInt32() => throw new NotSupportedException();
            public uint NextBounded(uint exclusiveUpperBound) => throw new NotSupportedException();
            public double NextUnitDouble() { Draws++; return value; }
        }
    }
}
