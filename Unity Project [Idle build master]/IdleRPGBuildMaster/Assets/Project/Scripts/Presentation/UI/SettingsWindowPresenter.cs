using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public interface IAdPrivacyOptionsPort
    {
        bool AdPrivacyOptionsRequired {get;}
        bool AdPrivacyOptionsBusy {get;}
        void ShowAdPrivacyOptions();
    }

    public sealed partial class SettingsWindowPresenter:MonoBehaviour
    {
        [Serializable] public struct FontBinding{public TMP_Text text;public int role;}
        [Serializable] public struct Section{public VerticalLayoutGroup group;public LayoutElement heading;}
        [Serializable] public struct Row{public HorizontalLayoutGroup group;public LayoutElement layout;public bool account;}
        [Serializable] public struct WidthBinding{public LayoutElement element;public int role;}
        public SettingsScreenCatalog catalog;
        public RectTransform panel,header,footer,viewport,dimmer,languagePanel;
        public ScrollRect scroll;
        public VerticalLayoutGroup content;
        public Section[] sections;public Row[] rows;public FontBinding[] fonts;
        public WidthBinding[] widths;
        public Button close,closeCross,languageOpen,languageClose,connect;
        public Button[] languageChoices,numberChoices;
        public TMP_Text[] languageNames,numberNames;
        public Image[] languageChecks,numberBackgrounds;
        public TMP_Text currentLanguage,profileName,accountState,accountHint,connectText,version;
        public TMP_Text[] volumeValues,toggleStates;
        public Slider[] volumes;
        public Toggle[] toggles;
        public Image[] toggleBacks;public RectTransform[] toggleKnobs;
        public Image placeholder,connectedCheck;
        public RawImage avatar;
        public RectTransform accountColumn;
        public GameObject languageDialog;
        [NonSerialized] public DeveloperPopup developerPopup;
        SettingsRuntime runtime;bool wired;float oldWidth=-1,oldHeight=-1;bool dirty=true;
        const string PrivacyPolicyUrl = "https://sites.google.com/view/reborn-stronger-privacy-policy";
        IAdPrivacyOptionsPort privacyOptions;
        LayoutElement privacyPolicyRow;
        TMP_Text privacyPolicyLabel;
        Button privacyButton;
        TMP_Text privacyLabel;
        LayoutElement privacyLayout;
        RectTransform languageList;
        ScrollRect languageScroll;
        public bool IsLanguageOpen=>languageDialog.activeSelf;
        public float Scale{get;private set;}=1;
        public void Open(SettingsRuntime services,IAdPrivacyOptionsPort privacy=null,IHardResetPort reset=null,Action afterReset=null)
        {
            Detach();
            runtime=services;privacyOptions=privacy;hardResetPort=reset;afterHardReset=afterReset;
            runtime.Initialize();Wire();transform.SetAsLastSibling();
            gameObject.SetActive(true);languageDialog.SetActive(false);
            runtime.Preferences.Changed-=Render;runtime.Preferences.Changed+=Render;
            runtime.Account.Changed-=Render;runtime.Account.Changed+=Render;
            GameLocalization.Changed-=Render;GameLocalization.Changed+=Render;
            dirty=true;Render();scroll.verticalNormalizedPosition=1;
        }
        public void Close(){CloseHardReset();developerPopup?.Close();Detach();languageDialog.SetActive(false);gameObject.SetActive(false);}
        void Wire()
        {
            if(wired)return;wired=true;
            EnsureLanguageChoices();
            privacyButton=Instantiate(close,content.transform);
            privacyButton.name="AdPrivacyOptions";
            privacyButton.gameObject.SetActive(false);
            privacyButton.onClick.RemoveAllListeners();
            privacyButton.onClick.AddListener(()=>privacyOptions?.ShowAdPrivacyOptions());
            privacyLayout=privacyButton.GetComponent<LayoutElement>()??privacyButton.gameObject.AddComponent<LayoutElement>();
            privacyLabel=privacyButton.GetComponentInChildren<TMP_Text>(true);
            foreach(var localized in privacyButton.GetComponentsInChildren<UiCatalogLabel>(true))
                localized.enabled=false;
            BuildHardReset();
#if UNITY_EDITOR || (DEVELOPMENT_BUILD && (UNITY_ANDROID || UNITY_STANDALONE_WIN))
            var dev=Instantiate(close,content.transform);dev.name="DevelopmentCheats";
            var layout=dev.GetComponent<LayoutElement>()??dev.gameObject.AddComponent<LayoutElement>();layout.preferredHeight=90;
            var label=dev.GetComponentInChildren<TMP_Text>();label.text="DEV · Читы / Cheats";label.enableAutoSizing=true;label.fontSizeMin=22;label.fontSizeMax=38;
            foreach(var localized in dev.GetComponentsInChildren<UiCatalogLabel>())
                if(UnityEngine.Application.isPlaying)Destroy(localized);else DestroyImmediate(localized);
            dev.onClick.RemoveAllListeners();dev.onClick.AddListener(()=>{var game=UnityEngine.Object.FindAnyObjectByType<IBM.Presentation.GameRoot>();if(game==null)return;Close();game.OpenDevelopmentPanel();});
#endif
            CreatePrivacyPolicyLink();
            close.onClick.AddListener(Close);closeCross.onClick.AddListener(Close);
            languageOpen.onClick.AddListener(()=>{languageDialog.SetActive(true);Render();});
            languageClose.onClick.AddListener(()=>languageDialog.SetActive(false));
            connect.onClick.AddListener(()=>runtime.Account.Connect());
            for(int i=0;i<languageChoices.Length;i++){int index=i;languageChoices[i].onClick.AddListener(()=>GameLocalization.SetLanguage(GameLocalization.SupportedLanguages[index]));}
            for(int i=0;i<volumes.Length;i++){int index=i;volumes[i].onValueChanged.AddListener(value=>runtime.Preferences.Update(s=>{if(index==0)s.music=value/100;else s.sound=value/100;}));}
            for(int i=0;i<toggles.Length;i++){int index=i;toggles[i].onValueChanged.AddListener(value=>runtime.Preferences.Update(s=>{if(index==0)s.vibration=value;else if(index==1)s.shake=value;else s.reduceFlashes=value;}));}
            for(int i=0;i<numberChoices.Length;i++){bool reduced=i==1;numberChoices[i].onClick.AddListener(()=>runtime.Preferences.Update(s=>s.reducedNumbers=reduced));}
        }
        void CreatePrivacyPolicyLink()
        {
            var row = new GameObject("PrivacyPolicyLink", typeof(RectTransform), typeof(Image),
                typeof(Button), typeof(LayoutElement));
            row.transform.SetParent(content.transform, false);
            row.GetComponent<Image>().color = Color.clear;
            privacyPolicyRow = row.GetComponent<LayoutElement>();

            var caption = new GameObject("Caption", typeof(RectTransform), typeof(TextMeshProUGUI));
            caption.transform.SetParent(row.transform, false);
            privacyPolicyLabel = caption.GetComponent<TMP_Text>();
            var rect = privacyPolicyLabel.rectTransform;
            rect.anchorMin = new Vector2(.04f, 0);
            rect.anchorMax = new Vector2(.96f, 1);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            privacyPolicyLabel.font = version.font;
            privacyPolicyLabel.alignment = TextAlignmentOptions.Center;
            privacyPolicyLabel.fontStyle = FontStyles.Underline;
            privacyPolicyLabel.color = new Color32(57, 91, 125, 255);
            privacyPolicyLabel.raycastTarget = false;
            privacyPolicyLabel.enableAutoSizing = true;

            var link = row.GetComponent<Button>();
            link.targetGraphic = privacyPolicyLabel;
            link.onClick.AddListener(() => UnityEngine.Application.OpenURL(PrivacyPolicyUrl));
        }

        public void Render()
        {
            if(runtime==null)return;
            var s=runtime.Preferences.Current;
            float[] values={s.music,s.sound};bool[] states={s.vibration,s.shake,s.reduceFlashes};
            for(int i=0;i<2;i++){int value=Mathf.RoundToInt(values[i]*100);volumes[i].SetValueWithoutNotify(value);volumeValues[i].text=value+"%";}
            for(int i=0;i<3;i++)
            {
                toggles[i].SetIsOnWithoutNotify(states[i]);toggleBacks[i].sprite=catalog.Sprite(states[i]?"toggle_on_base":"toggle_off_base");
                toggleKnobs[i].anchorMin=toggleKnobs[i].anchorMax=new Vector2(states[i]?.75f:.25f,.5f);
                toggleKnobs[i].anchoredPosition=Vector2.zero;
                toggleStates[i].text=T(states[i]?"on":"off");toggleStates[i].color=states[i]?catalog.connected:catalog.secondary;
            }
            for(int i=0;i<numberChoices.Length;i++)
            {
                bool selected=(i==1)==s.reducedNumbers;
                numberBackgrounds[i].sprite=catalog.Sprite(selected?"segment_selected":"segment_unselected");
                numberBackgrounds[i].pixelsPerUnitMultiplier=catalog.Multiplier(selected?"segment_selected":"segment_unselected");
                numberNames[i].color=selected?Color.white:catalog.ink;
            }
            currentLanguage.text=GameLocalization.LanguageName(GameLocalization.Language);
            for(int i=0;i<languageChoices.Length;i++)
            {string code=GameLocalization.SupportedLanguages[i];languageNames[i].text=GameLocalization.LanguageName(code);languageChecks[i].enabled=code==GameLocalization.Language;}
            var state=runtime.Account.State;var profile=runtime.Account.Profile;
            bool connected=state==AccountConnectionState.Connected&&profile!=null;
            profileName.text=connected?profile.Name:"";profileName.gameObject.SetActive(connected);
            avatar.texture=connected?profile.Avatar:null;avatar.gameObject.SetActive(avatar.texture!=null);placeholder.gameObject.SetActive(avatar.texture==null);
            connectedCheck.enabled=connected;
            connectedCheck.transform.parent.gameObject.SetActive(connected);
            string key=state==AccountConnectionState.NotConfigured?"unconfigured":state==AccountConnectionState.Unsupported?"unsupported":state==AccountConnectionState.Checking?"checking":state==AccountConnectionState.Connecting?"connecting":state==AccountConnectionState.Error?"error":connected?"connected":"disconnected";
            accountState.text=T("account."+key);accountState.color=connected?catalog.connected:catalog.secondary;
            accountHint.text=T(key=="unconfigured"?"account.setup.hint":key=="unsupported"?"account.platform.hint":key=="error"?"account.error.hint":"account.local.hint");
            accountHint.gameObject.SetActive(!connected);
            bool busy=state==AccountConnectionState.Checking||state==AccountConnectionState.Connecting;
            connect.gameObject.SetActive(!connected);connect.interactable=!busy&&state!=AccountConnectionState.NotConfigured&&state!=AccountConnectionState.Unsupported;
            connectText.text=T(state==AccountConnectionState.Error?"account.retry":"account.connect");
            version.text=string.Format(T("version"),UnityEngine.Application.version);
            privacyPolicyLabel.text=T("privacy.policy");
            privacyLabel.text=T("ad.privacy");
            RefreshPrivacyButton();
            RenderHardReset();
            runtime.audioManager.Apply();dirty=true;
        }
        public static string T(string key)=>GameLocalization.Text("settings."+key);
        void EnsureLanguageChoices()
        {
            // All native language names must render even before selecting a CJK locale.
            LocalizationFontFallback.Ensure("zh-Hans");
            int count=GameLocalization.SupportedLanguages.Length;
            if(languageChoices.Length<count)
            {
                int old=languageChoices.Length;
                Array.Resize(ref languageChoices,count);Array.Resize(ref languageNames,count);Array.Resize(ref languageChecks,count);
                for(int i=old;i<count;i++)
                {
                    var clone=Instantiate(languageChoices[0],languageChoices[0].transform.parent);
                    clone.name="Language_"+i;languageChoices[i]=clone;
                    languageNames[i]=clone.transform.Find("Name").GetComponent<TMP_Text>();
                    languageChecks[i]=clone.transform.Find("Selected").GetComponent<Image>();
                }
            }
            var view=new GameObject("LanguageViewport",typeof(RectTransform),typeof(RectMask2D));
            var viewportRect=(RectTransform)view.transform;
            viewportRect.SetParent(languagePanel,false);
            viewportRect.anchorMin=Vector2.zero;viewportRect.anchorMax=Vector2.one;
            languageList=new GameObject("Languages",typeof(RectTransform)).GetComponent<RectTransform>();
            languageList.SetParent(viewportRect,false);
            languageList.anchorMin=new Vector2(0,1);languageList.anchorMax=Vector2.one;
            languageList.pivot=new Vector2(.5f,1);
            languageScroll=view.AddComponent<ScrollRect>();
            languageScroll.viewport=viewportRect;languageScroll.content=languageList;
            languageScroll.horizontal=false;languageScroll.movementType=ScrollRect.MovementType.Clamped;
            for(int i=0;i<count;i++)
            {
                var rect=(RectTransform)languageChoices[i].transform;
                rect.SetParent(languageList,false);
                rect.anchorMin=new Vector2(0,1);rect.anchorMax=Vector2.one;rect.pivot=new Vector2(.5f,1);
                var nameRect=languageNames[i].rectTransform;
                nameRect.anchorMin=new Vector2(.12f,0);nameRect.anchorMax=new Vector2(.76f,1);
                nameRect.offsetMin=nameRect.offsetMax=Vector2.zero;
                languageNames[i].enableAutoSizing=true;
                languageNames[i].textWrappingMode=TextWrappingModes.NoWrap;
                var check=languageChecks[i].rectTransform;
                check.anchorMin=new Vector2(.025f,.28f);check.anchorMax=new Vector2(.095f,.72f);
                check.offsetMin=check.offsetMax=Vector2.zero;
                languageChecks[i].preserveAspect=true;
                var flag=new GameObject("Flag",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                flag.transform.SetParent(rect,false);
                flag.texture=Resources.Load<Texture2D>("LanguageFlags/"+GameLocalization.SupportedLanguages[i]);
                flag.raycastTarget=false;
                flag.rectTransform.anchorMin=flag.rectTransform.anchorMax=new Vector2(.88f,.5f);
            }
        }
        void ReflowLanguageDialog(float width,float height)
        {
            languagePanel.anchorMin=languagePanel.anchorMax=new Vector2(.5f,.5f);
            languagePanel.sizeDelta=new Vector2(Mathf.Min(width,820*Scale),Mathf.Min(1130*Scale,height*.92f));
            var title=(RectTransform)languagePanel.Find("Title");
            title.anchorMin=new Vector2(.06f,1);title.anchorMax=new Vector2(.94f,1);
            title.pivot=new Vector2(.5f,1);title.anchoredPosition=new Vector2(0,-20*Scale);title.sizeDelta=new Vector2(0,80*Scale);
            var closeRect=(RectTransform)languageClose.transform;
            closeRect.anchorMin=new Vector2(.27f,0);closeRect.anchorMax=new Vector2(.73f,0);
            closeRect.pivot=new Vector2(.5f,0);closeRect.anchoredPosition=new Vector2(0,24*Scale);closeRect.sizeDelta=new Vector2(0,76*Scale);
            if(languageList==null)return;
            languageScroll.viewport.offsetMin=new Vector2(28*Scale,120*Scale);
            languageScroll.viewport.offsetMax=new Vector2(-28*Scale,-110*Scale);
            languageList.sizeDelta=new Vector2(0,(languageChoices.Length*98-10)*Scale);
            for(int i=0;i<languageChoices.Length;i++)
            {
                var rect=(RectTransform)languageChoices[i].transform;
                rect.sizeDelta=new Vector2(0,88*Scale);rect.anchoredPosition=new Vector2(0,-i*98*Scale);
                languageNames[i].fontSize=catalog.bodySize*Scale;
                languageNames[i].fontSizeMax=catalog.bodySize*Scale;
                languageNames[i].fontSizeMin=24*Scale;
                var flag=rect.Find("Flag").GetComponent<RawImage>();
                float aspect=flag.texture!=null?(float)flag.texture.width/flag.texture.height:1.5f;
                flag.rectTransform.sizeDelta=new Vector2(64,64/aspect)*Scale;
            }
        }
        void RefreshPrivacyButton()
        {
            if(privacyButton==null)return;
            bool visible=privacyOptions?.AdPrivacyOptionsRequired==true;
            if(privacyButton.gameObject.activeSelf!=visible)
            {
                privacyButton.gameObject.SetActive(visible);
                dirty=true;
            }
            privacyButton.interactable=visible && !privacyOptions.AdPrivacyOptionsBusy;
        }

        void Update()
        {
            RefreshPrivacyButton();
            if(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame)
            {if(hardResetOverlay!=null&&hardResetOverlay.gameObject.activeSelf)CloseHardReset();else if(developerPopup?.IsOpen==true)developerPopup.Close();else if(languageDialog.activeSelf)languageDialog.SetActive(false);else Close();}
        }
        void LateUpdate()
        {
            var parent=(RectTransform)transform;float w=parent.rect.width,h=parent.rect.height;
            if(dirty||Mathf.Abs(w-oldWidth)>.1f||Mathf.Abs(h-oldHeight)>.1f)
            {oldWidth=w;oldHeight=h;dirty=false;Reflow();}
        }
        public void Reflow()
        {
            var parent=(RectTransform)transform;float width=Mathf.Min(catalog.maxWidth,parent.rect.width*(1-catalog.margin*2));
            Scale=Mathf.Clamp(width/catalog.referenceWidth,.4f,1);
            panel.anchorMin=new Vector2(.5f,catalog.bottom);panel.anchorMax=new Vector2(.5f,catalog.top);
            panel.sizeDelta=new Vector2(width,0);panel.anchoredPosition=Vector2.zero;
            float head=catalog.headerHeight*Scale,foot=catalog.footerHeight*Scale;
            header.anchorMin=new Vector2(0,1);header.anchorMax=Vector2.one;header.pivot=new Vector2(.5f,1);header.sizeDelta=new Vector2(0,head);header.anchoredPosition=Vector2.zero;
            footer.anchorMin=Vector2.zero;footer.anchorMax=Vector2.right;footer.pivot=new Vector2(.5f,0);footer.sizeDelta=new Vector2(0,foot);footer.anchoredPosition=Vector2.zero;
            viewport.anchorMin=Vector2.zero;viewport.anchorMax=Vector2.one;viewport.offsetMin=new Vector2(24*Scale,foot);viewport.offsetMax=new Vector2(-24*Scale,-head-12*Scale);
            content.spacing=catalog.sectionGap*Scale;content.padding=new RectOffset(0,0,10,10);
            foreach(var section in sections)
            {int p=Mathf.RoundToInt(22*Scale);section.group.padding=new RectOffset(p,p,0,p);section.group.spacing=12*Scale;section.heading.preferredHeight=catalog.sectionHeaderHeight*Scale;}
            foreach(var row in rows)
            {row.layout.preferredHeight=(row.account?catalog.accountHeight:catalog.rowHeight)*Scale;row.group.spacing=16*Scale;int p=Mathf.RoundToInt(20*Scale);row.group.padding=new RectOffset(p,p,p,p);}
            foreach(var b in widths){float value=catalog.widths[b.role]*Scale;b.element.preferredWidth=value;b.element.minWidth=value;}
            foreach(var b in fonts)
            {float size=b.role==0?catalog.titleSize:b.role==1?catalog.headingSize:b.role==2?catalog.bodySize:catalog.smallSize;b.text.fontSize=size*Scale;}
            foreach(var knob in toggleKnobs)knob.sizeDelta=new Vector2(64,64)*Scale;
            foreach(var slider in volumes)slider.handleRect.sizeDelta=new Vector2(64,64)*Scale;
            ReflowLanguageDialog(width,parent.rect.height);
            if(privacyLayout!=null)
            {
                privacyLayout.preferredHeight=catalog.rowHeight*Scale;
                privacyLabel.enableAutoSizing=true;
                privacyLabel.fontSizeMax=catalog.bodySize*Scale;
                privacyLabel.fontSizeMin=22*Scale;
            }
            if(privacyPolicyRow!=null)
            {
                privacyPolicyRow.preferredHeight=140*Scale;
                privacyPolicyLabel.fontSizeMin=24*Scale;
                privacyPolicyLabel.fontSizeMax=catalog.smallSize*Scale;
            }
            developerPopup?.ReflowEntry();
            ReflowHardReset(width,parent.rect.height);
            // One bounded rebuild for a resize/data update, never per actor or frame.
            LayoutRebuilder.ForceRebuildLayoutImmediate(content.GetComponent<RectTransform>());
            foreach(var row in rows)
            {float needed=0;foreach(RectTransform child in row.group.transform)if(child.gameObject.activeSelf&&(child.GetComponent<TMP_Text>()!=null||child.GetComponent<VerticalLayoutGroup>()!=null))needed=Mathf.Max(needed,LayoutUtility.GetPreferredHeight(child));row.layout.preferredHeight=Mathf.Max(row.layout.preferredHeight,needed+row.group.padding.vertical);}
            LayoutRebuilder.MarkLayoutForRebuild(content.GetComponent<RectTransform>());
            var canvas=GetComponentInParent<Canvas>().rootCanvas.GetComponent<RectTransform>();var corners=new Vector3[4];canvas.GetWorldCorners(corners);
            Vector2 min=parent.InverseTransformPoint(corners[0]),max=parent.InverseTransformPoint(corners[2]);
            dimmer.anchorMin=dimmer.anchorMax=Vector2.zero;dimmer.pivot=Vector2.zero;dimmer.anchoredPosition=min-parent.rect.min;dimmer.sizeDelta=max-min;
            CanvasDimmer.Fit((RectTransform)languageDialog.transform.Find("Dimmer"));
        }
        void Detach()
        {
            GameLocalization.Changed-=Render;
            if(runtime!=null){runtime.Preferences.Changed-=Render;runtime.Account.Changed-=Render;}
        }
        void OnDisable()=>Detach();
    }
}
