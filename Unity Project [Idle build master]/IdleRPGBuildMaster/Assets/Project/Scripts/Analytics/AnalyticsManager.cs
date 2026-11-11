using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using IBM.Application;
using IBM.Application.Telemetry;
using IBM.Domain;

namespace IBM.Analytics
{
    public sealed partial class AnalyticsManager:IGameTelemetryObserver,IDisposable
    {
        readonly IAnalyticsClock clock;readonly IAnalyticsStateStore store;readonly IAnalyticsArchive archive;
        readonly ContentCatalog catalog;readonly string balance,environment;readonly Func<TelemetryFrame> snapshot;
        TelemetryState state=new TelemetryState();TelemetryFrame frame;
        long sequence;double lastTime;bool started,disposed,foreground=true,paused,focused=true,collect,sequenceBlocked;
        readonly Func<string,bool> adMobTestPlacement;
        bool faultReported;
        long backgroundFailures;
        public bool DiagnosticsEnabled {get;set;}
        public string ConsentState {get;set;}="local_opt_in";
        public AnalyticsDiagnostics Diagnostics {get;}=new AnalyticsDiagnostics();
        public ProviderRouter Router {get;}
        public string CurrentBuildId=>state.Build;
        public string CurrentAttemptId=>state.Boss?.Attempt??"none";
        public double AccountActiveSeconds=>state.AccountActive;
        public bool ArchiveWarning=>archive?.Bytes>=25165824;
        public bool ArchiveFull=>archive?.Full??false;
        public AnalyticsManager(IAnalyticsClock clock,IAnalyticsStateStore store,ContentCatalog catalog,string balanceId,string environment,
            Func<TelemetryFrame> snapshot,IAnalyticsArchive archive=null,Func<string,bool> adMobTestPlacement=null)
        {
            this.clock=clock??throw new ArgumentNullException(nameof(clock));this.store=store??throw new ArgumentNullException(nameof(store));
            this.catalog=catalog??throw new ArgumentNullException(nameof(catalog));balance=balanceId;this.environment=environment;this.snapshot=snapshot;this.archive=archive;
            this.adMobTestPlacement=adMobTestPlacement;
            Router=new ProviderRouter(clock,Diagnostics);lastTime=clock.MonotonicSeconds;
        }
        public static string StableId(string value)
        {using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value??"none"))).Replace("-","").ToLowerInvariant();}
        public void Start(TelemetryFrame initial,bool newProfile=false)
        {
            if(started||disposed)return;started=true;frame=initial;
            lastTime=clock.MonotonicSeconds;foreground=!paused&&focused;
            collect=Router.HasRecipients||archive?.Enabled==true;
            if(!collect)return;
            bool restored=false;
            try
            {
                var saved=TelemetryStateCodec.Decode(store.Read());
                if(saved!=null&&saved.Profile==StableId(initial.Profile))
                {
                    state=saved;sequence=state.ReservedSequence;Router.RestoreProviders(state.Providers);Router.Restore(state.Outbox.Select(x=>x.Restore()));
                    state.Outbox.Clear();restored=true;
                    Diagnostics.DroppedCore=state.DroppedCore;Diagnostics.Invalid=state.Invalid;Diagnostics.OmittedP1=state.OmittedP1;Diagnostics.IncompleteWindows=state.Incomplete;
                    Diagnostics.CheckpointPending=state.CheckpointPending;
                    Diagnostics.Emitted=state.Emitted;Diagnostics.PayloadBytes=state.PayloadBytes;Diagnostics.StoreErrors=state.StoreErrors;Diagnostics.Recovered+=state.Recovered;
                    Diagnostics.ArchiveErrors=state.ArchiveErrors;foreach(var loss in state.ProviderLosses){Diagnostics.ProviderLosses.TryGetValue(loss.Key,out long existing);Diagnostics.ProviderLosses[loss.Key]=existing+loss.Value;}
                }
            }
            catch(Exception){Diagnostics.StoreErrors++;Diagnostics.IncompleteWindows++;Diagnostics.CheckpointPending=true;}
            state.Profile=StableId(initial.Profile);
            if(state.LedgerVersion==0)
            {
                // A v2 window already rounded its totals. Keep any ledger
                // that still reconciles exactly and report gaps for the rest.
                foreach(var wallet in state.Wallets.ToArray())
                {
                    try{EconomyAccumulator.Validate(wallet.Value);}
                    catch(InvalidOperationException){state.Wallets.Remove(wallet.Key);Diagnostics.IncompleteWindows++;}
                }
                state.LedgerVersion=1;
            }
            if(!restored){state.Run=initial.Run;state.RunNo=initial.RunNo;state.Stage=initial.Stage;state.Mode=initial.AutoPush?"push":"farm";}
            if(!state.ProfileObserved)
            {if(newProfile){state.CreatedUtcTicks=clock.UtcNow.Ticks;state.VisitOriginKnown=true;}Emit("profile_start",Parameters.Of("origin",newProfile?"new":"existing","run_no",initial.RunNo,"max_depth",initial.Depth,"cohort_version","local-v3","prior_active_known",newProfile,"consent_state",ConsentState));state.ProfileObserved=true;}
            bool prior=state.VisitOpen;
            if(prior)Diagnostics.Recovered++;
            if(restored&&state.Run!=initial.Run)
            {
                // A crash between game commit and telemetry checkpoint is a gap, never a reconstructed reward.
                Diagnostics.IncompleteWindows++;state.Wallets.Clear();state.Stats.Clear();state.Gear.Clear();state.Boss=null;
                ClearEndlessWindow();
                state.Run=initial.Run;state.RunNo=initial.RunNo;state.RunActive=0;state.Build="none";state.Fingerprint=null;
            }
            if(state.Boss!=null)state.Boss.Resumes++;
            if(restored&&state.Run==initial.Run&&(state.LastRevision!=initial.Revision||state.LastSim!=initial.SimMicroseconds||state.LastExp!=NumberEncoding.Encode(initial.Exp)||state.LastRp!=NumberEncoding.Encode(initial.Rp)||state.LastDiamonds!=initial.Diamonds))
            {
                Diagnostics.IncompleteWindows++;Diagnostics.CheckpointPending=true;FlushAll("recovery_gap");
                if(state.Boss!=null){FlushBossDamage();state.Boss.HpStart=state.Boss.HpEnd=NumberEncoding.Encode(initial.EnemyHp);state.Boss.Phase=initial.Phase;}
            }
            OpenVisit(prior?"recovery":"launch",prior);
            if(!restored&&newProfile)RunStart("new_profile","none",0,firstLocation:true);
            else if(!restored)Checkpoint(initial,"visit_start_recovery_after_missing_context",true);
            else Checkpoint(initial,"visit_start_recovery_after_missing_context",Diagnostics.CheckpointPending);
            if(initial.Endless)
            {
                FlushAll("endless_launch");
                FlushEndless(initial,"launch",true);
            }
            else
            {
                if(initial.Options.Count>0)Offer(initial,true);
                if(initial.Boss&&initial.Active&&state.Boss==null)EnterBoss(initial);
            }
            Remember(initial);SaveState();
        }
        string NewId()
        {
            if(sequenceBlocked)return null;
            if(sequence>=state.ReservedSequence)
            {
                try{long end=store.ReserveSequence(state.Installation,Math.Max(sequence,state.ReservedSequence),256);sequence=end-256;state.ReservedSequence=end;}
                catch(Exception){Diagnostics.StoreErrors++;sequenceBlocked=true;return null;}
            }
            return state.Installation+"-"+(++sequence).ToString(CultureInfo.InvariantCulture);
        }
        Dictionary<string,object> Context(Dictionary<string,object> data,string id)
        {
            var result=new Dictionary<string,object>(data,StringComparer.Ordinal);
            result.Add("schema_v",(long)EventSchema.Version);result.Add("event_id",id);result.Add("profile_id",state.Profile??StableId(frame.Profile));
            result.Add("run_id",state.Run??frame.Run);result.Add("visit_id",state.Visit??"none");result.Add("balance_id",balance);result.Add("env",environment);
            result.Add("account_active_s",state.AccountActive);result.Add("run_active_s",state.RunActive);result.Add("profile_age_s",state.CreatedUtcTicks==0||clock.UtcNow.Ticks<state.CreatedUtcTicks?-1d:(clock.UtcNow.Ticks-state.CreatedUtcTicks)/(double)TimeSpan.TicksPerSecond);
            return result;
        }
        AnalyticsEnvelope Make(string name,Dictionary<string,object> data)
        {
            var definition=EventSchema.All.FirstOrDefault(x=>x.Name==name);
            if(definition==null)throw new ArgumentException(name);
            if(definition.Diagnostic&&!DiagnosticsEnabled){Diagnostics.OmittedP1++;return null;}
            var id=NewId();if(id==null){Diagnostics.DroppedCore++;Diagnostics.CheckpointPending=true;return null;}
            try{return EventFactory.Create(name,Context(data,id));}
            catch(Exception){Diagnostics.Invalid++;Diagnostics.DroppedCore++;Diagnostics.IncompleteWindows++;Diagnostics.CheckpointPending=true;return null;}
        }
        void Emit(string name,Dictionary<string,object> data)
        {
            if(!collect||disposed)return;var e=Make(name,data);if(e!=null)Deliver(new[]{e});
        }
        void Deliver(IReadOnlyList<AnalyticsEnvelope> events)
        {
            Router.EnqueueGroup(events);
            foreach(var e in events)
            {
                Diagnostics.Emitted++;Diagnostics.PayloadBytes+=e.Utf8Bytes;
                try{if(archive?.Enabled==true)archive.Append(e);}catch(Exception){Diagnostics.ArchiveErrors++;}
            }
        }
        public void Pump()
        {
            if(disposed||!collect)return;
            try
            {
                Tick();Router.Pump();
                CheckVolume();
                if(store is IAnalyticsBackgroundStore background&&background.FailureCount>backgroundFailures)
                {Diagnostics.StoreErrors+=background.FailureCount-backgroundFailures;backgroundFailures=background.FailureCount;}
                if(!faultReported&&(Diagnostics.DroppedCore>0||Diagnostics.Invalid>0||Diagnostics.StoreErrors>0||Diagnostics.ArchiveErrors>0))
                {faultReported=true;Health();}
                if(Diagnostics.CheckpointPending&&!frame.Endless&&!sequenceBlocked&&Router.Count<500)
                {var recovered=snapshot();ChangeBuild();Checkpoint(recovered,"visit_start_recovery_after_missing_context",true);if(recovered.Boss&&recovered.Active&&state.Boss==null)EnterBoss(recovered);}
                if(state.SaveSeconds>=30){state.SaveSeconds=0;SaveState();}
            }
            catch(Exception){Diagnostics.Invalid++;Diagnostics.IncompleteWindows++;}
        }
        void Tick()
        {
            TickTo(clock.MonotonicSeconds);
        }
        void TickTo(double now,bool? downState=null,bool? activeState=null)
        {
            double delta=Math.Max(0,now-lastTime);lastTime=now;
            if(!foreground||frame==null)return;
            if(frame.Endless)
            {
                state.AccountActive+=delta;state.RunActive+=delta;state.VisitActive+=delta;state.SaveSeconds+=delta;
                state.EndlessActive+=delta;
                if(!(downState??frame.Downed)&&!frame.ChoiceBlocksSimulation&&(activeState??frame.Active))
                    state.EndlessCombat+=delta;
                CheckVolume();
                return;
            }
            // Split long deltas at every window boundary instead of assigning one oversize slice.
            while(delta>0)
            {
                double step=Math.Min(delta,Math.Min(60-state.ActivitySeconds,Math.Min(120-state.StageSeconds,300-state.EconomySeconds)));
                if(state.Boss!=null)step=Math.Min(step,120-state.Boss.WallSeconds);
                if(step<=0.0000001){FlushDue();continue;}
                state.AccountActive+=step;state.RunActive+=step;state.VisitActive+=step;state.SaveSeconds+=step;state.NoProgress+=step;state.OrdinaryWallSeconds+=step;
                state.ActivitySeconds+=step;state.StageSeconds+=step;state.EconomySeconds+=step;state.HealthSeconds+=step;
                bool down=downState??frame.Downed,choice=!down&&frame.ChoiceBlocksSimulation,combat=!down&&!choice&&(activeState??frame.Active);
                if(down)state.DownedSeconds+=step;else if(choice)state.ChoiceSeconds+=step;else if(combat){state.CombatSeconds+=step;state.StageCombat+=step;}else state.IdleSeconds+=step;
                if(state.Boss!=null){state.Boss.Active+=step;state.Boss.WallSeconds+=step;if(down){state.Boss.Downed+=step;state.Boss.WallDowned+=step;}}
                delta-=step;FlushDue();
            }
        }
        void FlushDue()
        {
            if(state.ActivitySeconds>=60-1e-7)FlushActivity("interval");
            if(state.StageSeconds>=120-1e-7)FlushStage();
            if(state.EconomySeconds>=300-1e-7)FlushEconomy();
            if(state.Boss?.WallSeconds>=120-1e-7)FlushWall();
            if(state.Boss==null&&state.NoProgress>=300&&state.OrdinaryWallSeconds>=300){FlushOrdinaryWall();state.OrdinaryWallSeconds=0;}
            if(frame.Active&&frame.PendingEventsCount==0)ObserveGameHealth("active_without_scheduled_events","scheduler","unknown");
            if(state.HealthSeconds>=300){Health();state.HealthSeconds=0;}
            CheckVolume();
        }
        void CheckVolume()
        {
            if(!state.VolumeWarned&&Diagnostics.Emitted-state.VolumeStartEmitted>1000){state.VolumeWarned=true;Diagnostics.VolumeWarnings++;}
            if(state.AccountActive-state.VolumeStartActive>=3600){state.VolumeStartActive=state.AccountActive;state.VolumeStartEmitted=Diagnostics.Emitted;state.VolumeWarned=false;}
        }
        void OpenVisit(string entry,bool prior)
        {
            FlushDiagnostics();state.Symptoms.Clear();
            state.ViewedScreens.Clear();
            state.Visit=NewId()??"none";state.VisitOpen=true;state.VisitActive=0;
            state.VisitCount++;
            double absence=!prior&&state.LastVisitEndUtcTicks>0&&clock.UtcNow.Ticks>=state.LastVisitEndUtcTicks?(clock.UtcNow.Ticks-state.LastVisitEndUtcTicks)/(double)TimeSpan.TicksPerSecond:-1d;
            Emit("visit_start",Parameters.Of("entry",entry,"absence_s",absence,"stage_id",frame.Stage,"depth",frame.Depth,"run_no",frame.RunNo,"prior_visit_open",prior,"clock_quality",absence<0?"unknown":"local_unverified","visit_no",VisitNumber));
            if(state.CurrentScreen!="none")ObserveView(state.CurrentScreen,"none","foreground");
        }
        public void SetPaused(bool value){paused=value;SetForeground(!paused&&focused);}
        public void SetFocused(bool value){focused=value;SetForeground(!paused&&focused);}
        void SetForeground(bool value)
        {
            if(disposed||!collect||foreground==value)return;Tick();foreground=value;lastTime=clock.MonotonicSeconds;
            if(!value)
            {
                FlushAll("background");FlushWall();FlushEndless(frame,"background");Health();
                EndVisit("background");
                state.VisitOpen=false;state.LastVisitEndUtcTicks=clock.UtcNow.Ticks;SaveState();try{archive?.Flush();}catch(Exception){Diagnostics.ArchiveErrors++;}
            }
            else OpenVisit("foreground",false);
        }
        long VisitNumber=>state.VisitOriginKnown?state.VisitCount:-1;
        void EndVisit(string reason)
        {
            if(DiagnosticsEnabled||(VisitNumber>=1&&VisitNumber<=5))
                Emit("visit_end",Parameters.Of("reason",reason,"duration_s",state.VisitActive,"max_depth",frame.Depth,"stage_id",frame.Stage,"visit_no",VisitNumber));
            if(state.VisitCount<=5&&tutorialCard!=null&&tutorialCardVisit==state.Visit)
                TutorialEvent(tutorialCard,"visit_end",reason,TutorialElapsed(tutorialCard));
        }
        public void SetProviderConsent(string id,bool enabled)
        {
            Router.SetEnabled(id,enabled);
            bool next=Router.HasRecipients||archive?.Enabled==true;
            if(!next){collect=false;state=new TelemetryState();sequence=0;try{store.Delete();}catch(Exception){Diagnostics.StoreErrors++;}}
            else if(!collect){started=false;Start(snapshot());}
            else SaveState();
        }
        public bool SaveState()
        {
            if(!collect||disposed)return false;
            try
            {
                state.Outbox=Router.Capture().Select(StoredEvent.Capture).ToList();
                state.Providers=Router.CaptureProviders();state.ProviderLosses=new Dictionary<string,long>(Diagnostics.ProviderLosses);
                state.DroppedCore=Diagnostics.DroppedCore;state.Invalid=Diagnostics.Invalid;state.OmittedP1=Diagnostics.OmittedP1;
                state.Incomplete=Diagnostics.IncompleteWindows;state.CheckpointPending=Diagnostics.CheckpointPending;state.ArchiveErrors=Diagnostics.ArchiveErrors;
                state.Emitted=Diagnostics.Emitted;state.PayloadBytes=Diagnostics.PayloadBytes;state.StoreErrors=Diagnostics.StoreErrors;state.Recovered=Diagnostics.Recovered;
                if(store is IAnalyticsBackgroundStore background)background.Schedule(state.Copy());
                else store.Write(TelemetryStateCodec.Encode(state));
                state.Outbox.Clear();return true;
            }
            catch(Exception){Diagnostics.StoreErrors++;return false;}
        }
        public string Export(string destination)
        {
            if(archive==null)throw new InvalidOperationException("Local archive not configured");SaveState();(store as IAnalyticsBackgroundStore)?.FlushPending();try{archive.Flush();}catch(Exception){Diagnostics.ArchiveErrors++;}
            string manifest="{\"schema_v\":"+EventSchema.Version+",\"firebase_connected\":"+(Router.IsReady("firebase")?"true":"false")+",\"profile_id\":"+CanonicalJson.Quote(state.Profile??"none")+
                ",\"balance_id\":"+CanonicalJson.Quote(balance)+",\"env\":"+CanonicalJson.Quote(environment)+",\"game_schema\":"+frame.Versions.Schema+",\"game_rules\":"+frame.Versions.Rules+",\"game_numeric\":"+frame.Versions.Numeric+",\"game_rng\":"+frame.Versions.Rng+",\"game_content\":"+CanonicalJson.Quote(frame.Versions.Content)+",\"collection_rules\":"+CollectionRules.Version+
                ",\"installation_id\":"+CanonicalJson.Quote(state.Installation)+",\"issued_sequence_through\":"+sequence+",\"reserved_sequence_through\":"+state.ReservedSequence+",\"sequence_gaps_may_include_context_ids_and_reservations\":true"+
                ",\"dropped_core\":"+Diagnostics.DroppedCore+",\"invalid\":"+Diagnostics.Invalid+",\"incomplete_windows\":"+Diagnostics.IncompleteWindows+
                ",\"high_volume_windows\":"+Diagnostics.VolumeWarnings+
                ",\"archive_errors\":"+Diagnostics.ArchiveErrors+",\"archive_full\":"+(archive.Full?"true":"false")+",\"recipients\":"+Router.ManifestRecipients()+",\"provider_losses\":{"+
                string.Join(",",Diagnostics.ProviderLosses.Select(x=>CanonicalJson.Quote(x.Key)+":"+x.Value))+"}}";
            return archive.Export(destination,manifest);
        }
        public void DeleteLocalArchive(){archive?.Delete();}
        public void ReportSourceErrors(long count)
        {if(count<=0)return;Diagnostics.Invalid+=count;Diagnostics.IncompleteWindows++;Diagnostics.CheckpointPending=true;}
        void Remember(TelemetryFrame value)
        {state.LastRevision=value.Revision;state.LastSim=value.SimMicroseconds;state.LastExp=NumberEncoding.Encode(value.Exp);state.LastRp=NumberEncoding.Encode(value.Rp);state.LastDiamonds=value.Diamonds;}
        public void Dispose()
        {
            if(disposed)return;
            if(collect)
            {
                Tick();FlushAll("dispose");FlushWall();FlushEndless(frame,"profile_close");
                if(state.VisitOpen||!frame.Endless)Health();
                if(state.VisitOpen){EndVisit("profile_close");state.VisitOpen=false;state.LastVisitEndUtcTicks=clock.UtcNow.Ticks;}
                SaveState();try{(store as IAnalyticsBackgroundStore)?.FlushPending();}catch(Exception){Diagnostics.StoreErrors++;}
            }
            disposed=true;Router.Dispose();try{archive?.Dispose();}catch(Exception){Diagnostics.ArchiveErrors++;}
        }
        void Health()
        {
            Emit("telemetry_health",Parameters.Of("queued",Router.Count,"dropped",Diagnostics.DroppedCore+Diagnostics.OmittedP1,"queue_age_s",Router.OldestAge,"invalid",Diagnostics.Invalid,"sdk_state",Router.DescribeState("firebase"),"recovered_end",Diagnostics.Recovered,"emitted",Diagnostics.Emitted,"payload_bytes",Diagnostics.PayloadBytes,"omitted_p1",Diagnostics.OmittedP1,"dropped_core",Diagnostics.DroppedCore,"incomplete_windows",Diagnostics.IncompleteWindows,"checkpoint_pending",Diagnostics.CheckpointPending));
        }
        void FlushAll(string reason){FlushActivity(reason);FlushStage();FlushEconomy();}
        void RunStart(string cause,string previous,int previousDepth,bool temporaryCarry=false,bool firstLocation=false)
        {
            state.Run=frame.Run;state.RunNo=frame.RunNo;state.RunActive=0;state.Stage=frame.Stage;state.Mode=frame.AutoPush?"push":"farm";
            state.NoProgress=state.OrdinaryWallSeconds=0;state.LastMilestoneActive=state.AccountActive;
            state.DownId=null;state.DownSim=0;state.DownTimingKnown=false;state.Offer=null;state.OfferPool=0;state.OfferAt=state.AccountActive;state.Preview=null;state.PreviewVisit=null;
            state.BossCheckpoints.Clear();Checkpoint(frame,"run_start",true);
            Emit("run_start",Parameters.Of("run_no",frame.RunNo,"cause",cause,"previous_run_id",previous,"previous_max_depth",previousDepth,"carry_count",frame.Carried.Count,"temp_carry",temporaryCarry||frame.TemporaryCarry,"build_id",state.Build));
            if(cause!="observed"||firstLocation)Milestone("location_enter",frame.StageDepth,frame.Location,frame.RunNo,firstLocation);
        }
    }
}
