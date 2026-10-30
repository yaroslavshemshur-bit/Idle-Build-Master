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
        public TMP_Text title,subtitle,summary,detailsTitle,enemiesTitle,findsTitle,message,farmText,previewNote;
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
        readonly List<WorldDetailIcon> enemyIcons=new List<WorldDetailIcon>(),findIcons=new List<WorldDetailIcon>();
        IWorldScreenPort port;string fingerprint,error;float next,locationPosition=1;bool busy;
        public static string T(string key)=>GameLocalization.Text("world."+key);
        static float Position(float x)=>float.IsNaN(x)||float.IsInfinity(x)?1:Mathf.Clamp01(x);
        public static string StageName(WorldStageData s)=>s==null?"":s.Boss?GameLocalization.Text("boss"):GameLocalization.Text("stage")+" "+s.Number;
        void Awake()
        {
            close.onClick.AddListener(()=>CloseRequested?.Invoke());back.onClick.AddListener(Back);
            farm.onClick.AddListener(()=>{if(farmGuard.Consume())Farm();else{error="StaleWorldTarget";RenderDetails();}});
        }
        void OnEnable(){GameLocalization.Changed+=Language;next=0;Refresh();}
        void OnDisable(){GameLocalization.Changed-=Language;}
        void Language(){fingerprint=null;Refresh();}
        void Update(){if(Time.unscaledTime>=next){next=Time.unscaledTime+catalog.refreshSeconds;Refresh();}}
        public void BindPort(IWorldScreenPort value){port=value;fingerprint=null;Refresh();}
        public void Refresh()
        {
            if(port==null)return;var data=port.ReadWorld();if(data==null)return;
            if(Data!=null&&Data.RunId!=data.RunId)
            {SelectedStageId=null;LocationId=null;locationPosition=1;locationsScroll.verticalNormalizedPosition=1;stagesScroll.verticalNormalizedPosition=1;detailsScroll.verticalNormalizedPosition=1;ShowLocations();}
            Data=data;
            if(LocationId!=null&&!data.Locations.Any(x=>x.Id==LocationId)){LocationId=null;SelectedStageId=null;ShowLocations();}
            var selected=FindStage(SelectedStageId);if(selected==null&&LocationId!=null)SelectedStageId=FindLocation()?.Stages.FirstOrDefault()?.Id;
            string key=data.RunId+"|"+data.CurrentStageId+"|"+data.MandatoryChoice+"|"+GameLocalization.Language+"|"+
                string.Join(";",data.Locations.SelectMany(x=>x.Stages).Select(s=>s.Id+":"+s.Completed+":"+s.Accessible+":"+s.Clears+":"+s.UnknownFinds+":"+string.Join(",",s.KnownFinds)));
            if(key==fingerprint)return;fingerprint=key;Render();
        }
        WorldLocationData FindLocation()=>Data?.Locations.FirstOrDefault(x=>x.Id==LocationId);
        WorldStageData FindStage(string id)=>Data?.Locations.SelectMany(x=>x.Stages).FirstOrDefault(x=>x.Id==id);
        public bool OpenSource(string stage)
        {Refresh();var row=FindStage(stage);if(row==null)return false;OpenLocation(row.LocationId);SelectStage(stage);return true;}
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
            title.text=nested&&location!=null?location.Number+". "+GameLocalization.Text(location.Id):GameLocalization.Text("world");subtitle.text=T(nested?"stages":"locations");
            previewNote.text=T("preview");farmText.text=T("farm");
            int i=0;foreach(var l in Data.Locations)
            {
                var row=Row(locations,i++,locationPrefab,locationsScroll.content,OpenLocation);row.Bind(l.Id,Data.RunId);
                row.title.text=l.Number+". "+GameLocalization.Text(l.Id);row.illustration.sprite=catalog.LocationThumbnail(l.Id);row.illustration.preserveAspect=true;
                row.description.text=T("progress")+" "+l.Completed+" / "+l.Total;
                row.status.text=(l.Current?T("here")+" · ":"")+(l.BossDefeated?T("boss.defeated"):l.Accessible?T("available"):Reason(l.Stages[0]));
                row.marker.gameObject.SetActive(!l.Accessible);row.marker.sprite=catalog.Sprite("world.lock");
                row.actionText.text=T("stages");row.progress.fillAmount=l.Total==0?0:(float)l.Completed/l.Total;
                row.background.color=l.Current?catalog.current:l.Accessible?catalog.available:catalog.locked;
            }
            for(;i<locations.Count;i++)locations[i].gameObject.SetActive(false);
            if(nested){RenderStages();RenderDetails();}
        }
        void RenderStages()
        {
            var l=FindLocation();if(l==null)return;
            var current=Data.Locations.SelectMany(x=>x.Stages).FirstOrDefault(x=>x.Current);
            summary.text=T("now")+" "+StageName(current)+"   ·   "+T("open")+" "+l.Stages.Count(x=>x.Accessible||x.Completed)+" / "+l.Stages.Count;
            int i=0;foreach(var s in l.Stages)
            {
                var row=Row(stages,i++,stagePrefab,stagesScroll.content,SelectStage);row.Bind(s.Id,Data.RunId+"|"+LocationId);
                row.title.text=StageName(s);row.status.text=(s.Current?T("here")+" · ":"")+(s.Completed?T("completed"):s.Accessible?T("available"):T("locked"));
                row.description.text=s.Boss?s.Completed?T("boss.defeated"):T("boss.once"):s.Clears+" / "+s.Required+" "+GameLocalization.Text("battles");
                row.illustration.sprite=catalog.StageThumbnail(s.LocationId);row.illustration.preserveAspect=true;
                row.marker.gameObject.SetActive(!s.Accessible&&!s.Completed||s.Boss);row.marker.sprite=catalog.Sprite(!s.Accessible&&!s.Completed?"world.lock":"hud.boss");
                row.background.color=s.Current?catalog.current:s.Boss?catalog.boss:s.Completed?catalog.completed:s.Accessible?catalog.available:catalog.locked;
                row.selection.gameObject.SetActive(s.Id==SelectedStageId);row.selection.color=catalog.selected;
                row.actionText.text=s.Id==SelectedStageId?T("selected"):"›";
            }
            for(;i<stages.Count;i++)stages[i].gameObject.SetActive(false);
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
            detailsTitle.text=T("selected")+": "+StageName(s);enemiesTitle.text=T("enemies");findsTitle.text=T("finds");
            Icons(enemyIcons,enemiesRoot,s.Enemies.GroupBy(x=>GameLocalization.Text(x)).Select(g=>(g.First(),g.Key)).ToList(),T("unknown"),true);
            Icons(findIcons,findsRoot,s.KnownFinds.Select(x=>(x,GameLocalization.Text("item."+x))).ToList(),T(s.UnknownFinds?"unknown.finds":"no.finds"));
            message.text=error=="StageNotAccessible"?Reason(s):error!=null?T(error):Data.MandatoryChoice?T("PowerChoiceRequired"):s.Accessible?T("farm.note"):Reason(s);
            farm.interactable=!busy&&!Data.MandatoryChoice&&s.Accessible;
            farm.image.sprite=catalog.Sprite(farm.interactable?"button_gold_wide":"button_disabled");
            farmGuard.Bind(Data.RunId+"|"+Data.CurrentStageId+"|"+SelectedStageId+"|"+s.Accessible+"|"+Data.MandatoryChoice);
        }
        void Icons(List<WorldDetailIcon> pool,Transform parent,List<(string id,string name)> values,string empty,bool enemyPortraits=false)
        {
            int count=Math.Max(1,values.Count);
            for(int i=0;i<count;i++)
            {
                if(i==pool.Count)pool.Add(Instantiate(iconPrefab,parent));var item=pool[i];item.gameObject.SetActive(true);
                item.caption.text=values.Count==0?empty:values[i].name;
                item.icon.sprite=values.Count==0?null:enemyPortraits?catalog.EnemyPortrait(values[i].id):catalog.Sprite(values[i].id);
                item.icon.transform.parent.gameObject.SetActive(item.icon.sprite!=null);
                item.caption.rectTransform.anchorMax=new Vector2(.99f,values.Count==0?1:.33f);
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
