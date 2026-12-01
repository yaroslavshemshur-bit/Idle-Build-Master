using System;
using System.IO;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using UnityEngine;

namespace IBM.Presentation
{
    // Unity owns lifecycle and presentation references; the session owns gameplay state.
    public sealed partial class GameRoot : MonoBehaviour
    {
        [SerializeField] private GameContentAsset contentAsset;
        [SerializeField] private BalanceTuningAsset balanceAsset;
        [SerializeField] private InterfaceTuningAsset interfaceAsset;

        public RewardsRuntime Rewards {get;private set;}
        public AccountRewards ReadConfirmedRewards() => Session?.ReadRewards() ?? new AccountRewards();
        private SaveCoordinator _saves;
        private CatalogGameplayLoop _gameplay;
        private ICombatClockAdjustment _clockAdjustment;
        private RealTimeResidue _frameResidue = new RealTimeResidue();
        private long _pendingMicroseconds;
        private const double CombatDiagnosticInterval = 15;
        private double _nextCombatRecoveryLog;
        private double _nextCombatErrorLog;
        private bool _away;
        private bool _paused;
        private bool departureSaved;
        public bool ResetConfirmationPaused {get;private set;}
        public void SetResetConfirmationPaused(bool value)=>ResetConfirmationPaused=value;
        internal bool TutorialCombatPaused { get; set; }
        internal bool TutorialFarmRoute { get; set; }
        internal CommandResult AcknowledgeTutorial(TutorialProgress step) =>
            Execute(new AcknowledgeTutorialCommand(Guid.NewGuid().ToString("N"), CommandRevision, step));
        public GameSession Session { get; private set; }
        public ContentCatalog Content { get; private set; }
        public BalanceCatalog Balance { get; private set; }
        public InterfaceTuningAsset Interface => interfaceAsset;
        public OfflineSettlementResult LastOfflineSettlement { get; private set; }
        public event Action<SessionView> ViewChanged;

        private void Awake()
        {
            UnityEngine.Application.runInBackground=true;
            if (contentAsset == null || balanceAsset == null || interfaceAsset == null)
                throw new InvalidOperationException("GameRoot requires content, balance and interface ScriptableObjects.");
#if UNITY_EDITOR || DEBUG
            StartDevelopmentLog();
            Debug.Log("[IBM.Dev] startup "+UnityEngine.Application.version+" profile="+LocalSaveLocation.Resolve(UnityEngine.Application.persistentDataPath));
#endif
            interfaceAsset.Validate();
            var collectionTuning=Resources.Load<CollectionTuningAsset>("CollectionTuning");
            if(collectionTuning==null)throw new InvalidOperationException("Authored CollectionTuning is required.");
            collectionTuning.Apply();
            var resetTuning=Resources.Load<BalanceTuningAsset>("ResetBalanceTuning");
            if(resetTuning==null)throw new InvalidOperationException("Authored ResetBalanceTuning is required.");
            var skins=Resources.Load<SkinCatalogAsset>("SkinCatalog");
            var seasons=Resources.Load<SeasonCatalogAsset>("SeasonCatalog");
            var pets = Resources.Load<TextAsset>("PetCatalog");
            if (pets == null) throw new InvalidOperationException("Authored PetCatalog is required.");
            var binding = new ProductionCatalogBinding(contentAsset, balanceAsset, ResetTuning.Compile(resetTuning.Compile()),skins,seasons,pets);
            Balance = binding.Balance;
            Content = binding.Content;
            var versions = binding.Versions;
            var store = new FileSaveStore(LocalSaveLocation.Resolve(UnityEngine.Application.persistentDataPath));
            // Version mismatch must preserve existing files and fail explicitly, never reset an epoch.
            _saves = binding.CreateSaves(store);
            bool restoring = _saves.HasExistingProfile;
            GameState state;
            try{state = !restoring ? NewGame(Content, versions) : _saves.RestoreOrThrow();}
            catch(IncompatibleSaveException e)
            {
                // Keep the rejected generation intact and never bind a live UI
                // adapter to a session that could not be activated.
                Debug.LogWarning("[IBM.Save] Profile activation blocked; saved bytes retained. "+e.Message);
                return;
            }
            var shopAsset=Resources.Load<ShopCatalogAsset>("ShopCatalog");
            if(shopAsset==null)throw new InvalidOperationException("Authored ShopCatalog is required.");
            Session = binding.CreateSession(state,shopAsset.Compile(),()=>Rewards?.ConfirmedUtcNow);
            InitializeAnalytics(restoring);
            nextAutosave = Time.realtimeSinceStartupAsDouble + AutosaveSeconds;
            ConfigureGameplay(new WeightedPowerOfferPolicy(Content, Balance));
            if (restoring) ResumeOffline();
            if(Session.LegacySkinMigrationPending)
            {
                try{Session.MigrateLegacySkinsPersisted(SaveImmediately);}
                catch(Exception error) when(error is IOException||error is UnauthorizedAccessException||error is SaveRecoveryRequiredException)
                {
                    Debug.LogWarning("[IBM.Save] Skin migration was not published; saved generations retained. "+error.Message);
                    Session=null;
                    return;
                }
            }
            ExpireCombatBoostIfNeeded();
            Rewards=GetComponent<RewardsRuntime>()??gameObject.AddComponent<RewardsRuntime>();Rewards.Initialize(this);InitializeAdvertisements();InitializeGooglePlayBilling();
            DontDestroyOnLoad(gameObject);
            ViewChanged?.Invoke(Session.ReadView());
        }

