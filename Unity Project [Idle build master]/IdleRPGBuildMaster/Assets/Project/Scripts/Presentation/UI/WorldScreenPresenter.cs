using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public interface IWorldScreenPort
    {
        WorldScreenData ReadWorld();
        CommandResult FarmWorld(string run,string current,string stage);
    }
    [Serializable] public sealed class WorldViewState
    {
        public string run,location,stage;public bool open,stages;
        public float locationsScroll=1,stagesScroll=1,detailsScroll=1;
        public int returnTab;public bool returnSwap;
    }
    public sealed class WorldScreenPresenter:MonoBehaviour
    {
        public WorldScreenCatalog catalog;
        public GameObject locationsPage,stagesPage;
        public TMP_Text title,subtitle,summary,accessibleSummary,detailsTitle,enemiesTitle,findsTitle,message,farmText,previewNote;
        public ScrollRect locationsScroll,stagesScroll,detailsScroll;
        public RectTransform enemiesRoot,findsRoot;
        public WorldRowView locationPrefab,stagePrefab;
        public WorldDetailIcon iconPrefab;
        public Button back,close,farm;
        public ResetPurchaseGuard farmGuard;
        public IReadOnlyList<WorldRowView> LocationRows=>locations;
        public IReadOnlyList<WorldRowView> StageRows=>stages;
        public WorldScreenData Data{get;private set;}
        public string SelectedStageId{get;private set;}
        public string LocationId{get;private set;}
        public event Action CloseRequested,Committed;
        readonly List<WorldRowView> locations=new List<WorldRowView>(),stages=new List<WorldRowView>();
        readonly List<WorldDetailIcon> enemyIcons=new List<WorldDetailIcon>();
        IWorldScreenPort port;string fingerprint,error;float next,locationPosition=1;bool busy;
        LayoutElement stageListLayout,selectedDetailsLayout;
        public static string T(string key)=>GameLocalization.Text("world."+key);
        static float Position(float x)=>float.IsNaN(x)||float.IsInfinity(x)?1:Mathf.Clamp01(x);
        public static string StageName(WorldStageData s)=>s==null?"":s.Id.StartsWith("location-09.endless@")?"e-"+s.Number:s.Boss?GameLocalization.Text("boss"):GameLocalization.Text("stage")+" "+s.Number;
        void Awake()
        {
            stageListLayout=stagesScroll.GetComponent<LayoutElement>();
            selectedDetailsLayout=detailsTitle.GetComponentInParent<LayoutElement>(true);
            // Approved November 7 layout: enemies use both former columns; reward facts below.
            void Bounds(RectTransform r,float x,float y,float x1,float y1)
            {r.anchorMin=new Vector2(x,y);r.anchorMax=new Vector2(x1,y1);r.offsetMin=r.offsetMax=Vector2.zero;}
            Bounds(enemiesTitle.rectTransform,.03f,.74f,.97f,.83f);
            Bounds(enemiesRoot,.03f,.44f,.97f,.73f);
            Bounds(findsTitle.rectTransform,.04f,.27f,.96f,.43f);
            findsTitle.font=catalog.shared.bodyFont??catalog.shared.font;findsTitle.fontSize=32;
            findsTitle.alignment=TextAlignmentOptions.Center;findsTitle.overflowMode=TextOverflowModes.Overflow;
            findsRoot.gameObject.SetActive(false);
            var divider=detailsTitle.transform.parent.Find("Divider");if(divider!=null)divider.gameObject.SetActive(false);
            Bounds((RectTransform)farm.transform,.025f,.095f,.975f,.25f);
            summary.fontSize=36;
            if(accessibleSummary!=null)accessibleSummary.fontSize=36;
            previewNote.fontSize=33;
            message.fontSize=32;
            close.onClick.AddListener(()=>CloseRequested?.Invoke());back.onClick.AddListener(Back);
            farm.onClick.AddListener(()=>{if(farmGuard.Consume())Farm();else{error="StaleWorldTarget";RenderDetails();}});
        }
        void OnEnable(){GameLocalization.Changed+=Language;next=0;Refresh();}
        void OnDisable(){GameLocalization.Changed-=Language;}
        void Language(){fingerprint=null;Refresh();}
        void Update(){if(Time.unscaledTime>=next){next=Time.unscaledTime+catalog.refreshSeconds;Refresh();}}
        void LateUpdate()
        {
            if(!stagesPage.activeSelf||stageListLayout==null||selectedDetailsLayout==null)return;
            // Keep the selected stage and its action visible under the scrolling list.
            float height=Mathf.Max(300,detailsScroll.viewport.rect.height-selectedDetailsLayout.preferredHeight-94);
            if(Mathf.Abs(stageListLayout.preferredHeight-height)>1)stageListLayout.preferredHeight=height;
        }
        public void BindPort(IWorldScreenPort value){port=value;fingerprint=null;Refresh();}
        public void Refresh()
        {
            if(port==null)return;var data=port.ReadWorld();if(data==null)return;
            if(Data!=null&&Data.RunId!=data.RunId)
            {SelectedStageId=null;LocationId=null;locationPosition=1;locationsScroll.verticalNormalizedPosition=1;stagesScroll.verticalNormalizedPosition=1;detailsScroll.verticalNormalizedPosition=1;ShowLocations();}
            Data=data;
            if(LocationId!=null&&!data.Locations.Any(x=>x.Id==LocationId)){LocationId=null;SelectedStageId=null;ShowLocations();}
            var selected=FindStage(SelectedStageId);if(selected==null&&LocationId!=null)SelectedStageId=FindLocation()?.Stages.FirstOrDefault()?.Id;
            string key=data.RunId+"|"+data.CurrentStageId+"|"+data.MandatoryChoice+"|"+data.AutoPush+"|"+GameLocalization.Language+"|"+
                string.Join(";",data.Locations.SelectMany(x=>x.Stages).Select(s=>s.Id+":"+s.Completed+":"+s.Accessible+":"+s.Clears+":"+s.MinItemLevel+":"+s.MaxItemLevel+":"+s.MinBattleExp+":"+s.MaxBattleExp));
            if(key==fingerprint)return;fingerprint=key;Render();
        }
        WorldLocationData FindLocation()=>Data?.Locations.FirstOrDefault(x=>x.Id==LocationId);
        WorldStageData FindStage(string id)=>Data?.Locations.SelectMany(x=>x.Stages).FirstOrDefault(x=>x.Id==id);
        public bool OpenSource(string stage)
        {Refresh();var row=FindStage(stage);if(row==null)return false;OpenLocation(row.LocationId);SelectStage(stage);return true;}
        public void OpenCurrent()
        {
            Refresh();
            var current=FindStage(Data?.CurrentStageId);
            if(current==null)return;
            SelectedStageId=current.Id;
            OpenLocation(current.LocationId);
        }
        public void OpenLocation(string id)
        {
            var location=Data?.Locations.FirstOrDefault(x=>x.Id==id);if(location==null)return;
            if(locationsPage.activeSelf)locationPosition=locationsScroll.verticalNormalizedPosition;
            bool changed=LocationId!=id;LocationId=id;error=null;
            if(changed||!location.Stages.Any(s=>s.Id==SelectedStageId))SelectedStageId=location.Stages.FirstOrDefault(s=>s.Current)?.Id??location.Stages[0].Id;
            locationsPage.SetActive(false);stagesPage.SetActive(true);back.gameObject.SetActive(true);Render();
            if(changed){Canvas.ForceUpdateCanvases();stagesScroll.verticalNormalizedPosition=1;detailsScroll.verticalNormalizedPosition=1;}
        }
        public void SelectStage(string id)
        {if(!FindLocation().Stages.Any(x=>x.Id==id))return;SelectedStageId=id;error=null;RenderStages();RenderDetails();}
        public void Back(){ShowLocations();Render();Canvas.ForceUpdateCanvases();locationsScroll.verticalNormalizedPosition=locationPosition;}
        void ShowLocations(){locationsPage.SetActive(true);stagesPage.SetActive(false);back.gameObject.SetActive(false);}
        public void Farm()
        {
            if(port==null||busy||Data==null)return;var stage=FindStage(SelectedStageId);if(stage==null)return;
            busy=true;
            try
            {
                var result=port.FarmWorld(Data.RunId,Data.CurrentStageId,stage.Id);
                error=result.Status==CommandStatus.Applied?null:result.Reason;
                Refresh();if(result.Status==CommandStatus.Applied)Committed?.Invoke();
            }
            finally{busy=false;RenderDetails();}
        }
        WorldRowView Row(List<WorldRowView> pool,int i,WorldRowView prefab,Transform parent,Action<string> callback)
        {if(i==pool.Count){var row=Instantiate(prefab,parent);row.Clicked+=callback;pool.Add(row);}pool[i].gameObject.SetActive(true);return pool[i];}
        void Render()
        {
            if(Data==null)return;bool nested=stagesPage.activeSelf;var location=FindLocation();
            title.text=GameLocalization.Text("world");subtitle.text=nested&&location!=null?LocationName(location):T("locations");
            previewNote.text=T("preview");farmText.text=T("farm");
            int i=0;foreach(var l in Data.Locations)
            {
                var row=Row(locations,i++,locationPrefab,locationsScroll.content,OpenLocation);row.Bind(l.Id,Data.RunId);
                row.title.text=LocationName(l);row.SetThumbnail(catalog.LocationThumbnail(l.Id));
                row.description.text=l.Accessible?T("stages")+" "+UiNumber.Format(IBM.Domain.GameNumber.FromInt64(l.Completed))+" / "+UiNumber.Format(IBM.Domain.GameNumber.FromInt64(l.Total)):
                    l.Number>1?string.Format(T("boss.gate"),l.Number-1):Reason(l.Stages[0]);
                row.status.text=l.BossDefeated?T("boss.defeated"):l.Current?"":l.Accessible?T("location.available"):T("location.locked");
                row.status.color=l.BossDefeated?catalog.completed:catalog.shared.ink;
                if(row.statusBadge!=null)row.statusBadge.SetActive(l.Current);
                if(row.badgeText!=null)row.badgeText.text=T("here");
                if(row.completedMark!=null)row.completedMark.SetActive(l.BossDefeated&&!l.Current);
                if(row.progressTrack!=null)row.progressTrack.SetActive(l.Accessible);
                row.marker.gameObject.SetActive(!l.Accessible);row.marker.sprite=catalog.Sprite("world.lock");
                row.actionText.text=T("stages");row.progress.fillAmount=l.Total==0?0:(float)l.Completed/l.Total;
                row.progress.type=Image.Type.Sliced;var fill=(RectTransform)row.progress.transform;
                fill.anchorMin=Vector2.zero;fill.anchorMax=new Vector2(row.progress.fillAmount,1);fill.offsetMin=Vector2.one*5;fill.offsetMax=-Vector2.one*5;row.progress.gameObject.SetActive(row.progress.fillAmount>0);
                if(row.normalAction!=null)row.action.image.sprite=l.Accessible?row.normalAction:row.lockedAction;
                // Closed locations remain browseable, as before R08; only farming is gated.
                row.action.interactable=true;row.background.color=Color.white;
                row.illustration.color=l.Accessible?Color.white:Color.Lerp(catalog.locked,Color.black,.35f);
                if(row.progressBlue!=null)row.progress.sprite=l.BossDefeated?row.progressGreen:row.progressBlue;
                SetLocationGeometry(row,l);
                row.SizeLocationTitle();
            }
            for(;i<locations.Count;i++)locations[i].gameObject.SetActive(false);
            if(nested){RenderStages();RenderDetails();}
        }
        void RenderStages()
        {
            var l=FindLocation();if(l==null)return;
            var current=Data.Locations.SelectMany(x=>x.Stages).FirstOrDefault(x=>x.Current);
            string access=T("open")+" "+l.Stages.Count(x=>!x.Boss&&(x.Accessible||x.Completed))+" / "+l.Total;
            summary.text=T("now")+" "+StageName(current)+(accessibleSummary==null?"   ·   "+access:"");
            if(accessibleSummary!=null)accessibleSummary.text=access;
            int i=0;foreach(var s in l.Stages)
            {
                var row=Row(stages,i++,stagePrefab,stagesScroll.content,SelectStage);row.Bind(s.Id,Data.RunId+"|"+LocationId);
                row.title.fontSize=44;
                row.description.fontSize=34;
                row.status.fontSize=34;
                row.title.text=StageName(s);row.status.text=s.Current?"":s.Completed?T("completed"):s.Accessible?T("available"):T("locked");
                row.status.color=s.Completed?catalog.completed:catalog.shared.ink;
                if(row.statusBadge!=null)row.statusBadge.SetActive(s.Current);
                if(row.badgeText!=null)row.badgeText.text=T(Data.AutoPush||s.Boss||!s.Accessible?"here":"farming");
                if(row.completedMark!=null)row.completedMark.SetActive(s.Completed&&!s.Current);
                if(row.currentMarker!=null)row.currentMarker.gameObject.SetActive(s.Current);
                row.description.text=s.Boss?s.Completed?T("boss.defeated"):T("boss.once"):s.Clears+" / "+s.Required+" "+GameLocalization.Text("battles");
                row.SetThumbnail(catalog.StageThumbnail(s.LocationId));
                row.marker.gameObject.SetActive(!s.Accessible&&!s.Completed||s.Boss);row.marker.sprite=catalog.Sprite(!s.Accessible&&!s.Completed?"world.lock":"hud.boss");
                row.background.color=s.Id==SelectedStageId?Color.Lerp(Color.white,catalog.selected,.4f):s.Current?catalog.current:s.Boss?catalog.boss:s.Accessible||s.Completed?catalog.available:catalog.locked;
                row.selection.gameObject.SetActive(s.Id==SelectedStageId);row.selection.color=catalog.selected;
                row.actionText.text="›";
            }
            for(;i<stages.Count;i++)stages[i].gameObject.SetActive(false);
        }
        static string LocationName(WorldLocationData location)
        {
            string text=GameLocalization.Text(location.Id);
            if(location.Id=="location-09")return text;
            if(text==location.Id)return T("location")+" "+location.Number;
            return text.StartsWith(location.Number+".",StringComparison.Ordinal)?text:location.Number+". "+text;
        }
        void SetLocationGeometry(WorldRowView row,WorldLocationData location)
        {
            var r=row.description.rectTransform;r.anchorMin=new Vector2(350f/1120,location.Accessible?100f/260:52f/260);
            r.anchorMax=new Vector2(766f/1120,148f/260);r.offsetMin=r.offsetMax=Vector2.zero;
            bool combined=location.Current&&location.BossDefeated;
            var status=row.status.rectTransform;status.anchorMin=new Vector2((combined?804f:844f)/1120,(combined?112f:166f)/260);
            status.anchorMax=new Vector2(1078f/1120,(combined?152f:214f)/260);status.offsetMin=status.offsetMax=Vector2.zero;
            row.status.font=combined?(catalog.shared.bodyFont??catalog.shared.font):catalog.shared.font;row.status.fontSize=combined?28:31;
            var action=(RectTransform)row.action.transform;action.anchorMax=new Vector2(1078f/1120,(combined?108f:126f)/260);
        }
        public string Reason(WorldStageData stage)
        {
            if(stage==null)return T("UnknownStage");
            if(stage.Reason!="StageNotAccessible")return T(stage.Reason??"available");
            var previous=FindStage(stage.RequiredStageId);
            return previous!=null?T("requires")+" "+StageName(previous):T("StageNotAccessible");
        }
        void RenderDetails()
        {
            var s=FindStage(SelectedStageId);if(s==null)return;
            detailsTitle.text=s.Id.StartsWith("location-09.endless@")?"e-"+s.Number:s.Boss?T("selected.boss"):string.Format(T("selected.stage"),s.Number);enemiesTitle.text=T("enemies");
            Icons(enemyIcons,enemiesRoot,s.Enemies.GroupBy(x=>GameLocalization.Text(x)).Select(g=>(g.First(),g.Key)).ToList(),T("unknown"),true);
            string level=s.MinItemLevel.HasValue?catalog.shared.Text("equipment.level")+" "+s.MinItemLevel+
                (s.MinItemLevel!=s.MaxItemLevel?"–"+s.MaxItemLevel:""):T("no.item.drops");
            string exp=UiNumber.Format(s.MinBattleExp)+(s.MinBattleExp!=s.MaxBattleExp?"–"+UiNumber.Format(s.MaxBattleExp):"");
            findsTitle.text=level+"\n"+string.Format(T("exp.per.battle"),exp);
            float captionHeight=enemyIcons.Where(x=>x.gameObject.activeSelf&&x.portraitSource!=null).Select(x=>x.CaptionHeight(x.GetComponent<LayoutElement>().preferredWidth)).DefaultIfEmpty(32).Max();
            var layout=detailsTitle.GetComponentInParent<LayoutElement>();if(layout!=null)layout.preferredHeight=Mathf.Max(540,(captionHeight+120)/.29f);
            farmText.text=T(s.EnablesAutoPush?"push":"farm");
            message.text=error=="StageNotAccessible"?Reason(s):error!=null?T(error):Data.MandatoryChoice?T("PowerChoiceRequired"):s.Accessible?T(s.EnablesAutoPush?"push.note":"farm.note"):Reason(s);
            farm.interactable=!busy&&!Data.MandatoryChoice&&s.Accessible;
            farm.image.sprite=catalog.Sprite(farm.interactable?"button_gold_wide":"button_disabled");
            farmGuard.Bind(Data.RunId+"|"+Data.CurrentStageId+"|"+SelectedStageId+"|"+s.Accessible+"|"+Data.MandatoryChoice);
        }
        void Icons(List<WorldDetailIcon> pool,Transform parent,List<(string id,string name)> values,string empty,bool enemyPortraits=false)
        {
            int count=Math.Max(1,values.Count);
            float available=Mathf.Max(360,((RectTransform)parent).rect.width);
            for(int i=0;i<count;i++)
            {
                if(i==pool.Count)pool.Add(Instantiate(iconPrefab,parent));var item=pool[i];item.gameObject.SetActive(true);
                item.caption.fontSize=32;
                item.caption.text=values.Count==0?empty:values[i].name;
                var element=item.GetComponent<LayoutElement>();element.flexibleWidth=values.Count==0?1:0;element.preferredWidth=values.Count==0?0:Mathf.Min(200,(available-12*(count-1))/count);
                item.caption.alignment=values.Count==0?TextAlignmentOptions.MidlineLeft:TextAlignmentOptions.Center;
                var sprite=values.Count==0?null:enemyPortraits?catalog.EnemyPortrait(values[i].id):catalog.Sprite(values[i].id);
                item.SetSource(sprite,catalog.VisiblePixels(sprite));
                item.icon.color=enemyPortraits&&values.Count>0?catalog.shared.ActorTint(values[i].id):Color.white;
                item.icon.transform.parent.gameObject.SetActive(item.icon.sprite!=null);
                item.caption.rectTransform.anchorMax=new Vector2(.99f,values.Count==0?1:.22f);
                if(values.Count==0){item.caption.rectTransform.anchorMin=Vector2.zero;item.caption.rectTransform.offsetMin=item.caption.rectTransform.offsetMax=Vector2.zero;}
            }
            for(int i=count;i<pool.Count;i++)pool[i].gameObject.SetActive(false);
        }
        public WorldViewState Capture()=>Data==null?null:new WorldViewState{run=Data.RunId,open=gameObject.activeSelf,location=LocationId,stage=SelectedStageId,
            stages=stagesPage.activeSelf,locationsScroll=locationsPage.activeSelf?locationsScroll.verticalNormalizedPosition:locationPosition,
            stagesScroll=stagesScroll.verticalNormalizedPosition,detailsScroll=detailsScroll.verticalNormalizedPosition};
        public void Restore(WorldViewState state)
        {
            Refresh();if(state==null||Data==null||state.run!=Data.RunId)return;
            locationPosition=Position(state.locationsScroll);
            if(state.stages&&FindStage(state.stage)?.LocationId==state.location){OpenLocation(state.location);SelectStage(state.stage);}else Back();
            Canvas.ForceUpdateCanvases();locationsScroll.verticalNormalizedPosition=locationPosition;
            stagesScroll.verticalNormalizedPosition=Position(state.stagesScroll);detailsScroll.verticalNormalizedPosition=Position(state.detailsScroll);
        }
    }
}
