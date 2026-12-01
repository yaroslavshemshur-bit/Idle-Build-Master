using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Domain;

namespace IBM.Application
{
    // Authoring validates that an ability resolves to a runtime handler with the
    // expected trigger and parameters before a production game can start.
    public static class PetAbilityHandlers
    {
        private static readonly IReadOnlyDictionary<string, (PetAbilityTrigger Trigger, string[] Parameters)> Signatures =
            new Dictionary<string, (PetAbilityTrigger, string[])>(StringComparer.Ordinal)
            {
                ["fire_breath"] = (PetAbilityTrigger.ReadyInCombat, new[] { "damageBp", "allLivingEnemies" }),
                ["assassinate"] = (PetAbilityTrigger.ReadyInCombat, new[] { "targetHpThresholdBp", "bossDamageBp", "bossProcsPerWindow" }),
                ["stone_shield"] = (PetAbilityTrigger.ReadyInCombat, new[] { "barrierMaxHpBp" }),
                ["frozen_armor"] = (PetAbilityTrigger.IncomingHit, new[] { "attackFrequencyReductionBp" }),
                ["overcharge"] = (PetAbilityTrigger.ReadyInCombat, new[] { "normalAttackCount" }),
                ["natures_blessing"] = (PetAbilityTrigger.LowHealth, new[] { "heroHpThresholdBp", "missingHpHealingBp" }),
                ["treasure_hunter"] = (PetAbilityTrigger.ReadyInCombat, new[] { "chanceBp", "extraItems" }),
                ["ancient_wisdom"] = (PetAbilityTrigger.ReadyInCombat, new[] { "experienceBonusBp" }),
                ["blood_frenzy"] = (PetAbilityTrigger.ReadyInCombat, new[] { "normalDamagePerStackBp", "maxStacks" }),
                ["last_stand"] = (PetAbilityTrigger.LethalHit, new[] { "remainingHp" }),
                ["time_distortion"] = (PetAbilityTrigger.DebuffApplied, new[] { "durationBonusBp", "maxExtraSeconds" }),
                ["fortunes_favor"] = (PetAbilityTrigger.StandardEggDrop, new[] { "chanceBp", "raritySteps" }),
                ["critical_overflow"] = (PetAbilityTrigger.ReadyInCombat, new[] { "chanceToDamageConversionBp" }),
                ["celestial_echo"] = (PetAbilityTrigger.ReadyInCombat, new[] { "actualCriticalDamageBp" }),
                ["divine_critical"] = (PetAbilityTrigger.ReadyInCombat, new[] { "criticalChanceBonusBp" }),
                ["dragons_fury"] = (PetAbilityTrigger.ReadyInCombat, new[] { "damagePerStackBp", "maxStacks" }),
                ["soul_reaper"] = (PetAbilityTrigger.ReadyInCombat, new[] { "maxDamageBonusBp" }),
                ["world_barrier"] = (PetAbilityTrigger.ReadyInCombat, new[] { "maxHpDamageCapBp" }),
                ["mirror_armor"] = (PetAbilityTrigger.ReadyInCombat, new[] { "actualDamageReflectionBp" }),
                ["adaptive_shell"] = (PetAbilityTrigger.ReadyInCombat, new[] { "damageReductionPerStackBp", "maxDamageReductionBp" }),
                ["titans_resolve"] = (PetAbilityTrigger.ReadyInCombat, new[] { "maxDamageReductionBp" }),
                ["perfect_guard"] = (PetAbilityTrigger.ReadyInCombat, new[] { "blockMultiplierBp" }),
                ["eternal_flame"] = (PetAbilityTrigger.ReadyInCombat, new[] { "maxNormalDamageBonusBp" }),
                ["temporal_surge"] = (PetAbilityTrigger.ReadyInCombat, new[] { "durationBonusBp" }),
                ["purifying_light"] = (PetAbilityTrigger.ReadyInCombat, Array.Empty<string>()),
                ["spirit_link"] = (PetAbilityTrigger.ReadyInCombat, new[] { "otherPetBonusBp" }),
                ["limit_break"] = (PetAbilityTrigger.ReadyInCombat, new[] { "primaryStatBonusBp" }),
                ["astral_fortune"] = (PetAbilityTrigger.BossDefeated, new[] { "chanceBp", "extraEggs" }),
                ["master_craftsman"] = (PetAbilityTrigger.ReadyInCombat, new[] { "chanceBp", "raritySteps" }),
                ["harvest_of_knowledge"] = (PetAbilityTrigger.ReadyInCombat, new[] { "baseExperienceBonusBp", "experienceBonusPerIntervalBp", "killsPerInterval", "maxExperienceBonusBp" }),
                ["double_fortune"] = (PetAbilityTrigger.StandardEggDrop, new[] { "chanceBp", "extraEggs" }),
                ["crystal_conjuration"] = (PetAbilityTrigger.OrdinaryKill, new[] { "chanceBp", "crystals" }),
            };

        public static void Validate(PetAbilityDefinition ability)
        {
            if (!Signatures.TryGetValue(ability.HandlerId.Value, out var signature) ||
                ability.Trigger != signature.Trigger || ability.Parameters.Count != signature.Parameters.Length ||
                signature.Parameters.Any(key => !ability.Parameters.ContainsKey(key)))
                throw new InvalidOperationException("Pet ability does not match an installed handler: " + ability.Id.Value);
        }
    }
}
