using IBM.Domain;

using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public static class PetScreenQuery
    {
        public static TimeSpan IncubationDuration(PetCatalog catalog, PetAccountState account, int slot, PetRarity egg) =>
            TimeSpan.FromTicks(account.IncubationTicks(catalog, account.Nest(slot).UpgradeLevel, egg));

        public static long SkipPrice(PetCatalog catalog, TimeSpan remaining) =>
            PetAccountState.SkipPrice(catalog.Incubation, Math.Max(0, remaining.Ticks));

        public static double BonusPercent(PetAccountState account, PetBonus bonus, bool trait)
        {
            var amplification = trait ? PetStat.TraitAmplification : PetStat.BaseAmplification;
            var factor = account.PassiveBonuses?.Nursery(amplification) ?? GameNumber.Zero;
            return GameNumber.Create(bonus.BasisPoints, -2).Multiply(GameNumber.One.Add(factor)).ToBoundedDouble();
        }

        public static double CooldownSeconds(PetAccountState account, PetAbilityDefinition ability) =>
            PetBattleState.Cooldown(account, ability) / 1_000_000d;

        // Only the parameters passed through the live battle resolver may display an increased value.
        private static readonly HashSet<string> ScaledKeys = new(StringComparer.Ordinal)
        {
            "damageBp", "bossDamageBp", "barrierMaxHpBp", "attackFrequencyReductionBp", "missingHpHealingBp",
            "experienceBonusBp", "normalDamagePerStackBp", "durationBonusBp", "chanceToDamageConversionBp",
            "actualCriticalDamageBp", "criticalChanceBonusBp", "damagePerStackBp", "actualDamageReflectionBp",
            "damageReductionPerStackBp", "primaryStatBonusBp", "otherPetBonusBp", "baseExperienceBonusBp",
            "experienceBonusPerIntervalBp", "chanceBp"
        };

        public static double AbilityParameter(PetAccountState account, PetAbilityDefinition ability, string key)
        {
            int value = ability.Parameters[key];
            if (!ScaledKeys.Contains(key)) return value;
            double scaled = PetBattleState.Scaled(account, new PetAbilityState { Definition = ability }, key).ToBoundedDouble() * 10_000;
            return key == "chanceBp" ? Math.Min(10_000, scaled) : scaled;
        }
    }

    public sealed partial class GameSession
    {
        public PetCatalog PetContent => _petCatalog;
    }
}
