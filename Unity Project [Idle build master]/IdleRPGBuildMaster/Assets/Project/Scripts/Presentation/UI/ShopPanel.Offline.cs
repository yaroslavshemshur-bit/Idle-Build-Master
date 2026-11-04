using System;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;

namespace IBM.Presentation.UI
{
    public sealed partial class ShopPanel
    {
        TMP_Text offlineAway,offlineExperience,offlineItems;
        ImageReferences offlinePictures;
        sealed class ImageReferences
        {
            public UnityEngine.UI.Image Item,Video;
        }

        static string OfflineText(string key)=>GameLocalization.Text("offline.b."+key);
        public static string OfflineItemCount(int count)
        {
            if(count==0)return OfflineText("empty");
            string form=count==1?"one":"many";
            if(GameLocalization.Language=="ru")
                form=count%10==1&&count%100!=11?"one":count%10>=2&&count%10<=4&&(count%100<12||count%100>14)?"few":"many";
            return string.Format(UiNumber.Culture(GameLocalization.Language),OfflineText("items."+form),UiNumber.Format(GameNumber.FromInt64(count)));
        }
        public static string OfflineInterval(decimal seconds)
        {
            long minutes=(long)decimal.Floor(Math.Max(0,seconds)/60);
            return minutes>=60?string.Format(OfflineText("hours"),minutes/60,minutes%60):string.Format(OfflineText("minutes"),minutes);
        }
        TMP_Text OfflineLabel(Transform parent,string name,int size,float x,float y,float right,float top)
        {
            var t=Label(parent,size);t.name=name;t.font=catalog.font;t.color=new Color32(18,25,61,255);t.enableAutoSizing=true;t.fontSizeMin=18;t.fontSizeMax=size;
            t.textWrappingMode=TextWrappingModes.NoWrap;
            LowerWindowLayout.Bounds(t.rectTransform,x,y,right,top);return t;
        }
        void BuildOfflineReward()
        {
            offlineWindow=Modal("ShopOfflineReward",out var card);offlineHeading=ModalHeading(card);
            LowerWindowLayout.Bounds(card,.09f,.30f,.91f,.64f);
            var stage=Picture("MiniBattle",card,Resources.Load<Sprite>("InfoPopup/panel_cream"),true);
            LowerWindowLayout.Bounds(stage.rectTransform,.016f,.52f,.984f,.85f);
            var mask=stage.gameObject.AddComponent<UnityEngine.UI.Mask>();mask.showMaskGraphic=false;
            var lawn=Picture("Lawn",stage.transform,Resources.Load<Sprite>("OfflineRewardB/MiniLawn"));lawn.preserveAspect=false;Fill(lawn.rectTransform);
            var mini=stage.gameObject.AddComponent<OfflineRewardMiniBattle>();mini.Initialize(catalog,view.transform.root.GetComponentInChildren<HeroScreenPresenter>(true)?.settingsRuntime);
            offlineAway=OfflineLabel(card,"Away",42,.055f,.44f,.945f,.52f);
            var experience=Node("ExperienceTile",card);
            var items=Node("ItemsTile",card);
            LowerWindowLayout.Bounds(experience,.067f,.23f,.488f,.44f);
            LowerWindowLayout.Bounds(items,.508f,.23f,.929f,.44f);
            var star=Picture("Experience",experience.transform,catalog.Sprite("exp"));
            LowerWindowLayout.Bounds(star.rectTransform,.28f,.34f,.72f,.99f);
            offlineExperience=OfflineLabel(experience.transform,"Amount",44,.04f,.01f,.96f,.34f);
            var item=Picture("Item",items.transform,null);
            LowerWindowLayout.Bounds(item.rectTransform,.28f,.34f,.72f,.99f);
            offlineItems=OfflineLabel(items.transform,"Amount",44,.04f,.01f,.96f,.34f);
            var divider=Picture("RewardSeparator",card,null);divider.color=new Color(.69f,.49f,.32f,.22f);
            LowerWindowLayout.Bounds(divider.rectTransform,.499f,.255f,.501f,.39f);
            var claim=MakeButton("Close",card,out closeLabel);claim.image.sprite=Art("button_outline");
            ad=MakeButton("Watch",card,out adLabel);
            var video=Picture("RewardedVideo",ad.transform,Resources.Load<Sprite>("OfflineRewardB/RewardedVideo"));
            LowerWindowLayout.Bounds(video.rectTransform,.065f,.17f,.245f,.83f);
            offlinePictures=new ImageReferences{Item=item,Video=video};
            foreach(var label in new[]{closeLabel,adLabel})
            {label.font=catalog.font;label.color=new Color32(18,25,61,255);label.enableAutoSizing=true;label.fontSizeMin=18;label.fontSizeMax=44;label.textWrappingMode=TextWrappingModes.NoWrap;}
            LowerWindowLayout.Bounds(closeLabel.rectTransform,.08f,.05f,.92f,.95f);
            check=MakeButton("Check",card,out checkLabel);
            abandon=MakeButton("Abandon",card,out abandonLabel);
            LowerWindowLayout.Bounds((RectTransform)check.transform,.055f,.08f,.49f,.21f);
            LowerWindowLayout.Bounds((RectTransform)abandon.transform,.51f,.08f,.945f,.21f);
            foreach(var label in new[]{checkLabel,abandonLabel})
            {label.enableAutoSizing=true;label.fontSizeMin=18;label.fontSizeMax=32;}
            offlineText=OfflineLabel(card,"Status",26,.045f,.005f,.955f,.075f);
            offlineText.textWrappingMode=TextWrappingModes.Normal;
        }
        void RenderOfflineReward(AdvertisementRewards ads,OfflineRewardOffer offer)
        {
            bool pending=ads.Pending;
            bool doubleAvailable=!pending&&offer!=null&&port.AdAvailable;
            offlineHeading.text=T("Офлайн-награда","Offline reward");
            offlineAway.text=offer==null?T("Здесь появится опыт, накопленный за время отдыха.","Your resting EXP will appear here.")
                :string.Format(OfflineText("away"),OfflineInterval(offer.EligibleSeconds));
            offlineExperience.text="+"+UiNumber.Format(offer?.Exp??GameNumber.Zero)+" EXP";
            int count=0;ItemInstanceState first=null;
            if(offer!=null)foreach(var batch in offer.Batches)foreach(var item in batch.Items){if(first==null)first=item;count=checked(count+1);}
            offlineItems.text=OfflineItemCount(count);
            var equipment=view.transform.root.GetComponentInChildren<EquipmentScreenPresenter>(true)?.catalog;
            var preview=first==null?null:(port as IEquipmentPreviewPort)?.ReadEquipmentPreview(first);
            offlinePictures.Item.sprite=first==null?null:preview!=null?equipment?.EquipmentSprite(preview):equipment?.ItemSprite(first.DefinitionId.Value);
            offlinePictures.Item.gameObject.SetActive(offlinePictures.Item.sprite!=null);
            offlineText.text=!string.IsNullOrEmpty(error)?ErrorText(error):pending
                ?T("Проверяем награду. Ресет временно недоступен.","Checking reward. Reset is temporarily unavailable."):ErrorText(port.AdError);
            ad.gameObject.SetActive(doubleAvailable);ad.interactable=doubleAvailable;
            offlinePictures.Video.gameObject.SetActive(!OwnsNoAds);
            adLabel.text=OfflineText("double");
            LowerWindowLayout.Bounds(adLabel.rectTransform,OwnsNoAds?.05f:.28f,.05f,.95f,.95f);
            var claim=ButtonAt(closeLabel);
            claim.gameObject.SetActive(!pending);
            LowerWindowLayout.Bounds((RectTransform)claim.transform,doubleAvailable?.055f:.22f,.08f,doubleAvailable?.39f:.78f,.21f);
            LowerWindowLayout.Bounds((RectTransform)ad.transform,.415f,.08f,.945f,.21f);
            check.gameObject.SetActive(pending);abandon.gameObject.SetActive(pending);
            checkLabel.text=T("Повторить проверку","Check again");check.interactable=pending&&ads.Attempt.CanAbandon;
            abandonLabel.text=T("Отказаться","Abandon");abandon.interactable=pending&&ads.Attempt.CanAbandon;
            closeLabel.text=offer!=null?T("Забрать","Claim"):T("Закрыть","Close");claim.interactable=!pending;
        }
    }
}
