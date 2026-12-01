using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public sealed class ProceduralGearGenerator : IProceduralItemGenerator
    {
        private readonly ContentCatalog _catalog;
        private readonly BalanceCatalog _balance;
        private readonly List<ContentId> _uniques = new List<ContentId>();
        private readonly List<ContentId> _primary = new List<ContentId>();
        private readonly List<ContentId> _all = new List<ContentId>();
        private readonly List<ContentId> _primaryMultipliers = new List<ContentId>();
        private readonly List<ContentId> _multipliers = new List<ContentId>();

        public ProceduralGearGenerator(ContentCatalog catalog, BalanceCatalog balance)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            foreach(var id in catalog.Items.Keys)if(CollectionRules.IsNamedItem(id))_uniques.Add(id);
            _uniques.Sort();
            if (catalog.AffixRepeatPolicy == AffixRepeatPolicy.Unspecified)
                throw new InvalidOperationException("Affix repetition policy is not authored.");
            foreach (var affix in catalog.Affixes.Values)
            {
                if (affix.Multiplier)
                {
                    _multipliers.Add(affix.Id);
                    if (affix.Primary) _primaryMultipliers.Add(affix.Id);
                }
                else
                {
                    _all.Add(affix.Id);
                    if (affix.Primary) _primary.Add(affix.Id);
                }
            }
            _all.Sort(); _primary.Sort(); _multipliers.Sort(); _primaryMultipliers.Sort();
            if (_primary.Count == 0 || _all.Count < 3 &&
                catalog.AffixRepeatPolicy == AffixRepeatPolicy.WithoutReplacement)
                throw new InvalidOperationException("Procedural affix pools cannot serve all rarity tiers.");
        }

        public ItemInstanceState Generate(ContentId itemDefinitionId, RewardRollDefinition roll,
            IRandomStream lootRandom) => Generate(itemDefinitionId,roll,lootRandom,null);

        public ItemInstanceState Generate(ContentId itemDefinitionId,RewardRollDefinition roll,IRandomStream lootRandom,ShopState shop,
            double rarityFactor = 1, Func<ItemRarity, ItemRarity> upgrade = null)
        {
            if (roll == null || !roll.Procedural || lootRandom == null ||
                !_catalog.Items.ContainsKey(itemDefinitionId))
                throw new ArgumentException("Invalid procedural gear roll.");
            bool unique = lootRandom.NextUnitDouble() < (EquipmentRarityRules.UniqueBaseChance*(shop?.Unique>0?2:1));
            var selectedRarity = SelectRarity(lootRandom, shop, rarityFactor);
            int rarity = (int)(upgrade?.Invoke(selectedRarity) ?? selectedRarity);
            if(unique)
            {
                if(_uniques.Count==0)throw new InvalidOperationException("Unique item pool is empty.");
                itemDefinitionId=_uniques[(int)lootRandom.NextBounded((uint)_uniques.Count)];
            }
            int count=EquipmentAffixRules.Count((ItemRarity)rarity);
            var affixes = new ContentId[count];
            affixes[0] = _primary[(int)lootRandom.NextBounded((uint)_primary.Count)];
            string slot=_catalog.Items[itemDefinitionId].Slot;
            var pool = _all.FindAll(id=>Allowed(id,slot));
            bool withoutReplacement = _catalog.AffixRepeatPolicy == AffixRepeatPolicy.WithoutReplacement;
            if (withoutReplacement) pool.Remove(affixes[0]);
            var primaryMultiplierPool = _primaryMultipliers.FindAll(id => Allowed(id, slot));
            var multiplierPool = count == 1 ? primaryMultiplierPool : _multipliers.FindAll(id => Allowed(id, slot));
            int multiplierSlots = multiplierPool.Count == 0 ? 0 : count;
            if (primaryMultiplierPool.Count == 0) multiplierSlots = Math.Min(multiplierSlots, count - 1);
            if (withoutReplacement) multiplierSlots = Math.Min(multiplierSlots, multiplierPool.Count);

            uint chance = (uint)Math.Max(5, (rarity - 1) * 15);
            int multiplierCount = 0;
            // Each successful roll unlocks the next roll. A larger integer range keeps fractional chances exact.
            while (multiplierCount < multiplierSlots && lootRandom.NextBounded(100u * (uint)(multiplierCount + 1)) < chance)
                multiplierCount++;
            if (multiplierCount == count)
            {
                affixes[0] = primaryMultiplierPool[(int)lootRandom.NextBounded((uint)primaryMultiplierPool.Count)];
                if (withoutReplacement) multiplierPool.Remove(affixes[0]);
            }
            for (int i = 1; i < count; i++)
            {
                var affixPool = i <= multiplierCount ? multiplierPool : pool;
                if (affixPool.Count == 0) throw new InvalidOperationException("Affix pool is exhausted.");
                int index = (int)lootRandom.NextBounded((uint)affixPool.Count);
                affixes[i] = affixPool[index];
                if (withoutReplacement) affixPool.RemoveAt(index);
            }
            return new ItemInstanceState { DefinitionId = itemDefinitionId, ItemLevel = roll.ItemLevel,
                Procedural = true, Rarity = (ItemRarity)rarity, AffixIds = affixes };
        }

        public bool Allowed(ContentId id,string slot)
        {
            var stat=_catalog.Affixes[id].Target;
            if(stat==CombatStat.MinDamage||stat==CombatStat.MaxDamage)return false;
            if(stat==CombatStat.AttackFrequency||stat==CombatStat.AttackSpeedRating)return slot=="Weapon"||slot=="Gloves"||slot=="Accessory";
            if(stat==CombatStat.ExperienceMultiplier)return slot=="Accessory";
            if(stat==CombatStat.Block||stat==CombatStat.Accuracy||stat==CombatStat.Evasion||stat==CombatStat.RegenPerSecond)return slot!="Weapon"&&slot!="Gloves";
            return true;
        }
        public GameNumber AffixPower(int itemLevel)
        {
            if (itemLevel <= 0) throw new ArgumentOutOfRangeException(nameof(itemLevel));
            var divisorValue = _balance.Require(new ContentId("gear.affix.level_divisor"),
                BalanceValueKind.Integer).Number;
            var minimum = _balance.Require(new ContentId("gear.affix.min_power"),
                BalanceValueKind.Integer).Number;
            double divisor = divisorValue.ToBoundedDouble();
            if (divisor < 1 || divisor > int.MaxValue || Math.Truncate(divisor) != divisor ||
                minimum.CompareTo(GameNumber.Zero) <= 0)
                throw new InvalidOperationException("Invalid authored affix-power curve.");
            long rounded = (long)Math.Round(itemLevel / divisor, MidpointRounding.AwayFromZero);
            return GameNumber.Max(minimum, GameNumber.FromInt64(rounded));
        }

        public StatModifier ResolveAffix(ContentId affixId, int itemLevel)
        {
            if (itemLevel <= 0) throw new ArgumentOutOfRangeException(nameof(itemLevel));
            if (!_catalog.Affixes.TryGetValue(affixId, out var affix))
                throw new InvalidOperationException("Unknown affix: " + affixId);
            if (affix.Multiplier)
            {
                // Continue the same slope for endless gear; level is durable on the
                // item, so equip, sale, carryover and reload do not depend on current depth.
                int level = itemLevel;
                bool bounded=affix.Target==CombatStat.Block||affix.Target==CombatStat.Accuracy||affix.Target==CombatStat.Evasion||affix.Target==CombatStat.RegenPerSecond||affix.Target==CombatStat.ExperienceMultiplier;
                if(bounded){long cap=(long)Math.Round(affix.MagnitudePerPower.ToBoundedDouble()*10000);long bp=100+(long)Math.Round((cap-100)*(Math.Min(level,560)-1)/559d,MidpointRounding.AwayFromZero);return new StatModifier(affix.Target,StatModifierKind.Multiplier,GameNumber.Create(10000+bp,-4));}
                long maxBasisPoints = (long)Math.Round(affix.MagnitudePerPower.ToBoundedDouble() * 10000);
                long bonus = 200 + (long)Math.Round(maxBasisPoints * (level - 1) / 559d,
                    MidpointRounding.AwayFromZero);
                return new StatModifier(affix.Target, StatModifierKind.Multiplier,
                    GameNumber.Parse((10000 + bonus).ToString(), "-4"));
            }
            return new StatModifier(affix.Target, StatModifierKind.Flat,
                affix.MagnitudePerPower.Multiply(AffixPower(itemLevel)));
        }

        // Independent conditional rolls, stopping at the first success. Common has no draw.
        internal static ItemRarity SelectRarity(IRandomStream random, ShopState shop, double rarityFactor = 1)
        {
            if(random.NextUnitDouble()<Chance(ItemRarity.Godlike))return ItemRarity.Godlike;
            if(random.NextUnitDouble()<Chance(ItemRarity.Legendary, shop?.Legendary>0))return ItemRarity.Legendary;
            if(random.NextUnitDouble()<Chance(ItemRarity.Epic, shop?.Epic>0))return ItemRarity.Epic;
            if(random.NextUnitDouble()<Chance(ItemRarity.Rare, shop?.Rare>0))return ItemRarity.Rare;
            if(random.NextUnitDouble()<Chance(ItemRarity.Uncommon))return ItemRarity.Uncommon;
            return ItemRarity.Common;
            double Chance(ItemRarity rarity, bool doubled = false) =>
                Math.Min(1, EquipmentRarityRules.BaseChance(rarity) * (doubled ? 2 : 1) * rarityFactor);
        }
    }
}