        public bool PersistenceRecoveryRequired => (_saves?.RecoveryRequired??false)||(Session?.PersistenceRecoveryRequired??false);
        private const double AutosaveSeconds = 5;
        private double nextAutosave;
        private System.Threading.Tasks.Task autosaveWrite;
        internal long CommandRevision => Session.ReadView().Revision;

        private void EnsurePersistenceReady()
        {
            if (PersistenceRecoveryRequired)
                throw new SaveRecoveryRequiredException("Save outcome unresolved; restart and restore before continuing.");
        }

        private void FinishAutosave()
        {
            var write = autosaveWrite;
            if (write == null) return;
            try { write.GetAwaiter().GetResult(); }
            catch (IOException error) { Debug.LogWarning("[IBM.Save] " + error.Message); }
            catch (UnauthorizedAccessException error) { Debug.LogWarning("[IBM.Save] " + error.Message); }
            finally { autosaveWrite = null; }
        }

        public CommandResult Execute(GameCommand command)
        {
            bool externalAdvertisement = command is StartAdvertisementCommand start && (!start.WithoutVideo||start.Placement==CombatBoostRules.Placement||start.Placement==RefundResetUpgradesCommand.AdPlacement||
                start.Placement==GameSession.PetIncubationAdPlacement) ||
                command is AdvertisementCommand ad && ad.Action == AdvertisementAction.Resolve &&
                ad.Outcome == AdvertisementOutcome.VerifiedSuccess;
            return ExecuteCommand(command, externalAdvertisement || command is ClaimDeveloperGiftCommand || command is RefundResetUpgradesCommand || command is CreditVerifiedCrystalPurchaseCommand ||
                command is EquipSkinCommand || command is MarkSkinViewedCommand || command is PetCommand);
        }

