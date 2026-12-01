using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using IBM.Application;
using IBM.Domain;
using UnityEngine;

namespace IBM.Authoring
{
    public static class PetCatalogCompiler
    {
        #pragma warning disable CS0649 // Populated by Unity's JSON serializer.
        [Serializable] private sealed class CatalogData
        {
            public SpeciesData[] pets;
            public SpeciesData[] uniquePets;
            public TraitData[] traits;
            public AbilityData[] abilities;
            public AbilityData[] uniqueAbilities;
            public NurseryData[] nursery;
            public DropData eggDrop;
            public IncubationData incubation;
            public RewardData rewards;
        }
        [Serializable] private sealed class SpeciesData
        {
            public string id, rarity, specialization, abilityId;
            public string[] fixedTraits;
            public BonusData[] bonuses, optionalBonus;
        }
        [Serializable] private sealed class TraitData
        {
            public string id, specialization;
            public BonusData[] epic, legendary;
        }
        [Serializable] private sealed class AbilityData
        {
            public string id, rarity, specialization, trigger, handlerId;
            public int cooldownSeconds, durationSeconds;
            public ParameterData[] parameters;
        }
        [Serializable] private sealed class ParameterData { public string name; public int value; }
        [Serializable] private sealed class BonusData { public string stat; public int basisPoints; }
        [Serializable] private sealed class NurseryData
        {
            public int level, lifetime;
            public string category;
            public BonusData bonus;
        }
        [Serializable] private sealed class DropData
        {
            public int chapters;
            public int[] ordinaryChancePpm, bossChancePpm, firstChapterWeights, lastChapterWeights;
        }
        [Serializable] private sealed class IncubationData
        {
            public int[] baseSeconds, localPrices;
            public long[] globalPrices;
            public int optionalStatChanceBp, localReductionBp, globalReductionBp, maxAds, adSeconds, skipSecondsPerCrystal;
        }
        [Serializable] private sealed class RewardData
        {
            public MilestoneData[] milestones;
            public ProductData[] store;
            public int[] nestBosses;
            public int secondPetLifetime, exchangeCount, duplicateUniqueCrystals;
        }
        [Serializable] private sealed class MilestoneData { public string id, mode, rarity; public int depth; }
        [Serializable] private sealed class ProductData { public string id, rarity; public int price; }
        #pragma warning restore CS0649

        public static PetCatalog Compile(TextAsset asset)
        {
            if (asset == null) throw new ArgumentNullException(nameof(asset));
            var data = JsonUtility.FromJson<CatalogData>(asset.text);
            Require(data?.pets?.Length == 32 && data.traits?.Length == 32 && data.abilities?.Length == 32
                && data.nursery?.Length == 50 && data.eggDrop != null && data.incubation != null && data.rewards != null,
                "Catalog sections are missing or have an incorrect row count.");

            string mechanicalHash = MechanicalHash(data);
            var pets = data.pets.Select(CompilePet).ToArray();
            var abilities = data.abilities.Select(CompileAbility).ToArray();
            var uniques = (data.uniquePets ?? Array.Empty<SpeciesData>()).Select(CompilePet).ToArray();
            var uniqueAbilities = (data.uniqueAbilities ?? Array.Empty<AbilityData>()).Select(CompileAbility).ToArray();
            var traits = data.traits.Select(CompileTrait).ToArray();
            var nursery = data.nursery.Select(row =>
                new PetNurseryLevel(row.level, row.lifetime, Parse<PetNurseryCategory>(row.category), Bonus(row.bonus))).ToArray();
            ValidatePools(pets, traits, abilities);
            ValidateUnique(uniques, traits, uniqueAbilities);
            ValidateNursery(nursery, data.rewards.secondPetLifetime);
            var drop = data.eggDrop;
            var eggDrop = CompileDrop(drop.chapters, drop.ordinaryChancePpm, drop.bossChancePpm,
                drop.firstChapterWeights, drop.lastChapterWeights);

            var tuning = data.incubation;
            ValidateIncubation(tuning);
            var rewards = data.rewards;
            var milestones = rewards.milestones.Select(row =>
                new PetEggMilestone(new ContentId(row.id), row.mode, row.depth, Parse<PetRarity>(row.rarity))).ToArray();
            var products = rewards.store.Select(row =>
                new PetEggProduct(new ContentId(row.id), Parse<PetRarity>(row.rarity), row.price)).ToArray();
            ValidateRewards(rewards, milestones, products);

            return new PetCatalog(pets.Concat(uniques), traits, abilities.Concat(uniqueAbilities), nursery,
                eggDrop,
                new PetIncubationTuning(tuning.baseSeconds, tuning.localPrices, tuning.globalPrices, tuning.optionalStatChanceBp,
                    tuning.localReductionBp, tuning.globalReductionBp, tuning.maxAds, tuning.adSeconds, tuning.skipSecondsPerCrystal),
                milestones, products, rewards.nestBosses, rewards.secondPetLifetime, rewards.exchangeCount,
                rewards.duplicateUniqueCrystals, mechanicalHash);
        }

