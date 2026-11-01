using System;
using IBM.Domain;

namespace IBM.Application
{
    public static class EquipmentSaleRules
    {
        // Temporary owner-selected curve. All callers use this single replaceable rule.
        public static GameNumber Quote(int itemLevel)
        {if(itemLevel<1)throw new ArgumentOutOfRangeException(nameof(itemLevel));return GameNumber.FromInt64(itemLevel);}
    }
    public static class EquipmentAffixRules
    {
        public static int Count(ItemRarity rarity)
        {int n=(int)rarity;if(n<1||n>6)throw new ArgumentOutOfRangeException(nameof(rarity));return (n+1)/2;}
    }
    public sealed class ResolveEquipmentCommand:GameCommand
    {
        public string RunId {get;}
        public ulong CandidateId {get;}
        public bool Sell {get;}
        public ResolveEquipmentCommand(string operationId,long revision,string runId,ulong candidateId,bool sell):base(operationId,revision)
        {RunId=runId;CandidateId=candidateId;Sell=sell;}
    }
    public sealed class PendingEquipmentData
    {
        public string RunId {get;}
        public string ContextId {get;}
        public int Count {get;}
        public EquippedItemData Candidate {get;}
        public EquippedItemData Current {get;}
        public GameNumber SaleExp {get;}
        public PendingEquipmentData(string runId,int count,EquippedItemData candidate,EquippedItemData current)
        {
            RunId=runId;Count=count;Candidate=candidate;Current=current;
            SaleExp=candidate==null?GameNumber.Zero:EquipmentSaleRules.Quote(candidate.Level);
            ContextId=runId+"|"+(candidate?.InstanceId??0)+"|"+(current?.InstanceId??0)+"|"+SaleExp;
        }
    }
    public sealed partial class GameSession
    {
        internal static bool HasBuildClock(CombatState combat)
        {
            if(combat.Active)return true;
            foreach(var actor in combat.Actors)if(actor.IsHero&&actor.Life==ActorLifeState.Downed)return true;
            return false;
        }
        // Completed encounters retain actors for saves even after their clocks stop.
        internal static bool RequiresBuildTransition(CombatState combat)
        {
            if(HasBuildClock(combat))return true;
            foreach(var actor in combat.Actors)if(actor.IsHero)return true;
            return false;
        }
        public PendingEquipmentData ReadPendingEquipment(BalanceCatalog balance)
        {
            if(balance==null)throw new ArgumentNullException(nameof(balance));
            var run=_state.Run;
            if(run.PendingEquipment.Count==0)return new PendingEquipmentData(run.RunId,0,null,null);
            var candidate=FindItem(run,run.PendingEquipment[run.PendingEquipment.Count-1]);
            if(candidate==null)throw new InvalidOperationException("Pending candidate is absent.");
            string slot=_catalog.Items[candidate.DefinitionId].Slot;
            run.EquippedItems.TryGetValue(slot,out var equipped);
            var current=FindItem(run,equipped);
            return new PendingEquipmentData(run.RunId,run.PendingEquipment.Count,
                ProjectEquipment(candidate,slot,balance),current==null?null:ProjectEquipment(current,slot,balance));
        }
        private string ResolveEquipment(GameState draft,ResolveEquipmentCommand command,IEquipmentTransitionPolicy transition)
        {
            var run=draft.Run;
            if(run.RunId!=command.RunId)return "StaleRun";
            if(!run.PendingEquipment.Contains(command.CandidateId))return "CandidateAlreadyResolved";
            if(run.PendingEquipment[run.PendingEquipment.Count-1]!=command.CandidateId)return "CandidateNoLongerCurrent";
            if(run.EquippedItems.ContainsValue(command.CandidateId))return "CandidateAlreadyEquipped";
            var candidate=FindItem(run,command.CandidateId);
            if(candidate==null)return "CandidateMissing";
            if(command.Sell)
            {
                run.Exp=run.Exp.Add(EquipmentSaleRules.Quote(candidate.ItemLevel));
                run.Inventory.Remove(candidate);
            }
            else
            {
                if(RequiresBuildTransition(draft.Combat)&&transition==null)return "LiveEquipmentPolicyRequired";
                string slot=_catalog.Items[candidate.DefinitionId].Slot;
                run.EquippedItems.TryGetValue(slot,out var oldId);
                run.EquippedItems[slot]=candidate.InstanceId;
                if(oldId!=0)run.Inventory.Remove(FindItem(run,oldId));
                if(RequiresBuildTransition(draft.Combat))transition.Apply(_state.Copy(),draft,slot);
            }
            run.PendingEquipment.Remove(command.CandidateId);
            return null;
        }
    }
}
