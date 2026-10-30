using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
namespace IBM.Presentation.UI
{
    public interface IResetPreparationScreenPort
    {
        ResetPreparationData ReadResetPreparation();
        ResetResultData ReadResetResult();
        CommandResult ConfirmReset(string run,string context,IReadOnlyList<string> powers);
        CommandResult CloseResetResult(string receipt);
        void SetResetConfirmationPaused(bool paused);
    }
    public enum ResetFlowPhase{Closed,Preparation,Confirmation,Result}
    [Serializable] public sealed class ResetFlowViewState
    {
        public string runId,infoId;
        public string[] selected=Array.Empty<string>();
        public int phase;
        public float position=1;
        public bool equipmentReturn,details;
    }
    public sealed class ResetPreparationPresenter:MonoBehaviour,ICancelHandler
    {
        public ResetScreenCatalog catalog;
        public PowerChoiceCatalog powers;
        public EquipmentScreenCatalog gear;
        public ResetPortablePowerRow rowPrefab;
        public RectTransform card,heading,footer,powersRoot;
        public GameObject blocker;
        public ScrollRect scroll;
        public TMP_Text title,summary,powersHeading,equipmentBody,consequences,error,backText,actionText,equipmentText,helpText;
        public Button back,action,equipment,help;
        public ResetFlowPhase Phase {get;private set;}
        public ResetPreparationData Data {get;private set;}
        public ResetResultData Result {get;private set;}
        public bool Active=>Phase!=ResetFlowPhase.Closed;
        public bool BlocksInput=>Phase==ResetFlowPhase.Confirmation||busy;
        public IReadOnlyCollection<string> Selected=>selected;
        public IReadOnlyList<ResetPortablePowerRow> Rows=>rows;
        public bool EquipmentReturn {get;private set;}
        public string InfoId {get;private set;}
        public event Action OpenRequested,EquipmentRequested,Committed,CloseResultRequested,Changed;
        public event Action<string,string> Inspect;
        IResetPreparationScreenPort port;
        readonly HashSet<string> selected=new HashSet<string>(StringComparer.Ordinal);
        readonly List<ResetPortablePowerRow> rows=new List<ResetPortablePowerRow>();
        readonly HashSet<Button> wired=new HashSet<Button>();
        bool busy,details,dirty=true;string signature,problem;float preparationPosition=1;Vector2 lastSize;
        int lastCancelFrame=-1;
        void Awake()=>Wire();
        void Wire()
        {
            Hook(back,Back);Hook(action,Advance);Hook(equipment,()=>{if(Phase==ResetFlowPhase.Preparation){EquipmentReturn=true;InfoId=null;EquipmentRequested?.Invoke();}});
            Hook(help,()=>Inspect?.Invoke(GameLocalization.Text("reset.flow.chance.title"),GameLocalization.Text("reset.flow.chance.info")));
        }
        void Hook(Button button,Action callback)
        {
            if(button==null||!wired.Add(button))return;
            var guard=button.GetComponent<ResetPurchaseGuard>()??button.gameObject.AddComponent<ResetPurchaseGuard>();
            button.onClick.AddListener(()=>{if(button.interactable&&guard.Consume())callback();});
        }
        public void BindPort(IResetPreparationScreenPort value)
        {
            port?.SetResetConfirmationPaused(false);port=value;selected.Clear();Data=null;Result=null;Phase=ResetFlowPhase.Closed;
            InfoId=null;signature=null;problem=null;EquipmentReturn=false;busy=false;
            gameObject.SetActive(false);
            RefreshFromPort();
        }
        public bool OpenPreparation()
        {
            if(port==null)return false;RefreshFromPort();if(Data?.CanReset!=true)return false;
            Phase=ResetFlowPhase.Preparation;EquipmentReturn=false;InfoId=null;problem=null;signature=null;
            OpenRequested?.Invoke();Render();return true;
        }
        public void ShowInResetTab(bool visible)
        {gameObject.SetActive(visible&&Active);if(visible&&Active){EquipmentReturn=false;RefreshFromPort();Render();}}
        public void RefreshFromPort()
        {
            if(port==null)return;
            var fresh=port.ReadResetPreparation();var receipt=port.ReadResetResult();
            bool newRun=Data!=null&&Data.RunId!=fresh.RunId;
            if(newRun){selected.Clear();InfoId=null;EquipmentReturn=false;port.SetResetConfirmationPaused(false);Phase=ResetFlowPhase.Closed;}
            if(receipt!=null&&(Result==null||Result.Receipt.OperationId!=receipt.Receipt.OperationId))
            {Result=receipt;Phase=ResetFlowPhase.Result;details=false;signature=null;}
            else if(receipt==null&&Phase==ResetFlowPhase.Result){Result=null;Phase=ResetFlowPhase.Closed;signature=null;}
            if(Phase==ResetFlowPhase.Confirmation&&Data?.ContextId!=fresh.ContextId)
            {port.SetResetConfirmationPaused(false);Phase=ResetFlowPhase.Preparation;problem="reset.flow.stale";signature=null;}
            Data=fresh;selected.RemoveWhere(id=>!fresh.Powers.Any(p=>p.Id==id));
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
        void ShowPowerInfo(string id)
        {
            if(Phase!=ResetFlowPhase.Preparation)return;InfoId=id;
            var power=Data?.Powers.FirstOrDefault(p=>p.Id==id);if(power!=null)Inspect?.Invoke(GameLocalization.Text(id),PowerDescriptionText.Format(power));
        }
        public void Advance()
        {
            if(busy||port==null)return;
            if(Phase==ResetFlowPhase.Result){details=!details;signature=null;Render();return;}
            if(Phase==ResetFlowPhase.Preparation)
            {
                preparationPosition=scroll.verticalNormalizedPosition;InfoId=null;
                port.SetResetConfirmationPaused(true);Data=port.ReadResetPreparation();
                if(!Data.CanReset){port.SetResetConfirmationPaused(false);problem="reset.flow.stale";signature=null;Render();return;}
                selected.RemoveWhere(id=>!Data.Powers.Any(p=>p.Id==id));
                Phase=ResetFlowPhase.Confirmation;problem=null;signature=null;Render();scroll.verticalNormalizedPosition=1;Changed?.Invoke();return;
            }
            if(Phase!=ResetFlowPhase.Confirmation)return;
            var fresh=port.ReadResetPreparation();
            if(fresh.ContextId!=Data.ContextId||!fresh.CanReset){RefreshFromPort();return;}
            busy=true;problem=null;signature=null;Render();
            try
            {
                var result=port.ConfirmReset(Data.RunId,Data.ContextId,selected.OrderBy(x=>x,StringComparer.Ordinal).ToArray());
                if(result.Status==CommandStatus.Applied||result.Status==CommandStatus.AlreadyApplied)
                {port.SetResetConfirmationPaused(false);selected.Clear();InfoId=null;RefreshFromPort();Committed?.Invoke();}
                else{problem="reset.flow.stale";busy=false;Back();}
            }
            catch(System.IO.IOException){problem="reset.flow.save.failure";}
            catch(UnauthorizedAccessException){problem="reset.flow.save.failure";}
            finally{busy=false;signature=null;Render();Changed?.Invoke();}
        }
        public void Back()
        {
            if(busy||port==null)return;InfoId=null;
            if(Phase==ResetFlowPhase.Confirmation)
            {port.SetResetConfirmationPaused(false);Phase=ResetFlowPhase.Preparation;signature=null;RefreshFromPort();Reflow();scroll.verticalNormalizedPosition=preparationPosition;}
            else if(Phase==ResetFlowPhase.Preparation)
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
        public void OnCancel(BaseEventData data){if(InformationPopup.BlocksCancel||lastCancelFrame==Time.frameCount)return;lastCancelFrame=Time.frameCount;Back();}
        void OnEnable(){GameLocalization.Changed-=LanguageChanged;GameLocalization.Changed+=LanguageChanged;signature=null;Render();}
        void OnDisable(){GameLocalization.Changed-=LanguageChanged;port?.SetResetConfirmationPaused(false);if(Phase==ResetFlowPhase.Confirmation){Phase=ResetFlowPhase.Preparation;signature=null;}}
        void OnDestroy()=>port?.SetResetConfirmationPaused(false);
        void OnApplicationPause(bool paused){if(paused&&Phase==ResetFlowPhase.Confirmation)Back();}
        void Update(){if(Active&&Keyboard.current?.escapeKey.wasPressedThisFrame==true)OnCancel(null);}
        void LanguageChanged(){signature=null;Render();if(InfoId!=null&&gameObject.activeInHierarchy)ShowPowerInfo(InfoId);}
        string T(string key)=>GameLocalization.Text(key);
        string F(string key,params object[] values)=>string.Format(CultureInfo.InvariantCulture,T(key),values);
        string ItemName(EquippedItemData item)=>GameLocalization.Text(item.DefinitionId,T(item.Procedural?"equipment.item."+item.Slot:"equipment.named"));
        string Chance(double value)=>(value*100).ToString("0.##",CultureInfo.InvariantCulture)+"%";
        public void Render()
        {
            Wire();if(catalog==null||Data==null)return;
            string key=Data.ContextId+":"+Phase+":"+GameLocalization.Language+":"+string.Join(",",selected.OrderBy(x=>x,StringComparer.Ordinal))+":"+details+":"+busy+":"+problem;
            if(key==signature)return;signature=key;
            title.text=T(Phase==ResetFlowPhase.Confirmation?"reset.flow.confirm.title":Phase==ResetFlowPhase.Result?"reset.flow.result.title":"reset.flow.prepare.title");
            int free=Math.Max(0,Data.Capacity-selected.Count);
            summary.text=F("reset.flow.summary",UiNumber.Format(Data.Balance),UiNumber.Format(Data.Reward))+"\n"+
                (Phase==ResetFlowPhase.Confirmation?F("reset.flow.balance.after",UiNumber.Format(Data.BalanceAfter))+"\n":"")+
                F("reset.flow.selected",selected.Count,Data.Capacity,free)+(Data.Capacity==0?"\n"+T("reset.flow.zero.capacity"):free>0?"\n"+T("reset.flow.unused"):"");
            if(Data.Reward.IsZero)summary.text+="\n"+T("reset.flow.zero.reward");
            powersHeading.text=T("reset.flow.powers");powersHeading.gameObject.SetActive(Phase!=ResetFlowPhase.Result);
            while(rows.Count<Data.Powers.Count){var row=Instantiate(rowPrefab,powersRoot);row.ToggleRequested+=Select;row.InfoRequested+=ShowPowerInfo;rows.Add(row);}
            for(int i=0;i<rows.Count;i++)
            {
                bool visible=Phase==ResetFlowPhase.Preparation&&i<Data.Powers.Count;rows[i].gameObject.SetActive(visible);
                if(visible)rows[i].Bind(Data.Powers[i],powers,selected.Contains(Data.Powers[i].Id),selected.Count<Data.Capacity,Data.ContextId);
            }
            var body=new StringBuilder();
            if(Phase==ResetFlowPhase.Confirmation)
                body.Append(T("reset.flow.carried")).Append("\n").Append(selected.Count==0?T("reset.flow.none"):string.Join("\n",selected.OrderBy(x=>x).Select(T))).Append("\n\n");
            body.Append(F("reset.flow.gear",Data.Equipment.Count,Chance(Data.Retention))).Append("\n");
            foreach(var slot in gear.slots)
            {
                var item=Data.Equipment.FirstOrDefault(x=>x.Slot==slot.id);
                body.Append(T("equipment.slot."+slot.id)).Append(": ").Append(item==null?T("equipment.empty"):ItemName(item)+" · "+T("equipment.level")+" "+item.Level+" · "+Chance(Data.Retention)).Append("\n");
            }
            equipmentBody.text=body.ToString();consequences.text=T("reset.flow.consequences")+"\n"+F("reset.flow.pending",Data.PendingDiscarded);
            if(Phase==ResetFlowPhase.Confirmation)consequences.text+="\n"+T("reset.flow.paused");
            if(Phase==ResetFlowPhase.Result&&Result!=null)
            {
                var receipt=Result.Receipt;
                summary.text=F("reset.flow.result.summary",UiNumber.Format(receipt.Reward),UiNumber.Format(receipt.BalanceAfter))+"\n"+
                    T("reset.flow.carried")+" "+(receipt.Powers.Count==0?T("reset.flow.none"):string.Join(", ",receipt.Powers.Select(id=>T(id.Value))))+
                    (receipt.IronConstitutionUnlocked?"\n"+F("reset.flow.unlocked",T("P004")):"");
                equipmentBody.text=F("reset.flow.result.gear",Result.Kept.Count,Result.Lost.Count);
                if(details)equipmentBody.text+="\n\n"+T("reset.flow.kept")+"\n"+string.Join("\n",Result.Kept.Select(ItemName))+"\n\n"+T("reset.flow.lost")+"\n"+string.Join("\n",Result.Lost.Select(ItemName));
                consequences.text=T("reset.flow.new.start");
            }
            blocker.SetActive(Phase==ResetFlowPhase.Confirmation);
            equipment.gameObject.SetActive(Phase==ResetFlowPhase.Preparation);help.gameObject.SetActive(Phase!=ResetFlowPhase.Result);
            equipmentText.text=T("reset.flow.equipment");helpText.text=T("reset.flow.chance.title");
            backText.text=T(Phase==ResetFlowPhase.Result?"reset.flow.close":"reset.flow.back");
            actionText.text=T(busy?"reset.flow.busy":Phase==ResetFlowPhase.Preparation?"reset.flow.continue":Phase==ResetFlowPhase.Result?"reset.flow.details":"reset.flow.confirm");
            action.interactable=!busy&&(Phase==ResetFlowPhase.Result||Data.CanReset);back.interactable=!busy;
            error.text=problem==null?"":T(problem);
            foreach(var button in wired){var guard=button.GetComponent<ResetPurchaseGuard>();guard.Bind(key);}
            dirty=true;
        }
        public ResetFlowViewState CaptureView()=>Data==null?null:new ResetFlowViewState{runId=Data.RunId,phase=(int)Phase,selected=selected.OrderBy(x=>x).ToArray(),
            position=scroll.verticalNormalizedPosition,equipmentReturn=EquipmentReturn,details=details,infoId=InfoId};
        public void RestoreView(ResetFlowViewState state)
        {
            if(state==null||Data==null||state.runId!=Data.RunId)return;
            selected.Clear();foreach(string id in state.selected??Array.Empty<string>())if(Data.Powers.Any(p=>p.Id==id)&&selected.Count<Data.Capacity)selected.Add(id);
            if(Phase!=ResetFlowPhase.Result)Phase=state.phase==(int)ResetFlowPhase.Preparation||state.phase==(int)ResetFlowPhase.Confirmation?ResetFlowPhase.Preparation:ResetFlowPhase.Closed;
            port?.SetResetConfirmationPaused(false);EquipmentReturn=state.equipmentReturn;details=state.details;signature=null;Render();Reflow();
            scroll.verticalNormalizedPosition=float.IsNaN(state.position)||float.IsInfinity(state.position)?1:Mathf.Clamp01(state.position);
            if(Phase==ResetFlowPhase.Preparation&&Data.Powers.Any(p=>p.Id==state.infoId))InfoId=state.infoId;
        }
        void LateUpdate()=>Reflow();
        public void Reflow()
        {
            if(catalog==null||card==null)return;var size=card.rect.size;if(size.x<=0||size.y<=0||!dirty&&(lastSize-size).sqrMagnitude<.01f)return;
            float position=scroll.verticalNormalizedPosition;dirty=false;lastSize=size;float p=catalog.padding,w=size.x-2*p;
            float headerHeight;
            if(Phase==ResetFlowPhase.Confirmation)
            {
                // This card is reused by the modal: retain its pre-R01 layout and typography.
                headerHeight=105;Top(heading,p,0,w,headerHeight);
                LowerWindowLayout.Bounds(title.rectTransform,.04f,.06f,.96f,.94f);
                title.fontSize=42;title.enableAutoSizing=false;
                title.alignment=TextAlignmentOptions.TopLeft;
                title.textWrappingMode=TextWrappingModes.Normal;title.overflowMode=TextOverflowModes.Overflow;
                var icon=heading.Find("R01Icon");if(icon!=null)icon.gameObject.SetActive(false);
            }
            else
            {
                var icon=heading.Find("R01Icon");if(icon!=null)icon.gameObject.SetActive(true);
                headerHeight=LowerWindowLayout.Header(heading,title,catalog.shared);
            }
            Top(footer,p,size.y-112-p,w,112);
            Top((RectTransform)back.transform,0,0,w*.38f,100);Top((RectTransform)action.transform,w*.40f,0,w*.60f,100);
            float h=Mathf.Max(40,size.y-headerHeight-112-p-24);Top((RectTransform)scroll.transform,p,headerHeight+12,w,h);Top(scroll.viewport,0,0,w-30,h);
            Top((RectTransform)scroll.verticalScrollbar.transform,w-36,0,48,h);
            foreach(var text in new[]{summary,powersHeading,equipmentBody,consequences,error})
                text.GetComponent<LayoutElement>().preferredHeight=Mathf.Max(30,text.GetPreferredValues(text.text,w-70,0).y+16);
            foreach(var row in rows)if(row.gameObject.activeSelf)
                row.GetComponent<LayoutElement>().preferredHeight=Mathf.Max(130,row.title.GetPreferredValues(row.title.text,(w-70)*.56f,0).y+24);
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);Canvas.ForceUpdateCanvases();scroll.verticalNormalizedPosition=position;
        }
        static void Top(RectTransform r,float x,float y,float width,float height)
        {r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(width,height);}
    }
}