        private static PetDefinition CompilePet(SpeciesData row)
        {
            var rarity = Parse<PetRarity>(row.rarity);
            var bonuses = Bonuses(row.bonuses);
            var optional = Bonuses(row.optionalBonus ?? Array.Empty<BonusData>());
            int expected = rarity <= PetRarity.Uncommon ? 1 : rarity <= PetRarity.Epic ? 2 : 3;
            Require(bonuses.Length == expected && optional.Length ==
                (rarity == PetRarity.Uncommon || rarity == PetRarity.Epic ? 1 : 0), "Invalid species bonuses: " + row.id);
            Require(bonuses.Concat(optional).All(bonus => bonus.Stat <= PetStat.EggRarity) &&
                bonuses.Concat(optional).Select(bonus => bonus.Stat).Distinct().Count() == bonuses.Length + optional.Length,
                "Invalid or duplicate species stat: " + row.id);
            return new PetDefinition(new ContentId(row.id), rarity, Parse<PetSpecialization>(row.specialization),
                bonuses, optional.Length == 0 ? null : (PetBonus?)optional[0],
                string.IsNullOrEmpty(row.abilityId) ? default : new ContentId(row.abilityId),
                row.fixedTraits?.Select(id => new ContentId(id)));
        }

        private static PetTraitDefinition CompileTrait(TraitData row)
        {
            var epic = Bonuses(row.epic);
            var legendary = Bonuses(row.legendary);
            Require(epic.Length <= 1 && legendary.Length >= 1 && legendary.Length <= 2 &&
                epic.Concat(legendary).All(bonus => bonus.Stat <= PetStat.EggRarity ||
                    bonus.Stat == PetStat.PowerDuration || bonus.Stat == PetStat.PowerStrength) &&
                (epic.Length == 0 || legendary.Length == 1 && epic[0].Stat == legendary[0].Stat),
                "Invalid trait: " + row.id);
            return new PetTraitDefinition(new ContentId(row.id), Parse<PetSpecialization>(row.specialization), epic, legendary);
        }

        private static PetAbilityDefinition CompileAbility(AbilityData row)
        {
            Require(row.cooldownSeconds > 0 && row.durationSeconds >= 0 && row.parameters != null &&
                row.parameters.All(parameter => !string.IsNullOrWhiteSpace(parameter.name) && parameter.value > 0 &&
                    (parameter.name != "chanceBp" || parameter.value <= 10_000)),
                "Invalid ability timing or parameter: " + row.id);
            var ability = new PetAbilityDefinition(new ContentId(row.id), Parse<PetRarity>(row.rarity),
                Parse<PetSpecialization>(row.specialization), Parse<PetAbilityTrigger>(row.trigger),
                row.cooldownSeconds, row.durationSeconds, row.parameters.ToDictionary(p => p.name, p => p.value, StringComparer.Ordinal),
                string.IsNullOrEmpty(row.handlerId) ? default : new ContentId(row.handlerId));
            PetAbilityHandlers.Validate(ability);
            return ability;
        }

