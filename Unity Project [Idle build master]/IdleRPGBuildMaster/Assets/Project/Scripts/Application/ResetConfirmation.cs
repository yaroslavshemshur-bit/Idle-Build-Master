using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using IBM.Domain;
namespace IBM.Application
{
    public sealed class ResetEquipmentOutcome
    {
        readonly ItemInstanceState item;
        public string Slot {get;}
        public bool Kept {get;}
        public ResetEquipmentOutcome(string slot,ItemInstanceState value,bool kept)
        {Slot=slot;item=value?.Copy()??throw new ArgumentNullException(nameof(value));Kept=kept;}
        public ItemInstanceState CopyItem()=>item.Copy();
    }
    // Immutable transaction receipt. Display/restore never calls the lottery again.
    public sealed class ResetReceipt
    {
        public string OperationId {get;}
        public string PreviousRunId {get;}
        public string NewRunId {get;}
        public GameNumber Reward {get;}
        public GameNumber BalanceAfter {get;}
        public double Retention {get;}
        public IReadOnlyList<ContentId> Powers {get;}
        public IReadOnlyList<ResetEquipmentOutcome> Equipment {get;}
        public int PendingDiscarded {get;}
        public bool IronConstitutionUnlocked {get;}
        public bool Acknowledged {get;}
        public ResetReceipt(string operation,string previous,string next,GameNumber reward,GameNumber balance,double chance,
            IEnumerable<ContentId> powers,IEnumerable<ResetEquipmentOutcome> equipment,int pending,bool unlocked,bool acknowledged=false)
        {
            OperationId=operation;PreviousRunId=previous;NewRunId=next;Reward=reward;BalanceAfter=balance;Retention=chance;
            Powers=new List<ContentId>(powers).AsReadOnly();Equipment=new List<ResetEquipmentOutcome>(equipment).AsReadOnly();
            PendingDiscarded=pending;IronConstitutionUnlocked=unlocked;Acknowledged=acknowledged;
        }
        internal ResetReceipt Acknowledge()=>new ResetReceipt(OperationId,PreviousRunId,NewRunId,Reward,BalanceAfter,Retention,Powers,Equipment,PendingDiscarded,IronConstitutionUnlocked,true);
    }
    public sealed class ResetPreparationData
    {
        public string RunId {get;}
        public string SeasonId {get;}
        public string ContextId {get;}
        public GameNumber Balance {get;}
        public GameNumber Reward {get;}
        public GameNumber BalanceAfter=>Balance.Add(Reward);
        public int Capacity {get;}
        public double Retention {get;}
        public int PendingDiscarded {get;}
        public bool CanReset {get;}
        public bool CanPrepare {get;}public int CarryCapacity {get;}public IReadOnlyList<ulong> CarrySelected {get;}public bool TemporaryCarry {get;}
        public bool UnlocksIronConstitution {get;}
        public IReadOnlyList<PowerDescriptionData> Powers {get;}
        public IReadOnlyList<string> RememberedPowers {get;}
        public IReadOnlyList<EquippedItemData> Equipment {get;}
        internal ResetPreparationData(GameState state,IReadOnlyList<PowerDescriptionData> powers,IReadOnlyList<EquippedItemData> equipment)
        {
            RunId=state.Run.RunId;SeasonId=state.Run.SeasonId;Balance=state.Account.ResetPoints;Reward=ResetRules.Reward(state);Capacity=ResetRules.Level(state.Account,"powers");
            Retention=ResetRules.Retention(state.Account);PendingDiscarded=state.Run.PendingEquipment.Count;
            CanPrepare=state.Account.ResetUnlocked&&!state.Offline.Suspended;CanReset=CanPrepare&&!state.Account.Advertisements.Pending&&state.Account.Advertisements.Offer==null;
            CarryCapacity=CarryoverRules.Capacity(state);TemporaryCarry=state.Run.TemporaryCarry;var carry=new List<ulong>(state.Run.CarrySelection);carry.Sort();CarrySelected=carry.AsReadOnly();
            UnlocksIronConstitution=state.Account.CompletedRunCount==0&&!state.Account.UnlockedPowers.Contains(new ContentId("P004"));
            RememberedPowers=state.Account.LastReset?.NewRunId==RunId
                ? state.Account.LastReset.Powers.Select(id=>id.Value).ToList().AsReadOnly()
                : new List<string>().AsReadOnly();
            Powers=new List<PowerDescriptionData>(powers).AsReadOnly();Equipment=new List<EquippedItemData>(equipment).AsReadOnly();
            var key=new StringBuilder(RunId).Append('|').Append(Balance).Append('|').Append(Reward).Append('|').Append(Capacity)
                .Append('|').Append(Retention.ToString("R",CultureInfo.InvariantCulture)).Append('|').Append(PendingDiscarded).Append('|').Append(CanReset)
                .Append('|').Append(state.Account.ResetTuningHash).Append('|').Append(UnlocksIronConstitution);
            key.Append('|').Append(CarryCapacity).Append('|').Append(TemporaryCarry);foreach(var id in CarrySelected)key.Append('|').Append(id);
            foreach(var power in Powers)key.Append('|').Append(power.Id);
            foreach(var item in Equipment)key.Append('|').Append(item.Slot).Append(':').Append(item.InstanceId).Append(':').Append(item.DefinitionId).Append(':').Append(item.Level);
            using(var sha=SHA256.Create())ContextId=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(key.ToString()))).Replace("-","").ToLowerInvariant();
        }
    }
    public sealed class ResetResultData
    {
        public ResetReceipt Receipt {get;}
        public IReadOnlyList<EquippedItemData> Kept {get;}
        public IReadOnlyList<EquippedItemData> Lost {get;}
        internal ResetResultData(ResetReceipt receipt,IReadOnlyList<EquippedItemData> kept,IReadOnlyList<EquippedItemData> lost)
        {Receipt=receipt;Kept=new List<EquippedItemData>(kept).AsReadOnly();Lost=new List<EquippedItemData>(lost).AsReadOnly();}
    }
    public sealed class ConfirmResetCommand:GameCommand
    {
        public string RunId {get;}
        public string ContextId {get;}
        public string NewRunId {get;}
        public ulong NewSeed {get;}
        public DateTime StartedAtUtc {get;}
        public string NextRulesetId {get;}
        public string NextRulesetRevision {get;}
        public IReadOnlyList<ContentId> SelectedPowers {get;}
        public ConfirmResetCommand(string op,long revision,string run,string context,IEnumerable<ContentId> powers,string next,ulong seed,DateTime utc,
            string nextRulesetId=RunRulesetDefinition.StandardId,string nextRulesetRevision="1"):base(op,revision)
        {RunId=run;ContextId=context;NewRunId=next;NewSeed=seed;StartedAtUtc=utc.ToUniversalTime();
            NextRulesetId=nextRulesetId;NextRulesetRevision=nextRulesetRevision;
            SelectedPowers=new List<ContentId>(powers??throw new ArgumentNullException(nameof(powers))).AsReadOnly();}
    }
    public sealed class AcknowledgeResetResultCommand:GameCommand
    {
        public string ReceiptId {get;}
        public AcknowledgeResetResultCommand(string op,long revision,string receipt):base(op,revision){ReceiptId=receipt;}
    }
    public sealed partial class GameSession
    {
        ResetPreparationData preparationSnapshot;
        long preparationRevision=-1;
        BalanceCatalog preparationBalance;
        bool HasActionablePowerCredit(GameState state,BalanceCatalog balance)
        {
            if(state.Run.PendingPowerOffer.Count>0)return true;
            if(state.Run.PendingPowerChoiceMilestones.Count==0)return false;
            var policy=new WeightedPowerOfferPolicy(_catalog,balance);
            foreach(var id in state.Run.PendingPowerChoiceMilestones)
                if(EligiblePowers(state,FindMilestone(id),policy).Count>0)return true;
            return false;
        }
        public ResetPreparationData ReadResetPreparation(BalanceCatalog balance)
        {
            if(balance==null)throw new ArgumentNullException(nameof(balance));
            if(preparationSnapshot!=null&&preparationRevision==_state.Revision&&preparationBalance==balance)return preparationSnapshot;
            var powers=new List<PowerDescriptionData>();var ids=new List<ContentId>(_state.Run.OwnedPowers);ids.Sort();
            foreach(var id in ids)powers.Add(ReadPowerDescription(id.Value));
            preparationSnapshot=new ResetPreparationData(_state,powers,ReadEquipmentScreen(balance));
            preparationRevision=_state.Revision;preparationBalance=balance;return preparationSnapshot;
        }
        public ResetResultData ReadResetResult(BalanceCatalog balance)
        {
            var receipt=_state.Account.LastReset;
            if(receipt==null||receipt.Acknowledged)return null;
            var kept=new List<EquippedItemData>();var lost=new List<EquippedItemData>();
            foreach(var outcome in receipt.Equipment)
                (outcome.Kept?kept:lost).Add(ProjectEquipment(outcome.CopyItem(),outcome.Slot,balance));
            return new ResetResultData(receipt,kept,lost);
        }
        string ConfirmReset(GameState draft,ConfirmResetCommand command,BalanceCatalog balance)
        {
            if(draft.Account.Advertisements.Pending)return "AdPending";
            if(balance==null)return "ResetBalanceRequired";
            if(draft.Run.RunId!=command.RunId)return "StaleRun";
            if(!draft.Account.ResetUnlocked)return "ResetLocked";
            if(draft.Offline.Suspended)return "OfflineSettlementRequired";
            if(string.IsNullOrWhiteSpace(command.NewRunId)||command.NewRunId==command.RunId)return "RunIdNotNew";
            if(draft.Account.CompletedRunCount==long.MaxValue)return "RunCountLimit";
            if(command.ContextId!=ReadResetPreparation(balance).ContextId)return "StaleResetSummary";
            if(!_runRulesets.TryResolve(command.NextRulesetId,command.NextRulesetRevision,out var destination))return "UnknownRunRuleset";
            DateTime startedAtUtc=command.StartedAtUtc;
            if(destination.SeasonId!=null)
            {
                if(!_seasonRewards.TryGetValue(destination.SeasonId,out var destinationRewards)||
                    destinationRewards.MechanicalHash!=destination.RewardHash)return "SeasonRewardsUnavailable";
                if(draft.Account.CompletedRunCount==0)return "EventRequiresFirstReset";
                var confirmed=_confirmedUtc?.Invoke();
                if(!confirmed.HasValue || confirmed.Value.Kind!=DateTimeKind.Utc)return "EventTimeUnavailable";
                if(!destination.EntryOpenAt(confirmed.Value))return "EventEntryClosed";
                startedAtUtc=confirmed.Value;
                if(draft.Account.Seasons.TryGetValue(destination.SeasonId,out var existingSeason) &&
                    existingSeason.RulesetRevision!=destination.Revision)return "SeasonRevisionConflict";
            }
            int capacity=ResetRules.Level(draft.Account,"powers");
            if(command.SelectedPowers.Count>capacity)return "PortableCapacityExceeded";
            var selected=new HashSet<ContentId>();
            foreach(var id in command.SelectedPowers)
                if(!draft.Run.OwnedPowers.Contains(id)||!selected.Add(id))return "InvalidPortablePower";
            var reward=ResetRules.Reward(draft);double chance=ResetRules.Retention(draft.Account);
            // A dedicated deterministic old-run stream: opening, cancelling and failed storage
            // cannot consume Combat/Loot/Offers/Offline RNG or reroll the old run's item lottery.
            var lottery=new Pcg32(RandomSeeds.Derive(draft.Random.RootSeed,"reset.retention."+command.RunId),
                RandomSeeds.Derive(draft.Random.RootSeed,"reset.retention.sequence"));
            var outcomes=new List<ResetEquipmentOutcome>();var slots=new List<string>(draft.Run.EquippedItems.Keys);slots.Sort(StringComparer.Ordinal);
            if(slots.Count>6)return "InvalidEquippedSet";
            var next=new RunState(command.NewRunId,destination.StartingStageId){NextItemSequence=draft.Run.NextItemSequence,
                RulesetId=destination.Id,RulesetRevision=destination.Revision,RulesetHash=destination.MechanicalHash,
                ProgressScopeId=destination.ProgressScopeId,SeasonId=destination.SeasonId};
            next.OwnedPowers.UnionWith(selected);
            int nextCapacity=CarryoverRules.PermanentCapacity(draft.Account);
            foreach(var slot in slots)
            {
                var item=FindItem(draft.Run,draft.Run.EquippedItems[slot]);
                if(item==null)throw new InvalidOperationException("Reset equipped item is absent.");
                bool keep=draft.Run.CarrySelection.Contains(item.InstanceId)||chance>0&&lottery.NextUnitDouble()<chance;
                outcomes.Add(new ResetEquipmentOutcome(slot,item,keep));
                if(keep){var carried = item.Copy(); carried.WeaponKills = 0; next.Inventory.Add(carried);next.EquippedItems.Add(slot,item.InstanceId);}
                if (draft.Run.CarrySelection.Contains(item.InstanceId) && next.CarrySelection.Count < nextCapacity)
                    next.CarrySelection.Add(item.InstanceId);
            }
            draft.Account.Rewards.Reset(reward);
            draft.Account.Shop.BestResetReward=GameNumber.Max(draft.Account.Shop.BestResetReward,reward);
            draft.Account.ResetPoints=draft.Account.ResetPoints.Add(reward);
            bool first=draft.Account.CompletedRunCount==0;var vitality=new ContentId("P004");
            if(first&&!_catalog.Powers.ContainsKey(vitality))return "FirstResetPowerMissing";
            bool unlocked=first&&draft.Account.UnlockedPowers.Add(vitality);
            draft.Account.CompletedRunCount++;
            if(destination.SeasonId!=null && !draft.Account.Seasons.ContainsKey(destination.SeasonId))
                draft.Account.Seasons.Add(destination.SeasonId,new SeasonProgressState(destination.SeasonId,destination.Revision));
            if(draft.Run.ProgressScopeId==RunRulesetDefinition.StandardScope)
                draft.Account.HighestResetDepth=Math.Max(draft.Account.HighestResetDepth,draft.Run.HighestResetDepth);
            draft.Account.LastReset=new ResetReceipt(command.OperationId,command.RunId,command.NewRunId,reward,draft.Account.ResetPoints,chance,
                command.SelectedPowers,outcomes,draft.Run.PendingEquipment.Count,unlocked);
            if(destination.ProgressScopeId==RunRulesetDefinition.StandardScope)
                draft.Account.DiscoveredStages.Add(destination.StartingStageId);
            draft.Run=next;draft.Combat=new CombatState();draft.Random=SessionRandomState.Create(command.NewSeed);
            draft.Account.Pets.ApplyMode(destination.Pets);
            next.StageEncounterRequirements[destination.StartingStageId]=StageTraversal.Required(next,_catalog.Stages[destination.StartingStageId],draft.Account);
            draft.Account.Advertisements.Offer=null;
            draft.Offline=new OfflineAccountingState{AccountedThroughUtc=startedAtUtc.ToString("O",CultureInfo.InvariantCulture)};
            return null;
        }
        string AcknowledgeReset(GameState draft,AcknowledgeResetResultCommand command)
        {
            if(draft.Account.LastReset==null||draft.Account.LastReset.OperationId!=command.ReceiptId)return "StaleResetResult";
            if(draft.Account.LastReset.Acknowledged)return "ResetResultAlreadyClosed";
            draft.Account.LastReset=draft.Account.LastReset.Acknowledge();return null;
        }
        public bool PersistenceRecoveryRequired { get; private set; }
        public CommandResult ExecutePersisted(GameCommand command,Action<GameState> persist,BalanceCatalog balance,
            IEquipmentTransitionPolicy equipmentTransition=null,IPrimaryStatTransitionPolicy primaryStatTransition=null)
        {
            if(persist==null)throw new ArgumentNullException(nameof(persist));
            var before=_state;
            int telemetryMarker=BeginTelemetryTransaction();
            bool confirmed=false;
            try
            {
                var result=Execute(command,equipmentTransition,balance,primaryStatTransition);
                if(result.Status!=CommandStatus.Applied)return result;
                try{persist(_state.Copy());}
                catch(SaveRecoveryRequiredException){PersistenceRecoveryRequired=true;throw;}
                catch{_state=before;resetSnapshot=null;preparationSnapshot=null;throw;}
                confirmed=true;
                return result;
            }
            finally{EndTelemetryTransaction(telemetryMarker,confirmed);}
        }
    }
}
