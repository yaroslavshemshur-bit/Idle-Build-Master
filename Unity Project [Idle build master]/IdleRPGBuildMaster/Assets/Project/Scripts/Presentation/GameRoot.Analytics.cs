using System;
using System.IO;
using IBM.Analytics;
using IBM.Application.Telemetry;
using IBM.Infrastructure;
using UnityEngine;

namespace IBM.Presentation
{
    public sealed partial class GameRoot
    {
        [SerializeField] bool localAnalyticsOptIn;
        AnalyticsHost analyticsHost;
        public AnalyticsManager Analytics=>analyticsHost?.Manager;
        static bool FirebaseAnalyticsAllowed
        {
            get
            {
#if IBM_FIREBASE && UNITY_ANDROID && !UNITY_EDITOR
                return !UnityEngine.Application.isBatchMode;
#else
                return false;
#endif
            }
        }
        static string AnalyticsEnvironment=>FirebaseAnalyticsAllowed?(Debug.isDebugBuild?"dev":"prod"):"internal";
        string AnalyticsDirectory
        {
            get
            {
                string root=Path.Combine(LocalSaveLocation.Resolve(UnityEngine.Application.persistentDataPath),"analytics");
                if(FirebaseAnalyticsAllowed)root=Path.Combine(root,AnalyticsEnvironment);
                return Path.Combine(root,AnalyticsManager.StableId(Session.CurrentProfileId));
            }
        }
        void InitializeAnalytics(bool restoring)
        {
            if(!localAnalyticsOptIn&&!FirebaseAnalyticsAllowed){Session.SetTelemetryObserver(NullObserver.Instance);return;}
            AnalyticsManager manager=null;
            try
            {
                analyticsHost=GetComponent<AnalyticsHost>()??gameObject.AddComponent<AnalyticsHost>();
                manager=new AnalyticsManager(new SystemAnalyticsClock(),new FileAnalyticsStateStore(AnalyticsDirectory),Content,
                    AnalyticsManager.StableId(Session.ReadTelemetryBalanceKey()),AnalyticsEnvironment,()=>Session.ReadTelemetryFrame(),
                    localAnalyticsOptIn?new JsonlAnalyticsArchive(AnalyticsDirectory,true):null,IsAdMobTestPlacement);
#if IBM_FIREBASE
                if(FirebaseAnalyticsAllowed)
                {
                    manager.ConsentState="owner_default_on";
                    manager.Router.Register(new IBM.Integrations.Firebase.FirebaseAnalyticsProvider(new IBM.Integrations.Firebase.FirebaseUnitySdk()),
                        AnalyticsManager.StableId(Session.CurrentProfileId),AnalyticsEnvironment,true);
                }
#endif
                analyticsHost.Initialize(Session,manager,!restoring);
            }
            catch(Exception error){manager?.Dispose();Debug.LogWarning("[IBM.Analytics] "+error.GetType().Name);Session.SetTelemetryObserver(NullObserver.Instance);}
        }
        public void SetLocalAnalyticsRecording(bool enabled)
        {
            if(localAnalyticsOptIn==enabled&&(!enabled||Analytics!=null))return;
            analyticsHost?.Shutdown();localAnalyticsOptIn=enabled;
            if(Session==null)return;
            InitializeAnalytics(true);
        }
        public string ExportLocalAnalytics(string destination)
        {if(Analytics==null||!localAnalyticsOptIn)throw new InvalidOperationException("Enable voluntary local recording first");return Analytics.Export(destination);}
        public void DeleteLocalAnalyticsArchive()
        {
            if(Analytics!=null&&localAnalyticsOptIn){Analytics.DeleteLocalArchive();return;}
            if(Session!=null)using(var archive=new JsonlAnalyticsArchive(AnalyticsDirectory,false))archive.Delete();
        }
        public void NotifyResetPreview(IBM.Application.ResetPreparationData data,System.Collections.Generic.IReadOnlyList<string> selected=null)
        {try{Analytics?.ObserveResetPreview(data,selected);}catch(Exception error){Debug.LogWarning("[IBM.Analytics] "+error.GetType().Name);}}
        internal void NotifyTutorialCard(string card)
        {try{Analytics?.ObserveTutorialCard(card);}catch(Exception error){Debug.LogWarning("[IBM.Analytics] "+error.GetType().Name);}}
        internal void NotifyEarlyPowerChoiceOpened(string offerId)
        {try{Analytics?.ObserveEarlyPowerChoiceOpened(offerId);}catch(Exception error){Debug.LogWarning("[IBM.Analytics] "+error.GetType().Name);}}
        void ReportAnalyticsGameHealth(string signature,string kind,string saveStatus)
        {try{Analytics?.ObserveGameHealth(signature,kind,saveStatus);}catch(Exception error){Debug.LogWarning("[IBM.Analytics] "+error.GetType().Name);}}
        [ContextMenu("Analytics/Enable voluntary local JSONL")]
        void EnableLocalJsonl()=>SetLocalAnalyticsRecording(true);
        [ContextMenu("Analytics/Disable local recording")]
        void DisableLocalJsonl()=>SetLocalAnalyticsRecording(false);
        [ContextMenu("Analytics/Export local JSONL")]
        void ExportLocalJsonl()
        {
            string directory=Path.Combine(AnalyticsDirectory,"exports",DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff",System.Globalization.CultureInfo.InvariantCulture));
            Debug.Log("[IBM.Analytics] Export: "+ExportLocalAnalytics(directory));
        }
        [ContextMenu("Analytics/Delete local archive explicitly")]
        void DeleteLocalJsonl()=>DeleteLocalAnalyticsArchive();
    }
}
