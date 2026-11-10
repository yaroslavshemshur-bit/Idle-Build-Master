using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed class PowersBrowserPanelPresenter : MonoBehaviour
    {
        public PowersBrowserCatalog catalog;
        public RectTransform heading,tabs,listArea;
        public TMP_Text title,empty;
        public Button close,currentTab,libraryTab;
        public TMP_Text currentText,libraryText;
        public ScrollRect scroll;
        public PowersBrowserData Data { get; private set; }
        public int ActiveTab { get; private set; }
        public IReadOnlyList<PowerChoiceCardView> Rows=>rows;
        public int VisibleCount=>Data==null?0:ActiveTab==0?Data.Current.Count:Data.Library.Count;
        public event Action CloseRequested;
        public string ContextId {get;private set;}
        public int RenderVersion {get;private set;}
        IPowersBrowserScreenPort source;
        TMP_Text nextChoice;
        string runId;
        readonly List<PowerChoiceCardView> rows=new List<PowerChoiceCardView>();
        readonly float[] positions={1,1};
        readonly string[] anchors=new string[2];
        readonly float[] offsets=new float[2];
        bool dirty=true,restorePosition;
        bool wired;
        Vector2 lastSize;
        void Awake()
        {
            Wire();
        }
        void Wire()
        {
            if(wired)return;wired=true;
            currentTab.onClick.AddListener(()=>SelectTab(0));libraryTab.onClick.AddListener(()=>SelectTab(1));
            close.onClick.AddListener(()=>CloseRequested?.Invoke());
            nextChoice=Instantiate(title,transform);
            nextChoice.name="NextSkillChoice";
            nextChoice.alignment=TextAlignmentOptions.Center;
            nextChoice.textWrappingMode=TextWrappingModes.Normal;
            nextChoice.overflowMode=TextOverflowModes.Overflow;
            nextChoice.enableAutoSizing=true;
            nextChoice.fontSizeMin=22;
            nextChoice.fontSizeMax=37;
            nextChoice.margin=new Vector4(4,0,4,0);
            nextChoice.raycastTarget=false;
        }
        void OnEnable(){GameLocalization.Changed+=Refresh;restorePosition=true;RefreshFromPort();Refresh();}
        void OnDisable(){GameLocalization.Changed-=Refresh;SavePosition();scroll.StopMovement();}
        public void Bind(PowersBrowserData data)
        {source=null;ContextId=null;runId=null;Apply(data,true);}
        public void BindPort(IPowersBrowserScreenPort port)
        {
            source=port;Wire();
            if(source==null){Bind(null);return;}
            RefreshFromPort();
        }
        public void RefreshFromPort()
        {
            if(source==null)return;
            var model=source.ReadPowersBrowser();
            if(model==null)throw new InvalidOperationException("Powers browser requires an authoritative snapshot.");
            if(ContextId==model.ContextId)return;
            var data=PowersBrowserData.Project(model,catalog.cardStyle.presentation);
            bool reset=runId!=model.RunId;runId=model.RunId;ContextId=model.ContextId;Apply(data,reset);
        }
        void Apply(PowersBrowserData data,bool reset)
        {
            Wire();if(!reset)SavePosition();Data=data;
            if(reset){ActiveTab=0;positions[0]=positions[1]=1;anchors[0]=anchors[1]=null;offsets[0]=offsets[1]=0;}
            RenderRows();
        }
        void SavePosition()
        {
            if(restorePosition||scroll.content.rect.height<=0)return;
            positions[ActiveTab]=Position(scroll.verticalNormalizedPosition);anchors[ActiveTab]=null;
            float top=scroll.content.anchoredPosition.y;
            foreach(var row in rows)
            {
                if(!row.gameObject.activeSelf||row.Data==null)continue;
                var rect=(RectTransform)row.transform;float y=-rect.anchoredPosition.y;
                if(y+rect.rect.height<=top)continue;
                anchors[ActiveTab]=row.Data.Id;offsets[ActiveTab]=top-y;break;
            }
        }
        public PowersBrowserViewState CaptureView()
        {
            SavePosition();return new PowersBrowserViewState{tab=ActiveTab,current=positions[0],library=positions[1],
                currentAnchor=anchors[0],libraryAnchor=anchors[1],currentOffset=offsets[0],libraryOffset=offsets[1]};
        }
        public void RestoreView(PowersBrowserViewState state)
        {
            if(state==null)return;
            ActiveTab=Mathf.Clamp(state.tab,0,1);positions[0]=Position(state.current);positions[1]=Position(state.library);
            anchors[0]=state.currentAnchor;anchors[1]=state.libraryAnchor;
            offsets[0]=Finite(state.currentOffset);offsets[1]=Finite(state.libraryOffset);RenderRows();
        }
        static float Position(float value)=>float.IsNaN(value)||float.IsInfinity(value)?1:Mathf.Clamp01(value);
        static float Finite(float value)=>float.IsNaN(value)||float.IsInfinity(value)?0:value;
        public void SelectTab(int tab)
        {
            if(tab<0||tab>1)throw new ArgumentOutOfRangeException(nameof(tab));
            if(ActiveTab==tab)return;
            SavePosition();ActiveTab=tab;RenderRows();
        }
        void RenderRows()
        {
            RenderVersion++;
            var data=Data==null?Array.Empty<PowerChoiceCardData>():ActiveTab==0?Data.Current:Data.Library;
            while(rows.Count<data.Count)
            {
                var row=Instantiate(catalog.cardPrefab,scroll.content);row.name="PowerRow_"+rows.Count;
                rows.Add(row);
            }
            for(int i=0;i<rows.Count;i++)
            {
                bool active=i<data.Count;rows[i].gameObject.SetActive(active);
                rows[i].browseMode=true;rows[i].Bind(catalog.cardStyle,active?data[i]:null);
            }
            scroll.StopMovement();restorePosition=true;Refresh();
        }
        public void Refresh()
        {
            if(catalog==null)return;
            if(!dirty&&!restorePosition)SavePosition();
            restorePosition=true;
            title.text=GameLocalization.Text("powers.browser.title")+" · "+(Data?.Current.Count??0);
            nextChoice.gameObject.SetActive(Data!=null);
            nextChoice.color=catalog.cardStyle.ink;
            var choice=Data?.NextChoice;
            if(Data?.ChoiceReady==true)nextChoice.text=GameLocalization.Text("powers.browser.choice.ready");
            else if(choice is { } campaign)
                nextChoice.text=string.Format(GameLocalization.Text("powers.browser.choice.next"),campaign.location,campaign.stage,campaign.battle);
            else if(Data?.NextEndlessChoice is int floor)
                nextChoice.text=string.Format(GameLocalization.Text("powers.browser.choice.endless"),floor);
            else nextChoice.text=GameLocalization.Text("powers.browser.choice.none");
            currentText.text=GameLocalization.Text("powers.browser.current");
            libraryText.text=GameLocalization.Text("powers.browser.library");
            empty.text=GameLocalization.Text(ActiveTab==0?"powers.browser.empty.current":"powers.browser.empty.library");
            empty.gameObject.SetActive(VisibleCount==0);
            foreach(var row in rows)if(row.gameObject.activeSelf)row.RefreshText();
            StyleTab(currentTab,currentText,ActiveTab==0);
            StyleTab(libraryTab,libraryText,ActiveTab==1);
            dirty=true;
        }
        void StyleTab(Button button,TMP_Text caption,bool selected)
        {
            button.image.sprite=(selected?catalog.selectedTab:catalog.unselectedTab)??
                catalog.cardStyle.shared.Sprite(selected?"owner.selected":"owner.mode");
            button.image.type=Image.Type.Sliced;button.image.color=Color.white;
            // Match the imported Settings segments: 17px blue borders, 30px beige borders / 2.
            button.image.pixelsPerUnitMultiplier=selected?1:2;
            caption.color=selected?Color.white:catalog.cardStyle.ink;
            LowerWindowLayout.Bounds(caption.rectTransform,.04f,.10f,.96f,.90f);
            caption.margin=new Vector4(10,0,10,0);
            caption.enableAutoSizing=true;caption.fontSizeMin=22;caption.fontSizeMax=34;
            caption.textWrappingMode=TextWrappingModes.NoWrap;
        }
        public void Invalidate(){dirty=true;}
        void LateUpdate(){Reflow();}
        public void Reflow()
        {
            var size=((RectTransform)transform).rect.size;
            if(catalog==null||size.x<=0||size.y<=0||!dirty&&(size-lastSize).sqrMagnitude<.01f)return;
            // Preserve the user's position when language or dimensions change.
            if(!restorePosition)SavePosition();
            dirty=false;lastSize=size;
            float p=catalog.padding,width=size.x-2*p,gap=catalog.spacing;
            float headingFraction=Data!=null?.50f:.88f;
            float headerHeight=LowerWindowLayout.Header(heading,title,catalog.cardStyle.shared,headingFraction);
            Top((RectTransform)close.transform,size.x-p-80,18,80,80);
            float choiceX=heading.anchorMax.x*size.x+8;
            Top(nextChoice.rectTransform,choiceX,8,Mathf.Max(24,size.x-p-94-choiceX),headerHeight-16);
            Top(tabs,p,headerHeight+gap,width,catalog.tabHeight);
            float half=(width-catalog.tabSpacing)/2;
            Top((RectTransform)currentTab.transform,0,0,half,catalog.tabHeight);
            Top((RectTransform)libraryTab.transform,half+catalog.tabSpacing,0,half,catalog.tabHeight);
            float top=headerHeight+catalog.tabHeight+gap*2;
            float height=Mathf.Max(50,size.y-top-p);
            Top(listArea,p,top,width,height);
            Top(scroll.viewport,10,10,width-38,height-20);
            Top((RectTransform)scroll.verticalScrollbar.transform,width-39,12,48,height-24);
            float y=0,cardWidth=width-38;
            foreach(var row in rows)
            {
                if(!row.gameObject.activeSelf)continue;
                float h=row.MeasureHeight(cardWidth);Top((RectTransform)row.transform,0,y,cardWidth,h);
                row.Arrange(cardWidth,h);y+=h+gap;
            }
            scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,Mathf.Max(0,y-gap));
            float position=positions[ActiveTab];
            if(anchors[ActiveTab]!=null)
            {
                foreach(var row in rows)
                {
                    if(!row.gameObject.activeSelf||row.Data?.Id!=anchors[ActiveTab])continue;
                    float range=Mathf.Max(0,scroll.content.rect.height-scroll.viewport.rect.height);
                    var rect=(RectTransform)row.transform;
                    float offset=Mathf.Clamp(offsets[ActiveTab],-gap,Mathf.Max(0,rect.rect.height-.01f));
                    float target=-rect.anchoredPosition.y+offset;
                    position=range>0?1-Mathf.Clamp01(target/range):1;break;
                }
            }
            scroll.verticalNormalizedPosition=position;restorePosition=false;
        }
        static void Top(RectTransform rect,float x,float y,float width,float height)
        {rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);rect.anchoredPosition=new Vector2(x,-y);rect.sizeDelta=new Vector2(width,height);}
    }
}
