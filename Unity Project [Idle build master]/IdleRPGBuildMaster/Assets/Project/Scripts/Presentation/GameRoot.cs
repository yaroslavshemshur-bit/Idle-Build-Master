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
    public sealed class GameRoot : MonoBehaviour
    {
        [SerializeField] private GameContentAsset contentAsset;
        [SerializeField] private BalanceTuningAsset balanceAsset;
        [SerializeField] private InterfaceTuningAsset interfaceAsset;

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
            Balance = balanceAsset.Compile();
            interfaceAsset.Validate();
            // The catalog includes future-trigger definitions. The gameplay loop rejects an
            // owned effect until its execution handler is installed.
            var authoredOperations = new HashSet<EffectOperation>();
            foreach (EffectOperation operation in Enum.GetValues(typeof(EffectOperation)))
                authoredOperations.Add(operation);
            Content = contentAsset.Compile(authoredOperations, Balance);
            var versions = new VersionStamp(GameSnapshotDto.CurrentSchemaVersion, 1, GameNumber.NumericVersion, Pcg32.AlgorithmVersion,
                contentAsset.contentVersion);
            var store = new FileSaveStore(Path.Combine(UnityEngine.Application.persistentDataPath, "saves"));
            // Version mismatch must preserve existing files and fail explicitly, never reset an epoch.
            _saves = new SaveCoordinator(new UnityJsonSaveCodec(), store, Content, versions);
            bool restoring = store.ReadCandidatesNewestFirst().Count != 0;
            var state = !restoring
                ? NewGame(Content, versions)
                : _saves.RestoreOrThrow();
            var resetTuning=Resources.Load<BalanceTuningAsset>("ResetBalanceTuning");
            if(resetTuning==null)throw new InvalidOperationException("Authored ResetBalanceTuning is required.");
            Session = new GameSession(state, Content,ResetTuning.Compile(resetTuning.Compile()));
            ConfigureGameplay(new WeightedPowerOfferPolicy(Content, Balance));
            if (restoring) ResumeOffline();
            else Save();
            DontDestroyOnLoad(gameObject);
            ViewChanged?.Invoke(Session.ReadView());
        }

        public CommandResult Execute(GameCommand command)
        {
            if (Session == null) throw new InvalidOperationException("GameRoot is not initialized.");
            if(command is StartNewRunCommand)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"ResetPreparationRequired");
            if(ResetConfirmationPaused)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"ResetConfirmationRequired");
            CombatBuildTransition transition = _clockAdjustment == null ? null :
                new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(Content, Balance), _clockAdjustment);
            var result = Session.Execute(command, transition, Balance, transition);
            if (result.Status == CommandStatus.Applied) ViewChanged?.Invoke(Session.ReadView());
            return result;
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
            if(Session==null||_saves==null)throw new InvalidOperationException("Reset requires an initialized session and durable save coordinator.");
            if(_away)return new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,"OfflineSettlementRequired");
            var bytes=new byte[8];using(var random=RandomNumberGenerator.Create())random.GetBytes(bytes);
            var command=new ConfirmResetCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision,runId,summaryContext,powers,
                Guid.NewGuid().ToString("N"),BitConverter.ToUInt64(bytes,0),DateTime.UtcNow);
            var result=Session.ExecutePersisted(command,snapshot=>_saves.SaveSnapshot(snapshot),Balance);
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
            if(Session==null||_saves==null)throw new InvalidOperationException("Reset result requires an initialized save coordinator.");
            var result=Session.ExecutePersisted(new AcknowledgeResetResultCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision,receiptId),
                snapshot=>_saves.SaveSnapshot(snapshot),Balance);
            if(result.Status==CommandStatus.Applied)ViewChanged?.Invoke(Session.ReadView());
            return result;
        }

        public CommandResult FarmStage(string run,string current,string stage)
        {
            if(Session==null)throw new InvalidOperationException("GameRoot is not initialized.");
            CommandResult Reject(string reason)=>new CommandResult(CommandStatus.Rejected,Session.ReadView().Revision,reason);
            if(ResetConfirmationPaused)return Reject("ResetConfirmationRequired");
            if(_away)return Reject("OfflineSettlementRequired");
            if(_saves==null)return Reject("SaveUnavailable");
            CommandResult result;
            try
            {
                result=Session.ExecutePersisted(new FarmStageCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision,run,current,new ContentId(stage)),
                    snapshot=>_saves.SaveSnapshot(snapshot),Balance);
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
        private void Update()
        {
            if (_gameplay == null || _away || ResetConfirmationPaused) return;
            _pendingMicroseconds = checked(_pendingMicroseconds + _frameResidue.ConsumeSeconds(Time.deltaTime));
            long before = Session.CombatMicroseconds;
            long revision=Session.ReadView().Revision;
            var result = _gameplay.Advance(new SimDuration(_pendingMicroseconds));
            _pendingMicroseconds = result == null ? 0 : checked(_pendingMicroseconds -
                (result.Combat.Time.Microseconds - before));
            if(result!=null){try{CombatPresented?.Invoke(result);}catch(Exception e){Debug.LogException(e);}}
            if(Session.ReadView().Revision!=revision)Save();
            ViewChanged?.Invoke(Session.ReadView());
        }

        public event Action Saving;
        public void Save()
        {
            try{Saving?.Invoke();}catch(Exception e){Debug.LogException(e);}
            _saves?.Save(Session);
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            SynchronizeOfflineLifecycle();
        }

        // Losing window focus does not stop the running game. OS suspension and quit
        // retain the offline lifecycle; no screen can stop the combat clock.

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
            if (Session == null || _away) return;
            Session.MarkOfflineDeparture(DateTime.UtcNow);
            Save();
            _away = true;
        }

        private void ResumeOffline()
        {
            if (Session == null) return;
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
