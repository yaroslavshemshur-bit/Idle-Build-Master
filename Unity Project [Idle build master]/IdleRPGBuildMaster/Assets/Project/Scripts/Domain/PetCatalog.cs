using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace IBM.Domain
{
    public enum PetRarity { Common = 1, Uncommon, Rare, Epic, Legendary, Unique }
    public enum PetSpecialization { Attack = 1, Defense, Support, Economy }
    public enum PetNurseryCategory { Hero = 1, Pet, Economy }
    public enum PetStat
    {
        Strength = 1, Vitality, Agility, Dexterity, MinDamage, MaxDamage, MaxHp, Block,
        Accuracy, Evasion, AttackSpeedRating, Regeneration, CriticalChance, CriticalDamage,
        DamageReduction, Experience, EquipmentDrop, EquipmentRarity, EggDrop, EggRarity,
        BaseAmplification, TraitAmplification, AbilityAmplification, CooldownReduction,
        PowerDuration, PowerStrength
    }
    public enum PetAbilityTrigger
    {
        ReadyInCombat = 1, IncomingHit, LowHealth, LethalHit, DebuffApplied, StandardEggDrop,
        BossDefeated, OrdinaryKill
    }

    // Values are hundredths of one percent. Critical stats use additive percentage points.
    public readonly struct PetBonus
    {
        public PetStat Stat { get; }
        public int BasisPoints { get; }
        public PetBonus(PetStat stat, int basisPoints) => (Stat, BasisPoints) = (stat, basisPoints);
    }

    public sealed class PetDefinition
    {
        public ContentId Id { get; }
        public string NameKey => "pets.species." + Id.Value;
        public PetRarity Rarity { get; }
        public PetSpecialization Specialization { get; }
        public IReadOnlyList<PetBonus> Bonuses { get; }
        public PetBonus? OptionalBonus { get; }
        public ContentId AbilityId { get; }
        public IReadOnlyList<ContentId> FixedTraits { get; }

        public PetDefinition(ContentId id, PetRarity rarity, PetSpecialization specialization,
            IEnumerable<PetBonus> bonuses, PetBonus? optionalBonus, ContentId abilityId, IEnumerable<ContentId> fixedTraits = null)
        {
            (Id, Rarity, Specialization, OptionalBonus, AbilityId) = (id, rarity, specialization, optionalBonus, abilityId);
            Bonuses = Array.AsReadOnly(bonuses.ToArray());
            FixedTraits = Array.AsReadOnly(fixedTraits?.ToArray() ?? Array.Empty<ContentId>());
        }
    }

    public sealed class PetTraitDefinition
    {
        public ContentId Id { get; }
        public string NameKey => "pets.trait." + Id.Value;
        public PetSpecialization Specialization { get; }
        public IReadOnlyList<PetBonus> Epic { get; }
        public IReadOnlyList<PetBonus> Legendary { get; }

        public PetTraitDefinition(ContentId id, PetSpecialization specialization,
            IEnumerable<PetBonus> epic, IEnumerable<PetBonus> legendary)
        {
            (Id, Specialization) = (id, specialization);
            Epic = Array.AsReadOnly(epic.ToArray());
            Legendary = Array.AsReadOnly(legendary.ToArray());
        }
    }

    public sealed class PetAbilityDefinition
    {
        public ContentId Id { get; }
        public ContentId HandlerId { get; }
        public string NameKey => "pets.ability." + Id.Value;
        public PetRarity Rarity { get; }
        public PetSpecialization Specialization { get; }
        public PetAbilityTrigger Trigger { get; }
        public int CooldownSeconds { get; }
        public int DurationSeconds { get; }
        // The ability ID selects the handler. Its named parameters declare their units.
        public IReadOnlyDictionary<string, int> Parameters { get; }

        public PetAbilityDefinition(ContentId id, PetRarity rarity, PetSpecialization specialization,
            PetAbilityTrigger trigger, int cooldownSeconds, int durationSeconds, IDictionary<string, int> parameters,
            ContentId handlerId = default)
        {
            (Id, Rarity, Specialization, Trigger, CooldownSeconds, DurationSeconds) =
                (id, rarity, specialization, trigger, cooldownSeconds, durationSeconds);
            Parameters = new ReadOnlyDictionary<string, int>(new Dictionary<string, int>(parameters, StringComparer.Ordinal));
            HandlerId = handlerId == default ? id : handlerId;
        }
    }

    public readonly struct PetNurseryLevel
    {
        public int Level { get; }
        public int Lifetime { get; }
        public PetNurseryCategory Category { get; }
        public PetBonus Bonus { get; }
        public PetNurseryLevel(int level, int lifetime, PetNurseryCategory category, PetBonus bonus) =>
            (Level, Lifetime, Category, Bonus) = (level, lifetime, category, bonus);
    }

    public sealed class PetEggDropTable
    {
        public int Chapters { get; }
        public IReadOnlyList<int> OrdinaryChancePpm { get; }
        public IReadOnlyList<int> BossChancePpm { get; }
        public IReadOnlyList<int> FirstChapterWeights { get; }
        public IReadOnlyList<int> LastChapterWeights { get; }

        public PetEggDropTable(int chapters, int[] ordinary, int[] boss, int[] first, int[] last)
        {
            Chapters = chapters;
            OrdinaryChancePpm = Array.AsReadOnly((int[])ordinary.Clone());
            BossChancePpm = Array.AsReadOnly((int[])boss.Clone());
            FirstChapterWeights = Array.AsReadOnly((int[])first.Clone());
            LastChapterWeights = Array.AsReadOnly((int[])last.Clone());
        }

        public double BaseChance(int chapter, bool boss)
        {
            var endpoints = boss ? BossChancePpm : OrdinaryChancePpm;
            return Interpolate(chapter, endpoints[0], endpoints[1]) / 1_000_000;
        }

        public double BaseRarityWeight(int chapter, PetRarity rarity)
        {
            int index = (int)rarity - (int)PetRarity.Common;
            if (index < 0 || index >= FirstChapterWeights.Count)
                throw new ArgumentOutOfRangeException(nameof(rarity));
            return Interpolate(chapter, FirstChapterWeights[index], LastChapterWeights[index]) / 10_000;
        }

        private double Interpolate(int chapter, int first, int last)
        {
            if (chapter < 1 || chapter > Chapters)
                throw new ArgumentOutOfRangeException(nameof(chapter));
            return first + (last - first) * (chapter - 1d) / (Chapters - 1);
        }
    }

    public sealed class PetIncubationTuning
    {
        public IReadOnlyList<int> BaseSeconds { get; }
        public IReadOnlyList<int> LocalPrices { get; }
        public IReadOnlyList<long> GlobalPrices { get; }
        public int OptionalStatChanceBp { get; }
        public int LocalReductionBp { get; }
        public int GlobalReductionBp { get; }
        public int MaxAds { get; }
        public int AdSeconds { get; }
        public int SkipSecondsPerCrystal { get; }

        public PetIncubationTuning(int[] baseSeconds, int[] localPrices, long[] globalPrices, int optionalChance,
            int localReduction, int globalReduction, int maxAds, int adSeconds, int skipSecondsPerCrystal)
        {
            BaseSeconds = Array.AsReadOnly((int[])baseSeconds.Clone());
            LocalPrices = Array.AsReadOnly((int[])localPrices.Clone());
            GlobalPrices = Array.AsReadOnly((long[])globalPrices.Clone());
            (OptionalStatChanceBp, LocalReductionBp, GlobalReductionBp, MaxAds, AdSeconds, SkipSecondsPerCrystal) =
                (optionalChance, localReduction, globalReduction, maxAds, adSeconds, skipSecondsPerCrystal);
        }
    }

    public readonly struct PetEggMilestone
    {
        public ContentId Id { get; }
        public string Mode { get; }
        public int Depth { get; }
        public PetRarity Rarity { get; }
        public PetEggMilestone(ContentId id, string mode, int depth, PetRarity rarity) =>
            (Id, Mode, Depth, Rarity) = (id, mode, depth, rarity);
    }

    public readonly struct PetEggProduct
    {
        public ContentId Id { get; }
        public PetRarity Rarity { get; }
        public int Price { get; }
        public PetEggProduct(ContentId id, PetRarity rarity, int price) => (Id, Rarity, Price) = (id, rarity, price);
    }

    public sealed class PetCatalog
    {
        public IReadOnlyDictionary<ContentId, PetDefinition> Pets { get; }
        public IReadOnlyDictionary<ContentId, PetTraitDefinition> Traits { get; }
        public IReadOnlyDictionary<ContentId, PetAbilityDefinition> Abilities { get; }
        public IReadOnlyList<PetNurseryLevel> Nursery { get; }
        public PetEggDropTable EggDrop { get; }
        public PetIncubationTuning Incubation { get; }
        public IReadOnlyList<PetEggMilestone> Milestones { get; }
        public IReadOnlyList<PetEggProduct> Store { get; }
        public IReadOnlyList<int> NestBosses { get; }
        public int SecondPetLifetime { get; }
        public int ExchangeCount { get; }
        public int DuplicateUniqueCrystals { get; }
        public string MechanicalHash { get; }

        public PetCatalog(IEnumerable<PetDefinition> pets, IEnumerable<PetTraitDefinition> traits,
            IEnumerable<PetAbilityDefinition> abilities, IEnumerable<PetNurseryLevel> nursery, PetEggDropTable eggDrop,
            PetIncubationTuning incubation, IEnumerable<PetEggMilestone> milestones, IEnumerable<PetEggProduct> store,
            int[] nestBosses, int secondPetLifetime, int exchangeCount, int duplicateUniqueCrystals, string mechanicalHash)
        {
            Pets = new ReadOnlyDictionary<ContentId, PetDefinition>(pets.ToDictionary(pet => pet.Id));
            Traits = new ReadOnlyDictionary<ContentId, PetTraitDefinition>(traits.ToDictionary(trait => trait.Id));
            Abilities = new ReadOnlyDictionary<ContentId, PetAbilityDefinition>(abilities.ToDictionary(ability => ability.Id));
            Nursery = Array.AsReadOnly(nursery.ToArray());
            Milestones = Array.AsReadOnly(milestones.ToArray());
            Store = Array.AsReadOnly(store.ToArray());
            NestBosses = Array.AsReadOnly((int[])nestBosses.Clone());
            (EggDrop, Incubation, SecondPetLifetime, ExchangeCount, DuplicateUniqueCrystals, MechanicalHash) =
                (eggDrop, incubation, secondPetLifetime, exchangeCount, duplicateUniqueCrystals, mechanicalHash);
        }
    }
}
