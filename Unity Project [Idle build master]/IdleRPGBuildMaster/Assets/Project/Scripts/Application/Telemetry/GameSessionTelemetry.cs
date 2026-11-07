using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application.Telemetry;
using IBM.Domain;

namespace IBM.Application
{
    public sealed partial class GameSession
    {
        private IGameTelemetryObserver telemetry=NullObserver.Instance;
        private string telemetryGeneration;
        private long telemetryObserverGeneration;
        private int telemetryTransaction;
        private readonly List<Action> telemetryPending=new List<Action>();
        public long TelemetryErrors {get;private set;}
        public void SetTelemetryObserver(IGameTelemetryObserver observer)
        {var next=observer??NullObserver.Instance;if(ReferenceEquals(telemetry,next))return;telemetry=next;telemetryObserverGeneration++;if(!ReferenceEquals(telemetry,NullObserver.Instance)&&telemetryGeneration==null)telemetryGeneration=Guid.NewGuid().ToString("N");}
        public TelemetryFrame ReadTelemetryFrame() => new TelemetryFrame(_state,_catalog,true);
        public string ReadTelemetryBalanceKey()=>_catalog.MechanicalHash+"|"+_state.Account.ResetTuning.Hash+"|"+_state.Account.ShopCatalog.Signature+"|"+CollectionRules.Signature;
        private void PublishTelemetry(GameState before,GameState after,GameFactKind kind,GameCommand command=null,CombatTimelineResult combat=null,IReadOnlyList<ItemInstanceState> items=null,int poolSize=0,IBM.Domain.GameNumber grantedExp=default,IBM.Domain.GameNumber confirmedCost=default)
        {
            if(ReferenceEquals(telemetry,NullObserver.Instance))return;
            var recipient=telemetry;long observerGeneration=telemetryObserverGeneration;
            void Publish()
            {
                if(observerGeneration!=telemetryObserverGeneration||!ReferenceEquals(recipient,telemetry))return;
                try
                {
                    bool full=kind!=GameFactKind.CombatStep;
                    bool returnsFromEndless=EndlessContent.IsStage(before.Run.SelectedStageId)&&!EndlessContent.IsStage(after.Run.SelectedStageId);
                    bool checkpoint=returnsFromEndless||kind==GameFactKind.EncounterStart||before.Run.RunId!=after.Run.RunId||kind==GameFactKind.EncounterClear&&_catalog.Stages[before.Run.SelectedStageId].IsBossStage;
                    var cost=confirmedCost;
                    var enemyHp=IBM.Domain.GameNumber.Zero;foreach(var a in before.Combat.Actors)if(!a.IsHero)enemyHp=enemyHp.Add(a.Hp);
                    var observedItems=items;
                    var expAward=grantedExp;
                    long skipped=0;
                    var nextLocation=_catalog.Stages[after.Run.SelectedStageId].LocationId;
                    bool firstLocation=_catalog.Stages[before.Run.SelectedStageId].LocationId!=nextLocation&&!_catalog.Locations[nextLocation].StageIds.Any(before.Account.DiscoveredStages.Contains);
                    if(kind==GameFactKind.EncounterClear&&!before.Run.CompletedStages.Contains(before.Run.SelectedStageId))
                    {
                        var stage=_catalog.Stages[before.Run.SelectedStageId];before.Run.StageRequiredClears.TryGetValue(stage.Id,out long prior);
                        int required=StageTraversal.Required(before.Run,stage,before.Account);
                        if(!stage.IsBossStage)skipped=Math.Max(0,StageTraversal.SourceIndex(stage,required,prior)-(prior==0?-1:StageTraversal.SourceIndex(stage,required,prior-1))-1);
                    }
                    if(after.Account.Advertisements.PaidSettlementSequence>before.Account.Advertisements.PaidSettlementSequence)
                    {
                        var offer=command is AdvertisementCommand?before.Account.Advertisements.Attempt?.Reward:before.Account.Advertisements.Offer;
                        if(offer!=null)
                        {
                            bool doubled=command is AdvertisementCommand||command is StartAdvertisementCommand;
                            expAward=doubled?offer.Exp.Add(offer.Exp):offer.Exp;
                            var received=new List<ItemInstanceState>();ulong sequence=before.Run.NextItemSequence;
                            foreach(var rewardBatch in offer.Batches)foreach(var template in rewardBatch.Items)
                            {var item=template.Copy();item.InstanceId=sequence++;item.SourceLocationId=_catalog.Stages[rewardBatch.StageId].LocationId;received.Add(item);}
                            observedItems=received;
                        }
                    }
                    string operation=command?.OperationId??after.Run.RunId+":"+kind+":"+after.Revision+":"+after.Combat.Time.Microseconds;
                    if(kind==GameFactKind.CombatStep)operation+="/"+telemetryGeneration+"/"+combat.PresentationSequence;
                    var batch=new GameFactBatch(kind,operation,
                        new TelemetryFrame(before,_catalog,full,checkpoint),new TelemetryFrame(after,_catalog,full,checkpoint),command,
                        combat==null?default:new CombatCounters(combat,enemyHp),after.Account.LastReset,
                        after.Account.UnlockedPowers.Except(before.Account.UnlockedPowers).Select(x=>x.Value),before.Account.Advertisements,after.Account.Advertisements,observedItems,cost,poolSize,expAward,
                        observedItems?.Where(item=>after.Run.Inventory.Exists(x=>x.InstanceId==item.InstanceId)).Select(item=>item.InstanceId),skipped,
                        kind==GameFactKind.OfflineOffer||command is AdvertisementCommand||command is StartAdvertisementCommand||command is ClaimOfflineRewardCommand||before.Run.RunId!=after.Run.RunId,firstLocation);
                    recipient.OnCommitted(in batch);
                }
                catch(Exception) { TelemetryErrors++; }
            }
            if(telemetryTransaction>0)telemetryPending.Add(Publish);else Publish();
        }
        private int BeginTelemetryTransaction(){telemetryTransaction++;return telemetryPending.Count;}
        private void EndTelemetryTransaction(int marker,bool commit)
        {
            if(!commit)telemetryPending.RemoveRange(marker,telemetryPending.Count-marker);
            telemetryTransaction--;
            if(telemetryTransaction!=0||!commit)return;
            var work=telemetryPending.ToArray();telemetryPending.Clear();foreach(var publish in work)publish();
        }
    }
}
