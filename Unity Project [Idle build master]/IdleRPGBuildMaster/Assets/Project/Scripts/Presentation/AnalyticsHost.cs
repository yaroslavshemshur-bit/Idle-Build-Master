using System;
using IBM.Analytics;
using IBM.Application;
using UnityEngine;

namespace IBM.Presentation
{
    [DefaultExecutionOrder(1000)]
    public sealed class AnalyticsHost:MonoBehaviour
    {
        AnalyticsManager manager;GameTelemetryBridge bridge;
        GameSession source;long sourceErrors;bool archiveWarned,archiveFull,pipelineWarned;
        long volumeWarnings;
        public AnalyticsManager Manager=>manager;
        public void Initialize(GameSession session,AnalyticsManager analytics,bool newProfile)
        {
            Shutdown();manager=analytics;source=session;sourceErrors=session.TelemetryErrors;
            try{manager.Start(session.ReadTelemetryFrame(),newProfile);bridge=new GameTelemetryBridge(session,manager);}
            catch(Exception error){Debug.LogWarning("[IBM.Analytics] initialization: "+error.GetType().Name);Shutdown();}
        }
        void Update()
        {
            if(manager==null)return;
            if(source.TelemetryErrors>sourceErrors){manager.ReportSourceErrors(source.TelemetryErrors-sourceErrors);sourceErrors=source.TelemetryErrors;}
            manager.Pump();
            if(manager.Diagnostics.VolumeWarnings>volumeWarnings){volumeWarnings=manager.Diagnostics.VolumeWarnings;Debug.LogWarning("[IBM.Analytics] Более 1000 событий в наблюдаемом активном часовом окне. P0 не семплируются и не ограничиваются этим порогом.");}
            if(!pipelineWarned&&(manager.Diagnostics.StoreErrors>0||manager.Diagnostics.DroppedCore>0||manager.Diagnostics.Invalid>0))
            {pipelineWarned=true;Debug.LogWarning("[IBM.Analytics] Данные неполны: store_errors="+manager.Diagnostics.StoreErrors+" dropped_core="+manager.Diagnostics.DroppedCore+" invalid="+manager.Diagnostics.Invalid+". Подробности доступны в локальном manifest.");}
            if(manager.ArchiveWarning&&!archiveWarned){archiveWarned=true;Debug.LogWarning("[IBM.Analytics] Локальный журнал достиг 24 MiB: выгрузите его вручную.");}
            if(manager.ArchiveFull&&!archiveFull){archiveFull=true;Debug.LogWarning("[IBM.Analytics] Локальная запись остановлена: достигнут лимит 32 MiB. Выгрузите и явно очистите архив.");}
        }
        void OnApplicationPause(bool value){Guard(()=>manager?.SetPaused(value));}
        void OnApplicationFocus(bool value){Guard(()=>manager?.SetFocused(value));}
        void OnApplicationQuit(){Guard(()=>manager?.SetPaused(true));}
        void OnDestroy(){Shutdown();}
        static void Guard(Action work){try{work();}catch(Exception error){Debug.LogWarning("[IBM.Analytics] "+error.GetType().Name);}}
        public void Shutdown(){Guard(()=>bridge?.Dispose());bridge=null;Guard(()=>manager?.Dispose());manager=null;}
    }
}
