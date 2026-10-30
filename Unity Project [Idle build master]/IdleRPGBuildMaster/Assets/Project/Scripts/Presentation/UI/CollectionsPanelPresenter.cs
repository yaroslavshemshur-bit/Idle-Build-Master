using System;
using System.Collections.Generic;
using System.Globalization;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public interface ICollectionsScreenPort
    {
        CollectionsData ReadCollections();
        CommandResult ClaimCollection(string id,int tier);
        CommandResult ClaimAllCollections();
    }
    public sealed class CollectionsPanelPresenter : MonoBehaviour
    {
        public CollectionsCatalog catalog;
        public CollectionCardView cardPrefab;
        public TMP_Text title,completed,summaryTitle,summary,allBonusesText,claimAllText,footer,empty,detailTitle,detailActionText,backText,sourceText;
        public Button allBonuses,claimAll,back,source,detailAction,clearFilter;
        public Button[] filters;
        public TMP_Text[] filterTexts;
        public ScrollRect scroll,detailScroll;
        public RectTransform listRoot,detailRoot;
        public TMP_Text detailBody;
        public CollectionsData Data {get;private set;}
        public IReadOnlyList<CollectionCardView> Cards=>cards.AsReadOnly();
        public int Filter {get;private set;}
        public event Action<bool> Notification;
        public event Action<string,string> Inspect;
        public event Action<string> SourceRequested;
        readonly List<CollectionCardView> cards=new List<CollectionCardView>();
        readonly float[] positions={1,1,1};
        ICollectionsScreenPort port;
        string detailId;
        bool bonuses,busy;
        float next;
        float lastWidth;
        CollectionClaimGuard allGuard,detailGuard;
        public static string T(string id)=>GameLocalization.Text("collections."+id);
        public static string Percent(double f)=>"+"+((f-1)*100).ToString("0.##",CultureInfo.InvariantCulture)+"%";
        static string Bonus(CollectionBonus b)=>T(b==CollectionBonus.Exp?"bonus.exp":b==CollectionBonus.Vitality?"bonus.vit":"bonus.reset");
        public static string Reward(CollectionDefinition d,int tier)=>Bonus(d.Bonus)+" "+Percent(d.TierFactor(tier))+(d.Id=="C002"&&tier==3?"\n+ "+T("retention.ready"):"");
        public static string TrackReward(CollectionData r)
        {double f=1;for(int i=1;i<=r.Claimed;i++)f*=r.Definition.TierFactor(i);return Bonus(r.Definition.Bonus)+" "+Percent(f)+(r.Definition.Id=="C002"&&r.Claimed>=3?"\n"+T("retention.ready"):"");}
        void Awake()
        {
            allGuard=claimAll.gameObject.AddComponent<CollectionClaimGuard>();
            detailGuard=detailAction.gameObject.AddComponent<CollectionClaimGuard>();
            for(int i=0;i<filters.Length;i++){int f=i;filters[i].onClick.AddListener(()=>SetFilter(f));}
            allBonuses.onClick.AddListener(()=>{bonuses=true;detailId=null;OpenDetail();});
            claimAll.onClick.AddListener(()=>{if(allGuard.Consume())ClaimAll();});back.onClick.AddListener(CloseDetail);
            source.onClick.AddListener(()=>{var row=Find(detailId);if(row==null)return;
                if(row.SourceImplemented&&row.Definition.SourceStageId!=null&&SourceRequested!=null)SourceRequested.Invoke(row.Definition.SourceStageId);
                else Inspect?.Invoke(GameLocalization.Text(detailId),Source(row));});
            detailAction.onClick.AddListener(()=>{var row=Find(detailId);if(row!=null&&detailGuard.Consume())Claim(row.Definition.Id,row.Claimed+1);});
            clearFilter.onClick.AddListener(()=>SetFilter(0));
            if(Data!=null)Render();
        }
        void OnEnable(){GameLocalization.Changed+=Render;next=0;if(Data!=null)Render();}
        void OnDisable(){GameLocalization.Changed-=Render;}
        public void Bind(ICollectionsScreenPort value){port=value;Refresh();}
        void Update(){if(port!=null&&Time.unscaledTime>=next){next=Time.unscaledTime+.2f;Refresh();}}
        void LateUpdate()
        {
            var summaryRect=(RectTransform)summaryTitle.transform.parent;
            summaryRect.anchorMax=new Vector2(.975f,.865f);
            float w=((RectTransform)transform).rect.width;if(Mathf.Abs(lastWidth-w)<1)return;lastWidth=w;bool narrow=w<850;
            footer.rectTransform.anchorMin=new Vector2(.035f,.005f);footer.rectTransform.anchorMax=new Vector2(narrow?.975f:.56f,narrow?.125f:.105f);
            var claim=(RectTransform)claimAll.transform;claim.anchorMin=new Vector2(narrow?.48f:.58f,narrow?.13f:.012f);claim.anchorMax=new Vector2(.975f,narrow?.235f:.10f);
            ((RectTransform)scroll.transform).anchorMin=new Vector2(.025f,narrow?.245f:.115f);
        }
        public void Refresh(){if(port==null)return;SetData(port.ReadCollections());}
        public void SetData(CollectionsData data)
        {
            if(data==null)return;
            bool changed=Data==null||Data.Rows.Count!=data.Rows.Count||Data.Available!=data.Available;
            if(!changed)for(int i=0;i<data.Rows.Count;i++){var a=Data.Rows[i];var b=data.Rows[i];if(a.Counter!=b.Counter||a.Claimed!=b.Claimed||a.HasCopy!=b.HasCopy){changed=true;break;}}
            Data=data;Notification?.Invoke(data.Available>0);if(changed)Render();
        }
        public void SetFilter(int value)
        {positions[Filter]=scroll.verticalNormalizedPosition;Filter=Mathf.Clamp(value,0,2);Render();Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=positions[Filter];}
        CollectionData Find(string id){if(Data!=null)foreach(var r in Data.Rows)if(r.Definition.Id==id)return r;return null;}
        public void Open(string id){if(Find(id)==null)return;detailId=id;bonuses=false;OpenDetail();}
        void OpenDetail(){listRoot.gameObject.SetActive(false);detailRoot.gameObject.SetActive(true);RenderDetail();detailScroll.verticalNormalizedPosition=1;}
        public void CloseDetail(){detailId=null;bonuses=false;detailRoot.gameObject.SetActive(false);listRoot.gameObject.SetActive(true);Render();}
        public void Claim(string id,int tier)
        {if(port==null||busy)return;busy=true;try{var result=port.ClaimCollection(id,tier);if(result.Status==CommandStatus.Rejected)Inspect?.Invoke(T("title"),T("unavailable"));Refresh();}finally{busy=false;Render();}}
        public void ClaimAll()
        {if(port==null||busy||Data==null||Data.Available==0)return;busy=true;try{var result=port.ClaimAllCollections();if(result.Status==CommandStatus.Rejected)Inspect?.Invoke(T("title"),T("unavailable"));Refresh();}finally{busy=false;Render();}}
        void Render()
        {
            if(Data==null)return;
            var claimContext=new List<string>();foreach(var r in Data.Rows)claimContext.Add(r.Definition.Id+":"+r.Claimed+":"+r.Earned);
            allGuard?.Bind(string.Join("|",claimContext));
            title.text=T("title");completed.text=T("completed")+" "+Data.Completed+" / "+Data.Rows.Count;
            summaryTitle.text=T("bonuses");summary.text=Summary(false);allBonusesText.text=T("all.bonuses")+" ›";
            claimAllText.text=T("claim.all")+" · "+Data.Available;claimAll.interactable=Data.Available>0&&!busy;
            footer.text=T("footer");empty.text=T("empty");clearFilter.GetComponentInChildren<TMP_Text>().text=T("filter.clear");
            for(int i=0;i<3;i++){filterTexts[i].text=T("filter."+i);filters[i].image.sprite=catalog.shared.Sprite(i==Filter?"owner.selected":"owner.mode");filterTexts[i].color=i==Filter?Color.white:catalog.shared.ink;}
            int n=0;foreach(var r in Data.Rows)
            {
                if(Filter==1&&r.Definition.Unique||Filter==2&&!r.Definition.Unique)continue;
                CollectionCardView card;
                if(n>=cards.Count){card=Instantiate(cardPrefab,scroll.content);cards.Add(card);card.Inspect+=Open;card.Claim+=Claim;}else card=cards[n];
                card.gameObject.SetActive(true);card.Bind(catalog,r);n++;
            }
            for(int i=n;i<cards.Count;i++)cards[i].gameObject.SetActive(false);
            empty.gameObject.SetActive(n==0);clearFilter.gameObject.SetActive(n==0&&Filter!=0);
            if(detailRoot.gameObject.activeSelf)RenderDetail();
        }
        string Summary(bool full)
        {
            var lines=new List<string>();if(Data.Exp>1)lines.Add(Bonus(CollectionBonus.Exp)+" "+Percent(Data.Exp));
            if(Data.Vitality>1)lines.Add(Bonus(CollectionBonus.Vitality)+" "+Percent(Data.Vitality));
            if(Data.Reset>1)lines.Add(Bonus(CollectionBonus.Reset)+" "+Percent(Data.Reset));
            if(Data.PortableEquip)lines.Add(T(full?"retention.ready":"retention.short"));
            if(lines.Count==0)lines.Add(T("no.bonuses"));
            string text=string.Join(full?"\n\n":"     ·     ",lines);
            if(full)text+="\n\n"+T("bonus.explanation");return text;
        }
        public static string Source(CollectionData row)=>GameLocalization.Text(row.Definition.Id+".source")+"\n\n"+GameLocalization.Text(row.Definition.Id+".rule")+
            (row.SourceImplemented?"":"\n\n"+T("source.future"))+"\n\n"+T("source.safe");
        void RenderDetail()
        {
            backText.text="‹ "+T("back");sourceText.text=T("source");
            source.gameObject.SetActive(!bonuses);detailAction.gameObject.SetActive(!bonuses);
            if(bonuses){detailTitle.text=T("bonuses");detailBody.text=Summary(true);return;}
            var r=Find(detailId);if(r==null){CloseDetail();return;}var d=r.Definition;
            detailGuard?.Bind(d.Id+":"+(r.Claimed+1));
            detailTitle.text=GameLocalization.Text(d.Id);
            string body=GameLocalization.Text(d.Id+".rule")+"\n\n"+T("lifetime")+": "+r.Counter.ToString("N0")+"\n"+T("earned")+": "+r.Earned+"   ·   "+T("claimed")+": "+r.Claimed+"\n\n"+T("received")+": "+TrackReward(r)+"\n\n";
            if(d.Unique)body+=T(r.HasCopy?"copy.yes":"copy.no")+"\n"+GameLocalization.Text(d.Id+".effect")+"\n\n";
            for(int i=1;i<=d.Thresholds.Count;i++)body+=T("tier")+" "+i+"  ·  "+d.Thresholds[i-1].ToString("N0")+"\n"+Reward(d,i)+"\n"+T(i<=r.Claimed?"received":i<=r.Earned?"ready":"later")+"\n\n";
            body+=Source(r)+"\n\n"+T(d.Id=="C003"?"offline.no":"offline.yes")+"\n"+T("footer");
            detailBody.text=body;detailActionText.text=r.Available>0?T("claim")+" · "+T("tier")+" "+(r.Claimed+1):T(r.Complete?"complete":"no.rewards");
            detailAction.interactable=r.Available>0&&!busy;
        }
    }
}