        private static void ValidatePools(PetDefinition[] pets, PetTraitDefinition[] traits, PetAbilityDefinition[] abilities)
        {
            var byAbility = abilities.ToDictionary(ability => ability.Id);
            var fixedAbilities = new HashSet<ContentId>();
            foreach (var pet in pets)
            {
                bool needsFixed = pet.Rarity == PetRarity.Rare || pet.Rarity == PetRarity.Epic;
                Require(pet.FixedTraits.Count == 0, "Standard pets do not have fixed traits.");
                Require(needsFixed
                    ? byAbility.TryGetValue(pet.AbilityId, out var ability) && ability.Rarity == pet.Rarity &&
                      ability.Specialization == pet.Specialization && fixedAbilities.Add(pet.AbilityId)
                    : pet.AbilityId == default, "Invalid species ability: " + pet.Id);
            }
            foreach (PetSpecialization specialization in Enum.GetValues(typeof(PetSpecialization)))
            {
                var species = pets.Where(pet => pet.Specialization == specialization).ToArray();
                var pool = traits.Where(trait => trait.Specialization == specialization).ToArray();
                Require(species.Count(pet => pet.Rarity == PetRarity.Common) == 2 &&
                    species.Count(pet => pet.Rarity == PetRarity.Uncommon) == 2 &&
                    species.Count(pet => pet.Rarity == PetRarity.Rare) == 2 &&
                    species.Count(pet => pet.Rarity == PetRarity.Epic) == 1 &&
                    species.Count(pet => pet.Rarity == PetRarity.Legendary) == 1,
                    "Incorrect species counts for " + specialization);
                Require(pool.Length == 8 && pool.Count(trait => trait.Epic.Count != 0) == 5 &&
                    abilities.Count(ability => ability.Specialization == specialization && ability.Rarity == PetRarity.Legendary) == 5,
                    "Incorrect ability or trait pools for " + specialization);
            }
        }

        private static void ValidateNursery(PetNurseryLevel[] nursery, int secondPetLifetime)
        {
            int previous = 0;
            for (int i = 0; i < nursery.Length; i++)
            {
                var row = nursery[i];
                Require(row.Level == i + 1 && row.Lifetime > previous &&
                    row.Category == NurseryCategory(row.Bonus.Stat), "Invalid nursery row: " + row.Level);
                previous = row.Lifetime;
            }
            Require(nursery[9].Lifetime == 20 && nursery[9].Lifetime == secondPetLifetime && nursery[19].Lifetime == 50 &&
                nursery[49].Lifetime == 500 && nursery.Count(row => row.Category == PetNurseryCategory.Hero) == 20 &&
                nursery.Count(row => row.Category == PetNurseryCategory.Pet) == 15 &&
                nursery.Count(row => row.Category == PetNurseryCategory.Economy) == 15 &&
                nursery.Where(row => row.Bonus.Stat == PetStat.CooldownReduction).Sum(row => row.Bonus.BasisPoints) <= 5000,
                "Invalid nursery thresholds or reward split.");
        }


        private static void ValidateUnique(PetDefinition[] pets, PetTraitDefinition[] traits, PetAbilityDefinition[] abilities)
        {
            Require(abilities.Length == pets.Length && pets.Select(pet => pet.AbilityId).Distinct().Count() == pets.Length,
                "Unique pets require one exclusive ability each.");
            foreach (var pet in pets)
                Require(pet.Rarity == PetRarity.Unique && pet.FixedTraits.Count == 2 &&
                    pet.FixedTraits.All(id => traits.Any(trait => trait.Id == id && trait.Specialization == pet.Specialization)) &&
                    abilities.Any(ability => ability.Id == pet.AbilityId && ability.Rarity == PetRarity.Unique &&
                        ability.Specialization == pet.Specialization), "Invalid unique pet: " + pet.Id.Value);
        }

        private static PetNurseryCategory NurseryCategory(PetStat stat)
        {
            if (stat <= PetStat.DamageReduction) return PetNurseryCategory.Hero;
            if (stat <= PetStat.EggRarity) return PetNurseryCategory.Economy;
            Require(stat <= PetStat.CooldownReduction, "Unsupported nursery reward.");
            return PetNurseryCategory.Pet;
        }

        private static void ValidateIncubation(IncubationData tuning)
        {
            Require(tuning.baseSeconds?.Length == 5 && tuning.baseSeconds.All(value => value > 0) &&
                tuning.localPrices?.Length == 5 && tuning.localPrices.All(value => value > 0) &&
                tuning.globalPrices?.Length == 30 && tuning.optionalStatChanceBp == 5000 &&
                tuning.localReductionBp == 600 && tuning.globalReductionBp == 100 &&
                tuning.maxAds == 3 && tuning.adSeconds > 0 && tuning.skipSecondsPerCrystal > 0,
                "Invalid incubation tuning.");
            BigInteger numerator = 1_000_000;
            BigInteger denominator = 1;
            for (int i = 0; i < tuning.globalPrices.Length; i++)
            {
                Require(tuning.globalPrices[i] == (numerator + denominator - 1) / denominator,
                    "Incorrect RP price at incubation level " + (i + 1));
                numerator *= 161;
                denominator *= 100;
            }
        }

