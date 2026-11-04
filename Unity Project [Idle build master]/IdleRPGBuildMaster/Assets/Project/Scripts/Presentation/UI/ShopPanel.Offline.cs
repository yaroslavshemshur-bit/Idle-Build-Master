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
            offlineAway=OfflineLabel(card,"Away",46,.055f,.735f,.945f,.825f);
            var tile=Resources.Load<Sprite>("OfflineRewardB/RewardTile");
            var experience=Picture("ExperienceTile",card,tile);experience.preserveAspect=false;
            var items=Picture("ItemsTile",card,tile);items.preserveAspect=false;
            LowerWindowLayout.Bounds(experience.rectTransform,.067f,.398f,.488f,.704f);
            LowerWindowLayout.Bounds(items.rectTransform,.508f,.398f,.929f,.704f);
            var star=Picture("Experience",experience.transform,catalog.Sprite("exp"));
            LowerWindowLayout.Bounds(star.rectTransform,.27f,.40f,.73f,.95f);
            offlineExperience=OfflineLabel(experience.transform,"Amount",48,.04f,.06f,.96f,.37f);
            var item=Picture("Item",items.transform,null);
            LowerWindowLayout.Bounds(item.rectTransform,.27f,.40f,.73f,.95f);
            offlineItems=OfflineLabel(items.transform,"Amount",48,.04f,.06f,.96f,.37f);
            var claim=MakeButton("Close",card,out closeLabel);claim.image.sprite=Art("button_outline");
            ad=MakeButton("Watch",card,out adLabel);
            var video=Picture("RewardedVideo",ad.transform,Resources.Load<Sprite>("OfflineRewardB/RewardedVideo"));
            LowerWindowLayout.Bounds(video.rectTransform,.065f,.17f,.245f,.83f);
            offlinePictures=new ImageReferences{Item=item,Video=video};
            foreach(var label in new[]{closeLabel,adLabel})
            {label.font=catalog.font;label.color=new Color32(18,25,61,255);label.enableAutoSizing=true;label.fontSizeMin=18;label.fontSizeMax=50;label.textWrappingMode=TextWrappingModes.NoWrap;}
            LowerWindowLayout.Bounds(closeLabel.rectTransform,.08f,.05f,.92f,.95f);
            check=MakeButton("Check",card,out checkLabel);
            abandon=MakeButton("Abandon",card,out abandonLabel);
            LowerWindowLayout.Bounds((RectTransform)check.transform,.08f,.195f,.49f,.32f);
            LowerWindowLayout.Bounds((RectTransform)abandon.transform,.51f,.195f,.92f,.32f);
            foreach(var label in new[]{checkLabel,abandonLabel})
            {label.enableAutoSizing=true;label.fontSizeMin=18;label.fontSizeMax=32;}
            offlineText=OfflineLabel(card,"Status",28,.065f,.04f,.935f,.18f);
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
            offlinePictures.Item.sprite=first==null?null:equipment?.ItemSprite(first.DefinitionId.Value);
            offlinePictures.Item.gameObject.SetActive(offlinePictures.Item.sprite!=null);
            offlineText.text=!string.IsNullOrEmpty(error)?ErrorText(error):pending
                ?T("Проверяем награду. Ресет временно недоступен.","Checking reward. Reset is temporarily unavailable."):ErrorText(port.AdError);
            ad.gameObject.SetActive(doubleAvailable);ad.interactable=doubleAvailable;
            offlinePictures.Video.gameObject.SetActive(!OwnsNoAds);
            adLabel.text=OfflineText("double");
            LowerWindowLayout.Bounds(adLabel.rectTransform,OwnsNoAds?.05f:.28f,.05f,.95f,.95f);
            var claim=ButtonAt(closeLabel);
            claim.gameObject.SetActive(!pending);
            LowerWindowLayout.Bounds((RectTransform)claim.transform,doubleAvailable?.081f:.22f,.193f,doubleAvailable?.403f:.78f,.32f);
            LowerWindowLayout.Bounds((RectTransform)ad.transform,.432f,.193f,.924f,.32f);
            check.gameObject.SetActive(pending);abandon.gameObject.SetActive(pending);
            checkLabel.text=T("Повторить проверку","Check again");check.interactable=pending&&ads.Attempt.CanAbandon;
            abandonLabel.text=T("Отказаться","Abandon");abandon.interactable=pending&&ads.Attempt.CanAbandon;
            closeLabel.text=offer!=null?T("Забрать","Claim"):T("Закрыть","Close");claim.interactable=!pending;
        }
    }
}
