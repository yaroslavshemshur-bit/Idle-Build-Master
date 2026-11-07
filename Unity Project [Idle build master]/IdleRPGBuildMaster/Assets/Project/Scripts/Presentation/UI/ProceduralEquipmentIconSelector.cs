using System.Collections.Generic;
using IBM.Application;
using IBM.Domain;

namespace IBM.Presentation.UI
{
    public enum EquipmentIconFamily { Attack, Defense, AttackSpeed, Accuracy }

    // Cosmetic only: never modifies affixes, saved items or combat calculations.
    public static class ProceduralEquipmentIconSelector
    {
        public static bool TrySelect(IReadOnlyList<EquipmentStatData> stats, out EquipmentIconFamily family)
        {
            family=default;
            int bestPriority=0;
            var bestValue=GameNumber.Zero;
            if(stats==null)return false;
            foreach(var stat in stats)
            {
                if(!TryFamily(stat.Stat,out var candidate))continue;
                int priority=stat.Kind==StatModifierKind.Multiplier?3:IsPrimary(stat.Stat)?2:1;
                // Strict comparison preserves the first matching stat on equal values.
                if(priority<bestPriority || priority==bestPriority && stat.Value.CompareTo(bestValue)<=0)continue;
                bestPriority=priority;bestValue=stat.Value;family=candidate;
            }
            return bestPriority>0;
        }

        static bool IsPrimary(CombatStat stat)=>stat==CombatStat.Strength || stat==CombatStat.Vitality ||
            stat==CombatStat.Agility || stat==CombatStat.Dexterity;

        static bool TryFamily(CombatStat stat,out EquipmentIconFamily family)
        {
            switch(stat)
            {
                case CombatStat.Strength:
                case CombatStat.MaxDamage:
                case CombatStat.Block: family=EquipmentIconFamily.Attack;return true;
                case CombatStat.Vitality:
                case CombatStat.MaxHp:
                case CombatStat.RegenPerSecond: family=EquipmentIconFamily.Defense;return true;
                case CombatStat.Agility:
                case CombatStat.AttackFrequency:
                case CombatStat.AttackSpeedRating:
                case CombatStat.Evasion: family=EquipmentIconFamily.AttackSpeed;return true;
                case CombatStat.Dexterity:
                case CombatStat.Accuracy:
                case CombatStat.MinDamage: family=EquipmentIconFamily.Accuracy;return true;
                default: family=default;return false;
            }
        }
    }
}
