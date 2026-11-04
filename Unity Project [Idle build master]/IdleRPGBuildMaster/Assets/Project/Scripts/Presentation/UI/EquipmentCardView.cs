using System.Text;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class EquipmentCardView : MonoBehaviour
    {
        public Image background,header,iconBack,badge,statsBack,specialBack,itemIcon,slotIcon,specialIcon;
        public TMP_Text itemName,level,rarity,special,empty,overflow;
        public Image[] statIcons;
        public TMP_Text[] statNames,statValues;
        public Button inspect;
        public RectTransform headerRect,bodyRect,statsRect,specialRect;
        private EquipmentScreenCatalog catalog;
        private EquipmentScreenCatalog.Slot slot;
        private EquippedItemData item;
        private string signature;
        public string SlotId=>slot?.id;
        public ulong? ItemInstanceId=>item?.InstanceId;

        public bool Bind(EquipmentScreenCatalog source,EquipmentScreenCatalog.Slot definition,EquippedItemData data)
        {
            var key=new StringBuilder(GameLocalization.Language).Append('|').Append(definition.id);
            if(data!=null)
            {
                key.Append('|').Append(data.InstanceId).Append('|').Append(data.DefinitionId).Append('|').Append(data.Level).Append('|').Append(data.Rarity).Append('|').Append(data.Procedural);
                foreach(var stat in data.Stats)key.Append('|').Append(stat.Stat).Append('=').Append(stat.Value).Append(':').Append(stat.Kind);
                foreach(var effect in data.EffectIds)key.Append('|').Append(effect);
            }
            if(catalog==source&&signature==key.ToString())return false;
            signature=key.ToString();catalog=source;slot=definition;item=data;
            var skin=catalog.FindSkin(data?.Rarity??ItemRarity.Common);
            background.sprite=skin.card;header.sprite=skin.header;iconBack.sprite=skin.iconBack;
            badge.sprite=skin.badge;statsBack.sprite=skin.statsBack;specialBack.sprite=skin.specialBack;
            bool occupied=data!=null;
            itemIcon.sprite=occupied?(catalog.ItemSprite(data.DefinitionId)??slot.placeholder):slot.placeholder;slotIcon.sprite=slot.placeholder;
            itemIcon.color=occupied?Color.white:new Color(1,1,1,.24f);
            itemName.text=occupied?ItemTitle():catalog.Text("equipment.slot."+slot.id);
            level.text=occupied?catalog.Text("equipment.level")+" "+data.Level:"";
            rarity.text=occupied?catalog.Text(data.Rarity==ItemRarity.None?"equipment.named":"equipment.rarity."+data.Rarity):"";
            badge.gameObject.SetActive(occupied);statsBack.gameObject.SetActive(occupied&&data.Stats.Count>0);
            specialBack.gameObject.SetActive(occupied);empty.gameObject.SetActive(!occupied);
            empty.text=catalog.Text("equipment.empty");
            for(int i=0;i<3;i++)
            {
                bool visible=occupied&&i<data.Stats.Count;
                statNames[i].transform.parent.gameObject.SetActive(visible);
                if(!visible)continue;
                var stat=data.Stats[i];statIcons[i].sprite=catalog.StatSprite(stat.Stat);
                statNames[i].text=catalog.Text("equipment.stat."+stat.Stat);
                statValues[i].text=StatValue(stat);
            }
            special.text=occupied?SpecialText():"";
            if(specialIcon!=null)
            {
                specialIcon.sprite=occupied&&data.EffectIds.Count>0?catalog.EffectSprite(data.EffectIds[0]):null;
                bool hasIcon=specialIcon.sprite!=null;specialIcon.gameObject.SetActive(hasIcon);
                special.rectTransform.anchorMin=new Vector2(hasIcon?.19f:.04f,.04f);
            }
            // Old saves may contain 4–6 affixes. Preserve them and expose all in inspection.
            overflow.gameObject.SetActive(occupied&&data.Stats.Count>3);
            overflow.text=occupied&&data.Stats.Count>3?"+"+(data.Stats.Count-3)+" "+catalog.Text("equipment.more"):"";
            return true;
        }

        public void CompareWith(EquippedItemData other,bool current=false)
        {
            if(item==null)return;
            for(int i=0;i<statValues.Length && i<item.Stats.Count;i++)
            {
                var stat=item.Stats[i];
                var previous=IBM.Domain.GameNumber.Zero;
                var total=IBM.Domain.GameNumber.Zero;
                foreach(var entry in item.Stats)if(entry.Stat==stat.Stat&&entry.Kind==stat.Kind)total=total.Add(entry.Value);
                if(other!=null)foreach(var entry in other.Stats)
                    if(entry.Stat==stat.Stat&&entry.Kind==stat.Kind)previous=previous.Add(entry.Value);
                int change=current?(previous.IsZero?-1:0):total.CompareTo(previous);
                string arrow=change>0?" <color=#278D43>▲</color>":change<0?" <color=#C03E39>▼</color>":"";
                DisplayTypography.Apply(statValues[i],false);
                statValues[i].text=StatValue(stat)+arrow;
            }
        }
        private string ItemTitle()=>GameLocalization.Text(item.DefinitionId,catalog.Text(item.Procedural?"equipment.item."+slot.id:"equipment.named"));
        private string SpecialText()
        {
            if(item.EffectIds.Count==0)return catalog.Text("equipment.no.special");
            var text=new StringBuilder();
            foreach(var effect in item.EffectIds)
            {if(text.Length>0)text.Append('\n');text.Append(GameLocalization.Text("equipment.effect."+effect,catalog.Text("equipment.special.details")));}
            return text.ToString();
        }
        public string InspectionTitle()=>item==null?catalog.Text("equipment.slot."+slot.id):ItemTitle();
        public InformationContent Information()
        {
            var result=new InformationContent(InspectionTitle(),item==null?catalog.Text("equipment.empty.info"):SpecialText(),itemIcon.sprite);
            result.Add(catalog.Text("tab.1"),catalog.Text("equipment.slot."+slot.id));
            if(item!=null)
            {
                result.Add(catalog.Text("equipment.level"),item.Level.ToString());
                result.Add(GameLocalization.Text("info.rarity"),rarity.text);
                foreach(var stat in item.Stats)result.Add(catalog.Text("equipment.stat."+stat.Stat),StatValue(stat));
                if(!string.IsNullOrEmpty(item.SourceLocationId))result.Source=GameLocalization.Text(item.SourceLocationId);
            }
            return result;
        }
        public string InspectionBody()
        {
            if(item==null)return catalog.Text("equipment.empty.info");
            var text=new StringBuilder(catalog.Text("equipment.slot."+slot.id)).Append(" · ").Append(level.text).Append(" · ").Append(rarity.text);
            foreach(var stat in item.Stats)text.Append('\n').Append(catalog.Text("equipment.stat."+stat.Stat)).Append(' ').Append(StatValue(stat));
            return text.Append("\n\n").Append(SpecialText()).ToString();
        }
        public float MeasureHeight(float width)
        {
            float legacy=item!=null&&item.Stats.Count>3?24:0;
            return Mathf.Max(catalog==null?444:catalog.minimumCardHeight,HeadingHeight(width)+150+132+FooterHeight(width)+30)+legacy;
        }
        // Use the actual child text width and height fractions, including panel padding.
        private float HeadingHeight(float width)=>Mathf.Max(54,(itemName.GetPreferredValues(itemName.text,Mathf.Max(40,(width-20)*.81f),10000).y+8)/.90f);
        private float FooterHeight(float width)=>Mathf.Max(64,(special.GetPreferredValues(special.text,Mathf.Max(40,(width-24)*(special.rectTransform.anchorMax.x-special.rectTransform.anchorMin.x)),10000).y+10)/.92f);
        public void Arrange(float width,float height)
        {
            float heading=HeadingHeight(width);
            float footer=FooterHeight(width);
            Top(headerRect,10,10,width-20,heading);
            Top(bodyRect,12,heading+18,width-24,140);
            Top(statsRect,12,heading+164,width-24,126);
            Top(overflow.rectTransform,12,heading+292,width-24,22);
            Top(specialRect,12,height-footer-12,width-24,footer);
        }
        private static void Top(RectTransform rect,float left,float top,float width,float height)
        {rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(left,-top);rect.sizeDelta=new Vector2(width,height);}
        private static string StatValue(EquipmentStatData stat)=>stat.Kind==IBM.Domain.StatModifierKind.Multiplier?
            "+"+UiNumber.Format(stat.Value.Subtract(IBM.Domain.GameNumber.One).Multiply(IBM.Domain.GameNumber.FromInt64(100)))+"%":
            "+"+UiNumber.Format(stat.Value);
    }
}
