using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class ResetPanelPresenter : MonoBehaviour
    {
        public ResetScreenCatalog catalog;
        public RectTransform heading,wallet,modes,footer,rewardPanel;
        public TMP_Text title,balanceLabel,balance,rewardLabel,reward,prepareText,empty;
        public Button balanceInfo,rewardInfo,prepare;
        public Button[] modeButtons;
        public TMP_Text[] modeTexts;
        public ScrollRect scroll;
        public ResetPanelData Data { get; private set; }
        public int ModeIndex { get; private set; }
        public int Batch=>new[]{1,10,0}[ModeIndex];
        public IReadOnlyList<ResetUpgradeRowView> Rows=>rows;
        public event Action<string,int> PurchaseRequested;
        public event Action PrepareRequested;
        public event Action<string> RefundConfirmationRequested;
        public event Action RefundAdAbandonRequested;
        public event Action<string,string> Inspect;
        public event Action<string> UpgradeInspected;
        public ResetScreenSnapshot Snapshot {get;private set;}
        IResetScreenPort port;
        IResetUpgradeRefundPort RefundPort=>port as IResetUpgradeRefundPort;
        RectTransform refundBanner;
        TMP_Text refundTitle,refundDescription,refundPrice,refundAdCaption;
        Button refundCrystals,refundAd;
        Image refundCrystalIcon,refundVideoIcon;
        const float RefundHeight=136,RefundSpace=148;
        const float RefundButtonGap=20,RefundButtonEndInset=24,RefundButtonVerticalInset=20;
        readonly List<ResetUpgradeRowView> rows=new List<ResetUpgradeRowView>();
        bool dirty=true,resetPosition;
        Vector2 lastSize;
        public void BindPort(IResetScreenPort value)
        {port=value;Snapshot=null;Bind(null);RefreshFromPort();}
        public void RefreshFromPort()
        {
            if(port==null)return;
            var next=port.ReadResetScreen();
            if(next.Context==Snapshot?.Context){RefreshRefundBanner();return;}
            bool newRun=Snapshot==null||Snapshot.RunId!=next.RunId;
            Snapshot=next;Bind(ResetScreenProjection.Build(next),!newRun);
        }
        void Awake()
        {
            for(int i=0;i<3;i++){int index=i;modeButtons[i].onClick.AddListener(()=>SelectMode(index));}
            balanceInfo.onClick.AddListener(()=>Inspect?.Invoke(GameLocalization.Text("reset.points"),GameLocalization.Text("reset.points.info")));
            rewardInfo.onClick.AddListener(()=>Inspect?.Invoke(GameLocalization.Text("reset.reward"),GameLocalization.Text("reset.reward.info")));
            prepare.onClick.AddListener(()=>{if(prepare.interactable)PrepareRequested?.Invoke();});
        }
        void OnEnable(){GameLocalization.Changed+=Refresh;Refresh();}
        void OnDisable(){GameLocalization.Changed-=Refresh;scroll.StopMovement();}
        public void Bind(ResetPanelData data,bool preserveContext=false)
        {
            Data=data;if(!preserveContext){ModeIndex=0;resetPosition=true;scroll.StopMovement();}
            int count=data?.Upgrades.Count??0;
            while(rows.Count<count)
            {
                var row=Instantiate(catalog.rowPrefab,scroll.content);row.name="ResetUpgrade_"+rows.Count;
                row.Purchase+=Request;row.Inspect+=InspectRow;rows.Add(row);
            }
            for(int i=0;i<rows.Count;i++)rows[i].gameObject.SetActive(i<count);
            Refresh();
        }
        void Request(ResetUpgradeRowView row)
        {if(row.Data!=null&&row.buy.interactable)PurchaseRequested?.Invoke(row.Data.Id,Batch);}
        void InspectRow(ResetUpgradeRowView row)
        {if(row.Data!=null)UpgradeInspected?.Invoke(row.Data.Id);}
        public void SelectMode(int index)
        {if(index<0||index>2)throw new ArgumentOutOfRangeException(nameof(index));ModeIndex=index;Refresh();}
        public void Refresh()
        {
            if(catalog==null)return;
            title.text=GameLocalization.Text("tab.3");balanceLabel.text=GameLocalization.Text("reset.points");balance.text=Data?.Balance??"—";
            rewardLabel.text=GameLocalization.Text("reset.reward");reward.text=Data?.Reward??"—";prepareText.text=GameLocalization.Text("reset.prepare");
            empty.text=GameLocalization.Text("reset.empty");empty.gameObject.SetActive(Data==null||Data.Upgrades.Count==0);
            for(int i=0;i<3;i++)
            {
                modeTexts[i].text=GameLocalization.Text("mode."+i);modeTexts[i].color=i==ModeIndex?Color.white:catalog.ink;
                modeButtons[i].image.sprite=catalog.shared.Sprite(i==ModeIndex?"owner.selected":"owner.mode");
            }
            for(int i=0;i<rows.Count;i++)rows[i].Bind(catalog,i<(Data?.Upgrades.Count??0)?Data.Upgrades[i]:null,ModeIndex,PurchaseRequested!=null,Snapshot?.Context);
            prepare.interactable=Data?.CanPrepare==true&&PrepareRequested!=null;
            RefreshRefundBanner();dirty=true;
        }
        void EnsureRefundBanner()
        {
            if(refundBanner!=null)return;
            var plate=RefundArt("ResetUpgradeRefund",transform,catalog.rowBackground);
            refundBanner=plate.rectTransform;
            refundTitle=RefundLabel("Title",refundBanner,44,TextAlignmentOptions.MidlineLeft,.03f,.51f,.56f,.91f);
            refundDescription=RefundLabel("Description",refundBanner,34,TextAlignmentOptions.MidlineLeft,.03f,.09f,.56f,.51f);
            refundCrystals=RefundButton("RefundWithCrystals",.56f,.73f,0,RefundButtonGap/2,"crystal",out refundPrice,out refundCrystalIcon);
            refundAd=RefundButton("RefundWithAd",.73f,1,RefundButtonGap/2,RefundButtonEndInset,null,out refundAdCaption,out refundVideoIcon);
            refundVideoIcon.sprite=Resources.Load<Sprite>("OfflineRewardB/RewardedVideo");
            refundCrystals.onClick.AddListener(()=>
            {
                if(RefundPort.ReadAdvertisements().PendingFor(RefundResetUpgradesCommand.AdPlacement))RefundAdAbandonRequested?.Invoke();
                else RefundConfirmationRequested?.Invoke(Snapshot.RunId);
            });
            refundAd.onClick.AddListener(()=>
            {
                if(RefundPort.ReadAdvertisements().PendingFor(RefundResetUpgradesCommand.AdPlacement))RefundPort.CheckAd();
                else RefundPort.StartResetRefundAdvertisement();
            });
        }
        void RefreshRefundBanner()
        {
            var actions=RefundPort;
            bool visible=actions!=null&&Snapshot!=null;
            if(!visible)
            {
                if(refundBanner!=null&&refundBanner.gameObject.activeSelf){refundBanner.gameObject.SetActive(false);dirty=true;}
                return;
            }
            if(!isActiveAndEnabled)return;
            EnsureRefundBanner();
            if(!refundBanner.gameObject.activeSelf){refundBanner.gameObject.SetActive(true);dirty=true;}
            var ads=actions.ReadAdvertisements();
            bool pending=ads.PendingFor(RefundResetUpgradesCommand.AdPlacement);
            bool canAbandon=pending&&ads.Attempt.CanAbandon;
            bool ready=Snapshot.PendingUpgradeId==null&&Snapshot.Upgrades.Any(upgrade=>upgrade.Level>0);
            refundTitle.text=GameLocalization.Text("reset.refund.title");
            refundDescription.text=GameLocalization.Text(pending?"daily.pending":"reset.refund.summary");
            refundPrice.text=canAbandon?GameLocalization.Text("daily.abandon"):RefundResetUpgradesCommand.CrystalPrice.ToString();
            refundAdCaption.text=GameLocalization.Text(pending?"daily.check":
                (actions as INoAdsStorePort)?.OwnsNoAds==true?"daily.claim":"reset.refund.ad");
            refundCrystalIcon.gameObject.SetActive(!canAbandon);
            LowerWindowLayout.Bounds(refundPrice.rectTransform,canAbandon?.04f:.44f,.07f,.96f,.93f);
            refundCrystals.interactable=canAbandon||ready&&!pending&&actions.CrystalBalance>=RefundResetUpgradesCommand.CrystalPrice;
            refundAd.interactable=!actions.AdvertisementBusy&&(pending||ready&&!ads.Pending&&actions.RefundAdAvailable);
        }
        Button RefundButton(string name,float left,float right,float leftInset,float rightInset,
            string iconId,out TMP_Text caption,out Image icon)
        {
            var face=RefundArt(name,refundBanner,catalog.shared.Sprite("owner.gold"));
            LowerWindowLayout.Bounds(face.rectTransform,left,0,right,1);
            face.rectTransform.offsetMin=new Vector2(leftInset,RefundButtonVerticalInset);
            face.rectTransform.offsetMax=new Vector2(-rightInset,-RefundButtonVerticalInset);
            face.raycastTarget=true;
            var button=face.gameObject.AddComponent<Button>();
            button.targetGraphic=face;
            icon=RefundArt("Icon",face.transform,iconId==null?null:catalog.shared.Sprite(iconId));
            icon.type=Image.Type.Simple;icon.preserveAspect=true;
            LowerWindowLayout.Bounds(icon.rectTransform,.08f,.17f,.38f,.83f);
            caption=RefundLabel("Caption",face.transform,44,TextAlignmentOptions.Center,.39f,.07f,.96f,.93f);
            return button;
        }
        static Image RefundArt(string name,Transform parent,Sprite sprite)
        {
            var image=new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent,false);image.sprite=sprite;image.type=Image.Type.Sliced;image.raycastTarget=false;
            return image;
        }
        TMP_Text RefundLabel(string name,Transform parent,float fontSize,TextAlignmentOptions alignment,float left,float bottom,float right,float top)
        {
            var label=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent,false);
            label.font=catalog.shared.bodyFont??catalog.shared.font;
            label.color=catalog.ink;label.alignment=alignment;label.raycastTarget=false;
            label.enableAutoSizing=true;label.fontSizeMin=18;label.fontSizeMax=fontSize;label.fontSize=fontSize;
            label.overflowMode=TextOverflowModes.Truncate;
            LowerWindowLayout.Bounds(label.rectTransform,left,bottom,right,top);
            return label;
        }
        public void Invalidate(){dirty=true;}
        void LateUpdate(){Reflow();}
        public void Reflow()
        {
            var size=((RectTransform)transform).rect.size;
            if(catalog==null||size.x<=0||size.y<=0||!dirty&&(size-lastSize).sqrMagnitude<.01f)return;
            float position=resetPosition?1:scroll.verticalNormalizedPosition;
            dirty=false;lastSize=size;
            float p=catalog.padding,width=size.x-2*p;bool narrow=width<900;
            float plateHeight=LowerWindowLayout.Header(heading,title,catalog.shared,.60f);
            float headerHeight=narrow?plateHeight+106:plateHeight;
            Top(wallet,narrow?p:p+width*.61f,narrow?plateHeight+6:12,narrow?width:width*.39f,narrow?94:Mathf.Min(100,plateHeight-12));
            if(refundBanner!=null&&refundBanner.gameObject.activeSelf)
            {
                Top(refundBanner,p,headerHeight+12,width,RefundHeight);
                headerHeight+=RefundSpace;
            }
            float modeWidth=Mathf.Min(width,440);Top(modes,size.x-p-modeWidth,headerHeight+12,modeWidth,catalog.modeHeight);
            for(int i=0;i<3;i++)Top((RectTransform)modeButtons[i].transform,i*(modeWidth/3),0,modeWidth/3,catalog.modeHeight);
            float footerHeight=narrow?224:catalog.footerHeight;
            Top(footer,p,size.y-p-footerHeight,width,footerHeight);
            Top(rewardPanel,0,0,narrow?width:width*.56f,narrow?106:footerHeight);
            Top((RectTransform)prepare.transform,narrow?0:width*.575f,narrow?118:0,narrow?width:width*.425f,narrow?106:footerHeight);
            float top=headerHeight+catalog.modeHeight+24;
            float viewportHeight=Mathf.Max(40,size.y-p-footerHeight-12-top);
            Top((RectTransform)scroll.transform,p,top,width,viewportHeight);
            Top(scroll.viewport,0,0,width-30,viewportHeight);
            Top((RectTransform)scroll.verticalScrollbar.transform,width-36,0,48,viewportHeight);
            float y=0,rowWidth=width-30;
            foreach(var row in rows)
            {
                if(!row.gameObject.activeSelf)continue;
                float h=row.MeasureHeight(rowWidth);Top((RectTransform)row.transform,0,y,rowWidth,h);row.Arrange(rowWidth,h);y+=h+catalog.spacing;
            }
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(0,y-catalog.spacing));
            scroll.verticalNormalizedPosition=position;resetPosition=false;
        }
        static void Top(RectTransform r,float x,float y,float w,float h)
        {r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
    }
}
