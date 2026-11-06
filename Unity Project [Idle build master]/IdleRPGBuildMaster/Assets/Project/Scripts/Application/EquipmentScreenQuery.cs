using System;
using System.Collections.Generic;
using IBM.Domain;

namespace IBM.Application
{
    public readonly struct EquipmentStatData
    {
        public readonly CombatStat Stat;
        public readonly GameNumber Value;
        public readonly StatModifierKind Kind;
        public EquipmentStatData(CombatStat stat, GameNumber value, StatModifierKind kind = StatModifierKind.Flat)
        { Stat=stat; Value=value; Kind=kind; }
    }

    // Read-only projection of equipped instances; never exposes spare inventory or mutable state.
    public sealed class EquippedItemData
    {
        public readonly string Slot, DefinitionId;
        public readonly ulong InstanceId;
        public readonly int Level;
        public readonly GameNumber SaleExp;
        public readonly ItemRarity Rarity;
        public readonly bool Procedural;
        public readonly string SourceLocationId;
        public readonly IReadOnlyList<EquipmentStatData> Stats;
        public readonly IReadOnlyList<string> EffectIds;
        public EquippedItemData(string slot, string definitionId, ulong instanceId, int level,
            ItemRarity rarity, bool procedural, IReadOnlyList<EquipmentStatData> stats,
            IReadOnlyList<string> effectIds,string sourceLocationId=null,GameNumber? saleExp=null)
        {
            Slot=slot; DefinitionId=definitionId; InstanceId=instanceId; Level=level;
            Rarity=rarity; Procedural=procedural;
            SourceLocationId=sourceLocationId; SaleExp=saleExp??EquipmentSaleRules.Quote(level);
            Stats=new List<EquipmentStatData>(stats).AsReadOnly();
            EffectIds=new List<string>(effectIds).AsReadOnly();
        }
    }

    public sealed partial class GameSession
    {
        // Also projects offered offline items before they enter the inventory. Read-only.
        public EquippedItemData ReadEquipmentPreview(ItemInstanceState item,BalanceCatalog balance)
        {
            if(item==null)return null;
            if(balance==null)throw new ArgumentNullException(nameof(balance));
            return ProjectEquipment(item,_catalog.Items[item.DefinitionId].Slot,balance);
        }

        public IReadOnlyList<EquippedItemData> ReadEquipmentScreen(BalanceCatalog balance)
        {
            if(balance==null)throw new ArgumentNullException(nameof(balance));
            var result=new List<EquippedItemData>();
            foreach(var equipped in _state.Run.EquippedItems)
            {
                ItemInstanceState item=null;
                foreach(var candidate in _state.Run.Inventory)
                    if(candidate.InstanceId==equipped.Value){item=candidate;break;}
                if(item==null||!_catalog.Items.TryGetValue(item.DefinitionId,out var definition))
                    throw new InvalidOperationException("Equipped item is absent from the authoritative item set.");
                result.Add(ProjectEquipment(item,equipped.Key,balance));
            }
            result.Sort((a,b)=>StringComparer.Ordinal.Compare(a.Slot,b.Slot));
            return result.AsReadOnly();
        }
        private EquippedItemData ProjectEquipment(ItemInstanceState item,string slot,BalanceCatalog balance)
        {
                var definition=_catalog.Items[item.DefinitionId];
                var stats=new List<EquipmentStatData>();
                if(item.Procedural)
                {
                    var generator=new ProceduralGearGenerator(_catalog,balance);
                    foreach(var affix in item.AffixIds)
                    {
                        var modifier=EquipmentAffixRules.Amplify(generator.ResolveAffix(affix,item.ItemLevel),_state.Account);
                        stats.Add(new EquipmentStatData(modifier.Target,modifier.Amount,modifier.Kind));
                    }
                }
                var effects=new List<string>();
                foreach(var id in definition.EffectIds)effects.Add(id.Value);
                return new EquippedItemData(slot,item.DefinitionId.Value,item.InstanceId,
                    item.ItemLevel,item.Rarity,item.Procedural,stats,effects,item.SourceLocationId.Value,EquipmentSaleRules.Quote(item));
        }
    }
}
