using System;
using System.Collections.Generic;
using IBM.Application;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class PowerChoicePanelPresenter:MonoBehaviour
    {
        public PowerChoiceCatalog catalog;
        public RectTransform heading;
        public TMP_Text title,context,owned,confirmText,error;
        public ScrollRect scroll,ownedScroll;
        public Button confirm;
        public PowerChoiceCardView[] cards;
        public IReadOnlyList<PowerChoiceCardData> Data {get;private set;}
        public string SelectedId {get;private set;}
        public string ContextId {get;private set;}
        public int InputVersion {get;private set;}
        public event Action<string> SelectionChanged;
        public event Action<string,string> ConfirmRequested;
        public event Action<string> InfoRequested;
        bool dirty=true,busy,failed,production;
        int milestonePoint;
        string[] ownedIds=Array.Empty<string>();
        Vector2 lastSize;
        float? restoreScroll,restoreOwned;
        readonly HashSet<Button> wired=new HashSet<Button>();
        void Awake()=>Wire();
        void Wire()
        {
            for(int i=0;i<cards.Length;i++)
            {
                int index=i;var card=cards[i];
                Hook(card.button,()=>Select(index));
                if(card.info!=null)Hook(card.info,()=>{if(Data!=null&&index<Data.Count)InfoRequested?.Invoke(Data[index].Id);});
            }
            if(confirm!=null)Hook(confirm,()=>{if(!busy&&production&&SelectedId!=null)ConfirmRequested?.Invoke(ContextId,SelectedId);});
        }
        void Hook(Button button,Action action)
        {
            if(!wired.Add(button))return;
            var guard=button.GetComponent<PowerChoiceInputGuard>()??button.gameObject.AddComponent<PowerChoiceInputGuard>();guard.owner=this;
            button.onClick.AddListener(()=>{if(guard.Accept())action();});
        }
        void OnEnable(){GameLocalization.Changed+=Refresh;Refresh();}
        void OnDisable(){GameLocalization.Changed-=Refresh;scroll.StopMovement();}
        public void Bind(IReadOnlyList<PowerChoiceCardData> data)=>BindData(data,null,null,0);
        public void BindOffer(HeroScreenData model)
        {
            catalog.presentation.Validate();
            var data=new List<PowerChoiceCardData>();foreach(var power in model.PowerCandidates)data.Add(catalog.presentation.Project(power));
            BindData(data,model.PowerOfferContext,model.OwnedPowers,model.PowerOfferPoint);
        }
        void BindData(IReadOnlyList<PowerChoiceCardData> data,string identity,IReadOnlyList<string> ownedPowers,int point)
        {
            if(data!=null)
            {
                if(data.Count<1||data.Count>7||data.Count>cards.Length)throw new ArgumentException("Expected one to seven Power cards.");
                var copy=new PowerChoiceCardData[data.Count];var ids=new HashSet<string>(StringComparer.Ordinal);
                for(int i=0;i<data.Count;i++)
                {if(data[i]==null||!ids.Add(data[i].Id))throw new ArgumentException("Power card IDs must be unique.");copy[i]=data[i];}
                Data=Array.AsReadOnly(copy);
            }
            else Data=null;
            Wire();ContextId=identity;production=!string.IsNullOrEmpty(identity);milestonePoint=point;
            ownedIds=new string[ownedPowers?.Count??0];for(int i=0;i<ownedIds.Length;i++)ownedIds[i]=ownedPowers[i];
            SelectedId=null;InputVersion++;busy=false;failed=false;
            restoreScroll=1;restoreOwned=1;
            for(int i=0;i<cards.Length;i++)
            {
                bool active=Data!=null&&i<Data.Count;
                cards[i].gameObject.SetActive(active);cards[i].Bind(catalog,active?Data[i]:null);
                if(cards[i].info!=null)cards[i].info.gameObject.SetActive(production);
            }
            Refresh();scroll.StopMovement();scroll.verticalNormalizedPosition=1;
            if(ownedScroll!=null)ownedScroll.verticalNormalizedPosition=1;
        }
        public void SelectId(string id)
        {
            if(Data==null||busy)return;
            foreach(var data in Data)if(data.Id==id)
            {
                if(SelectedId==id)return;
                SelectedId=id;InputVersion++;failed=false;
                foreach(var card in cards)card.SetSelected(card.Data?.Id==id);
                Refresh();SelectionChanged?.Invoke(id);return;
            }
        }
        void Select(int index){if(Data!=null&&index<Data.Count)SelectId(Data[index].Id);}
        public void SetBusy(bool value){busy=value;Refresh();}
        public void ShowFailure(){failed=true;Refresh();}
        public void Refresh()
        {
            if(catalog==null)return;
            if(!dirty)
            {
                restoreScroll=scroll.verticalNormalizedPosition;
                if(ownedScroll!=null)restoreOwned=ownedScroll.verticalNormalizedPosition;
            }
            title.text=GameLocalization.Text("power.choice.title");
            foreach(var card in cards)card.RefreshText();
            if(context!=null)
            {
                context.gameObject.SetActive(production);
                context.text=GameLocalization.Text("power.choice.context").Replace("{point}",milestonePoint.ToString());
            }
            if(ownedScroll!=null)
            {
                ownedScroll.gameObject.SetActive(production);
                var names=new List<string>();foreach(var id in ownedIds)names.Add(GameLocalization.Text(id));
                owned.text=GameLocalization.Text("power.choice.build").Replace("{count}",names.Count.ToString())+" "+string.Join(", ",names);
            }
            if(confirm!=null)
            {
                confirm.gameObject.SetActive(production);confirm.interactable=production&&SelectedId!=null&&!busy;
                confirmText.text=SelectedId==null?GameLocalization.Text("choose.power"):GameLocalization.Text("power.choice.confirm").Replace("{name}",GameLocalization.Text(SelectedId));
            }
            if(error!=null){error.gameObject.SetActive(production&&failed);error.text=GameLocalization.Text("error");}
            dirty=true;
        }
        public void Invalidate(){dirty=true;}
        void LateUpdate()=>Reflow();
        public void Reflow()
        {
            var size=((RectTransform)transform).rect.size;
            if(catalog==null||size.x<=0||size.y<=0||!dirty&&(size-lastSize).sqrMagnitude<.01f)return;
            dirty=false;lastSize=size;
            float position=restoreScroll??scroll.verticalNormalizedPosition;
            float buildPosition=restoreOwned??ownedScroll?.verticalNormalizedPosition??1;
            restoreScroll=null;restoreOwned=null;
            float p=catalog.panelPadding,width=size.x-2*p;
            Top(heading,p,0,Mathf.Min(width,820),catalog.headerHeight);
            float top=catalog.headerHeight+catalog.spacing,footer=0;
            if(production)
            {
                float h=Mathf.Max(72,context.GetPreferredValues(context.text,width,10000).y+8);
                Top((RectTransform)context.transform,p,top,width,h);top+=h+8;
                Top(ownedScroll.viewport,p,top,width,76);top+=76+catalog.spacing;
                owned.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(76,owned.GetPreferredValues(owned.text,width-12,10000).y+8));
                float confirmHeight=Mathf.Max(88,confirmText.GetPreferredValues(confirmText.text,width-36,10000).y+24);
                footer=confirmHeight+p+(failed?48:0);
                Top((RectTransform)confirm.transform,p,size.y-footer,width,confirmHeight);
                Top((RectTransform)error.transform,p,size.y-p-44,width,44);
            }
            Top(scroll.viewport,p,top,width,Mathf.Max(40,size.y-top-p-footer));
            float y=0;
            foreach(var card in cards)
            {
                if(!card.gameObject.activeSelf)continue;
                float h=card.MeasureHeight(width);Top((RectTransform)card.transform,0,y,width,h);card.Arrange(width,h);
                y+=h+catalog.spacing;
            }
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(0,y-catalog.spacing));
            scroll.verticalNormalizedPosition=position;
            if(ownedScroll!=null)ownedScroll.verticalNormalizedPosition=buildPosition;
        }
        static void Top(RectTransform rect,float x,float y,float width,float height)
        {rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(width,height);}
    }
}
