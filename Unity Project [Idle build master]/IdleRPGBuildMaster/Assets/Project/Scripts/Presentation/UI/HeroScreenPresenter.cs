using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IBM.Presentation.UI
{
    public sealed partial class HeroScreenPresenter : MonoBehaviour
    {
        public HeroScreenCatalog catalog;
        public HeroScreenView view;
        public Camera worldCamera;
        public SpriteRenderer backdrop;
        public Transform worldRoot;
        public CombatActorVisual actorPrefab;
        public ActorHudView hudPrefab;
        public SettingsRuntime settingsRuntime;
        public HeroCombatFeedback combatFeedback;
        private CombatPetVisuals combatPets;
        private IHeroScreenPort port;
        private ShopPanel shop;
        private HeroScreenData model;
        static readonly Color[] HeroPalettes={Color.white,new Color(1f,.84f,.71f),new Color(.75f,.93f,1f),new Color(.83f,1f,.76f),new Color(.94f,.79f,1f)};
        private int mode=1;
        private float nextRefresh;
        private string selectedPower;
        private bool settingsOpen;
        private string feedbackRunId;
        private bool languageChanged;
        private int powersReturnTab;
        private int worldReturnTab;
        private int collectionsReturnTab;
        private bool worldReturnSwap;
        public bool WorldOpen=>view.world!=null&&view.world.gameObject.activeSelf;
        private bool powersReturnSwap;
        private bool choiceDialog;
        private bool browsingChoicePowers;
        private bool choosingPower;
        private string powerInfoId;
        private bool equipmentInspectionOpen;
        private IEquipmentQueueScreenPort equipmentQueue;
        private EquipmentQueueData queueData;
        private bool swapPreview;
        public int? PendingEquipmentCount => queueData?.Count;
        public event Action WorldRequested;
        public int SelectedTab { get; private set; }
        private readonly List<Button> choices=new List<Button>();
        private readonly Dictionary<ulong,ActorBinding> actors=new Dictionary<ulong,ActorBinding>();
        private readonly Stack<ActorBinding> pool=new Stack<ActorBinding>();
        private readonly List<ulong> removals=new List<ulong>();
        private sealed class ActorBinding { public CombatActorVisual visual;public ActorHudView hud;public ActorData data;public GameNumber oldHp;public float flash;public int slot;public bool deathShown;public readonly CombatMotionPulse motion=new CombatMotionPulse(),hitMotion=new CombatMotionPulse(); }

        public void Bind(IHeroScreenPort value)
        {
            if(port is IDeferredPurchasePort previousPurchases)previousPurchases.PurchaseCompleted-=Result;
            if(value is IDeferredPurchasePort nextPurchases)nextPurchases.PurchaseCompleted+=Result;
            CloseEquipmentInspection();
            offerKey="";selectedPower=null;powerInfoId=null;choiceDialog=false;browsingChoicePowers=false;
            view.powerChoice?.Bind(null);view.powerChoice?.gameObject.SetActive(false);SetPowerInfo(false);view.dialog.SetActive(false);
            RewardsPanel.Ensure(view,catalog).Bind(value as IRewardsScreenPort);
            view.GetComponent<HeaderRewardView>()?.Bind(view,catalog,value as IRewardsScreenPort,()=>!InputBusy());
            shop=ShopPanel.Ensure(view,catalog);shop.Bind(value as IShopScreenPort);
            DeveloperPopup.Ensure(view,catalog).Bind(value as IDeveloperGiftPort,shop,()=>!InputBusy());
            CombatBoostView.Ensure(view,catalog).Bind(value,()=>!InputBusy());
            shop.collections.onClick.RemoveAllListeners();shop.collections.onClick.AddListener(()=>SelectTab((int)GameplayPanel.Collections));
            var crystalButton=view.crystals.GetComponent<Button>()??view.crystals.gameObject.AddComponent<Button>();view.crystals.raycastTarget=true;
            crystalButton.onClick.RemoveAllListeners();crystalButton.onClick.AddListener(()=>shop?.OpenStore());
            (equipmentQueue as IEquipmentInspectionPort)?.SetEquipmentInspection(null,0);
            port=value;equipmentQueue=value as IEquipmentQueueScreenPort;queueData=null;swapPreview=false;
            view.equipmentSwap?.Bind(null);
            if(view.equipmentSwap!=null&&view.equipmentSwap.gameObject.activeSelf)ShowPanel(GameplayPanel.Equipment);
            if(combatFeedback!=null)combatFeedback.Bind(this,value as ICombatFeedbackPort);
            BindMotion(value as ICombatFeedbackPort);
            view.equipment?.Bind(value as IEquipmentScreenPort);view.collections?.Bind(value as ICollectionsScreenPort);
            view.powersBrowser?.BindPort(value as IPowersBrowserScreenPort);
            view.reset?.BindPort(value as IResetScreenPort);
            view.resetFlow?.BindPort(value as IResetPreparationScreenPort);
            view.world?.BindPort(value as IWorldScreenPort);
            Refresh();
            if(view.resetFlow?.Phase==ResetFlowPhase.Result&&!InputBusy())ShowPanel(GameplayPanel.Reset);
        }
        public void BindEquipmentQueue(IEquipmentQueueScreenPort value)
        {
            (equipmentQueue as IEquipmentInspectionPort)?.SetEquipmentInspection(null,0);
            equipmentQueue=value;queueData=null;swapPreview=false;view.equipmentSwap?.Bind(null);
            if(view.equipmentSwap!=null&&view.equipmentSwap.gameObject.activeSelf)ShowPanel(GameplayPanel.Equipment);
            Refresh();
        }
        public GameplayViewState CaptureView()
        {
            if(model==null)return null;
            var worldState=view.world?.Capture();if(worldState!=null){worldState.returnTab=worldReturnTab;worldState.returnSwap=worldReturnSwap;}
            return new GameplayViewState{runId=model.RunId,tab=SelectedTab,mode=mode,world=worldState,
                comparison=view.equipmentSwap!=null&&view.equipmentSwap.gameObject.activeSelf,
                candidateContext=queueData?.ContextId,powerContext=offerKey,selectedPower=selectedPower,
                choiceVisible=choiceDialog,powerInfoId=powerInfoId,powerScroll=view.powerChoice?.scroll.verticalNormalizedPosition??1,
                powerBuildScroll=view.powerChoice?.ownedScroll?.verticalNormalizedPosition??1,
                powers=view.powersBrowser?.CaptureView(),powersReturnTab=powersReturnTab,powersReturnSwap=powersReturnSwap,
                inspectionSlot=equipmentInspectionOpen?view.equipment?.InspectionSlotId:null,
                dialog=view.dialog.activeSelf&&!choiceDialog&&!equipmentInspectionOpen&&view.dialog.GetComponent<InformationPopup>()?.IsParticipantContext!=true,
                dialogTitle=view.dialogTitle.text,dialogBody=view.dialogBody.text,
                heroScroll=view.panel.GetComponentInChildren<ScrollRect>(true).verticalNormalizedPosition,
                equipmentScroll=view.equipment?.scroll.verticalNormalizedPosition??1,
                comparisonScroll=view.equipmentSwap?.scroll.verticalNormalizedPosition??1,
                collectionFilter=view.collections?.Filter??0,collectionScroll=view.collections?.scroll.verticalNormalizedPosition??1,
                resetMode=view.reset?.ModeIndex??0,resetScroll=view.reset?.scroll.verticalNormalizedPosition??1,
                resetFlow=view.resetFlow?.CaptureView(),
                settings=view.settings!=null&&view.settings.gameObject.activeSelf,settingsScroll=view.settings?.scroll.verticalNormalizedPosition??1};
        }
        public void RestoreView(GameplayViewState state)
        {
            if(state==null||model==null||state.runId!=model.RunId)return;
            mode=state.mode==1||state.mode==10||state.mode==0?state.mode:1;
            view.resetFlow?.RestoreView(state.resetFlow);
            var panel=state.tab==(int)GameplayPanel.Equipment?GameplayPanel.Equipment:
                state.tab==(int)GameplayPanel.Powers&&view.powersBrowser?.Data!=null?GameplayPanel.Powers:
                state.tab==(int)GameplayPanel.Reset&&view.reset?.Data!=null?GameplayPanel.Reset:
                state.tab==(int)GameplayPanel.Collections&&view.collections?.Data!=null?GameplayPanel.Collections:state.tab==(int)GameplayPanel.Shop&&shop!=null?GameplayPanel.Shop:GameplayPanel.Hero;
            ShowPanel(panel,panel==GameplayPanel.Equipment&&state.comparison&&view.equipmentSwap?.Data!=null);
            view.collections?.SetFilter(Mathf.Clamp(state.collectionFilter,0,2));
            view.powersBrowser?.RestoreView(state.powers);
            powersReturnTab=state.powersReturnTab>=0&&state.powersReturnTab<5?state.powersReturnTab:0;powersReturnSwap=state.powersReturnSwap;
            Refresh();Canvas.ForceUpdateCanvases();
            if(state.choiceVisible&&state.powerContext==model.PowerOfferContext&&model.PowerOffer.Count>0)
            {
                PowerChoice();
                view.powerChoice.SelectId(model.PowerOffer.Contains(state.selectedPower)?state.selectedPower:null);
                view.powerChoice.Reflow();
                view.powerChoice.scroll.verticalNormalizedPosition=Position(state.powerScroll);
                view.powerChoice.ownedScroll.verticalNormalizedPosition=Position(state.powerBuildScroll);
                if(model.PowerOffer.Contains(state.powerInfoId))ShowPowerInfo(state.powerInfoId);
            }
            view.panel.GetComponentInChildren<ScrollRect>(true).verticalNormalizedPosition=Position(state.heroScroll);
            if(view.equipment!=null)view.equipment.scroll.verticalNormalizedPosition=Position(state.equipmentScroll);
            if(view.equipmentSwap!=null&&state.candidateContext==queueData?.ContextId)view.equipmentSwap.scroll.verticalNormalizedPosition=Position(state.comparisonScroll);
            if(view.collections!=null)view.collections.scroll.verticalNormalizedPosition=Position(state.collectionScroll);
            if(view.reset!=null){view.reset.SelectMode(Mathf.Clamp(state.resetMode,0,2));view.reset.Reflow();view.reset.scroll.verticalNormalizedPosition=Position(state.resetScroll);}
            if(view.resetFlow?.InfoId!=null&&view.resetFlow.gameObject.activeSelf)
            {var power=view.resetFlow.Data.Powers.FirstOrDefault(p=>p.Id==view.resetFlow.InfoId);if(power!=null)Show(catalog.Text(power.Id),PowerDescriptionText.Format(power));}
            if(!choiceDialog)
            {
                if(!string.IsNullOrEmpty(state.inspectionSlot)&&panel==GameplayPanel.Equipment&&!state.comparison)view.equipment?.InspectSlot(state.inspectionSlot);
                else if(state.dialog&&view.resetFlow?.InfoId==null)Show(state.dialogTitle??"",state.dialogBody??"");
                if(state.settings){ShowSettings();if(view.settings!=null)view.settings.scroll.verticalNormalizedPosition=Position(state.settingsScroll);}
            }
            if(state.world?.open==true&&!InputBusy()&&view.world!=null)
            {OpenWorld();worldReturnTab=Mathf.Clamp(state.world.returnTab,0,(int)GameplayPanel.Shop);worldReturnSwap=state.world.returnSwap;view.world.Restore(state.world);}
        }
        static float Position(float value)=>float.IsNaN(value)||float.IsInfinity(value)?1:Mathf.Clamp01(value);
        private void Awake()
        {
            HeroPrimaryParameters.Ensure(view,catalog);
            if(view.world!=null)LowerWindowLayout.PrepareLargeWindow((RectTransform)view.world.transform);
            if(view.collections!=null&&view.world!=null)
            {
                var root=(RectTransform)view.collections.transform;
                LowerWindowLayout.PrepareLargeWindow(root);
                var close=Instantiate(view.world.close,root);
                close.name="CloseCollections";
                LowerWindowLayout.Bounds((RectTransform)close.transform,.875f,.927f,.98f,.987f);
                close.onClick.AddListener(()=>SelectTab(collectionsReturnTab));
            }
            for(int i=0;i<4;i++){int index=i;view.primaryInfo[i].onClick.AddListener(()=>ShowPrimaryParameterInformation(index));}
            view.autoPushButton.onClick.AddListener(()=> { if(port!=null&&!InputBusy()&&model!=null)Result(port.AutoPush(!model.AutoPush)); });
            for(int i=0;i<3;i++){int m=new[]{1,10,0}[i];view.modes[i].onClick.AddListener(()=>{if(!InputBusy()){mode=m;Refresh();}});}
            for(int i=0;i<4;i++){int index=i;view.purchases[i].Purchase+=()=>Buy(index);view.statInfo[i].onClick.AddListener(()=>ShowStatInformation(index,false));}
            for(int i=0;i<5;i++)
            {
                var panel=(GameplayPanel)(i==4?(int)GameplayPanel.Shop:i);
                view.tabs[i].onClick.AddListener(()=>
                {
                    if(InputBusy())return;
                    OpenTutorialScreenFromTab(panel);
                    SelectTab((int)panel);
                });
            }
            if(view.equipment!=null)
            {
                view.equipment.Inspect+=(title,body)=>ShowDialog(title,body,true);
                view.equipment.InspectionUpdated+=(title,body)=>
                {
                    if(equipmentInspectionOpen&&view.dialog.activeSelf&&!choiceDialog)
                    {view.dialogTitle.text=title;view.dialogBody.text=body;}
                };
            }
            if(view.equipmentSwap!=null)
            {
                view.equipmentSwap.VisibilityChanged+=SyncEquipmentInspection;
                view.equipmentSwap.Inspect+=(title,body)=>ShowCardInformation(view.equipmentSwap.InspectionCard);
                view.equipmentSwap.EquipmentRequested+=ShowEquippedItems;
                view.equipmentSwap.EquipRequested+=id=>DecideEquipment(id,false);
                view.equipmentSwap.SellRequested+=RequestEquipmentSale;
                view.swapResume.onClick.AddListener(ResumeEquipmentSwap);
            }
            var multiplierButton=view.multiplier.GetComponent<Button>()??view.multiplier.gameObject.AddComponent<Button>();
            view.multiplier.raycastTarget=true;multiplierButton.targetGraphic=view.multiplier;multiplierButton.onClick.AddListener(ShowExpInformation);
            view.expButton.onClick.AddListener(()=>{if(InputBusy())return;if(view.GetComponent<UnifiedCombatHeaderLayout>()!=null)ShowDialog(catalog.Text("exp"),catalog.Text("exp.info"),false);else SelectTab((int)GameplayPanel.Hero);});
            for(int i=0;i<view.derivedInfo.Length;i++){int index=i;view.derivedInfo[i].onClick.AddListener(()=>ShowStatInformation(index,true));}
            view.settingsButton.onClick.AddListener(ShowSettings);
            view.locationButton.onClick.AddListener(OpenWorld);
            view.stageButton.onClick.AddListener(OpenWorld);
            view.worldButton.onClick.AddListener(OpenWorld);
            if(view.world!=null){view.world.CloseRequested+=CloseWorld;view.world.Committed+=()=>{combatFeedback?.ClearPresentation();Refresh();};}
            if(view.powersBrowser!=null)view.powersBrowser.CloseRequested+=ClosePowersBrowser;
            if(view.reset!=null)
            {
                view.reset.Inspect+=ShowResetInformation;
                view.reset.UpgradeInspected+=ShowResetUpgradeInformation;
                view.reset.PurchaseRequested+=PurchaseReset;
                view.reset.PrepareRequested+=PrepareReset;
                view.reset.RefundConfirmationRequested+=ConfirmResetUpgradeRefund;
                view.reset.RefundAdAbandonRequested+=()=>shop?.OpenAbandon();
            }
            if(view.resetFlow!=null)
            {
                view.resetFlow.OpenRequested+=()=>ShowPanel(GameplayPanel.Reset);
                view.resetFlow.Inspect+=Show;
                view.resetFlow.PreparationInspected+=ShowResetPreparationInformation;
                view.resetFlow.Changed+=()=>{if(view.resetFlow.Phase==ResetFlowPhase.Closed)ShowPanel(GameplayPanel.Reset);};
                view.resetFlow.CloseResultRequested+=()=>ShowPanel(GameplayPanel.Hero);
                view.resetFlow.Committed+=()=>
                {
                    CloseEquipmentInspection();queueData=null;offerKey="";selectedPower=null;powerInfoId=null;choiceDialog=false;
                    view.dialog.SetActive(false);view.equipment?.Refresh();Refresh();ShowPanel(GameplayPanel.Reset);
                };
            }
            if(view.collections!=null){view.collections.Inspect+=Show;view.collections.Notification+=visible=>{view.SetNavigationNotification((int)GameplayPanel.Collections,false);if(view.combatHeader!=null)view.combatHeader.collectionsBadge.SetActive(visible);else if(shop!=null)shop.collections.image.color=visible?new Color(1,.9f,.55f):Color.white;};
                view.collections.SourceRequested+=stage=>{OpenWorld();if(WorldOpen&&!view.world.OpenSource(stage))Show(catalog.Text("world"),WorldScreenPresenter.T("UnknownStage"));};}
            view.dialogClose.onClick.AddListener(()=>
            {
                if(powerInfoId!=null){powerInfoId=null;SetPowerInfo(false);view.dialog.SetActive(false);Refresh();return;}
                CloseEquipmentInspection();settingsOpen=false;view.dialog.SetActive(false);
                view.resetFlow?.CloseInfo();
            });
            if(view.powerChoice!=null)
            {
                view.powerChoice.SelectionChanged+=id=>selectedPower=id;
                view.powerChoice.ConfirmRequested+=ConfirmPower;
                view.powerChoice.InfoRequested+=ShowPowerInfo;
                view.powerChoice.MyPowersRequested+=ShowMyPowers;
            }
            foreach(var p in view.purchases){p.delay=catalog.holdDelay;p.interval=catalog.holdInterval;}
        }
        private void OnEnable() {GameLocalization.Changed+=LanguageChanged;EnableMotion();}
        private void OnDisable() {GameLocalization.Changed-=LanguageChanged;DisableMotion();combatPets?.Hide();if(tutorialRoot!=null)ChangeGuide(Guide.None);}
        private void LanguageChanged()
        {
            // Static catalog labels update in the same event. Refresh dynamic fields
            // on the next frame, after every label has received the new language.
            languageChanged=true;nextRefresh=0;
        }
        private void RefreshLanguage()
        {
            languageChanged=false;
            if(choiceDialog && powerInfoId!=null)RenderPowerInfo();
            else if(settingsOpen)ShowSettings();
            else if(!equipmentInspectionOpen&&view.dialog.activeSelf&&view.dialog.GetComponent<InformationPopup>()==null&&(model==null||model.PowerOffer.Count==0))view.dialog.SetActive(false);
            Refresh();
        }
        public void ShowSettings()
        {
            if(InputBusy())return;
            CloseEquipmentInspection();
            if(view.settings!=null){view.dialog.SetActive(false);view.settings.Open(settingsRuntime,port as IAdPrivacyOptionsPort,port as IHardResetPort,()=>ShowPanel(GameplayPanel.Hero));return;}
            Show(catalog.Text("settings"),catalog.Text("language.choose"));settingsOpen=true;
            foreach(var code in GameLocalization.SupportedLanguages)
            {
                var language=code;var button=Instantiate(view.choicePrefab,view.choicesRoot);button.gameObject.SetActive(true);
                button.GetComponentInChildren<TMP_Text>().text=(code==GameLocalization.Language?"[x] ":"")+GameLocalization.LanguageName(code);
                choices.Add(button);button.onClick.AddListener(()=>GameLocalization.SetLanguage(language));
            }
        }
        private IEnumerable<string> Names(IReadOnlyList<string> ids) { foreach(var id in ids)yield return catalog.Text(id); }
        Sprite standardLocationPlaque;
        internal bool SeasonEntryVisible => !WorldOpen && !settingsOpen && !InputBusy() && !view.dialog.activeSelf &&
            view.powerChoice?.gameObject.activeSelf != true;

        private bool InputBusy()
        {
            return view.resetFlow?.BlocksInput==true;
        }
        public void OpenWorld()
        {
            if(InputBusy() || (guide != Guide.None && guide != Guide.Farm))return;
            if(view.world!=null&&port is IWorldScreenPort)
            {
                if(WorldOpen)return;
                worldReturnTab=SelectedTab;worldReturnSwap=view.equipmentSwap!=null&&view.equipmentSwap.gameObject.activeSelf;
                ShowPanel((GameplayPanel)SelectedTab,worldReturnSwap);
                view.panel.gameObject.SetActive(false);view.equipment?.gameObject.SetActive(false);view.equipmentSwap?.gameObject.SetActive(false);
                view.powersBrowser?.gameObject.SetActive(false);view.reset?.gameObject.SetActive(false);view.resetFlow?.ShowInResetTab(false);view.collections?.gameObject.SetActive(false);
                shop?.SetVisible(false);shop?.CloseOverlays();view.world.transform.SetAsLastSibling();view.world.gameObject.SetActive(true);view.world.OpenCurrent();OpenTutorialStages();HighlightWorld(true);return;
            }
            if(WorldRequested!=null){WorldRequested.Invoke();return;}
            Show(catalog.Text("world"),catalog.Text("world.info"));
        }
        public void CloseWorld()
        {
            if(InputBusy())return;
            ReadEquipmentQueue();ShowPanel((GameplayPanel)Mathf.Clamp(worldReturnTab,0,(int)GameplayPanel.Shop),worldReturnSwap&&queueData?.Count>0);
        }
        void HighlightWorld(bool active)
        {
            view.worldButton.image.color=active?new Color(.45f,.85f,1):Color.white;
            if(active)foreach(var tab in view.tabs)tab.image.sprite=catalog.Sprite("owner.nav");
        }
        public void SelectTab(int tab)
        {
            if(tab<0||tab>(int)GameplayPanel.Shop)return;
            if(tab==(int)GameplayPanel.Powers)browsingChoicePowers=false;
            if(InputBusy())return;
            ReadEquipmentQueue();
            if(tab==(int)GameplayPanel.Powers)
            {
                if(model?.PowerOffer.Count>0)
                {
                    PowerChoice();
                    if(guide==Guide.Power)RevealTutorialPower();
                }
                else OpenPowersBrowser();
                return;
            }
            bool available=tab==(int)GameplayPanel.Shop&&shop!=null||tab==(int)GameplayPanel.Hero||
                tab==(int)GameplayPanel.Equipment&&view.equipment!=null||
                tab==(int)GameplayPanel.Reset&&view.reset!=null&&view.reset.Data!=null||
                tab==(int)GameplayPanel.Collections&&view.collections!=null&&view.collections.Data!=null;
            if(!available){Show(catalog.Text("tab."+tab),catalog.Text("next.phase"));return;}
            ShowPanel((GameplayPanel)tab,tab==(int)GameplayPanel.Equipment&&view.equipmentSwap!=null&&view.equipmentSwap.Data!=null);
        }
        private void ShowPanel(GameplayPanel panel,bool candidate=false)
        {
            (port as IUiAnalyticsPort)?.ViewShown(panel.ToString(),((GameplayPanel)SelectedTab).ToString());
            view.world?.gameObject.SetActive(false);HighlightWorld(false);
            CloseEquipmentInspection();
            choiceDialog=false;powerInfoId=null;SetPowerInfo(false);
#if UNITY_EDITOR || DEBUG
            Debug.Log("[IBM.UI] panel="+panel+" pendingChoice="+(model?.PowerOffer.Count??0));
#endif
            if(panel==GameplayPanel.Collections&&view.collections!=null)
            {
                if(SelectedTab!=(int)panel)collectionsReturnTab=SelectedTab;
                view.collections.transform.SetAsLastSibling();
            }
            SelectedTab=(int)panel;shop?.SetVisible(panel==GameplayPanel.Shop);
            if(panel==GameplayPanel.Shop&&guide==Guide.StrengthShop&&guideScreenOpened)shop?.RevealStrengthUpgrade();
            view.dialog.SetActive(false);settingsOpen=false;view.settings?.Close();
            view.panel.gameObject.SetActive(panel==GameplayPanel.Hero);
            view.equipment?.gameObject.SetActive(panel==GameplayPanel.Equipment&&!candidate);
            view.equipmentSwap?.gameObject.SetActive(panel==GameplayPanel.Equipment&&candidate);
            view.powerChoice?.gameObject.SetActive(false);
            view.powersBrowser?.gameObject.SetActive(panel==GameplayPanel.Powers);
            view.reset?.gameObject.SetActive(panel==GameplayPanel.Reset);
            view.resetFlow?.ShowInResetTab(panel==GameplayPanel.Reset);
            if(panel==GameplayPanel.Reset&&view.resetFlow?.Active==true)view.reset?.gameObject.SetActive(false);
            view.collections?.gameObject.SetActive(panel==GameplayPanel.Collections);
            // The bottom Equipment tab is the return route under the new contract.
            if(view.swapResume!=null)view.swapResume.gameObject.SetActive(false);
            HighlightNavigation();
        }
        void HighlightNavigation()
        {
            for(int i=0;i<view.tabs.Length;i++)
            {
                var image=view.tabs[i].GetComponent<Image>();var sprite=catalog.Sprite((i==SelectedTab&&SelectedTab!=4||i==4&&SelectedTab==(int)GameplayPanel.Shop)?"owner.nav.selected":"owner.nav");
                if(image is UiRoundedPanel skin)
                {if(skin.paletteSprites==null||skin.paletteSprites.Length<10)skin.paletteSprites=new Sprite[10];skin.paletteSprites[0]=sprite;skin.SetPalette(UiPanelPalette.Custom);}
                image.sprite=sprite;image.color=Color.white;
            }
        }
        public void ShowEquippedItems()
        {
            if(InputBusy()||view.equipment==null)return;
            ShowPanel(GameplayPanel.Equipment);
        }
        private void DecideEquipment(ulong id,bool sell)
        {
            if(!(port is IEquipmentDecisionPort decisions))return;
            if(InputBusy()){view.equipmentSwap.SetBusy(false);return;}
            try
            {
                var result=decisions.DecideEquipment(queueData?.ContextId,id,sell);
                Result(result);view.equipment?.Refresh();
            }
            finally{view.equipmentSwap.SetBusy(false);}
        }
        private void ReadEquipmentQueue()
        {
            SyncEquipmentInspection();
            if(equipmentQueue!=null)
            {
                var fresh=equipmentQueue.ReadEquipmentQueue();
                if(fresh==null)throw new InvalidOperationException("Queue adapter must return an authoritative snapshot.");
                bool changed=queueData==null||queueData.ContextId!=fresh.ContextId;
                queueData=fresh;
                if(changed&&view.equipmentSwap!=null)view.equipmentSwap.Bind(fresh.Candidate);
                if(fresh.Count==0&&view.equipmentSwap!=null&&view.equipmentSwap.gameObject.activeSelf)
                    ShowPanel(GameplayPanel.Equipment);
                SyncEquipmentInspection();
            }
            if(view.pendingEquipmentCount!=null)
            {
                view.pendingEquipmentCount.text=queueData?.Count.ToString()??"";
                view.SetNavigationNotification((int)GameplayPanel.Equipment,queueData?.Count>0);
            }
        }
        void SyncEquipmentInspection()
        {
            if(!(equipmentQueue is IEquipmentInspectionPort inspection))return;
            bool visible=view.equipmentSwap!=null&&view.equipmentSwap.gameObject.activeInHierarchy;
            inspection.SetEquipmentInspection(visible?queueData?.ContextId:null,
                visible?view.equipmentSwap.Data?.Candidate.InstanceId??0:0);
        }
        public bool ShowPowersBrowserPreview(PowersBrowserData data)
        {
            if(port is IPowersBrowserScreenPort||view.powersBrowser==null||data==null||model!=null&&model.PowerOffer.Count>0)return false;
            view.powersBrowser.Bind(data);OpenPowersBrowser();return true;
        }
        public bool ShowResetPreview(ResetPanelData data)
        {
            if(port is IResetScreenPort||view.reset==null||data==null||model!=null&&model.PowerOffer.Count>0)return false;
            view.reset.Bind(data);SelectTab(3);view.dialog.SetActive(false);return true;
        }
        public void OpenPowersBrowser()
        {
            browsingChoicePowers=false;
            if(InputBusy())return;
            view.powersBrowser?.RefreshFromPort();
            if(view.powersBrowser==null||view.powersBrowser.Data==null)
            {Show(catalog.Text("powers"),model==null?"":string.Join("\n",Names(model.OwnedPowers)));return;}
            if(view.powersBrowser.gameObject.activeSelf)return;
            powersReturnTab=SelectedTab;powersReturnSwap=view.equipmentSwap!=null&&view.equipmentSwap.gameObject.activeSelf;
            ShowPanel(GameplayPanel.Powers);
        }
        public void ClosePowersBrowser()
        {
            if(browsingChoicePowers && model?.PowerOffer.Count>0)
            {
                browsingChoicePowers=false;
                PowerChoice();
                return;
            }
            browsingChoicePowers=false;
            if(InputBusy())return;
            if(powersReturnSwap)
            {
                ReadEquipmentQueue();
                if(view.equipmentSwap!=null&&view.equipmentSwap.Data!=null)ResumeEquipmentSwap();else ShowEquippedItems();
            }
            else if(powersReturnTab==(int)GameplayPanel.Equipment)ShowEquippedItems();
            else SelectTab(powersReturnTab==(int)GameplayPanel.Powers?(int)GameplayPanel.Hero:powersReturnTab);
        }
        public void ShowMyPowers()
        {
            if(port==null||view.powersBrowser==null)return;
            model=port.Read(mode);
            if(model.PowerOffer.Count==0){OpenPowersBrowser();return;}
            view.powersBrowser.RefreshFromPort();
            if(view.powersBrowser.Data==null)return;
            PowerChoice(); // Validate the context before enabling its read-only navigation exception.
            browsingChoicePowers=true;view.powersBrowser.SelectTab(0);PowerChoice();
        }
        public bool ShowPowerChoicePreview(IReadOnlyList<PowerChoiceCardData> data)
        {
            if(view.powerChoice==null||data==null||model!=null&&model.PowerOffer.Count>0)return false;
            view.powerChoice.Bind(data);SelectTab(0);view.panel.gameObject.SetActive(false);
            view.dialog.SetActive(false);view.powerChoice.gameObject.SetActive(true);return true;
        }
        public bool ShowEquipmentSwap(EquipmentSwapData data)
        {
            if(equipmentQueue!=null||view.equipmentSwap==null||data==null||InputBusy())return false;
            swapPreview=true;view.equipmentSwap.Bind(data);ResumeEquipmentSwap();return true;
        }
        public void ResumeEquipmentSwap()
        {
            if(InputBusy())return;
            ReadEquipmentQueue();
            if(view.equipmentSwap==null||view.equipmentSwap.Data==null)return;
            ShowPanel(GameplayPanel.Equipment,true);
        }
        public void ClearEquipmentSwap()
        {
            if(equipmentQueue!=null||!swapPreview||view.equipmentSwap==null)return;
            swapPreview=false;view.equipmentSwap.Bind(null);ShowEquippedItems();
        }
        private void Buy(int index)
        {
            if(port==null||InputBusy())return;
            var p=model.Purchases[index];if(p.Affordable)Result(port is IStatBatchPurchasePort batches?batches.BuyBatch(p.Stat,mode):port.Buy(p.Stat,p.Count));
        }
        public event Action ResetPreparationRequested;
        private void RequestEquipmentSale(ulong id)
        {
            var swap = view.equipmentSwap;
            var candidate = swap.Data?.Candidate;
            if (!swap.ConfirmUniqueSale || candidate == null ||
                candidate.Rarity != ItemRarity.Unique && !CollectionRules.IsNamedItem(new ContentId(candidate.DefinitionId)))
            {
                DecideEquipment(id, true);
                return;
            }
            swap.SetBusy(false);
            if (!BeginInformation()) return;
            int bindingVersion = swap.BindingVersion;
            InformationPopup.Ensure(view, catalog).Show("sell:unique:" + id,
                () => swap.gameObject.activeInHierarchy && swap.BindingVersion == bindingVersion && swap.Data?.Candidate?.InstanceId == id
                    ? new InformationContent(GameLocalization.Text("swap.protect.unique.title"), GameLocalization.Text("swap.protect.unique.prompt"))
                    : null,
                () =>
                {
                    if (swap.gameObject.activeInHierarchy && swap.BindingVersion == bindingVersion && swap.Data?.Candidate?.InstanceId == id)
                        DecideEquipment(id, true);
                }, "swap.sell");
        }

        private void ConfirmResetUpgradeRefund(string runId)
        {
            if(!(port is IResetUpgradeRefundPort refund)||!BeginInformation())return;
            InformationPopup.Ensure(view,catalog).Show("reset:refund",()=>new InformationContent(
                GameLocalization.Text("reset.refund.title"),
                string.Format(GameLocalization.Text("reset.refund.confirm"),RefundResetUpgradesCommand.CrystalPrice),
                catalog.Sprite("crystal")),
                ()=>Result(refund.RefundResetUpgrades(runId)),"reset.refund.action");
        }
        private void PurchaseReset(string id,int batch)
        {
            if(!(port is IResetScreenPort reset)||InputBusy())return;
            var snapshot=view.reset.Snapshot;if(snapshot==null)return;
            foreach(var row in snapshot.Upgrades)if(row.Definition.Id==id)
            {Result(reset.PurchaseResetUpgrade(snapshot.RunId,id,batch,row.Level));return;}
        }
        private void PrepareReset()
        {
            if(InputBusy()||!(port is IResetScreenPort reset)||!reset.ReadResetScreen().CanReset)return;
            if(view.resetFlow!=null&&port is IResetPreparationScreenPort){view.resetFlow.OpenPreparation();UpdateTutorialPause();return;}
            if(ResetPreparationRequested!=null)ResetPreparationRequested.Invoke();
            else Show(catalog.Text("reset.prepare"),catalog.Text("reset.preparation.pending"));
        }
        private void Result(CommandResult r) {if(r.Status==CommandStatus.Applied)settingsRuntime?.audioManager?.Play("ui.confirm");else if(r.Status==CommandStatus.Rejected)settingsRuntime?.audioManager?.Play("ui.reject");view.feedback.text=r.Status==CommandStatus.Applied||r.Status==CommandStatus.Pending?"":catalog.Text(r.Reason=="RecoveryPrecisionUnsupported"?"reset.precision":"error");Refresh();}
        private void Update() {if(languageChanged)RefreshLanguage();if(port!=null&&Time.unscaledTime>=nextRefresh){nextRefresh=Time.unscaledTime+catalog.refreshSeconds;Refresh();}}
        private void Refresh()
        {
            if(port==null)return;
            model = !view.dialog.activeSelf && port is IHeroHudPort hud ? hud.ReadHud(mode) : port.Read(mode);
            if(backdrop!=null)backdrop.sprite=catalog.Backdrop(model.LocationId);
            if(feedbackRunId!=null&&feedbackRunId!=model.RunId){combatFeedback?.ClearPresentation();view.dialog.SetActive(false);if(WorldOpen)ShowPanel(GameplayPanel.Hero);}
            feedbackRunId=model.RunId;
            ReadEquipmentQueue();
            view.collections?.Refresh();
            view.powersBrowser?.RefreshFromPort();
            view.reset?.RefreshFromPort();
            var resetWasActive=view.resetFlow?.Active==true;view.resetFlow?.RefreshFromPort();
            if(!resetWasActive&&view.resetFlow?.Phase==ResetFlowPhase.Result&&model.PowerOffer.Count==0)ShowPanel(GameplayPanel.Reset);
            UpdateTutorial();
            var stageProgress = view.combatHeader?.stageProgress;
            string locationTitle = catalog.Text(model.LocationId);
            if (view.location.text != locationTitle) view.location.text = locationTitle;
            string stageTitle = CombatHeaderView.StageLabel(catalog.Text("stage"), model.LocationId, model.Stage);
            if (view.stage.text != stageTitle) view.stage.text = stageTitle;
            if (stageProgress)
                stageProgress.Render(model.Required, model.HudClears, model.HasBossMarker, catalog.Sprite("stage-sign." + model.LocationId));
            else if (view.locationButton != null && view.locationButton.image != null)
            {
                if (standardLocationPlaque == null) standardLocationPlaque = view.locationButton.image.sprite;
                var seasonalPlaque = catalog.Sprite("stage-sign." + model.LocationId);
                view.locationButton.image.sprite = seasonalPlaque ?? standardLocationPlaque;
            }
            view.battles.text=model.Clears+" / "+model.Required+" "+catalog.Text("battles");
            if(model.IsBoss){view.battles.text=catalog.Text("boss."+model.BossPhase)+" "+(model.BossPhase=="fortify"?model.BossBreak+" / "+model.BossBreakRequired:model.BossSeconds.ToString("0.#",UiNumber.Culture(GameLocalization.Language))+catalog.Text("seconds.short"));}
            view.exp.text=catalog.Text("exp")+" "+UiNumber.Format(model.Exp);view.panelExp.text=UiNumber.Format(model.Exp);
            view.multiplier.text=(view.GetComponent<UnifiedCombatHeaderLayout>()!=null?"×":catalog.Text("exp.multiplier")+" ×")+UiNumber.Format(model.ExpMultiplier);
            if(shop!=null){shop.RefreshView(guide==Guide.None&&!InputBusy());if(InputBusy())shop.CloseOverlays();var labels=view.tabs[4].GetComponentsInChildren<TMP_Text>(true);foreach(var label in labels)label.text=ShopPanel.T("Улучшения","Upgrades");}
            view.crystals.text=(port as IRewardsScreenPort)?.ReadRewards().Balance.ToString(CultureInfo.InvariantCulture)??"0";
            // R04: ownership belongs in the browser heading; only an actionable offer lights Powers.
            view.powerCount.transform.parent.gameObject.SetActive(false);view.powerNew.SetActive(false);
            view.SetNavigationNotification((int)GameplayPanel.Powers,model.PowerOffer.Count>0);
            view.autoPush.text=view.GetComponent<UnifiedCombatHeaderLayout>()!=null?"AUTO":catalog.Text("auto.title");view.autoPushState.text=view.GetComponent<UnifiedCombatHeaderLayout>()!=null?(model.AutoPush?"ON":"OFF"):catalog.Text(model.AutoPush?"on":"off");view.autoPushState.color=model.AutoPush?new Color(.04f,.60f,.07f):new Color(.60f,.14f,.1f);
            bool fortify=model.IsBoss&&model.BossPhase=="fortify";SlicedBarFill.SetTrackVisible(view.progress,fortify);view.stageTrack.SetActive(!fortify);
            for(int i=0;i<view.progressDots.Length;i++)view.progressDots[i].color=i<=model.Progress*4?new Color(.2f,.87f,.17f):new Color(.21f,.35f,.48f);
            if (view.combatHeader)
            {
                view.stageTrack.SetActive(false);
                bool showBossPhase = model.IsBoss && (!stageProgress || !string.IsNullOrEmpty(model.BossPhase));
                if (view.battles.gameObject.activeSelf != showBossPhase) view.battles.gameObject.SetActive(showBossPhase);
                if (!stageProgress) view.combatHeader.Refresh(model.IsBoss ? 1 : model.Required, model.Clears, model.AutoPush);
            }
            SlicedBarFill.Ensure(view.progress);
            view.progress.fillAmount=(float)model.Progress;
            if(model.IsBoss&&model.BossPhase=="fortify")view.progress.fillAmount=model.BossBreakRequired>0?(float)model.BossBreak/model.BossBreakRequired:0;
            for(int i=0;i<3;i++){var panel=view.modes[i].GetComponent<UiRoundedPanel>();panel.SetPalette(mode==new[]{1,10,0}[i]?UiPanelPalette.Blue:UiPanelPalette.Inset);panel.color=Color.white;view.modes[i].GetComponentInChildren<TMP_Text>().color=mode==new[]{1,10,0}[i]?Color.white:catalog.ink;}
            for(int i=0;i<4;i++)
            {var p=model.Purchases[i];view.statValues[i].text=UiNumber.Format(p.Value);view.statGains[i].text="+"+UiNumber.Format(p.Gain);
             var pending=(port as IStatBatchPurchasePort)?.PendingStatPurchase;
             view.statPrices[i].text=pending==p.Stat?"...":UiNumber.Format(p.Cost)+" "+catalog.Text("exp");
             view.purchases[i].GetComponent<Button>().interactable=p.Affordable&&!pending.HasValue;view.purchases[i].allowRepeat=mode==1&&guide!=Guide.Stats;}
            var d=model.Derived;
            var values=new[]{UiNumber.Format(d.MinDamage),UiNumber.Format(d.MaxDamage),UiNumber.Format(d.MaxHp),UiNumber.Format(d.RegenPerSecond)+catalog.Text("per.second"),UiNumber.Format(d.Block),UiNumber.Format(d.Accuracy),UiNumber.Format(d.Evasion),d.AttacksPerSecond.ToString("0.#",UiNumber.Culture(GameLocalization.Language))+catalog.Text("per.second"),UiNumber.StatPercent(d.CriticalChance),UiNumber.StatPercent(d.CriticalDamage)};
            for(int i=0;i<values.Length;i++)view.derivedValues[i].text=values[i];
            if(model.PrimaryParameters!=null)for(int i=0;i<4;i++)view.primaryValues[i].text=UiNumber.Format(model.PrimaryParameters[i].Value);
            SyncActors();
            if(choiceDialog && !browsingChoicePowers && model.PowerOffer.Count>0 && model.PowerOfferContext!=offerKey)PowerChoice();
            else if(model.PowerOffer.Count==0 && choiceDialog)
            {
                choiceDialog=false;browsingChoicePowers=false;selectedPower=null;powerInfoId=null;offerKey="";SetPowerInfo(false);
                view.powerChoice.Bind(null);view.dialog.SetActive(false);ClearChoices();
                ShowPanel((GameplayPanel)SelectedTab,SelectedTab==(int)GameplayPanel.Equipment&&queueData?.Count>0);
                if(view.resetFlow?.Phase==ResetFlowPhase.Result)ShowPanel(GameplayPanel.Reset);
            }
        }
        private void Show(string title,string body)
        {ShowDialog(title,body,false);}
        private void CloseEquipmentInspection()
        {
            if(equipmentInspectionOpen&&view.dialog!=null)view.dialog.SetActive(false);
            equipmentInspectionOpen=false;view.equipment?.CloseInspection();
        }
        private void ShowDialog(string title,string body,bool equipment)
        {
            if(InputBusy()){CloseEquipmentInspection();return;}
            if(!equipment)CloseEquipmentInspection();
            equipmentInspectionOpen=equipment&&view.equipment!=null&&view.equipment.InspectionSlotId!=null;
            settingsOpen=false;
            ClearChoices();view.dialog.SetActive(true);view.dialogTitle.text=title;view.dialogBody.text=body;
            view.dialog.transform.SetAsLastSibling();
            view.dialogClose.gameObject.SetActive(true);view.dialogConfirm.gameObject.SetActive(false);
            OpenInformation("text:"+title,()=>ReadInformation(title,body,equipment));
        }
        private void ClearChoices(){foreach(var c in choices){c.gameObject.SetActive(false);Destroy(c.gameObject);}choices.Clear();}
        private string offerKey="";
        private void ConfirmPower(string context,string id)
        {
            if(port==null||choosingPower||browsingChoicePowers||powerInfoId!=null||id!=selectedPower)return;
            var fresh=port.Read(mode);
            if(context!=fresh.PowerOfferContext||!fresh.PowerOffer.Contains(id))
            {Refresh();view.powerChoice.ShowFailure();return;}
            if(!(port is IContextualPowerChoicePort choicePort)){view.powerChoice.ShowFailure();return;}
            choosingPower=true;view.powerChoice.SetBusy(true);
            try
            {
                var result=choicePort.Choose(context,id);
                view.feedback.text=result.Status==CommandStatus.Applied?"":catalog.Text("error");
                Refresh();if(result.Status!=CommandStatus.Applied)view.powerChoice.ShowFailure();
            }
            finally{choosingPower=false;view.powerChoice.SetBusy(false);}
        }
        private void PowerChoice()
        {
            SelectedTab=(int)GameplayPanel.Powers;HighlightNavigation();
            view.SetNavigationNotification((int)GameplayPanel.Powers,model.PowerOffer.Count>0);
            view.world?.gameObject.SetActive(false);HighlightWorld(false);
            view.resetFlow?.SuspendForChoice();
            CloseEquipmentInspection();
            view.settings?.Close();settingsOpen=false;
            bool same=offerKey==model.PowerOfferContext;
            if(!same)
            {
                selectedPower=null;powerInfoId=null;offerKey=model.PowerOfferContext;browsingChoicePowers=false;
                ClearChoices();view.powerChoice.BindOffer(model);
            }
            shop?.CloseOverlays();shop?.SetVisible(false);
            choiceDialog=true;
            view.panel.gameObject.SetActive(false);view.equipment?.gameObject.SetActive(false);
            view.equipmentSwap?.gameObject.SetActive(false);view.powersBrowser?.gameObject.SetActive(browsingChoicePowers);
            view.reset?.gameObject.SetActive(false);view.collections?.gameObject.SetActive(false);
            view.powerChoice.gameObject.SetActive(!browsingChoicePowers);
            if(powerInfoId==null){SetPowerInfo(false);view.dialog.SetActive(false);}else RenderPowerInfo();
            if(view.powerChoice.gameObject.activeInHierarchy&&!view.dialog.activeSelf)
                tutorialRoot?.NotifyEarlyPowerChoiceOpened(model.PowerOfferContext);
        }
        private void ShowPowerInfo(string id)
        {
            if(port==null)return;
            var fresh=port.Read(mode);
            if(fresh.PowerOfferContext!=offerKey||!fresh.PowerOffer.Contains(id)){Refresh();return;}
            powerInfoId=id;RenderPowerInfo();
        }
        private void RenderPowerInfo()
        {
            var data=view.powerChoice.Data?.FirstOrDefault(p=>p.Id==powerInfoId);
            if(data==null){powerInfoId=null;SetPowerInfo(false);view.dialog.SetActive(false);return;}
            view.dialog.SetActive(true);view.dialogTitle.text=catalog.Text(data.NameKey);
            view.dialogBody.text=data.Description;SetPowerInfo(true);view.powerInfo.Bind(view.powerChoice.catalog,data);
            view.dialogClose.gameObject.SetActive(true);view.dialogConfirm.gameObject.SetActive(false);
            OpenInformation("power:"+data.Id,()=>ReadCandidateInformation(data.Id));
        }
        private void SetPowerInfo(bool active)
        {
            if(view.powerInfo==null)return;
            view.powerInfo.gameObject.SetActive(active);view.dialogBody.gameObject.SetActive(!active);
            view.choicesRoot.parent.gameObject.SetActive(!active);
        }
        private readonly CombatSlots combatSlots=new CombatSlots();
        private readonly Vector3[] combatCorners=new Vector3[4];
        private void SyncActors()
        {
            SyncMotionContext();
            int initialCount=0;foreach(var actor in model.Actors)if(!actor.Hero)initialCount++;
            bool hadUpperEnemy = combatSlots.InitialEnemyCount >= 2;
            combatSlots.Begin(model.RunId,model.EncounterToken,initialCount);
            bool hasUpperEnemy = combatSlots.InitialEnemyCount >= 2;
            if (hadUpperEnemy != hasUpperEnemy)
                view.GetComponent<UnifiedCombatHeaderLayout>()?.SetCrowded(hasUpperEnemy);
            removals.Clear();foreach(var pair in actors){bool found=false;foreach(var a in model.Actors)if(a.Id==pair.Key){found=true;break;}if(!found)removals.Add(pair.Key);}
            foreach(var id in removals){combatFeedback?.FlushActor(id);var a=actors[id];ResetMotion(a);a.visual.gameObject.SetActive(false);a.hud.gameObject.SetActive(false);a.hud.inspect.onClick.RemoveAllListeners();pool.Push(a);actors.Remove(id);}
            foreach(var data in model.Actors)
            {
                if(!actors.TryGetValue(data.Id,out var a))
                {a=pool.Count>0?pool.Pop():new ActorBinding{visual=Instantiate(actorPrefab,worldRoot),hud=Instantiate(hudPrefab,view.actorHudLayer)};
                 a.oldHp=data.Hp;a.flash=0;a.deathShown=false;actors.Add(data.Id,a);var binding=a;
                 a.hud.inspect.onClick.AddListener(()=>ShowActorInformation(binding.data));
                 a.hud.EnsureEffectSlots(4);HookEffectInformation(a.hud);}
                a.data=data;a.slot=data.Hero?-1:combatSlots.Get(data.Id);
                if(data.Life!=ActorLifeState.Alive)ResetMotion(a);
                a.visual.gameObject.SetActive(data.Life!=ActorLifeState.Dead);a.hud.gameObject.SetActive(data.Life!=ActorLifeState.Dead);
                string icon=data.Hero?"hero":catalog.Sprite(data.DefinitionId)!=null?data.DefinitionId:"goblin";
                a.visual.body.sprite = data.Hero && !string.IsNullOrEmpty(model.EquippedSkinId)
                    ? catalog.Sprite(model.EquippedSkinId) ?? catalog.Sprite(icon)
                    : catalog.Sprite(icon);
                a.hud.title.text=data.Hero?catalog.Text("hero"):catalog.Text(data.DefinitionId);
                if(a.hud.title.text==data.DefinitionId)a.hud.title.text=catalog.Text("goblin");
                if(data.EndlessBoss)a.hud.title.text=catalog.Text("boss")+" · "+a.hud.title.text;
                a.hud.hp.text=UiNumber.Format(data.Hp)+" / "+UiNumber.Format(data.MaxHp);
                SlicedBarFill.Ensure(a.hud.health);SlicedBarFill.Ensure(a.hud.readiness);
                a.hud.health.fillAmount=UiNumber.Ratio(data.Hp,data.MaxHp);a.hud.readiness.fillAmount=data.Readiness;a.hud.target.SetActive(data.Target);
                SlicedBarFill.SetBarrier(a.hud.health,UiNumber.Ratio(data.Barrier,data.MaxHp));
                if (a.hud.effects.isActiveAndEnabled)
                {
                    var labels = new List<string>();
                    foreach (var effect in data.Effects)
                        labels.Add(catalog.Text(effect.Id) + " ×" + effect.Stacks + " " +
                            effect.Seconds.ToString("0.#",UiNumber.Culture(GameLocalization.Language)) + catalog.Text("seconds.short"));
                    if (data.Life == ActorLifeState.Downed) labels.Add(catalog.Text("recovering"));
                    a.hud.effects.text = string.Join(" • ", labels);
                }
                for(int i=0;i<a.hud.effectIcons.Length;i++)
                {
                    bool visible=i<data.Effects.Count;a.hud.effectIcons[i].transform.parent.gameObject.SetActive(visible);
                    if(!visible)continue;var effect=data.Effects[i];
                    a.hud.effectIcons[i].sprite=ActiveStatePresentation.Icon(effect.IconId,catalog,view.powerChoice?.catalog?.presentation);
                    a.hud.effectIcons[i].color=Color.white;
                    a.hud.effectCounts[i].text=effect.Stacks>1||effect.Kind==ActiveStateKind.Charges?effect.Stacks.ToString():"";
                    var frame=a.hud.effectIcons[i].transform.parent.GetComponent<Image>();
                    if(frame!=null)frame.color=effect.Disposition==StateDisposition.Debuff?new Color(1,.65f,.65f):effect.Disposition==StateDisposition.Buff?new Color(.7f,1,.75f):Color.white;
                }
                if(data.Life==ActorLifeState.Downed||data.Life==ActorLifeState.Reviving)a.hud.title.text=catalog.Text("recovering");
                if(combatFeedback!=null&&!combatFeedback.HasEventPort&&data.Hp.CompareTo(a.oldHp)<0)combatFeedback.Observe(data.Id,a.oldHp.Subtract(data.Hp),false,data.Hero);
                a.oldHp=data.Hp;
            }
        }
        private void LateUpdate()
        {
            RenderTutorial();
            TickSlashes();
            TickFalls();
            combatFeedback?.RestoreCamera();
            view.navigation.anchorMax=new Vector2(1,catalog.navigationHeight);
            if(view.powerChoice!=null)((RectTransform)view.powerChoice.transform).anchorMax=new Vector2(1,catalog.panelTop);
            var safeRoot=view.GetComponentInChildren<SafeAreaRoot>(true);
            if(safeRoot==null)safeRoot=view.GetComponentInParent<SafeAreaRoot>();
            var safeTransform=safeRoot!=null?(RectTransform)safeRoot.transform:view.actorHudLayer;
            safeTransform.GetWorldCorners(combatCorners);
            var canvas=view.GetComponentInParent<Canvas>();
            var uiCamera=canvas!=null&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            Vector2 bottom=RectTransformUtility.WorldToScreenPoint(uiCamera,combatCorners[0]);
            Vector2 top=RectTransformUtility.WorldToScreenPoint(uiCamera,combatCorners[2]);
            var rect=new Rect(bottom,top-bottom);
            float s=rect.width/1206f;
            bool petsPlaced = false;
            foreach(var pair in actors)
            {
                var a=pair.Value;bool boss=model!=null&&model.IsBoss&&!a.data.Hero;
                Vector2 foot=CombatComposition.Foot(rect,a.slot,boss,out float maxHeight,combatSlots.InitialEnemyCount);
                var sprite=a.visual.body.sprite;if(sprite==null)continue;
                var visible=catalog.VisibleBounds(sprite);
                float pixelsPerUnit=CombatComposition.BodyPixelsPerUnit(rect.width,visible,maxHeight,a.data.Hero,boss,
                    combatSlots.InitialEnemyCount,catalog.ActorWidthMultiplier(sprite));
                float bodyHeight=visible.height*pixelsPerUnit;
                var origin=foot-new Vector2(visible.center.x,visible.yMin)*pixelsPerUnit;
                var pos=worldCamera.ScreenToWorldPoint(new Vector3(origin.x,origin.y,-worldCamera.transform.position.z));pos.z=0;
                a.visual.transform.position=pos;
                a.visual.transform.localScale=Vector3.one*(pixelsPerUnit/worldCamera.pixelHeight*(worldCamera.orthographicSize*2));
                ApplyMotion(a,visible,pixelsPerUnit);
                a.visual.body.sortingOrder=CombatComposition.UpperRow(a.slot,combatSlots.InitialEnemyCount)?19:20;
                if (a.data.Hero && model != null &&
                    (combatPets != null || model.RearPet.Species.Value != null || model.FrontPet.Species.Value != null))
                {
                    combatPets ??= new CombatPetVisuals(worldRoot);
                    combatPets.Place(model.RearPet, model.FrontPet, a.visual.body, worldCamera, rect, foot, bodyHeight);
                    petsPlaced = true;
                }
                float hudTop=foot.y+bodyHeight+80*s;
                float clickWidth=Mathf.Max(Mathf.Max(visible.width*pixelsPerUnit,205*s),44*rect.width/360f);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(view.actorHudLayer,new Vector2(foot.x,foot.y),uiCamera,out var localFoot);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(view.actorHudLayer,new Vector2(foot.x+clickWidth/2,hudTop),uiCamera,out var localTop);
                var root=(RectTransform)a.hud.transform;root.anchorMin=root.anchorMax=Vector2.one*.5f;root.pivot=new Vector2(.5f,0);
                root.anchoredPosition=localFoot;root.sizeDelta=new Vector2((localTop.x-localFoot.x)*2,localTop.y-localFoot.y);
                if(a.hud.compactRoot!=null){float units=(localTop.x-localFoot.x)/(clickWidth/2);a.hud.compactRoot.localScale=Vector3.one*(s*units);
                    var anchored=a.hud.compactRoot.anchoredPosition;anchored.x=CombatComposition.HudOffset(rect,a.slot,combatSlots.InitialEnemyCount)*units;a.hud.compactRoot.anchoredPosition=anchored;}
                a.hud.damage.gameObject.SetActive(false);
                bool mild=settingsRuntime!=null&&settingsRuntime.Preferences!=null&&settingsRuntime.Preferences.Current.reduceFlashes;
                a.visual.body.color=(a.data.Hero ? HeroPalettes[model.Appearance] : catalog.ActorTint(a.data.DefinitionId))*(Time.unscaledTime<a.flash?(mild?new Color(1,.90f,.88f):new Color(1,.65f,.65f)):Color.white);
            }
            if (!petsPlaced) combatPets?.Hide();
            RenderRewardedRevive();
        }
        public void PulseActor(ulong id,float seconds){if(actors.TryGetValue(id,out var a))a.flash=Time.unscaledTime+seconds;}
        public bool TryDamageAnchor(ulong id,out Vector3 point)
        {
            point=default;
            if(!actors.TryGetValue(id,out var actor)||actor.visual.body.sprite==null)return false;
            var body=actor.visual.body;
            var bounds=catalog.VisibleBounds(body.sprite);
            var position=body.transform.TransformPoint(new Vector3(bounds.center.x,bounds.yMin+bounds.height*.73f,0));
            var canvas=view.actorHudLayer.GetComponentInParent<Canvas>();
            var uiCamera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
            return RectTransformUtility.ScreenPointToWorldPointInRectangle(view.actorHudLayer,worldCamera.WorldToScreenPoint(position),uiCamera,out point);
        }
        public bool IsHeroActor(ulong id)=>actors.TryGetValue(id,out var actor)&&actor.data.Hero;
        private void OnDestroy(){UnbindTutorial();DestroyMotion();combatPets?.Dispose();if(port is IDeferredPurchasePort purchases)purchases.PurchaseCompleted-=Result;foreach(var a in actors.Values)if(a.visual!=null)Destroy(a.visual.gameObject);foreach(var a in pool)if(a.visual!=null)Destroy(a.visual.gameObject);}
    }
}
