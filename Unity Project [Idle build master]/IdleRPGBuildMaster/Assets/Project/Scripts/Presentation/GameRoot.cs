using System;
using System.IO;
using System.Security.Cryptography;
using System.Collections.Generic;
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
        AccountRewards confirmedRewards=new AccountRewards();
        public AccountRewards ReadConfirmedRewards()=>confirmedRewards.Copy();
        void SaveConfirmed(GameState snapshot){_saves.SaveSnapshot(snapshot);confirmedRewards=snapshot.Account.Rewards.Copy();ConfirmShopSnapshot(snapshot);}
        private SaveCoordinator _saves;
        private CatalogGameplayLoop _gameplay;
        private ICombatClockAdjustment _clockAdjustment;
        private RealTimeResidue _frameResidue = new RealTimeResidue();
        private long _pendingMicroseconds;
        private bool _away;
        private bool _paused;
        public bool ResetConfirmationPaused {get;private set;}
        public void SetResetConfirmationPaused(bool value)=>ResetConfirmationPaused=value;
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
            var resetTuning=Resources.Load<BalanceTuningAsset>("ResetBalanceTuning");
            if(resetTuning==null)throw new InvalidOperationException("Authored ResetBalanceTuning is required.");
            var binding = new ProductionCatalogBinding(contentAsset, balanceAsset, ResetTuning.Compile(resetTuning.Compile()));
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
            Session = binding.CreateSession(state,shopAsset.Compile());
            ConfirmShopSnapshot(Session.CaptureAtSafePoint());
            confirmedRewards=state.Account.Rewards.Copy();
            ConfigureGameplay(new WeightedPowerOfferPolicy(Content, Balance));
            if (restoring) ResumeOffline();
            else Save();
            Rewards=GetComponent<RewardsRuntime>()??gameObject.AddComponent<RewardsRuntime>();Rewards.Initialize(this);InitializeAdvertisements();
            DontDestroyOnLoad(gameObject);
            ViewChanged?.Invoke(Session.ReadView());
        }

        public bool PersistenceRecoveryRequired => (_saves?.RecoveryRequired??false)||(Session?.PersistenceRecoveryRequired??false);
        bool checkpointPending;
        private GameSession.DamageCheckpoint pendingDamage;
        // Commands created now execute after the outstanding combat generation is published.
        internal long CommandRevision => pendingDamage?.Revision ?? Session.ReadView().Revision;
        private System.Threading.Tasks.Task damageWrite;

        private void QueueDamageWrite()
        {
            var checkpoint = pendingDamage;
            var saves = _saves;
            damageWrite = System.Threading.Tasks.Task.Run(() => checkpoint.Persist(saves));
        }

        // Only the detached snapshot and store are touched by the worker. Unity events and
        // publication stay on the main thread. Commands and suspension fence the outstanding write.
        private bool FinishDamageWrite(bool wait, bool retry)
        {
            if (pendingDamage == null) return true;
            if (damageWrite == null)
            {
                if (!retry) throw new IOException("Pending combat checkpoint must be retried.");
                QueueDamageWrite();
            }
            if (!wait && !damageWrite.IsCompleted) return false;
            try { damageWrite.GetAwaiter().GetResult(); }
            finally { damageWrite = null; }

            var checkpoint = pendingDamage;
            checkpoint.Publish();
            pendingDamage = null;
            var snapshot = Session.CaptureAtSafePoint();
            ConfirmShopSnapshot(snapshot);
            confirmedRewards = snapshot.Account.Rewards.Copy();
            PresentCombat(checkpoint.Result);
            return true;
        }
        void EnsurePersistenceReady(bool retryCheckpoint=false)
        {if(PersistenceRecoveryRequired)throw new SaveRecoveryRequiredException("Save outcome unresolved; restart and restore before continuing.");
            FinishDamageWrite(true, retryCheckpoint);
            if(checkpointPending&&!retryCheckpoint)throw new System.IO.IOException("Pending checkpoint must be saved before new commands.");}
        public CommandResult Execute(GameCommand command)
        {
            EnsurePersistenceReady();
            if (Session == null) throw new InvalidOperationException("GameRoot is not initialized.");
            if(command is StartNewRunCommand)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"ResetPreparationRequired");
            if(ResetConfirmationPaused)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"ResetConfirmationRequired");
            CombatBuildTransition transition = _clockAdjustment == null ? null :
                new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(Content, Balance), _clockAdjustment);
            if (_saves == null) return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"SaveUnavailable");
            CommandResult result;
            try { result = Session.ExecutePersisted(command, PersistPurchaseSnapshot, Balance, transition, transition); }
            catch (System.IO.IOException) { return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"SaveUnavailable"); }
            catch (UnauthorizedAccessException) { return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"SaveUnavailable"); }
            if (result.Status == CommandStatus.Applied) ViewChanged?.Invoke(Session.ReadView());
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
            return Execute(new BuyStatUpgradeCommand(Guid.NewGuid().ToString("N"),state.Revision,stat,count));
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
            return Execute(new BuyStatUpgradeCommand(pendingStatOperation,state.Revision,pendingStatKind,count));
        }
        // The old production shortcut cannot bypass preparation, payout or retention.
        [Obsolete("Use Reset preparation and ConfirmReset.")]
        public CommandResult StartNewRun()
        {
            if(Session==null)throw new InvalidOperationException("GameRoot is not initialized.");
            return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"ResetPreparationRequired");
        }

        public CommandResult ConfirmReset(string runId,string summaryContext,IEnumerable<ContentId> powers)
        {
            EnsurePersistenceReady();
            if(Session==null||_saves==null)throw new InvalidOperationException("Reset requires an initialized session and durable save coordinator.");
            if(_away)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"OfflineSettlementRequired");
            var bytes=new byte[8];using(var random=RandomNumberGenerator.Create())random.GetBytes(bytes);
            var command=new ConfirmResetCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision,runId,summaryContext,powers,
                Guid.NewGuid().ToString("N"),BitConverter.ToUInt64(bytes,0),DateTime.UtcNow);
            var result=Session.ExecutePersisted(command,snapshot=>SaveConfirmed(snapshot),Balance);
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
            var result=Session.ExecutePersisted(new AcknowledgeResetResultCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision,receiptId),
                snapshot=>SaveConfirmed(snapshot),Balance);
            if(result.Status==CommandStatus.Applied)ViewChanged?.Invoke(Session.ReadView());
            return result;
        }

        public CommandResult FarmStage(string run,string current,string stage)
        {
            EnsurePersistenceReady();
            if(Session==null)throw new InvalidOperationException("GameRoot is not initialized.");
            CommandResult Reject(string reason)=>new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,reason);
            if(ResetConfirmationPaused)return Reject("ResetConfirmationRequired");
            if(_away)return Reject("OfflineSettlementRequired");
            if(_saves==null)return Reject("SaveUnavailable");
            CommandResult result;
            try
            {
                result=Session.ExecutePersisted(new FarmStageCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision,run,current,new ContentId(stage)),
                    snapshot=>SaveConfirmed(snapshot),Balance);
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
        void PersistPurchaseSnapshot(GameState snapshot)
        {try{Saving?.Invoke();}catch(Exception e){Debug.LogException(e);}SaveConfirmed(snapshot);}
        public void AdvancePurchaseCalculations()
        {
            if(Session==null||_saves==null||_away||PersistenceRecoveryRequired||checkpointPending||pendingDamage!=null)return;
            var statResult=AdvanceStatPurchaseCalculation();
            if(statResult.HasValue){PurchaseCompleted?.Invoke(statResult.Value);ViewChanged?.Invoke(Session.ReadView());}
            if(!Session.HasPendingResetPurchase)return;
            CombatBuildTransition transition=_clockAdjustment==null?null:
                new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(Content,Balance),_clockAdjustment);
            CommandResult? completed;
            try { completed=Session.AdvanceResetPurchaseCalculation(8,PersistPurchaseSnapshot,Balance,transition,transition); }
            catch(System.IO.IOException){completed=new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"SaveUnavailable");}
            catch(UnauthorizedAccessException){completed=new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"SaveUnavailable");}
            if(completed.HasValue){PurchaseCompleted?.Invoke(completed.Value);ViewChanged?.Invoke(Session.ReadView());}
        }
        private void Update()
        {
            if (damageWrite?.IsFaulted == true) FinishDamageWrite(false, false);
            if (_away || ResetConfirmationPaused || PersistenceRecoveryRequired) return;
            if (!FinishDamageWrite(false, true))
            {
                _pendingMicroseconds = checked(_pendingMicroseconds + _frameResidue.ConsumeSeconds(Time.deltaTime));
                return;
            }
            if(checkpointPending)Save();
            Advertisements?.Tick();
            AdvancePurchaseCalculations();
            if (_gameplay == null) return;
            _pendingMicroseconds = checked(_pendingMicroseconds + _frameResidue.ConsumeSeconds(Time.deltaTime));
            long before = Session.CombatMicroseconds;
            long revision=Session.ReadView().Revision;
#if UNITY_WEBGL && !UNITY_EDITOR
            var result = _gameplay.Advance(new SimDuration(_pendingMicroseconds));
#else
            var result = _gameplay.AdvanceForPresentation(new SimDuration(_pendingMicroseconds), out pendingDamage);
#endif
            _pendingMicroseconds = result == null ? 0 : checked(_pendingMicroseconds -
                (result.Combat.Time.Microseconds - before));
            if (pendingDamage != null)
            {
                try { Saving?.Invoke(); } catch (Exception error) { Debug.LogException(error); }
                QueueDamageWrite();
                return;
            }
            if(Session.ReadView().Revision!=revision)Save();
            PresentCombat(result);
        }

        private void PresentCombat(CombatTimelineResult result)
        {
            if(result!=null){try{CombatPresented?.Invoke(result);}catch(Exception e){Debug.LogException(e);}}
            ViewChanged?.Invoke(Session.ReadView());
        }

        public event Action Saving;
        public void Save()
        {
            EnsurePersistenceReady(true);
            checkpointPending=true;
            try{Saving?.Invoke();}catch(Exception e){Debug.LogException(e);}
            var snapshot=Session.CaptureAtSafePoint();
            _saves?.SaveSnapshot(snapshot);ConfirmShopSnapshot(snapshot);
            confirmedRewards=Session.ReadRewards();
            checkpointPending=false;
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;Advertisements?.LostContinuity();
            SynchronizeOfflineLifecycle();
        }

        // Losing window focus does not stop the running game. OS suspension and quit
        // retain the offline lifecycle; no screen can stop the combat clock.

        private void OnDisable()
        {
            if (pendingDamage != null && !PersistenceRecoveryRequired) FinishDamageWrite(true, true);
        }

        private void OnApplicationQuit()
        {
            if (!_away) SuspendOffline();
        }

        private void SynchronizeOfflineLifecycle()
        {
            if (_paused) SuspendOffline();
            else if (_away) ResumeOffline();
        }

        private void SuspendOffline()
        {
            if (Session == null || _away || PersistenceRecoveryRequired) return;
            FinishDamageWrite(true, true);
            Session.MarkOfflineDeparture(DateTime.UtcNow);
            Save();
            _away = true;
        }

        private void ResumeOffline()
        {
            if (Session == null || PersistenceRecoveryRequired) return;
            if(checkpointPending)Save();
            LastOfflineSettlement = Session.SettleOfflineReturn(DateTime.UtcNow, Balance,
                new CatalogEncounterRewardPolicy(Content, new ProceduralGearGenerator(Content, Balance)));
            if (LastOfflineSettlement.Applied) Save();
            _away = false;
            ViewChanged?.Invoke(Session.ReadView());
        }

        private static GameState NewGame(ContentCatalog content, VersionStamp versions)
        {
            var bytes = new byte[8];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(bytes);
            ulong seed = BitConverter.ToUInt64(bytes, 0);
            var account = new AccountState(Guid.NewGuid().ToString("N"));
            account.DiscoveredStages.Add(content.StartingStageId);
            int firstOfferPoint = int.MaxValue;
            ProgressMilestone? firstOffer = null;
            foreach (var location in content.Locations.Values)
                foreach (var milestone in location.Milestones)
                    if (milestone.Kind == ProgressMilestoneKind.PowerChoice &&
                        milestone.FixedOfferOptions.Count != 0 && milestone.Point < firstOfferPoint)
                    { firstOfferPoint = milestone.Point; firstOffer = milestone; }
            if (firstOffer.HasValue)
                foreach (var power in firstOffer.Value.FixedOfferOptions)
                    account.UnlockedPowers.Add(power);
            return new GameState(account,
                new RunState(Guid.NewGuid().ToString("N"), content.StartingStageId), new CombatState(), versions,
                SessionRandomState.Create(seed), new OfflineAccountingState
                {
                    AccountedThroughUtc = DateTime.UtcNow.ToString("O")
                });
        }
    }
}
