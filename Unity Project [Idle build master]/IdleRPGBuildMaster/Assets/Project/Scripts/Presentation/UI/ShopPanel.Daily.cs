using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed partial class ShopPanel
    {
        RectTransform offersRoot,storeViewport;
        ScrollRect storeScroll;
        Button dailyFree,dailyAd,dailyAbandon;
        TMP_Text dailyFreeText,dailyAdText,dailyState;
        static string Daily(string key)=>GameLocalization.Text("daily."+key);
        IRewardsScreenPort DailyPort=>port as IRewardsScreenPort;

        void BuildDailyTiles(float units)
        {
            var root=Node("FreeCrystals",storeRows);DesignRect(root,0,660*units,374,304);root.localScale=Vector3.one*units;
            var heading=DesignLabel(root,"Section",Daily("title"),0,18,374,23,"3B2A2B");
            heading.enableAutoSizing=true;heading.fontSizeMin=16;heading.fontSizeMax=23;
            Button Tile(bool video,float x,out TMP_Text caption)
            {
                var tile=Picture(video?"DailyAdvertisement":"DailyFree",root,StoreArt("mosaic_shards"));
                DesignRect(tile.rectTransform,x,44,181,216);
                DesignLabel(tile.transform,"Amount","10",5,24,171,31,"FFE4A1");
                DesignLabel(tile.transform,"Unit",T("кристаллов","crystals"),5,46,171,13,"EBDAC8",true);
                var art=Picture("Crystals",tile.transform,StoreArt("shards"));DesignRect(art.rectTransform,22,57,137,70);
                if(video){var icon=Picture("Video",tile.transform,Resources.Load<Sprite>("OfflineRewardB/RewardedVideo"));DesignRect(icon.rectTransform,110,96,46,35);}
                var label=DesignLabel(tile.transform,"Name",Daily(video?"advertisement":"free"),5,151,171,19,"FFF2DC");
                label.enableAutoSizing=true;label.fontSizeMin=13;label.fontSizeMax=19;
                var face=DesignPlate(tile.transform,"Action",12,177,157,33,8,"FFD16B");face.raycastTarget=true;
                var button=face.gameObject.AddComponent<Button>();button.targetGraphic=face;
                caption=DesignLabel(face.transform,"Caption","",3,16,151,20,"402D2B");caption.enableAutoSizing=true;caption.fontSizeMin=12;caption.fontSizeMax=20;
                return button;
            }
            dailyFree=Tile(false,0,out dailyFreeText);dailyAd=Tile(true,193,out dailyAdText);
            dailyFree.onClick.AddListener(()=>DailyPort?.ClaimDaily(1));
            dailyAd.onClick.AddListener(()=>{if(port.ReadAdvertisements().Pending)port.CheckAd();else DailyPort?.ClaimDaily(2);});
            dailyState=DesignLabel(root,"Status","",0,278,374,13,"3B2A2B",true);dailyState.enableAutoSizing=true;dailyState.fontSizeMin=10;dailyState.fontSizeMax=13;
            dailyAbandon=MakeButton("AbandonDaily",root,out var abandonText);DesignRect((RectTransform)dailyAbandon.transform,193,302,181,32);
            abandonText.text=Daily("abandon");abandonText.fontSizeMin=12;abandonText.fontSizeMax=18;
            dailyAbandon.onClick.AddListener(()=>port.AbandonAd());
            var achievements=MakeButton("Achievements",root,out var achievementsText);DesignRect((RectTransform)achievements.transform,0,302,181,32);
            achievementsText.text=Daily("achievements");achievementsText.fontSizeMin=12;achievementsText.fontSizeMax=18;
            achievements.onClick.AddListener(()=>RewardsPanel.Ensure(view,catalog).OpenAchievements());
            RefreshDailyTiles();
        }
        void RefreshDailyTiles()
        {
            if(dailyFree==null||DailyPort==null)return;
            var r=DailyPort.ReadRewards();var ads=port.ReadAdvertisements();
            bool pending=ads.Pending,busy=DailyPort.RewardsBusy;
            dailyFreeText.text=r.LoginClaimed?Daily("claimed"):busy?Daily("checking"):Daily("claim");
            dailyFree.interactable=!r.LoginClaimed&&!busy;
            dailyAdText.text=r.ActiveClaimed?Daily("claimed"):pending?Daily("check"):busy?Daily("checking"):OwnsNoAds?Daily("claim"):Daily("watch");
            dailyAd.interactable=!r.ActiveClaimed&&!busy&&(pending||port.AdAvailable);
            dailyAbandon.gameObject.SetActive(pending&&ads.Attempt.Placement=="daily.crystals");dailyAbandon.interactable=pending&&ads.Attempt.CanAbandon;
            dailyState.text=pending?Daily("pending"):!string.IsNullOrEmpty(DailyPort.RewardsError)?Daily("time.required"):!port.AdAvailable&&!r.ActiveClaimed?Daily("unavailable"):!string.IsNullOrEmpty(port.AdError)?ErrorText(port.AdError):Daily("utc");
        }
        void TreasuryBadge(Transform parent,bool visible)
        {
            if(parent==null)return;
            var found=parent.Find("TreasuryNotification");
            if(found==null)
            {
                var badge=Node("TreasuryNotification",parent);badge.anchorMin=badge.anchorMax=new Vector2(1,1);badge.pivot=Vector2.one;badge.anchoredPosition=new Vector2(-3,-3);badge.sizeDelta=new Vector2(22,22);
                var circle=badge.gameObject.AddComponent<UiRoundedPanel>();circle.radius=11;circle.color=new Color(.95f,.12f,.14f);circle.raycastTarget=false;found=badge;
            }
            found.gameObject.SetActive(visible);
        }
        void RefreshTreasuryNotification()
        {
            bool visible=DailyPort?.ReadRewards().TreasuryNotification==true;
            TreasuryBadge(chestButton?.transform,visible);TreasuryBadge(view.crystals?.transform,visible);
            TreasuryBadge(packagesLabel?.transform.parent,visible);
            TreasuryBadge(view.GetComponent<HeaderRewardView>()?.button?.transform,visible);
        }
    }
}
