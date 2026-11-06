using System.Collections.Generic;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed partial class ResetPreparationPresenter
    {
        RectTransform resultRoot,resultEmpty;
        TMP_Text resultHeading,resultEquipmentHeading,resultEmptyCaption;
        Image resultEmptyArt;
        readonly List<ResetPortablePowerRow> resultPowers=new List<ResetPortablePowerRow>();
        readonly List<EquipmentPreview> resultEquipment=new List<EquipmentPreview>();

        TMP_Text ResultLabel(string name,Transform parent)
        {
            var label=Instantiate(equipmentHeading,parent);label.name=name;label.gameObject.SetActive(true);return label;
        }
        void EnsureResultContent()
        {
            if(resultRoot!=null)return;
            resultRoot=new GameObject("ResetResultContent",typeof(RectTransform),typeof(VerticalLayoutGroup),typeof(LayoutElement)).GetComponent<RectTransform>();
            resultRoot.SetParent(scroll.content,false);resultRoot.SetSiblingIndex(rewardsRoot.GetSiblingIndex()+1);
            var group=resultRoot.GetComponent<VerticalLayoutGroup>();group.spacing=10;
            group.childControlWidth=group.childControlHeight=true;group.childForceExpandWidth=true;group.childForceExpandHeight=false;
            resultHeading=ResultLabel("CarriedHeading",resultRoot);
            resultEquipmentHeading=ResultLabel("KeptEquipmentHeading",resultRoot);
            resultEmpty=new GameObject("EmptyEquipment",typeof(RectTransform),typeof(LayoutElement)).GetComponent<RectTransform>();
            resultEmpty.SetParent(resultRoot,false);
            resultEmptyArt=new GameObject("SadHero",typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            resultEmptyArt.transform.SetParent(resultEmpty,false);resultEmptyArt.sprite=Resources.Load<Sprite>("ResetResult/EmptyEquipment");
            resultEmptyArt.preserveAspect=true;resultEmptyArt.raycastTarget=false;
            resultEmptyCaption=ResultLabel("EmptyCaption",resultEmpty);resultEmptyCaption.fontStyle=FontStyles.Bold;
            resultEmptyCaption.alignment=TextAlignmentOptions.Center;
        }
        void RenderResultContent()
        {
            EnsureResultContent();resultRoot.gameObject.SetActive(true);
            var receipt=Result.Receipt;
            summary.richText=true;
            summary.text="<size=140%><b>"+F("reset.result.award",UiNumber.Format(receipt.Reward))+"</b></size>\n"
                +"<size=80%>"+T("r06.balance.after")+": "+UiNumber.Format(receipt.BalanceAfter)+"</size>";
            resultHeading.text=T("reset.result.carried");resultHeading.gameObject.SetActive(receipt.Powers.Count>0||Result.Kept.Count>0);
            while(resultPowers.Count<receipt.Powers.Count)
            {
                var row=Instantiate(rowPrefab,resultRoot);resultPowers.Add(row);
            }
            int sibling=1;
            for(int i=0;i<resultPowers.Count;i++)
            {
                var row=resultPowers[i];bool visible=i<receipt.Powers.Count;row.gameObject.SetActive(visible);
                if(visible){row.transform.SetSiblingIndex(sibling++);row.BindResult(receipt.Powers[i].Value,powers);}
            }
            resultEquipmentHeading.transform.SetSiblingIndex(sibling++);
            resultEquipmentHeading.text=T("tab.1");resultEquipmentHeading.gameObject.SetActive(Result.Kept.Count>0);
            while(resultEquipment.Count<Result.Kept.Count)
            {
                // Clone the actual preparation row, including its skin, fonts and 9-slice settings.
                var template=equipmentSlots[0];var root=Instantiate(template.root,resultRoot);
                var preview=new EquipmentPreview{root=root,
                    icon=root.Find(template.icon.name).GetComponent<Image>(),
                    name=root.Find(template.name.name).GetComponent<TMP_Text>(),
                    chance=root.Find(template.chance.name).GetComponent<TMP_Text>()};
                foreach(var button in root.GetComponentsInChildren<Button>(true)){button.onClick.RemoveAllListeners();button.enabled=false;}
                preview.chance.raycastTarget=false;resultEquipment.Add(preview);
            }
            for(int i=0;i<resultEquipment.Count;i++)
            {
                var row=resultEquipment[i];bool visible=i<Result.Kept.Count;row.root.gameObject.SetActive(visible);
                if(!visible)continue;
                row.root.SetSiblingIndex(sibling++);var item=Result.Kept[i];
                var slot=System.Array.Find(gear.slots,s=>s.id==item.Slot);
                row.icon.sprite=gear.EquipmentSprite(item)??slot?.placeholder;row.icon.color=Color.white;
                row.name.text=T("equipment.slot."+item.Slot)+"\n"+ItemName(item)+" · "+T("equipment.level")+" "+item.Level;
                row.chance.text=T("reset.result.saved");
            }
            resultEmpty.SetAsLastSibling();resultEmpty.gameObject.SetActive(Result.Kept.Count==0);
            resultEmptyCaption.text=T("reset.result.empty.equipment");
        }
        float ArrangeEquipmentRow(EquipmentPreview slot,float width)
        {
            float chanceWidth=Mathf.Clamp(width*.30f,180,280),chanceX=width-24-chanceWidth,nameX=140;
            float checkWidth=slot.selectionBox!=null?116:0;
            float nameWidth=Mathf.Max(60,chanceX-checkWidth-20-nameX);
            float height=Mathf.Max(136,Mathf.Max(slot.name.GetPreferredValues(slot.name.text,nameWidth,0).y,
                slot.chance.GetPreferredValues(slot.chance.text,chanceWidth,0).y)+32);
            slot.root.GetComponent<LayoutElement>().preferredHeight=height;
            Top(slot.icon.rectTransform,24,(height-96)/2,96,96);
            Top(slot.name.rectTransform,nameX,16,nameWidth,height-32);
            if(slot.selectionBox!=null)Top(slot.selectionBox.rectTransform,chanceX-116,(height-96)/2,96,96);
            Top(slot.chance.rectTransform,chanceX,16,chanceWidth,height-32);return height;
        }
        void ArrangeResultContent(float width)
        {
            if(resultRoot==null||!resultRoot.gameObject.activeSelf)return;
            foreach(var text in new[]{resultHeading,resultEquipmentHeading})
                text.GetComponent<LayoutElement>().preferredHeight=Mathf.Max(40,text.GetPreferredValues(text.text,width,0).y+16);
            foreach(var row in resultPowers)if(row.gameObject.activeSelf)
                row.GetComponent<LayoutElement>().preferredHeight=row.Arrange(width);
            foreach(var row in resultEquipment)if(row.root.gameObject.activeSelf)ArrangeEquipmentRow(row,width);
            if(resultEmpty.gameObject.activeSelf)
            {
                float artHeight=Mathf.Clamp(width*.4f,180,380);
                float captionHeight=resultEmptyCaption.GetPreferredValues(resultEmptyCaption.text,width,0).y+16;
                Top(resultEmptyArt.rectTransform,0,0,width,artHeight);
                Top(resultEmptyCaption.rectTransform,0,artHeight+8,width,captionHeight);
                resultEmpty.GetComponent<LayoutElement>().preferredHeight=artHeight+8+captionHeight;
            }
            var group=resultRoot.GetComponent<VerticalLayoutGroup>();float height=group.padding.vertical;int visible=0;
            foreach(RectTransform child in resultRoot)
                if(child.gameObject.activeSelf){height+=LayoutUtility.GetPreferredHeight(child);visible++;}
            resultRoot.GetComponent<LayoutElement>().preferredHeight=height+Mathf.Max(0,visible-1)*group.spacing;
        }
    }
}
