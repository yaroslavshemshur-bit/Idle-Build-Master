using System;
using System.Collections.Generic;
using System.Linq;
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
        public ScrollRect bonusScroll;
        public RectTransform bonusContent,detailHeader,detailBonuses,detailTiers;
        public CollectionBonusView bonusPrefab;
        public CollectionTierView tierPrefab;
        public Image detailIcon,footerInfo;
        public TMP_Text detailDescription,detailCounters,detailProgressText,detailReceivedTitle,detailTierTitle,detailNotes,bonusSubtitle,bonusEmpty;
        public CollectionProgressView detailProgress;
        public CollectionsData Data {get;private set;}
        public IReadOnlyList<CollectionCardView> Cards=>cards.AsReadOnly();
        public int Filter {get;private set;}
        public event Action<bool> Notification;
        public event Action<string,string> Inspect;
        public event Action<string> SourceRequested;
        readonly List<TMP_Text> sectionHeaders=new List<TMP_Text>();
        readonly List<CollectionCardView> cards=new List<CollectionCardView>();
        readonly List<CollectionBonusView> bonusViews=new List<CollectionBonusView>(),detailBonusViews=new List<CollectionBonusView>();
        readonly List<CollectionTierView> tierViews=new List<CollectionTierView>();
        readonly float[] positions={1,1,1};
        ICollectionsScreenPort port;
        string detailId;
        bool bonuses,busy;
        float next;
        Vector2 lastSize;
        CollectionClaimGuard allGuard,detailGuard;
        public static string T(string id)=>GameLocalization.Text("collections."+id);
        public static string Percent(double f)=>"+"+((f-1)*100).ToString("0.#",UiNumber.Culture(GameLocalization.Language))+"%";
        static string Bonus(CollectionBonus b)=>GameLocalization.Text("collections.bonus."+b.ToString().ToLowerInvariant());
        public static string ProgressText(CollectionData row,int tier)
        {
            string Count(long value,long goal)=>Math.Min(value,goal).ToString("N0",UiNumber.Culture(GameLocalization.Language))+" / "+goal.ToString("N0",UiNumber.Culture(GameLocalization.Language));
            string value=Count(row.Counter,row.Definition.ThresholdAt(tier));
            if(row.Definition.SecondaryThresholds!=null)value+=" · "+Count(row.SecondaryCounter,row.Definition.SecondaryThresholds[tier-1]);
            return value;
        }
        public static string RewardValue(CollectionDefinition d,int tier)
        {var reward=d.RewardAt(tier);
            if(reward.Bonus==CollectionBonus.Egg)return PetsPopups.EggName(reward.Egg);
            if(reward.Bonus==CollectionBonus.Crystals)return reward.Crystals+" ♦";
            if(reward.Bonus==CollectionBonus.PowerUnlock)return GameLocalization.Text("N31");
            if(reward.Bonus==CollectionBonus.CarrySlot)return GameLocalization.Text("C025.slot");
            return reward.Bonus==CollectionBonus.PortableEquip?T("retention.label"):Bonus(reward.Bonus)+" "+Percent(reward.Factor);}
        public static string Reward(CollectionDefinition d,int tier)=>RewardValue(d,tier);
        public static string TrackValue(CollectionData r)
        {
            if (r.Definition.Id == CollectionRules.BossEggTrackId && r.Claimed > 0)
                return string.Join(" · ", Enumerable.Range(1, r.Claimed)
                    .Select(i => r.Definition.RewardAt(i).Egg).GroupBy(egg => egg)
                    .Select(group => PetsPopups.EggName(group.Key) + " ×" + group.Count()));
            var parts=new List<string>();long crystals=0;
            foreach(CollectionBonus bonus in Enum.GetValues(typeof(CollectionBonus)))
            {double factor=TrackFactor(r,bonus);if(factor>1)parts.Add(Bonus(bonus)+" "+Percent(factor));}
            for(int i=0;i<r.Claimed;i++)crystals+=r.Definition.RewardAt(i+1).Crystals;
            if(crystals>0)parts.Add(crystals+" ♦");
            if(r.Definition.Id=="P4"&&r.Claimed>0)parts.Add(GameLocalization.Text("N31"));
            if(r.Definition.Id==CollectionRules.SpendingId&&r.Complete)parts.Add(GameLocalization.Text("C025.slot"));
            return parts.Count>0?string.Join(" · ",parts):T("no.bonuses");
        }
        static double TrackFactor(CollectionData row,CollectionBonus bonus)
        {double factor=1;for(int i=0;i<row.Claimed;i++)if(row.Definition.RewardAt(i+1).Bonus==bonus)factor+=row.Definition.RewardAt(i+1).Factor-1;return factor;}
        static bool TrackUnlock(CollectionData row)
        {for(int i=0;i<row.Claimed;i++)if(row.Definition.RewardAt(i+1).Bonus==CollectionBonus.PortableEquip)return true;return false;}
        public static string TrackReward(CollectionData r)
        {return TrackValue(r)+(TrackUnlock(r)?"\n"+T("retention.ready"):"");}
        void Awake()
        {
            allGuard=claimAll.gameObject.AddComponent<CollectionClaimGuard>();
            detailGuard=detailAction.gameObject.AddComponent<CollectionClaimGuard>();
            for(int i=0;i<filters.Length;i++){int f=i;filters[i].onClick.AddListener(()=>SetFilter(f));}
            allBonuses.onClick.AddListener(()=>{bonuses=true;detailId=null;OpenDetail();});
            claimAll.onClick.AddListener(()=>{if(allGuard.Consume())ClaimAll();});back.onClick.AddListener(CloseDetail);
            source.onClick.AddListener(()=>{var row=Find(detailId);if(row==null)return;
                if(!row.Definition.Unique&&row.SourceImplemented&&row.Definition.SourceStageId!=null&&SourceRequested!=null)SourceRequested.Invoke(row.Definition.SourceStageId);
                else Inspect?.Invoke(GameLocalization.Text(detailId),Source(row));});
            detailAction.onClick.AddListener(()=>{var row=Find(detailId);if(row!=null&&detailGuard.Consume())Claim(row.Definition.Id,row.Claimed+1);});
            clearFilter.onClick.AddListener(()=>SetFilter(0));
            if(Data!=null)Render();
        }
        void OnEnable(){detailId=null;bonuses=false;Filter=0;if(detailRoot!=null)detailRoot.gameObject.SetActive(false);if(listRoot!=null)listRoot.gameObject.SetActive(true);GameLocalization.Changed+=Render;next=0;if(Data!=null)Render();}
        void OnDisable(){GameLocalization.Changed-=Render;}
        public void Bind(ICollectionsScreenPort value){port=value;Refresh();}
        void Update(){if(port!=null&&Time.unscaledTime>=next){next=Time.unscaledTime+.2f;Refresh();}}
        void LateUpdate()
        {
            var size=((RectTransform)transform).rect.size;if((size-lastSize).sqrMagnitude<.01f)return;
            lastSize=size;Layout();if(Data!=null&&detailRoot.gameObject.activeSelf)RenderDetail();
        }
        public void Refresh(){if(port==null)return;SetData(port.ReadCollections());}
        public void SetData(CollectionsData data)
        {
            if(data==null)return;
            bool changed=Data==null||Data.Rows.Count!=data.Rows.Count||Data.Available!=data.Available;
            if(!changed)for(int i=0;i<data.Rows.Count;i++){var a=Data.Rows[i];var b=data.Rows[i];if(a.Counter!=b.Counter||a.SecondaryCounter!=b.SecondaryCounter||a.Earned!=b.Earned||a.Claimed!=b.Claimed||a.HasCopy!=b.HasCopy){changed=true;break;}}
            Data=data;Notification?.Invoke(data.Available>0);if(changed)Render();
        }
        public void SetFilter(int value)
        {Filter=0;Render();}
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
            summaryTitle.text=T("bonus.title");summary.text=Summary(false);allBonusesText.text=T("all.bonuses")+" ›";
            RenderBonuses(bonusContent,bonusViews,Data.Exp,Data.Vitality,Data.Reset,Data.PortableEquip,Find(CollectionRules.SpendingId)?.Complete==true);
            claimAllText.text=T("claim.all")+" · "+Data.Available;claimAll.interactable=Data.Available>0&&!busy;
            footer.text=T("footer");empty.text=T("empty");clearFilter.GetComponentInChildren<TMP_Text>().text=T("filter.clear");
            for(int i=0;i<3;i++){filterTexts[i].text=T("review.filter."+i);filters[i].image.sprite=i==Filter?catalog.selected:catalog.normal;filterTexts[i].color=i==Filter?Color.white:catalog.shared.ink;}
            int n=0,h=0;string section=null;foreach(var r in Data.Rows)
            {

                if(section!=r.Definition.Section)
                {
                    section=r.Definition.Section;
                    if(h==sectionHeaders.Count)
                    {
                        var header=Instantiate(title,scroll.content);header.raycastTarget=false;
                        var layout=header.GetComponent<LayoutElement>()??header.gameObject.AddComponent<LayoutElement>();layout.preferredHeight=70;
                        header.fontSize=32;header.enableAutoSizing=true;header.fontSizeMin=20;header.fontSizeMax=32;header.color=catalog.shared.ink;
                        sectionHeaders.Add(header);
                    }
                    var label=sectionHeaders[h++];label.gameObject.SetActive(true);label.text=T("section."+section);label.transform.SetAsLastSibling();
                }
                CollectionCardView card;
                if(n>=cards.Count){card=Instantiate(cardPrefab,scroll.content);cards.Add(card);card.Inspect+=Open;card.Claim+=Claim;}else card=cards[n];
                card.gameObject.SetActive(true);card.transform.SetAsLastSibling();card.Bind(catalog,r);n++;
            }
            for(int i=n;i<cards.Count;i++)cards[i].gameObject.SetActive(false);
            for(int i=h;i<sectionHeaders.Count;i++)sectionHeaders[i].gameObject.SetActive(false);
            empty.gameObject.SetActive(n==0);clearFilter.gameObject.SetActive(n==0&&Filter!=0);
            Layout();if(detailRoot.gameObject.activeSelf)RenderDetail();
        }
        string Summary(bool full)
        {
            var lines=new List<string>();if(Data.Exp>1)lines.Add(Bonus(CollectionBonus.Exp)+" "+Percent(Data.Exp));
            if(Data.Vitality>1)lines.Add(Bonus(CollectionBonus.Vitality)+" "+Percent(Data.Vitality));
            if(Data.Reset>1)lines.Add(Bonus(CollectionBonus.Reset)+" "+Percent(Data.Reset));
            foreach(var pair in Data.Factors)if(pair.Key!=CollectionBonus.Exp&&pair.Key!=CollectionBonus.Vitality&&pair.Key!=CollectionBonus.Reset&&pair.Value>1)lines.Add(Bonus(pair.Key)+" "+Percent(pair.Value));
            if(Data.PortableEquip)lines.Add(T(full?"retention.ready":"retention.short"));
            if(Find(CollectionRules.SpendingId)?.Complete==true)lines.Add(GameLocalization.Text("C025.slot"));
            if(lines.Count==0)lines.Add(T("no.bonuses"));
            string text=string.Join(full?"\n\n":"     ·     ",lines);
            if(full)text+="\n\n"+T("bonus.explanation");return text;
        }
        void RenderBonuses(RectTransform parent,List<CollectionBonusView> views,double exp,double vit,double reset,bool portable,bool extraSlot=false,long crystals=0)
        {
            int n=0;
            void Add(Sprite sprite,string text)
            {
                if(n==views.Count)views.Add(Instantiate(bonusPrefab,parent));
                var view=views[n++];view.gameObject.SetActive(true);view.Bind(sprite,text);
            }
            if(exp>1)Add(catalog.exp,Bonus(CollectionBonus.Exp)+" "+Percent(exp));
            if(vit>1)Add(catalog.vit,Bonus(CollectionBonus.Vitality)+" "+Percent(vit));
            if(reset>1)Add(catalog.reset,Bonus(CollectionBonus.Reset)+" "+Percent(reset));
            foreach(CollectionBonus kind in Enum.GetValues(typeof(CollectionBonus)))
                if(kind!=CollectionBonus.Exp&&kind!=CollectionBonus.Vitality&&kind!=CollectionBonus.Reset)
                {
                    double factor=1;
                    if(parent==bonusContent)Data.Factors.TryGetValue(kind,out factor);
                    else {var row=Find(detailId);if(row!=null)factor=TrackFactor(row,kind);}
                    if(factor>1)Add(catalog.BonusIcon(kind),Bonus(kind)+" "+Percent(factor));
                }
            if(portable)Add(catalog.portable,T("retention.label"));
            if(extraSlot)Add(catalog.portable,GameLocalization.Text("C025.slot"));
            if(crystals>0)Add(catalog.BonusIcon(CollectionBonus.Crystals),crystals+" ♦");
            for(int i=n;i<views.Count;i++)views[i].gameObject.SetActive(false);
            if(parent==bonusContent){bonusEmpty.text=T("no.bonuses");bonusEmpty.gameObject.SetActive(n==0);bonusSubtitle.text=T("bonus.subtitle");}
        }
        void Layout()
        {
            var size=((RectTransform)transform).rect.size;if(size.x<=0||size.y<=0)return;
            float w=size.x,p=30,header=size.y*LowerWindowLayout.LargeHeaderFraction;
            float summaryTop=header+12,summaryHeight=212,filterTop=summaryTop+summaryHeight+14;
            Top((RectTransform)summaryTitle.transform.parent,p,summaryTop,w-2*p,summaryHeight);
            filters[0].transform.parent.gameObject.SetActive(false);
            float footerH=w<850?158:140,listTop=filterTop;
            Top((RectTransform)scroll.transform,p,listTop,w-2*p,Mathf.Max(40,size.y-listTop-footerH-12));
            Top(footerInfo.rectTransform,p,size.y-footerH+(footerH-44)/2,42,42);
            Top(footer.rectTransform,p+56,size.y-footerH,w*.53f-56,footerH-12);
            Top((RectTransform)claimAll.transform,w*.58f,size.y-footerH+8,w*.395f,footerH-24);
            Top((RectTransform)detailScroll.transform,p,header+14,w-2*p,Mathf.Max(40,size.y-header-128));
            Top((RectTransform)source.transform,p,size.y-96,(w-3*p)*.48f,78);
            Top((RectTransform)detailAction.transform,w*.51f,size.y-96,w*.465f,78);
        }
        static void Top(RectTransform r,float x,float y,float w,float h){r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);}
        public static string ShortSource(CollectionDefinition track)
        {
            if(track.Section!=null)return T("section."+track.Section);
            if(track.Unique)return GameLocalization.Text("equipment.unique.locations");
            if(track.Id==CollectionRules.SpendingId)return GameLocalization.Text("r03.source.shop");
            if(track.SourceStageId==null)return GameLocalization.Text(track.Id=="C012"?"tab.2":"tab.1");
            string location=GameLocalization.Text(track.SourceStageId.Split('.')[0]);
            if(track.Id=="C003")return location+" · "+GameLocalization.Text("boss");
            if(track.Id=="C002")return location+" · "+GameLocalization.Text("stage")+" 8";
            if(track.Unique||track.Id=="C001"){
                string range=track.Unique?(track.SourceStageId.EndsWith("06",StringComparison.Ordinal)?"6–10":"1–5"):"1–10";
                return location+" · "+GameLocalization.Text("world.stages")+" "+range;
            }
            return location;
        }
        public static string Source(CollectionData row)=>(row.Definition.Unique?GameLocalization.Text("equipment.unique.source"):GameLocalization.Text(row.Definition.Id+".source"))+"\n\n"+GameLocalization.Text(row.Definition.Id+".rule")+
            (row.SourceImplemented?"":"\n\n"+T("source.future"))+"\n\n"+T("source.safe");
        void RenderDetail()
        {
            backText.text="‹ "+T("back");sourceText.text=T("source");
            source.gameObject.SetActive(!bonuses);detailAction.gameObject.SetActive(!bonuses);
            detailHeader.gameObject.SetActive(!bonuses);detailTiers.gameObject.SetActive(!bonuses);detailTierTitle.gameObject.SetActive(!bonuses);detailNotes.gameObject.SetActive(false);detailBody.gameObject.SetActive(bonuses);
            if(bonuses){detailTitle.text=T("bonuses");detailBody.text=Summary(true);return;}
            var r=Find(detailId);if(r==null){CloseDetail();return;}var d=r.Definition;
            detailGuard?.Bind(d.Id+":"+(r.Claimed+1));
            detailTitle.text=GameLocalization.Text(d.Id);
            string body=GameLocalization.Text(d.Id+".rule")+"\n\n"+T("lifetime")+": "+r.Counter.ToString("N0",UiNumber.Culture(GameLocalization.Language))+"\n"+T("earned")+": "+r.Earned+"   ·   "+T("claimed")+": "+r.Claimed+"\n\n"+T("received")+": "+TrackReward(r)+"\n\n";
            if(d.Unique)body+=T(r.HasCopy?"copy.yes":"copy.no")+"\n"+GameLocalization.Text(d.Id+".effect")+"\n\n";
            for(int i=1;i<=d.Thresholds.Count;i++)body+=T("tier")+" "+i+"  ·  "+d.Thresholds[i-1].ToString("N0",UiNumber.Culture(GameLocalization.Language))+"\n"+Reward(d,i)+"\n"+T(i<=r.Claimed?"received":i<=r.Earned?"ready":"later")+"\n\n";
            body+=Source(r)+"\n\n"+T(d.Offline?"offline.yes":"offline.no")+"\n"+T("footer");
            detailBody.text=body;detailActionText.text=r.Available>0?T("claim")+" · "+T("tier")+" "+(r.Claimed+1):T(r.Complete?"complete":"no.rewards");
            detailAction.interactable=r.Available>0&&!busy;
            detailIcon.sprite=catalog.DisplayIcon(d.Id);detailIcon.color=d.Unique&&r.Earned==0?new Color(.38f,.38f,.38f):Color.white;
            detailDescription.text=GameLocalization.Text(d.Id+".rule")+(!r.SourceImplemented?"\n"+T("source.unavailable"):"");
            detailCounters.text=d.Unique?T(r.Earned==0?"notfound":r.Complete?"received":"found"):T("tier")+" "+Math.Min(r.Claimed,d.Thresholds.Count)+" / "+d.Thresholds.Count+(d.Repeats&&r.Claimed>=d.Thresholds.Count?" · "+GameLocalization.Text("location-09")+" "+(r.Claimed-d.Thresholds.Count):"");
            if(d.Unique)detailCounters.text+="\n"+T(r.HasCopy?"copy.yes":"copy.no");
            int tier=r.Available>0?r.Claimed+1:(d.Repeats?r.Earned+1:Math.Min(r.Earned+1,d.Thresholds.Count));long threshold=d.ThresholdAt(tier);
            detailProgress.Set((float)r.Progress(tier),r.Available>0?catalog.progressGreen:catalog.progressBlue);
            detailProgress.gameObject.SetActive(!d.Unique&&!r.Complete);
            detailProgressText.text=r.Complete?T("complete"):ProgressText(r,tier);
            double exp=TrackFactor(r,CollectionBonus.Exp),vit=TrackFactor(r,CollectionBonus.Vitality),reset=TrackFactor(r,CollectionBonus.Reset);
            // One-time finds have no useful tier ladder. Show their reward once,
            // clearly labelled as a preview until it is claimed.
            if(d.Unique&&r.Claimed==0){var preview=d.Rewards[0];if(preview.Bonus==CollectionBonus.Exp)exp=preview.Factor;else if(preview.Bonus==CollectionBonus.Vitality)vit=preview.Factor;else if(preview.Bonus==CollectionBonus.Reset)reset=preview.Factor;}
            long crystals=0;
            for(int i=0;i<r.Claimed;i++)crystals+=d.RewardAt(i+1).Crystals;
            RenderBonuses(detailBonuses,detailBonusViews,exp,vit,reset,TrackUnlock(r),d.Id==CollectionRules.SpendingId&&r.Complete,crystals);
            detailReceivedTitle.text=T(r.Claimed>0?"bonus.received":d.Unique?"reward.short":"no.bonuses");detailTierTitle.text=T("tiers.title");
            detailTiers.gameObject.SetActive(!d.Unique);detailTierTitle.gameObject.SetActive(!d.Unique);
            detailNotes.text=Source(r)+"\n\n"+T(d.Offline?"offline.yes":"offline.no")+"\n"+T("footer");
            float width=Mathf.Max(100,detailScroll.viewport.rect.width-32),left=width-204;
            float descH=Mathf.Max(160,detailDescription.GetPreferredValues(detailDescription.text,left,0).y);
            float counterH=detailCounters.GetPreferredValues(detailCounters.text,width-32,0).y;
            Top((RectTransform)detailIcon.transform.parent,16,16,160,160);Top(detailDescription.rectTransform,198,16,left,descH);
            Top(detailCounters.rectTransform,16,descH+36,width-32,counterH);
            float y=descH+counterH+48;Top((RectTransform)detailProgress.transform,16,y,width-32,44);if(detailProgress.gameObject.activeSelf)y+=66;
            Top(detailReceivedTitle.rectTransform,16,y,width-32,48);y+=60;
            float bx=0,by=0;
            foreach(var bonus in detailBonusViews)if(bonus.gameObject.activeSelf){float bw=Mathf.Min(width-32,bonus.layout.preferredWidth);if(bx>0&&bx+bw>width-32){bx=0;by+=116;}Top((RectTransform)bonus.transform,bx,by,bw,104);bx+=bw+14;}
            float bonusH=bx>0?by+104:0;Top(detailBonuses,16,y,width-32,bonusH);
            detailHeader.GetComponent<LayoutElement>().preferredHeight=y+bonusH+18;
            for(int i=0;i<d.Thresholds.Count;i++)
            {
                if(i==tierViews.Count)tierViews.Add(Instantiate(tierPrefab,detailTiers));
                var view=tierViews[i];view.gameObject.SetActive(true);view.Bind((d.Id==CollectionRules.SpendingId?GameLocalization.Text(d.Id+"."+(i+1)):T("tier")+" "+(i+1))+" · "+T("goal")+" "+(d.SecondaryThresholds==null?d.Thresholds[i].ToString("N0",UiNumber.Culture(GameLocalization.Language)):d.Thresholds[i]+" + "+d.SecondaryThresholds[i]),Reward(d,i+1),T(i<r.Claimed?"claimed.short":i<r.Earned?"ready.short":"later.short"),i<r.Claimed,width);
            }
            int shown=d.Thresholds.Count;
            if(d.Repeats)
            {
                if(shown==tierViews.Count)tierViews.Add(Instantiate(tierPrefab,detailTiers));
                int next=Math.Max(11,r.Claimed+1);var view=tierViews[shown++];view.gameObject.SetActive(true);
                view.Bind(GameLocalization.Text("location-09")+" · e-"+d.ThresholdAt(next),Reward(d,next),T(next<=r.Earned?"ready.short":"later.short"),false,width);
            }
            for(int i=shown;i<tierViews.Count;i++)tierViews[i].gameObject.SetActive(false);
        }
    }
}
