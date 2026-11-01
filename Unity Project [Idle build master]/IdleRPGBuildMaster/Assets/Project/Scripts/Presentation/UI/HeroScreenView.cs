using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;
namespace IBM.Presentation.UI
{
    [DefaultExecutionOrder(-100)]
    public sealed class HeroScreenView : MonoBehaviour
    {
        public CombatHeaderView combatHeader;
        private void Awake() => LowerWindowLayout.Apply(this);
        private void LateUpdate() => LowerWindowLayout.Apply(this);
        public EquipmentScreenPresenter equipment;
        public EquipmentSwapPresenter equipmentSwap;
        public PowerChoicePanelPresenter powerChoice;
        public PowerChoiceInfoView powerInfo;
        public PowersBrowserPanelPresenter powersBrowser;
        public ResetPanelPresenter reset;
        public ResetPreparationPresenter resetFlow;
        public CollectionsPanelPresenter collections;
        public SettingsWindowPresenter settings;
        public WorldScreenPresenter world;
        public Button swapResume;
        public TMP_Text location,stage,battles,exp,multiplier,panelExp,crystals,powerCount,autoPush,feedback;
        public Button autoPushButton,settingsButton,locationButton,stageButton;
        [FormerlySerializedAs("powersButton")] public Button worldButton;
        public TMP_Text pendingEquipmentCount;
        public Button[] tabs,modes;
        public TMP_Text[] statValues,statGains,statPrices,derivedValues;
        [System.NonSerialized] public TMP_Text[] primaryValues;
        [System.NonSerialized] public Button[] primaryInfo;
        public HoldPurchaseButton[] purchases;
        public Button[] statInfo,derivedInfo;
        public Button expButton;
        public Image progress;
        public Image[] progressDots;
        public GameObject stageTrack;
        public TMP_Text autoPushState;
        public GameObject[] navigationBadges;
        public void SetNavigationNotification(int tab,bool visible)
        {if(navigationBadges!=null&&tab>=0&&tab<navigationBadges.Length&&navigationBadges[tab]!=null)navigationBadges[tab].SetActive(visible);}
        public RectTransform panel,navigation,battleViewport,actorHudLayer;
        public GameObject derivedContent,powerNew;
        public Button derivedToggle;
        public GameObject dialog;
        public TMP_Text dialogTitle,dialogBody;
        public Button dialogClose,dialogConfirm;
        public Transform choicesRoot;
        public Button choicePrefab;
    }
}
