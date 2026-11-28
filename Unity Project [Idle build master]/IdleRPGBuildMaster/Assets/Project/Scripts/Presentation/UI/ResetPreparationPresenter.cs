using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public interface IResetAnalyticsPort { void ResetPreviewShown(ResetPreparationData data,IReadOnlyList<string> selected); }
    public interface IResetPreparationScreenPort
    {
        ResetPreparationData ReadResetPreparation();
        ResetResultData ReadResetResult();
        CommandResult ConfirmReset(string run,string context,IReadOnlyList<string> powers);
        CommandResult CloseResetResult(string receipt);
        void SetResetConfirmationPaused(bool paused);
    }
    public interface IResetRunOptionsPort
    {
        IReadOnlyList<RunOptionView> ReadRunOptions();
        CommandResult ConfirmReset(string run,string context,IReadOnlyList<string> powers,string rulesetId,string revision);
    }
    public enum ResetFlowPhase{Closed,Preparation,Confirmation,Result}
    [Serializable] public sealed class ResetFlowViewState
    {
        public string runId,infoId,nextRulesetId,nextRulesetRevision;
        public string[] selected=Array.Empty<string>();
        public int phase;
        public float position=1;
        public bool equipmentReturn,details;
    }
    public sealed partial class ResetPreparationPresenter:MonoBehaviour,ICancelHandler
    {
        public ResetScreenCatalog catalog;
        public PowerChoiceCatalog powers;
        public EquipmentScreenCatalog gear;
        public ResetPortablePowerRow rowPrefab;
        public RectTransform card,heading,footer,powersRoot;
        public GameObject blocker;
        public ScrollRect scroll;
        public TMP_Text title,summary,powersHeading,equipmentBody,consequences,error,backText,actionText,helpText;
        public Button back,action,help;
        [Serializable] public sealed class EquipmentPreview
        {public RectTransform root;public Image icon;public TMP_Text name,chance;[NonSerialized] public Image selectionBox,checkmark;}
        public RectTransform rewardsRoot,unlockRewardRoot,equipmentRoot;
        public TMP_Text selectionHint,equipmentHeading,unlockReward;
        public Image actionCurrency;
        public Sprite primaryButtonSprite;
        public EquipmentPreview[] equipmentSlots=Array.Empty<EquipmentPreview>();
        public ResetFlowPhase Phase {get;private set;}
        public ResetPreparationData Data {get;private set;}
        public ResetResultData Result {get;private set;}
        public bool Active=>Phase!=ResetFlowPhase.Closed;
        public bool BlocksInput=>busy;
        public IReadOnlyCollection<string> Selected=>selected;
        public IReadOnlyList<RunOptionView> RunOptions{get;private set;}=Array.Empty<RunOptionView>();
        public string NextRulesetId{get;private set;}=RunRulesetDefinition.StandardId;
        public string NextRulesetRevision{get;private set;}="1";
        public IReadOnlyList<ResetPortablePowerRow> Rows=>rows;
        public bool EquipmentReturn {get;private set;}
        public string InfoId {get;private set;}
        public event Action OpenRequested,Committed,CloseResultRequested,Changed;
        public event Action PreparationInspected;
        public event Action<string,string> Inspect;
        IResetPreparationScreenPort port;
        readonly HashSet<string> selected=new HashSet<string>(StringComparer.Ordinal);
        readonly List<ResetPortablePowerRow> rows=new List<ResetPortablePowerRow>();
        readonly HashSet<Button> wired=new HashSet<Button>();
        bool busy,details,openResultAtTop,dirty=true,destinationTouched;string signature,problem;Vector2 lastSize;
        int lastCancelFrame=-1;
        void Awake()=>Wire();
        void Wire()
        {
            Hook(back,Back);Hook(action,Advance);
            Hook(help,()=>{if(Phase==ResetFlowPhase.Preparation){InfoId=null;PreparationInspected?.Invoke();}});
        }
        void Hook(Button button,Action callback)
        {
            if(button==null||!wired.Add(button))return;
            var guard=button.GetComponent<ResetPurchaseGuard>()??button.gameObject.AddComponent<ResetPurchaseGuard>();
            button.onClick.AddListener(()=>{if(button.interactable&&guard.Consume())callback();});
        }
        public void BindPort(IResetPreparationScreenPort value)
        {
            port?.SetResetConfirmationPaused(false);port=value;if(value is ICarryScreenPort)BindCarryControls();selected.Clear();Data=null;Result=null;Phase=ResetFlowPhase.Closed;destinationTouched=false;
            InfoId=null;signature=null;problem=null;EquipmentReturn=false;busy=false;
            gameObject.SetActive(false);
            RefreshFromPort();
        }
        public bool OpenPreparation()
        {
            if(port==null)return false;RefreshFromPort();if(Data?.CanPrepare!=true)return false;
            Phase=ResetFlowPhase.Preparation;EquipmentReturn=false;InfoId=null;problem=null;signature=null;
            OpenRequested?.Invoke();Render();(port as IResetAnalyticsPort)?.ResetPreviewShown(Data,selected.OrderBy(x=>x,StringComparer.Ordinal).ToArray());return true;
        }
        public void ShowInResetTab(bool visible)
        {bool wasVisible=gameObject.activeSelf;gameObject.SetActive(visible&&Active);if(visible&&Active){EquipmentReturn=false;RefreshFromPort();Render();if(!wasVisible&&Phase==ResetFlowPhase.Preparation)(port as IResetAnalyticsPort)?.ResetPreviewShown(Data,selected.OrderBy(x=>x,StringComparer.Ordinal).ToArray());}}
        public void RefreshFromPort()
        {
            if(port==null)return;
            var fresh=port.ReadResetPreparation();var receipt=port.ReadResetResult();
            bool firstRead=Data==null;
            bool newRun=Data!=null&&Data.RunId!=fresh.RunId;
            if(newRun){selected.Clear();InfoId=null;EquipmentReturn=false;port.SetResetConfirmationPaused(false);Phase=ResetFlowPhase.Closed;destinationTouched=false;}
            if(receipt!=null&&(Result==null||Result.Receipt.OperationId!=receipt.Receipt.OperationId))
            {Result=receipt;Phase=ResetFlowPhase.Result;details=false;signature=null;scroll.StopMovement();openResultAtTop=true;}
            else if(receipt==null&&Phase==ResetFlowPhase.Result){Result=null;Phase=ResetFlowPhase.Closed;signature=null;}
            // Keep the old serialized enum value readable; R06 never enters Confirmation.
            if(Phase==ResetFlowPhase.Confirmation)
            {port.SetResetConfirmationPaused(false);Phase=ResetFlowPhase.Preparation;signature=null;}
            Data=fresh;selected.RemoveWhere(id=>!fresh.Powers.Any(p=>p.Id==id));
            RunOptions=(port as IResetRunOptionsPort)?.ReadRunOptions()??Array.Empty<RunOptionView>();
            if(newRun||firstRead||!destinationTouched||string.IsNullOrEmpty(NextRulesetId))
            {
                var preferred=RunOptions.FirstOrDefault(x=>x.SeasonId!=null&&x.Available&&x.SeasonId==fresh.SeasonId);
                var fallback=preferred??RunOptions.FirstOrDefault(x=>x.RulesetId==RunRulesetDefinition.StandardId&&x.Available);
                NextRulesetId=fallback?.RulesetId??RunRulesetDefinition.StandardId;
                NextRulesetRevision=fallback?.Revision??"1";
            }
            if(selected.Count>fresh.Capacity){selected.Clear();problem="reset.flow.stale";}
            Render();
        }
        public void SuspendForChoice()
        {
            if(Phase==ResetFlowPhase.Confirmation){Phase=ResetFlowPhase.Preparation;signature=null;}
            port?.SetResetConfirmationPaused(false);InfoId=null;gameObject.SetActive(false);
        }
        public void CloseInfo()=>InfoId=null;
        public void Select(string id)
        {
            if(Phase!=ResetFlowPhase.Preparation||busy)return;RefreshFromPort();
            if(Data==null||!Data.Powers.Any(p=>p.Id==id))return;
            if(!selected.Remove(id)&&selected.Count<Data.Capacity)selected.Add(id);
            problem=null;signature=null;Render();
        }
        public bool SelectNextRuleset(string id,string revision)
        {
            if(Phase!=ResetFlowPhase.Preparation||busy)return false;
            RefreshFromPort();
            if(!RunOptions.Any(x=>x.RulesetId==id&&x.Revision==revision&&x.Available))return false;
            NextRulesetId=id;NextRulesetRevision=revision;destinationTouched=true;signature=null;Render();Changed?.Invoke();return true;
        }
        void ShowPowerInfo(string id)
        {
            if(Phase!=ResetFlowPhase.Preparation)return;InfoId=id;
            var power=Data?.Powers.FirstOrDefault(p=>p.Id==id);if(power!=null)Inspect?.Invoke(GameLocalization.Text(id),PowerDescriptionText.Format(power));
        }
        public void Advance()
        {
            if(busy||port==null)return;
            if(Phase==ResetFlowPhase.Result){Back();return;}
            if(Phase!=ResetFlowPhase.Preparation)return;
            var fresh=port.ReadResetPreparation();
            if(fresh.ContextId!=Data?.ContextId||!fresh.CanReset||selected.Count>fresh.Capacity||selected.Any(id=>!fresh.Powers.Any(p=>p.Id==id)))
            {problem="reset.flow.stale";signature=null;RefreshFromPort();return;}
            busy=true;InfoId=null;problem=null;signature=null;Render();
            try
            {
                var chosen=RunOptions.FirstOrDefault(x=>x.RulesetId==NextRulesetId&&x.Revision==NextRulesetRevision&&x.Available);
                if(port is IResetRunOptionsPort&&chosen==null){problem="reset.flow.stale";RefreshFromPort();return;}
                var powers=selected.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
                var result=port is IResetRunOptionsPort options
                    ?options.ConfirmReset(Data.RunId,Data.ContextId,powers,NextRulesetId,NextRulesetRevision)
                    :port.ConfirmReset(Data.RunId,Data.ContextId,powers);
                if(result.Status==CommandStatus.Applied||result.Status==CommandStatus.AlreadyApplied)
                {port.SetResetConfirmationPaused(false);selected.Clear();InfoId=null;RefreshFromPort();Committed?.Invoke();}
                else{problem="reset.flow.stale";RefreshFromPort();}
            }
            catch(System.IO.IOException){problem="reset.flow.save.failure";}
            catch(UnauthorizedAccessException){problem="reset.flow.save.failure";}
            finally{busy=false;signature=null;Render();Changed?.Invoke();}
        }
        public void Back()
        {
            if(busy||port==null)return;InfoId=null;
            if(Phase==ResetFlowPhase.Preparation||Phase==ResetFlowPhase.Confirmation)
            {Phase=ResetFlowPhase.Closed;selected.Clear();EquipmentReturn=false;signature=null;port.SetResetConfirmationPaused(false);gameObject.SetActive(false);Changed?.Invoke();}
            else if(Phase==ResetFlowPhase.Result&&Result!=null)
            {
                try
                {
                    var result=port.CloseResetResult(Result.Receipt.OperationId);
                    if(result.Status==CommandStatus.Applied||result.Status==CommandStatus.AlreadyApplied)
                    {Result=null;Phase=ResetFlowPhase.Closed;gameObject.SetActive(false);CloseResultRequested?.Invoke();}
                }
                catch(System.IO.IOException){problem="reset.flow.save.failure";signature=null;Render();}
                catch(UnauthorizedAccessException){problem="reset.flow.save.failure";signature=null;Render();}
            }
        }
        public void OnCancel(BaseEventData data){if(InformationPopup.BlocksCancel||SeasonEventWindow.BlocksCancel||lastCancelFrame==Time.frameCount)return;lastCancelFrame=Time.frameCount;Back();}
        void OnEnable(){GameLocalization.Changed-=LanguageChanged;GameLocalization.Changed+=LanguageChanged;signature=null;Render();}
        void OnDisable(){GameLocalization.Changed-=LanguageChanged;port?.SetResetConfirmationPaused(false);if(Phase==ResetFlowPhase.Confirmation){Phase=ResetFlowPhase.Preparation;signature=null;}}
        void OnDestroy()=>port?.SetResetConfirmationPaused(false);
        void OnApplicationPause(bool paused){if(paused&&Phase==ResetFlowPhase.Confirmation)Back();}
        void Update(){if(Active&&Keyboard.current?.escapeKey.wasPressedThisFrame==true)OnCancel(null);}
        void LanguageChanged(){signature=null;Render();if(InfoId!=null&&gameObject.activeInHierarchy)ShowPowerInfo(InfoId);}
        string T(string key)=>GameLocalization.Text(key);
        string F(string key,params object[] values)=>string.Format(CultureInfo.InvariantCulture,T(key),values);
        string ItemName(EquippedItemData item)=>GameLocalization.Text(item.DefinitionId,T(item.Procedural?"equipment.item."+item.Slot:"equipment.named"));
        string Chance(double value)=>(value*100).ToString("0.#",UiNumber.Culture(GameLocalization.Language))+"%";
        public void Render()
        {
            Wire();if(catalog==null||Data==null)return;RenderCarryControls();
            string key=Data.ContextId+":"+Phase+":"+Result?.Receipt.OperationId+":"+GameLocalization.Language+":"+string.Join(",",selected.OrderBy(x=>x,StringComparer.Ordinal))+":"+busy+":"+problem+":"+NextRulesetId+":"+NextRulesetRevision;
            if(key==signature)return;signature=key;
            title.text=T(Phase==ResetFlowPhase.Result?"reset.flow.result.title":"reset.flow.prepare.title");
            int free=Math.Max(0,Data.Capacity-selected.Count);
            bool preparing=Phase==ResetFlowPhase.Preparation;
            bool showingResult=Phase==ResetFlowPhase.Result&&Result!=null;
            if(resultRoot!=null)resultRoot.gameObject.SetActive(showingResult);
            summary.text=F("r06.reward",UiNumber.Format(Data.Reward));
            if(preparing&&Data.Reward.IsZero)summary.text+="\n"+T("r06.zero.reward");
            if (preparing && NextRulesetId != RunRulesetDefinition.StandardId)
                summary.text += "\n" + T("season.window.destination");
            powersHeading.text=F("r06.transfer",selected.Count,Data.Capacity);powersHeading.gameObject.SetActive(preparing);
            if(selectionHint!=null){selectionHint.text=T(Data.Capacity==0?"r06.zero.capacity":Data.Powers.Count==0?"r06.no.powers":free>0?"r06.free":"r06.full");selectionHint.gameObject.SetActive(preparing);}
            if(unlockRewardRoot!=null)unlockRewardRoot.gameObject.SetActive(preparing&&Data.UnlocksIronConstitution||showingResult&&Result.Receipt.IronConstitutionUnlocked);
            if(unlockReward!=null)unlockReward.text=F(showingResult?"reset.flow.unlocked":"r06.unlock.reward",T("P004"));
            if(equipmentHeading!=null){equipmentHeading.text=T("tab.1");equipmentHeading.gameObject.SetActive(preparing);}
            if(equipmentRoot!=null)equipmentRoot.gameObject.SetActive(preparing);
            powersRoot.gameObject.SetActive(preparing&&Data.Powers.Count>0);
            if(preparing)while(rows.Count<Data.Powers.Count){var row=Instantiate(rowPrefab,powersRoot);row.ToggleRequested+=Select;row.InfoRequested+=ShowPowerInfo;rows.Add(row);}
            for(int i=0;i<rows.Count;i++)
            {
                bool visible=Phase==ResetFlowPhase.Preparation&&i<Data.Powers.Count;rows[i].gameObject.SetActive(visible);
                if(visible)rows[i].Bind(Data.Powers[i],powers,selected.Contains(Data.Powers[i].Id),selected.Count<Data.Capacity,Data.ContextId);
            }
            for(int i=0;i<equipmentSlots.Length;i++)
            {
                var slot=gear.slots[i];var preview=equipmentSlots[i];
                var item=Data.Equipment.FirstOrDefault(x=>x.Slot==slot.id);
                preview.icon.sprite=item==null?slot.placeholder:gear.EquipmentSprite(item)??slot.placeholder;
                preview.icon.color=item==null?new Color(1,1,1,.5f):Color.white;
                preview.name.text=T("equipment.slot."+slot.id)+(item==null?"":"\n"+ItemName(item)+" · "+T("equipment.level")+" "+item.Level);
                preview.chance.text=item==null?T("equipment.empty"):F("r06.chance",Chance(Data.Retention));BindCarryItem(preview,item);
            }
            equipmentBody.gameObject.SetActive(false);
            consequences.text=T("r06.warning");
            if(showingResult)
            {
                RenderResultContent();
                consequences.text=T("reset.flow.new.start");
            }
            if(blocker!=null)blocker.SetActive(false);
            help.gameObject.SetActive(preparing);helpText.text="i";
            backText.text=T(Phase==ResetFlowPhase.Result?"reset.flow.close":"reset.flow.back");
            back.gameObject.SetActive(!showingResult);
            actionText.text=busy?T("reset.flow.busy"):preparing?F("r06.action",UiNumber.Format(Data.Reward)):T("reset.result.continue");
            action.image.sprite=preparing?primaryButtonSprite:catalog.shared.Sprite("owner.gold");
            action.image.color=preparing?new Color(.58f,.26f,.85f):Color.white;
            if(actionCurrency!=null)actionCurrency.gameObject.SetActive(preparing);
            action.interactable=!busy&&(Phase==ResetFlowPhase.Result||Data.CanReset);back.interactable=!busy;
            error.text=problem==null?"":T(problem);
            foreach(var button in wired){var guard=button.GetComponent<ResetPurchaseGuard>();guard.Bind(key);}
            dirty=true;
        }
        public InformationContent PreparationInformation()
        {
            if(Data==null||Phase!=ResetFlowPhase.Preparation)return null;
            return new InformationContent(T("reset.flow.prepare.title"),T("r06.info"),catalog.points)
                .Add(T("r06.reward.label"),UiNumber.Format(Data.Reward)+" "+T("reset.points"))
                .Add(T("r06.balance.after"),UiNumber.Format(Data.BalanceAfter))
                .Add(T("r06.selected.label"),F("r06.transfer",selected.Count,Data.Capacity))
                .Add(T("r06.gear.chance"),Chance(Data.Retention))
                .Add(T("r06.pending"),Data.PendingDiscarded.ToString());
        }
        public ResetFlowViewState CaptureView()=>Data==null?null:new ResetFlowViewState{runId=Data.RunId,phase=(int)Phase,selected=selected.OrderBy(x=>x).ToArray(),
            position=scroll.verticalNormalizedPosition,equipmentReturn=EquipmentReturn,details=details,infoId=InfoId,
            nextRulesetId=NextRulesetId,nextRulesetRevision=NextRulesetRevision};
        public void RestoreView(ResetFlowViewState state)
        {
            if(state==null||Data==null||state.runId!=Data.RunId)return;
            selected.Clear();foreach(string id in state.selected??Array.Empty<string>())if(Data.Powers.Any(p=>p.Id==id)&&selected.Count<Data.Capacity)selected.Add(id);
            if(RunOptions.Any(x=>x.RulesetId==state.nextRulesetId&&x.Revision==state.nextRulesetRevision&&x.Available))
            {NextRulesetId=state.nextRulesetId;NextRulesetRevision=state.nextRulesetRevision;destinationTouched=true;}
            if(Phase!=ResetFlowPhase.Result)Phase=state.phase==(int)ResetFlowPhase.Preparation||state.phase==(int)ResetFlowPhase.Confirmation?ResetFlowPhase.Preparation:ResetFlowPhase.Closed;
            port?.SetResetConfirmationPaused(false);EquipmentReturn=state.equipmentReturn;details=state.details;signature=null;Render();Reflow();
            scroll.verticalNormalizedPosition=float.IsNaN(state.position)||float.IsInfinity(state.position)?1:Mathf.Clamp01(state.position);
            if(Phase==ResetFlowPhase.Preparation&&Data.Powers.Any(p=>p.Id==state.infoId))InfoId=state.infoId;
        }
        void LateUpdate(){RenderCarryControls();Reflow();}
        public void Reflow()
        {
            if(catalog==null||card==null)return;var size=card.rect.size;if(size.x<=0||size.y<=0||!dirty&&(lastSize-size).sqrMagnitude<.01f)return;
            float position=Phase==ResetFlowPhase.Result&&openResultAtTop?1:scroll.verticalNormalizedPosition;openResultAtTop=false;dirty=false;lastSize=size;float p=catalog.padding,w=size.x-2*p;
            float headerHeight=LowerWindowLayout.Header(heading,title,catalog.shared,.84f);
            Top((RectTransform)help.transform,size.x-p-96,Mathf.Max(4,(headerHeight-96)/2),96,96);
            float warningHeight=Mathf.Max(32,consequences.GetPreferredValues(consequences.text,w,0).y+8);
            float footerHeight=warningHeight+132;
            Top(footer,p,size.y-footerHeight-p,w,footerHeight);
            Top(consequences.rectTransform,0,0,w,warningHeight);
            Top((RectTransform)back.transform,0,warningHeight+12,w*.30f,116);
            bool result=Phase==ResetFlowPhase.Result;
            Top((RectTransform)action.transform,result?0:w*.32f,warningHeight+12,result?w:w*.68f,116);
            LowerWindowLayout.Bounds(actionText.rectTransform,.04f,.06f,Phase==ResetFlowPhase.Preparation?.82f:.96f,.94f);
            float h=Mathf.Max(40,size.y-headerHeight-footerHeight-p-24);Top((RectTransform)scroll.transform,p,headerHeight+12,w,h);Top(scroll.viewport,0,0,w-30,h);
            Top((RectTransform)scroll.verticalScrollbar.transform,w-36,0,48,h);
            foreach(var text in new[]{powersHeading,equipmentBody,error,selectionHint,equipmentHeading})
                if(text!=null)text.GetComponent<LayoutElement>().preferredHeight=Mathf.Max(30,text.GetPreferredValues(text.text,w-70,0).y+16);
            error.gameObject.SetActive(!string.IsNullOrEmpty(error.text));
            float rewardHeight=Mathf.Max(128,summary.GetPreferredValues(summary.text,(w-58)*.78f,0).y/.84f+24);
            rewardsRoot.GetComponent<LayoutElement>().preferredHeight=rewardHeight;
            if(unlockRewardRoot!=null)unlockRewardRoot.GetComponent<LayoutElement>().preferredHeight=Mathf.Max(128,unlockReward.GetPreferredValues(unlockReward.text,(w-58)*.78f,0).y/.84f+24);
            var equipmentGroup=equipmentRoot.GetComponent<VerticalLayoutGroup>();
            float rowWidth=w-58,equipmentHeight=0;
            foreach(var slot in equipmentSlots)
            {
                float rowHeight=ArrangeEquipmentRow(slot,rowWidth);
                equipmentHeight+=rowHeight+equipmentGroup.spacing;
            }
            equipmentRoot.GetComponent<LayoutElement>().preferredHeight=Mathf.Max(0,equipmentHeight-equipmentGroup.spacing);
            foreach(var row in rows)if(row.gameObject.activeSelf)
                row.GetComponent<LayoutElement>().preferredHeight=row.Arrange(w-58);
            ArrangeResultContent(w-58);
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=position;
        }
        static void Top(RectTransform r,float x,float y,float width,float height)
        {r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(width,height);}
    }
}
