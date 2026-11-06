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

        static void BindGoldScrollbar(ScrollRect scroll,RectTransform root)
        {
            var hit=root.gameObject.AddComponent<Image>();hit.color=Color.clear;
            var rail=Node("Track",root);LowerWindowLayout.Bounds(rail,.35f,0,.65f,1);
            var track=rail.gameObject.AddComponent<UiRoundedPanel>();track.radius=8;track.color=new Color32(151,123,97,90);track.raycastTarget=false;
            var area=Node("SlidingArea",root);LowerWindowLayout.Bounds(area,.15f,0,.85f,1);
            var handle=Node("Handle",area);LowerWindowLayout.Bounds(handle,0,0,1,1);
            var gold=handle.gameObject.AddComponent<UiRoundedPanel>();gold.radius=8;gold.color=new Color32(255,202,67,255);
            var shine=Node("Highlight",handle);LowerWindowLayout.Bounds(shine,.18f,.02f,.42f,.98f);
            var highlight=shine.gameObject.AddComponent<UiRoundedPanel>();highlight.radius=4;highlight.color=new Color32(255,240,144,180);highlight.raycastTarget=false;
            var bar=root.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;bar.handleRect=handle;bar.targetGraphic=gold;
            var colors=bar.colors;colors.highlightedColor=new Color(1,1,.92f);colors.pressedColor=new Color(.92f,.82f,.6f);bar.colors=colors;
            bar.navigation=new Navigation{mode=Navigation.Mode.None};
            scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
        }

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
            storeRows.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,dailyAbandon.gameObject.activeSelf?1002:956);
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
        }
    }
}
