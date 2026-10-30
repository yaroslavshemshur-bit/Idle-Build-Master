using System;
using System.Collections.Generic;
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
        public event Action<string,string> Inspect;
        public ResetScreenSnapshot Snapshot {get;private set;}
        IResetScreenPort port;
        readonly List<ResetUpgradeRowView> rows=new List<ResetUpgradeRowView>();
        bool dirty=true,resetPosition;
        Vector2 lastSize;
        public void BindPort(IResetScreenPort value)
        {port=value;Snapshot=null;Bind(null);RefreshFromPort();}
        public void RefreshFromPort()
        {
            if(port==null)return;
            var next=port.ReadResetScreen();
            if(next.Context==Snapshot?.Context)return;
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
        {Inspect?.Invoke(GameLocalization.Text(row.Data.NameKey),GameLocalization.Text(row.Data.DescriptionKey)+
            (string.IsNullOrEmpty(row.Data.ConditionKey)?"":"\n"+GameLocalization.Text(row.Data.ConditionKey)));}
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
            prepare.interactable=Data?.CanPrepare==true&&PrepareRequested!=null;dirty=true;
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
