using System;
using IBM.Application;
using IBM.Domain;
using UnityEngine;

namespace IBM.Presentation.UI
{
    [CreateAssetMenu(menuName="IBM/Presentation/Equipment Screen Catalog")]
    public sealed class EquipmentScreenCatalog : ScriptableObject
    {
        [Serializable] public sealed class Skin
        {
            public ItemRarity rarity;
            public Sprite card,header,iconBack,badge,statsBack,specialBack;
        }
        [Serializable] public sealed class Slot
        {
            public string id;
            public Sprite placeholder;
        }
        [Serializable] public sealed class StatIcon { public CombatStat stat; public Sprite sprite; }
        [Serializable] public sealed class ContentIcon { public string id; public Sprite sprite; }
        [Serializable] public sealed class ProceduralIcon
        { public string slot; public EquipmentIconFamily family; public Sprite sprite; }
        public HeroScreenCatalog shared;
        public Skin[] skins=Array.Empty<Skin>();
        public Slot[] slots=Array.Empty<Slot>();
        public StatIcon[] statIcons=Array.Empty<StatIcon>();
        public ContentIcon[] itemIcons=Array.Empty<ContentIcon>();
        public ProceduralIcon[] proceduralIcons=Array.Empty<ProceduralIcon>();
        public ContentIcon[] effectIcons=Array.Empty<ContentIcon>();
        public float minimumCardHeight=444, spacing=14, minimumColumnWidth=300;
        public Skin FindSkin(ItemRarity rarity)
        {
            if(rarity==ItemRarity.Unique)rarity=ItemRarity.Godlike;
            foreach(var skin in skins)if(skin.rarity==rarity)return skin;
            return skins.Length>0?skins[0]:null;
        }
        public Sprite StatSprite(CombatStat stat)
        { if(stat==CombatStat.AttackFrequency)stat=CombatStat.AttackSpeedRating;if(stat==CombatStat.ExperienceMultiplier)return shared.Sprite("exp");foreach(var entry in statIcons)if(entry.stat==stat)return entry.sprite;return null; }
        public Sprite ItemSprite(string id)
        { foreach(var entry in itemIcons)if(entry.id==id)return entry.sprite;return null; }
        public Sprite EquipmentSprite(EquippedItemData item)
        {
            if(item==null)return null;
            // Named drops also roll procedural stats; their authored art takes priority.
            var authored=ItemSprite(item.DefinitionId);
            if(authored!=null && !item.DefinitionId.StartsWith("procedural-",StringComparison.Ordinal))return authored;
            if(item.Procedural && ProceduralEquipmentIconSelector.TrySelect(item.Stats,out var family))
                foreach(var entry in proceduralIcons)
                    if(entry.slot==item.Slot && entry.family==family && entry.sprite!=null)return entry.sprite;
            return authored;
        }
        public Sprite EffectSprite(string id)
        { foreach(var entry in effectIcons)if(entry.id==id)return entry.sprite;return null; }
        public string Text(string key)=>GameLocalization.Text(key);
    }
}
