using System;
using IBM.Domain;

namespace IBM.Application
{
    public static class EquipmentSaleRules
    {
        public static GameNumber Quote(ItemInstanceState item)
        {
            if (item == null) throw new ArgumentNullException(nameof(item));
            var value = item.SaleExp ?? Quote(item.ItemLevel);
            if (value.CompareTo(GameNumber.Zero) < 0) throw new InvalidOperationException("Negative item sale EXP.");
            return value;
        }
        // Legacy synthetic items without drop provenance retain their old quote.
        // All production reward drops receive a durable per-enemy SaleExp.
        public static GameNumber Quote(int itemLevel)
        {if(itemLevel<1)throw new ArgumentOutOfRangeException(nameof(itemLevel));return GameNumber.FromInt64(itemLevel);}
    }
    public static class EquipmentAffixRules
    {
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ContentCatalog,ProceduralGearGenerator> affixResolvers=new System.Runtime.CompilerServices.ConditionalWeakTable<ContentCatalog,ProceduralGearGenerator>();
        internal static ProceduralGearGenerator AffixResolver(ContentCatalog catalog)=>affixResolvers.GetValue(catalog,c=>new ProceduralGearGenerator(c,c.Balance));
        // Scale the bonus, not the neutral 1 in a percentage modifier. Named effects never enter here.
        public static GameNumber Factor(int level)=>GameNumber.One.Add(GameNumber.Create(level,-1));
        public static StatModifier Amplify(StatModifier modifier,AccountState account)
        {
            var factor=Factor(ResetRules.Level(account,"item-stats"));
            var origin=modifier.Kind==StatModifierKind.Multiplier?GameNumber.One:GameNumber.Zero;
            return new StatModifier(modifier.Target,modifier.Kind,
                origin.Add(modifier.Amount.Subtract(origin).Multiply(factor)),modifier.Source);
        }
        public static GameNumber ExpFactor(RunState run,ContentCatalog catalog,AccountState account)
        {
            if(run.EquippedItems.Count==0)return GameNumber.One;
            var bonus=GameNumber.Zero;var gear=AffixResolver(catalog);
            foreach(var equipped in run.EquippedItems.Values){var item=run.Inventory.Find(i=>i.InstanceId==equipped);if(item==null||!item.Procedural)continue;
                foreach(var id in item.AffixIds){var affix=Amplify(gear.ResolveAffix(id,item.ItemLevel),account);if(affix.Target==CombatStat.ExperienceMultiplier)bonus=bonus.Add(affix.Amount.Subtract(GameNumber.One));}}
            return GameNumber.One.Add(bonus);
        }
        public static int Count(ItemRarity rarity)
        {int n=(int)rarity;if(n<1||n>6)throw new ArgumentOutOfRangeException(nameof(rarity));return (n+1)/2;}
    }
    public static class EquipmentRarityRules
    {
        public const double UniqueBaseChance=.05;
        public static double BaseChance(ItemRarity color)
        {
            switch(color){case ItemRarity.Godlike:return .01;case ItemRarity.Legendary:return .05;
                case ItemRarity.Epic:return .10;case ItemRarity.Rare:return .20;case ItemRarity.Uncommon:return .30;
                default:throw new ArgumentOutOfRangeException(nameof(color));}
        }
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
            SaleExp=candidate==null?GameNumber.Zero:candidate.SaleExp;
            ContextId=runId+"|"+(candidate?.InstanceId??0)+"|"+(current?.InstanceId??0)+"|"+SaleExp;
        }
    }
    public sealed partial class GameSession
    {
        // Transient UI context, deliberately excluded from saves and gameplay revisions.
        // Only the displayed queue head can be pinned; incoming loot never replaces it.
        string equipmentInspectionRun;
        ulong equipmentInspectionCandidate;
        public void SetEquipmentInspection(string runId,ulong candidateId)
        {
            bool valid=candidateId!=0&&runId==_state.Run.RunId&&_state.Run.PendingEquipment.Count>0&&
                _state.Run.PendingEquipment[0]==candidateId;
            equipmentInspectionRun=valid?runId:null;
            equipmentInspectionCandidate=valid?candidateId:0;
        }
        void EnqueueEquipment(GameState draft,ItemInstanceState item)
        {
            var queue=draft.Run.PendingEquipment;
            int firstWaiting=equipmentInspectionRun==draft.Run.RunId&&queue.Count>0&&
                queue[0]==equipmentInspectionCandidate?1:0;
            var next=firstWaiting<queue.Count?FindItem(draft.Run,queue[firstWaiting]):null;
            // One insertion, no repeated sorting. Equal levels retain arrival order.
            if(next==null||item.ItemLevel>next.ItemLevel)queue.Insert(firstWaiting,item.InstanceId);
            else queue.Add(item.InstanceId);
        }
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
        private static bool RequiresExpBuildTransition(GameState state) =>
            RequiresBuildTransition(state.Combat) && state.Run.OwnedPowers.Contains(new ContentId("N53"));

        public PendingEquipmentData ReadPendingEquipment(BalanceCatalog balance)
        {
            if(balance==null)throw new ArgumentNullException(nameof(balance));
            var run=_state.Run;
            if(run.PendingEquipment.Count==0)return new PendingEquipmentData(run.RunId,0,null,null);
            var candidate=FindItem(run,run.PendingEquipment[0]);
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
            if(run.PendingEquipment[0]!=command.CandidateId)return "CandidateNoLongerCurrent";
            if(run.EquippedItems.ContainsValue(command.CandidateId))return "CandidateAlreadyEquipped";
            var candidate=FindItem(run,command.CandidateId);
            if(candidate==null)return "CandidateMissing";
            if(command.Sell)
            {
                bool live = RequiresExpBuildTransition(draft);
                if(live&&transition==null)return "LiveEquipmentPolicyRequired";
                run.Exp=run.Exp.Add(EquipmentSaleRules.Quote(candidate));
                run.Inventory.Remove(candidate);
                if(live)transition.Apply(_state.Copy(),draft,"equipment.sale");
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
