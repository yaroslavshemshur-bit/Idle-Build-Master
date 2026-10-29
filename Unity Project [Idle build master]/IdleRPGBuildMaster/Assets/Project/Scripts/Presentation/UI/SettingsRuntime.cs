using UnityEngine;

namespace IBM.Presentation.UI
{
    // Owned by the existing UI composition root, survives modal close/reopen.
    public sealed class SettingsRuntime:MonoBehaviour
    {
        public SettingsScreenCatalog catalog;
        public GameAudioManager audioManager;
        public UserSettingsService Preferences{get;private set;}
        public IGameAccountService Account{get;private set;}
        public void Initialize(IUserSettingsStore store=null,IGameAccountService account=null)
        {
            if(Preferences!=null)return;
            Preferences=new UserSettingsService(store??new PlayerPrefsSettingsStore(),catalog.defaults);
            Account=account??new GooglePlayAccountService(catalog.googlePlayConfigured);
            audioManager.Bind(catalog,Preferences);Account.Check();
        }
        void Awake(){Initialize();}
        float nextProfileRefresh;
        void Update(){if(Time.unscaledTime<nextProfileRefresh)return;nextProfileRefresh=Time.unscaledTime+1;(Account as GooglePlayAccountService)?.RefreshProfile();}
#if UNITY_EDITOR
        public void UsePreviewServices(IUserSettingsStore store,IGameAccountService account)
        {Account?.Dispose();Preferences=new UserSettingsService(store,catalog.defaults);Account=account;audioManager.Bind(catalog,Preferences);Account.Check();}
#endif
        void OnDestroy(){Account?.Dispose();}
    }
}
