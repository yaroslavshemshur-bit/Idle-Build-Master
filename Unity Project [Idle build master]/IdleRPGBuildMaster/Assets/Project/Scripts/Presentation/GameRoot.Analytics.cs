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
        string AnalyticsDirectory=>Path.Combine(LocalSaveLocation.Resolve(UnityEngine.Application.persistentDataPath),"analytics",AnalyticsManager.StableId(Session.CurrentProfileId));
        void InitializeAnalytics(bool restoring)
        {
            if(!localAnalyticsOptIn){Session.SetTelemetryObserver(NullObserver.Instance);return;}
            try
            {
                analyticsHost=GetComponent<AnalyticsHost>()??gameObject.AddComponent<AnalyticsHost>();
                var manager=new AnalyticsManager(new SystemAnalyticsClock(),new FileAnalyticsStateStore(AnalyticsDirectory),Content,
                    AnalyticsManager.StableId(Session.ReadTelemetryBalanceKey()),"internal",()=>Session.ReadTelemetryFrame(),new JsonlAnalyticsArchive(AnalyticsDirectory,true));
                // Explicit provider registry is empty. No Firebase, external collection or networking.
                analyticsHost.Initialize(Session,manager,!restoring);
            }
            catch(Exception error){Debug.LogWarning("[IBM.Analytics] "+error.GetType().Name);Session.SetTelemetryObserver(NullObserver.Instance);}
        }
        public void SetLocalAnalyticsRecording(bool enabled)
        {
            if(localAnalyticsOptIn==enabled&&(!enabled||Analytics!=null))return;
            analyticsHost?.Shutdown();localAnalyticsOptIn=enabled;
            if(Session==null)return;
            if(enabled)InitializeAnalytics(true);else Session.SetTelemetryObserver(NullObserver.Instance);
        }
        public string ExportLocalAnalytics(string destination)
        {if(Analytics==null)throw new InvalidOperationException("Enable voluntary local recording first");return Analytics.Export(destination);}
        public void DeleteLocalAnalyticsArchive()
        {
            if(Analytics!=null){Analytics.DeleteLocalArchive();return;}
            if(Session!=null)using(var archive=new JsonlAnalyticsArchive(AnalyticsDirectory,false))archive.Delete();
        }
        public void NotifyResetPreview(IBM.Application.ResetPreparationData data,System.Collections.Generic.IReadOnlyList<string> selected=null)
        {try{Analytics?.ObserveResetPreview(data,selected);}catch(Exception error){Debug.LogWarning("[IBM.Analytics] "+error.GetType().Name);}}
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
