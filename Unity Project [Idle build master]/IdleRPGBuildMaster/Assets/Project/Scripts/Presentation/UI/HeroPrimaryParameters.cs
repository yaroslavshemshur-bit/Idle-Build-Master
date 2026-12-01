using System;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    // Extend the saved Hero content without rebuilding unrelated screens or changing R01 geometry.
    public static class HeroPrimaryParameters
    {
        static readonly string[] primaryIcons={"str","Heart","agi","Accuracy"};
        static readonly string[] combatIcons={"Sword","Sword","Heart","Regen","Shield","Accuracy","Evasion","AttackSpeed","CriticalChance","CriticalDamage"};
        public static Sprite Icon(int index,bool combat)=>Resources.Load<Sprite>("HeroStatIcons/"+(combat?combatIcons:primaryIcons)[index]);

        public static void Ensure(HeroScreenView view,HeroScreenCatalog catalog)
        {
            if(view.primaryValues!=null&&view.primaryValues.Length==4)return;
            var content=view.derivedContent.transform;
            var original=new Transform[8];
            for(int i=0;i<8;i++)original[i]=view.derivedValues[i].transform.parent;
            view.primaryValues=new TMP_Text[4];view.primaryInfo=new Button[4];
            for(int i=0;i<4;i++)
            {
                var cell=UnityEngine.Object.Instantiate(original[0].gameObject,content).transform;
                cell.name="PrimaryParameter_"+i;
                var label=cell.Find("Name").GetComponent<TMP_Text>();
                var localized=label.GetComponent<UiCatalogLabel>();
                if(localized!=null)localized.key="r03.primary."+i;
                label.text=GameLocalization.Text("r03.primary."+i);
                LowerWindowLayout.Bounds(label.rectTransform,.15f,0,.46f,1);
                var value=cell.Find("Value").GetComponent<TMP_Text>();
                var valueLabel=value.GetComponent<UiCatalogLabel>();
                if(valueLabel!=null)valueLabel.key="empty";
                LowerWindowLayout.Bounds(value.rectTransform,.47f,0,.98f,1);
                value.enableAutoSizing=true;value.fontSizeMin=16;
                value.textWrappingMode=TextWrappingModes.NoWrap;value.overflowMode=TextOverflowModes.Overflow;
                var icon=cell.Find("StatIcon").GetComponent<Image>();
                icon.sprite=Icon(i,false);
                icon.color=Color.white;icon.preserveAspect=true;
                view.statInfo[i].transform.parent.Find("Icon").localScale=Vector3.one*.85f;
                view.primaryValues[i]=value;view.primaryInfo[i]=cell.GetComponent<Button>();
                view.primaryInfo[i].onClick.RemoveAllListeners();
                cell.SetSiblingIndex(i);
            }
            // Retain the previous two columns below the new row-major primary rows.
            int[] order={0,4,1,5,2,6,3,7};
            for(int i=0;i<8;i++)
            {
                var icon=original[i].Find("StatIcon").GetComponent<Image>();
                icon.sprite=Icon(i,true);
                icon.color=Color.white;icon.preserveAspect=true;
                original[order[i]].SetSiblingIndex(4+i);
            }
            int derivedCount = HeroScreenData.DerivedStatOrder.Count;
            var values = view.derivedValues;
            var buttons = view.derivedInfo;
            Array.Resize(ref values, derivedCount);
            Array.Resize(ref buttons, derivedCount);
            view.derivedValues = values;
            view.derivedInfo = buttons;
            for (int i = original.Length; i < derivedCount; i++)
            {
                var cell = UnityEngine.Object.Instantiate(original[0].gameObject, content).transform;
                cell.name = "Derived_" + i;
                var label = cell.Find("Name").GetComponent<TMP_Text>();
                var localized = label.GetComponent<UiCatalogLabel>();
                if (localized) localized.key = "derived." + i;
                label.text = catalog.Text("derived." + i);
                label.enableAutoSizing = true;
                label.fontSizeMin = 24;
                LowerWindowLayout.Bounds(label.rectTransform, .15f, 0, .64f, 1);
                var value = cell.Find("Value").GetComponent<TMP_Text>();
                LowerWindowLayout.Bounds(value.rectTransform, .65f, 0, .98f, 1);
                value.enableAutoSizing = true;
                value.fontSizeMin = 24;
                value.textWrappingMode = TextWrappingModes.NoWrap;
                var icon = cell.Find("StatIcon").GetComponent<Image>();
                icon.sprite = Icon(i, true);
                icon.preserveAspect = true;
                buttons[i] = cell.GetComponent<Button>();
                buttons[i].onClick.RemoveAllListeners();
                values[i] = value;
            }
            var grid=content.GetComponent<GridLayoutGroup>();grid.startAxis=GridLayoutGroup.Axis.Horizontal;
            content.GetComponent<ResponsiveStatGrid>().rows=(4 + derivedCount)/2;
            var panel=(RectTransform)content.parent;
            var layout=panel.GetComponent<LayoutElement>();
            float oldHeight=layout.preferredHeight,newHeight=oldHeight+225;
            layout.preferredHeight=newHeight;
            float header=oldHeight*.21f/newHeight;
            var heading=(RectTransform)panel.Find("DerivedHeader");
            if(heading==null)heading=(RectTransform)panel.Find("DerivedToggle");
            LowerWindowLayout.Bounds(heading,0,1-header,1,1);
            LowerWindowLayout.Bounds((RectTransform)content,.02f,.02f,.98f,1-header-.01f);
            var divider=(RectTransform)panel.Find("ColumnDivider");
            if(divider!=null)LowerWindowLayout.Bounds(divider,.499f,.04f,.501f,1-header-.02f);
        }
    }
}