        private static void ValidateRewards(RewardData rewards, PetEggMilestone[] milestones, PetEggProduct[] products)
        {
            Require(milestones.Length == 8 && milestones.Select(row => row.Id).Distinct().Count() == 8 &&
                milestones.Select(row => (row.Mode, row.Depth)).Distinct().Count() == 8 &&
                milestones.All(row => row.Depth > 0 && row.Rarity < PetRarity.Unique &&
                    (row.Mode == "campaign" || row.Mode == "endless" || row.Mode == "event.winter")),
                "Invalid egg milestones.");
            Require(products.Length == 2 && products[0].Id != products[1].Id &&
                products.All(row => row.Price > 0) && products.Count(row => row.Rarity == PetRarity.Uncommon) == 1 &&
                products.Count(row => row.Rarity == PetRarity.Epic) == 1, "Invalid egg products.");
            Require(rewards.nestBosses?.SequenceEqual(new[] { 4, 8 }) == true && rewards.exchangeCount == 3 &&
                rewards.duplicateUniqueCrystals > 0, "Invalid nest or exchange rules.");
        }

        private static void ValidateDistribution(int[] weights) =>
            Require(weights?.Length == 5 && weights.All(weight => weight >= 0 && weight <= 10_000) &&
                weights.Sum() == 10_000, "Egg rarity weights must sum to 100%.");

        internal static PetEggDropTable CompileDrop(int chapters, int[] ordinary, int[] boss, int[] first, int[] last)
        {
            Require(chapters == 8, "The drop curve must have eight chapters.");
            ValidateDistribution(first);
            ValidateDistribution(last);
            ValidateChance(ordinary);
            ValidateChance(boss);
            return new PetEggDropTable(chapters, ordinary, boss, first, last);
        }

        private static void ValidateChance(int[] endpoints) =>
            Require(endpoints?.Length == 2 && endpoints[0] >= 0 && endpoints[0] <= endpoints[1] &&
                endpoints[1] <= 1_000_000, "Invalid egg drop chance endpoints.");

        private static PetBonus[] Bonuses(BonusData[] rows) => rows.Select(Bonus).ToArray();

        private static PetBonus Bonus(BonusData row)
        {
            Require(row != null && row.basisPoints > 0 && row.basisPoints <= 10_000, "Invalid pet bonus magnitude.");
            return new PetBonus(Parse<PetStat>(row.stat), row.basisPoints);
        }

        private static T Parse<T>(string value) where T : struct, Enum
        {
            Require(Enum.TryParse<T>(value, out var parsed) && parsed.ToString() == value && Enum.IsDefined(typeof(T), parsed),
                "Unknown " + typeof(T).Name + ": " + value);
            return parsed;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static string MechanicalHash(CatalogData data)
        {
            data.pets = data.pets.OrderBy(row => row.id, StringComparer.Ordinal).ToArray();
            data.traits = data.traits.OrderBy(row => row.id, StringComparer.Ordinal).ToArray();
            data.abilities = data.abilities.OrderBy(row => row.id, StringComparer.Ordinal).ToArray();
            data.uniquePets = (data.uniquePets ?? Array.Empty<SpeciesData>()).OrderBy(row => row.id, StringComparer.Ordinal).ToArray();
            data.uniqueAbilities = (data.uniqueAbilities ?? Array.Empty<AbilityData>()).OrderBy(row => row.id, StringComparer.Ordinal).ToArray();
            foreach (var ability in data.abilities.Concat(data.uniqueAbilities))
                ability.parameters = ability.parameters.OrderBy(row => row.name, StringComparer.Ordinal).ToArray();
            data.rewards.milestones = data.rewards.milestones.OrderBy(row => row.id, StringComparer.Ordinal).ToArray();
            data.rewards.store = data.rewards.store.OrderBy(row => row.id, StringComparer.Ordinal).ToArray();
            using var sha = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes("pets.v1\n" + JsonUtility.ToJson(data));
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}