        private CommandResult ExecuteCommand(GameCommand command, bool externalTransaction)
        {
            EnsurePersistenceReady();
            if (Session == null) throw new InvalidOperationException("GameRoot is not initialized.");
            if(command is StartNewRunCommand)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"ResetPreparationRequired");
            if(ResetConfirmationPaused)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"ResetConfirmationRequired");
            CombatBuildTransition transition = _clockAdjustment == null ? null :
                new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(Content, Balance), _clockAdjustment);
            if (_saves == null) return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"SaveUnavailable");
            CommandResult result;
            try { result = externalTransaction || Session.AdvancesTutorial(command)
                    ? Session.ExecutePersisted(command, SaveImmediately, Balance, transition, transition)
                    : Session.Execute(command, transition, Balance, transition); }
            catch (System.IO.IOException) { return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"SaveUnavailable"); }
            catch (UnauthorizedAccessException) { return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"SaveUnavailable"); }
            if (result.Status == CommandStatus.Applied) ViewChanged?.Invoke(Session.ReadView());
            if(result.Status==CommandStatus.Rejected)Analytics?.ObserveRejected(command.GetType().Name,result.Reason,"gameplay");
            return result;
        }

        StatMaxCalculation pendingStatCalculation;
        PrimaryStatKind pendingStatKind;
        string pendingStatRun,pendingStatOperation;
        long pendingStatOwned;
        public PrimaryStatKind? PendingStatPurchase => pendingStatCalculation==null?(PrimaryStatKind?)null:pendingStatKind;
        public CommandResult BuyStatBatch(PrimaryStatKind stat,int batch)
        {
            EnsurePersistenceReady();
            if(Session==null)throw new InvalidOperationException("GameRoot is not initialized.");
            if(_saves==null)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"SaveUnavailable");
            if(pendingStatCalculation!=null)return new CommandResult(CommandStatus.Pending,Session.ReadView().Revision,"StatCalculationPending");
            if(batch!=0&&batch!=1&&batch!=10)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"InvalidStatBatch");
            var state=Session.CaptureAtSafePoint();state.Run.PurchasedStats.TryGetValue(PrimaryStatProgression.Id(stat),out long owned);
            if(batch==0)
            {
                try
                {
                    pendingStatKind=stat;pendingStatRun=state.Run.RunId;pendingStatOwned=owned;pendingStatOperation=Guid.NewGuid().ToString("N");
                    pendingStatCalculation=new StatMaxCalculation(stat,owned,state.Run.Exp,Balance);
                }
                catch(ArithmeticException){return new CommandResult(CommandStatus.Rejected,state.Revision,"PriceOutOfRange");}
                catch(InvalidOperationException){return new CommandResult(CommandStatus.Rejected,state.Revision,"InvalidStatPrice");}
                return AdvanceStatPurchaseCalculation()??new CommandResult(CommandStatus.Pending,state.Revision,"StatCalculationPending");
            }
            long count=Math.Min(batch,long.MaxValue-owned);
            if(count==0)return new CommandResult(CommandStatus.Rejected,state.Revision,"InsufficientExp");
            return Execute(new BuyStatUpgradeCommand(Guid.NewGuid().ToString("N"),state.Revision,stat,count,batch.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
        CommandResult? AdvanceStatPurchaseCalculation()
        {
            if(pendingStatCalculation==null)return null;
            try { pendingStatCalculation.Advance(1); }
            catch(ArithmeticException)
            {pendingStatCalculation=null;return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"PriceOutOfRange");}
            catch(InvalidOperationException)
            {pendingStatCalculation=null;return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"InvalidStatPrice");}
            if(!pendingStatCalculation.IsComplete)return null;
            long count=pendingStatCalculation.Count;pendingStatCalculation=null;
            var state=Session.CaptureAtSafePoint();state.Run.PurchasedStats.TryGetValue(PrimaryStatProgression.Id(pendingStatKind),out long owned);
            if(state.Run.RunId!=pendingStatRun||owned!=pendingStatOwned)return new CommandResult(CommandStatus.Rejected,state.Revision,"StaleStatPurchase");
            if(count==0)return new CommandResult(CommandStatus.Rejected,state.Revision,"InsufficientExp");
            return Execute(new BuyStatUpgradeCommand(pendingStatOperation,state.Revision,pendingStatKind,count,"max"));
        }
        // The old production shortcut cannot bypass preparation, payout or retention.
        [Obsolete("Use Reset preparation and ConfirmReset.")]
        public CommandResult StartNewRun()
        {
            if(Session==null)throw new InvalidOperationException("GameRoot is not initialized.");
            return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"ResetPreparationRequired");
        }

        public CommandResult ConfirmReset(string runId,string summaryContext,IEnumerable<ContentId> powers,
            string nextRulesetId=RunRulesetDefinition.StandardId,string nextRulesetRevision="1")
        {
            EnsurePersistenceReady();
            if(Session==null||_saves==null)throw new InvalidOperationException("Reset requires an initialized session and durable save coordinator.");
            if(_away)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"OfflineSettlementRequired");
            var bytes=new byte[8];using(var random=RandomNumberGenerator.Create())random.GetBytes(bytes);
            var command=new ConfirmResetCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision,runId,summaryContext,powers,
                Guid.NewGuid().ToString("N"),BitConverter.ToUInt64(bytes,0),DateTime.UtcNow,
                nextRulesetId,nextRulesetRevision);
            var result=Session.ExecutePersisted(command,SaveImmediately,Balance);
            if(result.Status==CommandStatus.Applied)
            {
                ResetConfirmationPaused=false;
                _pendingMicroseconds=0;_frameResidue=new RealTimeResidue();LastOfflineSettlement=default;
                ViewChanged?.Invoke(Session.ReadView());
            }
            return result;
        }

        public CommandResult AcknowledgeResetResult(string receiptId)
        {
            EnsurePersistenceReady();
            if(Session==null||_saves==null)throw new InvalidOperationException("Reset result requires an initialized save coordinator.");
            return ExecuteCommand(new AcknowledgeResetResultCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision,receiptId),false);
        }

        public CommandResult FarmStage(string run,string current,string stage)
        {
            EnsurePersistenceReady();
            if(Session==null)throw new InvalidOperationException("GameRoot is not initialized.");
            CommandResult Reject(string reason)=>new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,reason);
            if(ResetConfirmationPaused)return Reject("ResetConfirmationRequired");
            if(_away)return Reject("OfflineSettlementRequired");
            if(_saves==null)return Reject("SaveUnavailable");
            if(TutorialFarmRoute && stage != Content.StartingStageId.Value) return Reject("TutorialFirstStageRequired");
            CommandResult result;
            try
            {
                var command=new FarmStageCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision,run,current,new ContentId(stage),TutorialFarmRoute);
                result=Session.AdvancesTutorial(command) ? Session.ExecutePersisted(command,SaveImmediately,Balance) :
                    Session.Execute(command,purchaseBalance: Balance);
            }
            catch(System.IO.IOException){return Reject("SaveUnavailable");}
            catch(UnauthorizedAccessException){return Reject("SaveUnavailable");}
            if(result.Status==CommandStatus.Applied)
            {
                _pendingMicroseconds=0;_frameResidue=new RealTimeResidue();
                ViewChanged?.Invoke(Session.ReadView());
            }
            return result;
        }

        public void ConfigureGameplay(IPowerOfferPolicy offers)
        {
            if (Session == null) throw new InvalidOperationException("GameRoot is not initialized.");
            int attackPriority = SchedulerPriority("gameplay.priority.attack");
            int revivePriority = SchedulerPriority("gameplay.priority.revive");
            _clockAdjustment = new RelativeCombatClockAdjustment(Balance, attackPriority, revivePriority);
            _gameplay = new CatalogGameplayLoop(Session, Content, Balance, new NearestCombatTargetPolicy(), offers,
                new CatalogEncounterRewardPolicy(Content, new ProceduralGearGenerator(Content, Balance)),
                HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,
                attackPriority, revivePriority,
                SchedulerPriority("gameplay.priority.boss"),
                SchedulerPriority("gameplay.priority.effect_expiry"),
                SchedulerPriority("gameplay.max_events_per_frame"));
        }

        private int SchedulerPriority(string key) => checked((int)Balance.Require(new ContentId(key),
            BalanceValueKind.Integer).Number.ToBoundedDouble());

        public event Action<CombatTimelineResult> CombatPresented;
        public event Action<CommandResult> PurchaseCompleted;
        public void AdvancePurchaseCalculations()
        {
            if(Session==null||_saves==null||_away||PersistenceRecoveryRequired)return;
            var statResult=AdvanceStatPurchaseCalculation();
            if(statResult.HasValue){PurchaseCompleted?.Invoke(statResult.Value);ViewChanged?.Invoke(Session.ReadView());}
            if(!Session.HasPendingResetPurchase)return;
            CombatBuildTransition transition=_clockAdjustment==null?null:
                new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(Content,Balance),_clockAdjustment);
            CommandResult? completed;
            try { completed=Session.AdvanceResetPurchaseCalculation(8,null,Balance,transition,transition); }
            catch(System.IO.IOException){completed=new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"SaveUnavailable");}
            catch(UnauthorizedAccessException){completed=new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"SaveUnavailable");}
            if(completed.HasValue){PurchaseCompleted?.Invoke(completed.Value);ViewChanged?.Invoke(Session.ReadView());}
        }
        private void Update()
        {
            if (autosaveWrite?.IsCompleted == true) FinishAutosave();
            if (Session == null || _away || PersistenceRecoveryRequired) return;
            Save();
            Advertisements?.Tick();
            googlePlayBilling?.Tick();
            if (ResetConfirmationPaused) return;
            adMob?.Tick();
            ExpireCombatBoostIfNeeded();
            AdvancePurchaseCalculations();
            if (_gameplay == null || TutorialCombatPaused || Advertisements?.ShowingReviveVideo == true) return;
            _pendingMicroseconds = checked(_pendingMicroseconds + _frameResidue.ConsumeSeconds(Time.deltaTime));
            long before = Session.CombatMicroseconds;
            CombatTimelineResult result;
            try { result = _gameplay.Advance(new SimDuration(_pendingMicroseconds)); }
            catch (Exception error)
            {
                if (ShouldLogCombatIssue(ref _nextCombatErrorLog))
                {
                    LogCombatIssue("advance-failed");
                    Debug.LogException(error, this);
                }
                return;
            }
            _pendingMicroseconds = result == null ? 0 : checked(_pendingMicroseconds -
                (result.Combat.Time.Microseconds - before));
            if (result?.DeferredAttackDuringRecovery is ScheduledEvent deferred &&
                ShouldLogCombatIssue(ref _nextCombatRecoveryLog))
                LogCombatIssue("attack-paused-during-recovery", deferred);
            PresentCombat(result);
        }

        private static bool ShouldLogCombatIssue(ref double nextLog)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (now < nextLog) return false;
            nextLog = now + CombatDiagnosticInterval;
            return true;
        }

        private void LogCombatIssue(string issue, ScheduledEvent? deferred = null)
        {
            var state = Session.CaptureAtSafePoint();
            var combat = state.Combat;
            var log = new StringBuilder("[IBM.Combat] ").Append(issue)
                .Append(" stage=").Append(EndlessProgression.Current(state.Run))
                .Append(" encounter=").Append(combat.EncounterId.Value)
                .Append(" simUs=").Append(combat.Time.Microseconds)
                .Append(" active=").Append(combat.Active)
                .Append(" pending=").Append(combat.PendingEvents.Count)
                .Append(" paused=").Append(combat.PausedEvents.Count);
            if (deferred is ScheduledEvent attack)
                log.Append(" deferredActor=").Append(attack.Owner.Value)
                    .Append(" attackDueUs=").Append(attack.Due.Microseconds)
                    .Append(" attackRevision=").Append(attack.OwnerRevision);
            foreach (var entry in combat.PendingEvents)
                if (entry.Kind == ScheduledEventKind.Revive)
                    log.Append(" reviveDueUs=").Append(entry.Due.Microseconds);
            foreach (var actor in combat.Actors)
            {
                var powers = actor.IsHero ? (IEnumerable<ContentId>)state.Run.OwnedPowers : EnemyPowerRules.Powers(Content, actor);
                log.Append(" | actor=").Append(actor.InstanceId).Append('/').Append(actor.DefinitionId.Value)
                    .Append(" life=").Append(actor.Life)
                    .Append(" hp=").Append(actor.Hp).Append('/').Append(actor.MaxHp)
                    .Append(" depth=").Append(actor.EndlessLevel)
                    .Append(" powers=").AppendJoin(",", powers);
            }
            Debug.LogFormat(LogType.Warning, LogOption.NoStacktrace, this, "{0}", log.ToString());
        }

        private void PresentCombat(CombatTimelineResult result)
        {
            if(result!=null){try{CombatPresented?.Invoke(result);}catch(Exception e){Debug.LogException(e);}}
            ViewChanged?.Invoke(Session.ReadView());
        }

        public event Action Saving;
        private void NotifySaving()
        {
            try { Saving?.Invoke(); } catch (Exception error) { Debug.LogException(error); }
        }

        // One detached, coherent generation per interval, even when combat does not
        // change the command revision. The worker never touches the live session.
        public void Save() => TickAutosave(Time.realtimeSinceStartupAsDouble);

        private void TickAutosave(double now)
        {
            if (_saves == null || Session == null || _away || PersistenceRecoveryRequired) return;
            if (autosaveWrite != null)
            {
                if (!autosaveWrite.IsCompleted) return;
                FinishAutosave();
            }
            if (nextAutosave == 0) nextAutosave = now + AutosaveSeconds;
            if (now < nextAutosave) return;
            nextAutosave = now + AutosaveSeconds;
            NotifySaving();
            var snapshot = Session.CaptureAtSafePoint();
            var saves = _saves;
#if UNITY_WEBGL && !UNITY_EDITOR
            saves.SaveSnapshot(snapshot);
#else
            autosaveWrite = System.Threading.Tasks.Task.Run(() => saves.SaveSnapshot(snapshot));
#endif
        }

        private void SaveImmediately(GameState snapshot)
        {
            FinishAutosave();
            EnsurePersistenceReady();
            nextAutosave = Time.realtimeSinceStartupAsDouble + AutosaveSeconds;
            try{_saves.SaveSnapshot(snapshot);}
            catch(Exception error) when(error is IOException||error is UnauthorizedAccessException||error is SaveRecoveryRequiredException)
            {ReportAnalyticsGameHealth("save_write_failed","persistence",error is SaveRecoveryRequiredException?"recovery_required":"failed");throw;}
            NotifySaving();
        }

        private void OnApplicationPause(bool paused)
        {
            Rewards?.SetApplicationPaused(paused);
            _paused = paused;
            SynchronizeOfflineLifecycle();
        }

        // Losing window focus does not stop the running game. OS suspension and quit
        // retain the offline lifecycle; no screen can stop the combat clock.

        private void OnDisable()
        {
            FinishAutosave();
        }

        private void OnDestroy()
        {
            adMob?.Dispose();
            googlePlayBilling?.Dispose();
#if UNITY_EDITOR || DEBUG || DEVELOPMENT_BUILD
            UnityEngine.Application.logMessageReceived -= RecordDevelopmentEvent;
#endif
        }

        private void OnApplicationQuit()
        {
            if (!_away) Rewards?.FinishActiveTime();
            SuspendOffline();
        }

        private void SynchronizeOfflineLifecycle()
        {
            if (_paused) SuspendOffline();
            else if (_away) ResumeOffline();
        }

        private void SuspendOffline()
        {
            if (Session == null || departureSaved || PersistenceRecoveryRequired) return;
            Session.MarkOfflineDeparture(DateTime.UtcNow);
            _away = true;
            SaveImmediately(Session.CaptureAtSafePoint());
            departureSaved = true;
        }

        private void ResumeOffline()
        {
            if (Session == null || PersistenceRecoveryRequired) return;
            LastOfflineSettlement = Session.SettleOfflineReturn(DateTime.UtcNow, Balance,
                new CatalogEncounterRewardPolicy(Content, new ProceduralGearGenerator(Content, Balance)),1m,SaveImmediately);
            nextAutosave = Time.realtimeSinceStartupAsDouble + AutosaveSeconds;
            _away = false;
            departureSaved = false;
            ExpireCombatBoostIfNeeded();
            ViewChanged?.Invoke(Session.ReadView());
        }

        public HardResetQuote QuoteHardReset()=>Session?.QuoteHardReset();

        public CommandResult CreditVerifiedCrystalPurchase(VerifiedCrystalPurchase purchase) =>
            ExecuteCommand(new CreditVerifiedCrystalPurchaseCommand(CommandRevision,purchase),true);

        public CommandResult ConfirmHardReset(HardResetQuote quote)
        {
            if(Session==null||_saves==null||_away||PersistenceRecoveryRequired)
                return new CommandResult(CommandStatus.Rejected,Session?.ReadView().Revision??0,"HardResetUnavailable");
            CommandResult result;
            try{result=Session.HardReset(quote,FreshSeed(),DateTime.UtcNow,SaveImmediately);}
            catch(Exception error) when(error is IOException||error is UnauthorizedAccessException||error is SaveRecoveryRequiredException)
            {return new CommandResult(CommandStatus.Rejected,CommandRevision,"SaveUnavailable");}
            if(result.Status==CommandStatus.Applied)
            {
                pendingStatCalculation=null;
                _pendingMicroseconds=0;
                _frameResidue=new RealTimeResidue();
                LastOfflineSettlement=default;
                ResetConfirmationPaused=TutorialCombatPaused=TutorialFarmRoute=false;
                ViewChanged?.Invoke(Session.ReadView());
            }
            return result;
        }

        private static GameState NewGame(ContentCatalog content,VersionStamp versions)=>
            GameSession.CreateFreshState(content,versions,Guid.NewGuid().ToString("N"),FreshSeed(),DateTime.UtcNow);

        private static ulong FreshSeed()
        {
            var bytes=new byte[8];
            using(var random=RandomNumberGenerator.Create())random.GetBytes(bytes);
            return BitConverter.ToUInt64(bytes,0);
        }
    }
}
