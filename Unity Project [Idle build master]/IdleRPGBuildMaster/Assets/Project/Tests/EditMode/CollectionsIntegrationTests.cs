using System;
using System.Collections.Generic;
using System.Linq;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEditor;

namespace IBM.Tests.EditMode
{
    public sealed partial class CollectionsIntegrationTests
    {
        ContentCatalog content;
        BalanceCatalog balance;
        VersionStamp versions;
        CE12Fixture production;
        [SetUp] public void Setup()
        {
            production=new CE12Fixture();
            content=production.Catalog;balance=production.Balance;versions=production.Versions;
        }
        static void Set(object target,string property,object value)=>target.GetType().GetProperty(property).SetValue(target,value);
        GameState State(string stage="location-01.stage-08")
        {
            var account=new AccountState("collections-integration");account.DiscoveredStages.Add(content.StartingStageId);
            Set(account,"ResetUnlocked",true);
            Set(account,"ResetTuning",production.Binding.ResetTuning);Set(account,"ResetTuningHash",production.Binding.ResetTuning.Hash);
            return new GameState(account,new RunState("collections-run",new ContentId(stage)),new CombatState(),versions,SessionRandomState.Create(55),new OfflineAccountingState());
        }
        static CollectionData Row(GameSession s,string id)=>s.ReadCollections().Rows.Single(r=>r.Definition.Id==id);
        byte[] Encode(GameSession s)=>production.Binding.Codec.Encode(s.CaptureAtSafePoint(),content);
        GameSession Reload(GameSession s)=>new GameSession(production.Binding.Codec.Decode(Encode(s),content,versions),content);
        CommandResult Claim(GameSession s,string id,int tier)=>s.Execute(new ClaimCollectionCommand(Guid.NewGuid().ToString("N"),s.ReadView().Revision,id,tier),purchaseBalance:balance,primaryStatTransition:Transition());
        CombatBuildTransition Transition()=>new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(content,balance),new RelativeCombatClockAdjustment(balance,0,1));
        static ItemInstanceState Named()=>new ItemInstanceState{DefinitionId=new ContentId("hobgoblin-bulwark"),ItemLevel=8};
        static ItemInstanceState Ordinary()=>new ItemInstanceState{DefinitionId=new ContentId("procedural-head"),ItemLevel=8,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{new ContentId("affix.vitality")}};
        sealed class Rewards:IEncounterRewardPolicy
        {
            readonly ItemInstanceState[] items;
            public Rewards(params ItemInstanceState[] items){this.items=items;}
            public EncounterRewardPlan Resolve(EncounterDefinition e,GameState snapshot,IRandomStream rng)=>new EncounterRewardPlan(
                GameNumber.FromInt64(100).Multiply(CollectionRules.FactorNumber(snapshot.Account,CollectionBonus.Exp)),items.Select(x=>x.Copy()).ToArray());
        }
        sealed class ZeroExpRewards:IEncounterRewardPolicy
        {
            readonly ItemInstanceState[] items;
            public ZeroExpRewards(params ItemInstanceState[] items){this.items=items;}
            public EncounterRewardPlan Resolve(EncounterDefinition e,GameState snapshot,IRandomStream rng)=>
                new EncounterRewardPlan(GameNumber.Zero,items.Select(item=>item.Copy()).ToArray());
        }
        GameSession Cleared(GameState state,bool complete=true)
        {
            var stage=content.Stages[state.Run.SelectedStageId];
            if(complete&&!stage.IsBossStage&&!state.Run.CompletedStages.Contains(stage.Id))
            {state.Run.CompletedStages.Add(stage.Id);state.Run.CompletedStageOrder.Add(stage.Id);state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters;}
            // Real prepared actors provide positive reconstructed MaxHP, clocks and allocator.
            // Only the controlled outcome is synthetic: all enemies are already defeated.
            var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            foreach(var actor in combat.Actors.Where(a=>!a.IsHero))
            {actor.Life=ActorLifeState.Dead;actor.Hp=GameNumber.Zero;actor.RegenAnchorHp=GameNumber.Zero;}
            Set(combat,"Active",false);
            return new GameSession(new GameState(state.Account,state.Run,combat,versions,state.Random,state.Offline),content);
        }
        static void AssertCounters(GameSession s,long farm,long guard,long boss,long items,long named)
        {
            Assert.That(new[]{"C001","C002","C003","C004","C005"}.Select(id=>Row(s,id).Counter),Is.EqualTo(new[]{farm,guard,boss,items,named}));
        }
        [Test] public void OnlineAwardCountsClearAndBothInstancesBeforeAnyEquipmentDecision()
        {
            var s=Cleared(State());var rewards=new Rewards(Ordinary(),Named());var result=s.ResolveEncounterClear(rewards);
            Assert.That(result.Applied,Is.True);Assert.That(result.ItemsGranted.Count,Is.EqualTo(2));AssertCounters(s,1,1,0,2,1);
            Assert.That(s.ReadPendingEquipment(balance).Count,Is.EqualTo(2));Assert.That(Row(s,"C005").HasCopy,Is.True);
            Assert.That(s.ReadCollections().Vitality,Is.EqualTo(1),"Discovery is not an automatic claim");
            Assert.That(s.ResolveEncounterClear(rewards).Applied,Is.False);AssertCounters(Reload(s),1,1,0,2,1);
            s=Reload(s);var before=s.CaptureAtSafePoint().Account.CollectionCounters.ToArray();
            // Reading either panel is read-only, and both decisions consume an already credited instance.
            s.ReadEquipmentScreen(balance);s.ReadPendingEquipment(balance);s.ReadCollections();
            var q=s.ReadPendingEquipment(balance);
            Assert.That(s.Execute(new ResolveEquipmentCommand("equip",s.ReadView().Revision,q.RunId,q.Candidate.InstanceId,false),Transition()).Status,Is.EqualTo(CommandStatus.Applied));
            q=s.ReadPendingEquipment(balance);
            Assert.That(s.Execute(new ResolveEquipmentCommand("sale",s.ReadView().Revision,q.RunId,q.Candidate.InstanceId,true),Transition()).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.CaptureAtSafePoint().Account.CollectionCounters,Is.EqualTo(before));Assert.That(s.ReadPendingEquipment(balance).Count,Is.Zero);
            AssertCounters(Reload(s),1,1,0,2,1);
        }
        [Test] public void RepeatNamedCopiesCountAsFindsButDiscoveryStaysOne()
        {
            var s=Cleared(State());s.Execute(new SetAutoPushCommand("farm",s.ReadView().Revision,false));s.ResolveEncounterClear(new Rewards(Named(),Named()));AssertCounters(s,1,1,0,2,1);
            s=Cleared(s.CaptureAtSafePoint());s.ResolveEncounterClear(new Rewards(Named()));AssertCounters(s,2,2,0,3,1);
        }
        [Test] public void ProductionSeededLootMatchesCreditedInstancesAndQueueExactly()
        {
            var policy=new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance));var s=new GameSession(State("location-01.stage-01"),content);int items=0,named=0;
            s.Execute(new SetAutoPushCommand("farm",s.ReadView().Revision,false));
            for(int i=0;i<256;i++)
            {
                s=Cleared(s.CaptureAtSafePoint());var result=s.ResolveEncounterClear(policy);items+=result.ItemsGranted.Count;named+=result.ItemsGranted.Count(x=>x.DefinitionId.Value=="hobgoblin-bulwark");
            }
            Assert.That(items,Is.GreaterThan(0));Assert.That(named,Is.GreaterThan(0),"Seeded authored drops must exercise the unique discovery path");
            AssertCounters(s,256,0,0,items,1);Assert.That(s.ReadPendingEquipment(balance).Count,Is.EqualTo(items));Assert.That(Row(s,"C005").HasCopy,Is.True);
            AssertCounters(Reload(s),256,0,0,items,1);
        }
        [TestCase("location-01.stage-01",1,0,0)]
        [TestCase("location-01.stage-08",1,1,0)]
        [TestCase("location-01.boss",0,0,1)]
        public void CreditUsesRewardedBattleNotEnemyOrStageCount(string stage,int farm,int guard,int boss)
        {
            var s=Cleared(State(stage),false);s.ResolveEncounterClear(new Rewards());AssertCounters(s,farm,guard,boss,0,0);
        }
        [Test] public void BossReloadAndSameRunReentryCannotRepeatRewardButNextRunCan()
        {
            var s=Cleared(State("location-01.boss"),false);s.ResolveEncounterClear(new Rewards());
            s=Reload(s);Assert.That(s.ResolveEncounterClear(new Rewards()).Applied,Is.False);AssertCounters(s,0,0,1,0,0);
            // Boss1 now advances AUTO into Location2; explicitly reconstruct the already-paid Boss1 reentry.
            var reentry=s.CaptureAtSafePoint();Assert.That(reentry.Run.CompletedStages.Contains(new ContentId("location-01.boss")),Is.True);
            Set(reentry.Run,"SelectedStageId",new ContentId("location-01.boss"));
            var retry=Cleared(reentry,false);var unchanged=Encode(retry);
            Assert.Throws<InvalidOperationException>(()=>retry.ResolveEncounterClear(new Rewards()));
            Assert.That(Encode(retry),Is.EqualTo(unchanged));AssertCounters(retry,0,0,1,0,0);
            Assert.That(s.Execute(new StartNewRunCommand("new-run",s.ReadView().Revision,"next-run",77,DateTime.UtcNow)).Status,Is.EqualTo(CommandStatus.Applied));
            var state=s.CaptureAtSafePoint();Set(state.Run,"SelectedStageId",new ContentId("location-01.boss"));
            s=Cleared(state,false);s.ResolveEncounterClear(new Rewards());AssertCounters(s,0,0,2,0,0);Assert.That(s.CollectionResetMultiplier,Is.EqualTo(1));
        }
        [Test] public void OfflineSettlementFreezesPayoutCreditsActualInstancesAndCannotReplayAfterReload()
        {
            var state=State();var stage=content.Stages[state.Run.SelectedStageId];state.Run.CompletedStages.Add(stage.Id);state.Run.CompletedStageOrder.Add(stage.Id);state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters;
            state.Account.CollectionCounters[new ContentId("C001")]=9;state.Account.CollectionClaims[new ContentId("C001")]=0;
            var s=new GameSession(state,content);var departure=new DateTime(2026,10,29,0,0,0,DateTimeKind.Utc);s.MarkOfflineDeparture(departure);
            s=Reload(s);var result=s.SettleOfflineReturn(departure.AddHours(1),balance,new Rewards(Ordinary(),Named()));
            Assert.That(result.VirtualClears,Is.GreaterThan(10));Assert.That(result.ItemsGranted,Is.EqualTo(result.VirtualClears*2));
            Assert.That(result.ExpGranted,Is.EqualTo(GameNumber.FromInt64(100*result.VirtualClears)));
            AssertCounters(s,9,0,0,0,0);
            Assert.That(s.ReadPendingEquipment(balance).Count,Is.Zero);
            s=Reload(s);var bytes=Encode(s);Assert.That(s.SettleOfflineReturn(departure.AddHours(1),balance,new Rewards(Named())).Applied,Is.False);Assert.That(Encode(s),Is.EqualTo(bytes));
            var offer=s.ReadAdvertisements().Offer;
            var claim=new ClaimOfflineRewardCommand("offline-claim",s.ReadView().Revision,offer.Sequence);
            Assert.That(s.Execute(claim).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.Execute(claim).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            AssertCounters(s,9+result.VirtualClears,result.VirtualClears,0,result.ItemsGranted,1);
            Assert.That(s.ReadPendingEquipment(balance).Count,Is.EqualTo(result.ItemsGranted));
            Assert.That(Claim(s,"C001",1).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(new Rewards().Resolve(content.Encounters[stage.EncounterIds.Last()],s.CaptureAtSafePoint(),new Pcg32(1,2)).ExpGranted,Is.EqualTo(GameNumber.FromInt64(101)));
        }
        [Test] public void UnclaimedOfflinePeriodsAccumulateAndSurviveReload()
        {
            var state=State();
            var stage=content.Stages[state.Run.SelectedStageId];
            state.Run.CompletedStages.Add(stage.Id);
            state.Run.CompletedStageOrder.Add(stage.Id);
            state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters;
            var session=new GameSession(state,content);
            var start=new DateTime(2026,10,29,0,0,0,DateTimeKind.Utc);
            session.MarkOfflineDeparture(start);
            var first=session.SettleOfflineReturn(start.AddHours(1),balance,new Rewards());
            var firstOffer=session.ReadAdvertisements().Offer;
            Assert.That(firstOffer,Is.Not.Null);
            Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.Zero));
            session=Reload(session);
            session.MarkOfflineDeparture(start.AddHours(1));
            var second=session.SettleOfflineReturn(start.AddHours(2),balance,new Rewards());
            session=Reload(session);
            var combined=session.ReadAdvertisements().Offer;
            Assert.That(combined.Exp,Is.EqualTo(first.ExpGranted.Add(second.ExpGranted)));
            Assert.That(combined.EligibleSeconds,Is.EqualTo(7200m));
            Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.Zero));
            Assert.That(session.Execute(new ClaimOfflineRewardCommand("claim-two-periods",session.ReadView().Revision,combined.Sequence)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(combined.Exp));
            Assert.That(session.ReadAdvertisements().Offer,Is.Null);
        }
        [Test] public void PendingCapKeepsFractionalSecondsAcrossReturns()
        {
            var state=State();
            var stage=content.Stages[state.Run.SelectedStageId];
            state.Run.CompletedStages.Add(stage.Id);
            state.Run.CompletedStageOrder.Add(stage.Id);
            state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters;
            var session=new GameSession(state,content);
            var start=new DateTime(2026,10,29,0,0,0,DateTimeKind.Utc);
            var secondStart=start.AddHours(1).AddMilliseconds(500);
            session.MarkOfflineDeparture(start);
            var first=session.SettleOfflineReturn(secondStart,balance,new Rewards());
            session=Reload(session);
            Assert.That(session.ReadAdvertisements().Offer.EligibleSeconds,Is.EqualTo(3600.5m));
            session.MarkOfflineDeparture(secondStart);
            var second=session.SettleOfflineReturn(start.AddHours(4),balance,new Rewards());
            var fullOffer=session.ReadAdvertisements().Offer;
            Assert.That(fullOffer.EligibleSeconds,Is.EqualTo(10800m));
            Assert.That(first.VirtualClears+second.VirtualClears,Is.EqualTo(90));
            session.MarkOfflineDeparture(start.AddHours(4));
            var empty=session.SettleOfflineReturn(start.AddHours(5),balance,new Rewards());
            Assert.That(empty.VirtualClears,Is.Zero);
            Assert.That(session.ReadAdvertisements().Offer.SettlementId,Is.EqualTo(fullOffer.SettlementId));
            Assert.That(session.ReadAdvertisements().Offer.Exp,Is.EqualTo(fullOffer.Exp));
        }
        [Test] public void ZeroExpItemPeriodPreservesPendingExpAndCreditsCollectionsAtClaim()
        {
            var state=State();
            var stage=content.Stages[state.Run.SelectedStageId];
            state.Run.CompletedStages.Add(stage.Id);
            state.Run.CompletedStageOrder.Add(stage.Id);
            state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters;
            var session=new GameSession(state,content);
            var start=new DateTime(2026,10,29,0,0,0,DateTimeKind.Utc);
            session.MarkOfflineDeparture(start);
            var first=session.SettleOfflineReturn(start.AddHours(1),balance,new Rewards());
            session.MarkOfflineDeparture(start.AddHours(1));
            var second=session.SettleOfflineReturn(start.AddHours(2),balance,new ZeroExpRewards(Named()));
            session=Reload(session);
            var offer=session.ReadAdvertisements().Offer;
            Assert.That(offer.Exp,Is.EqualTo(first.ExpGranted));
            Assert.That(second.ExpGranted,Is.EqualTo(GameNumber.Zero));
            Assert.That(offer.Batches.Sum(batch=>batch.Clears),Is.EqualTo(first.VirtualClears+second.VirtualClears));
            Assert.That(offer.Batches.Sum(batch=>batch.Items.Count),Is.EqualTo(second.ItemsGranted));
            Assert.That(session.ReadPendingEquipment(balance).Count,Is.Zero);
            Assert.That(session.Execute(new ClaimOfflineRewardCommand("zero-exp-claim",session.ReadView().Revision,offer.Sequence)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(first.ExpGranted));
            Assert.That(session.ReadPendingEquipment(balance).Count,Is.EqualTo(second.ItemsGranted));
            Assert.That(Row(session,"C001").Counter,Is.EqualTo(first.VirtualClears+second.VirtualClears));
        }
        [Test] public void ZeroExpClearStillWaitsToCreditCollection()
        {
            var state=State();
            var stage=content.Stages[state.Run.SelectedStageId];
            state.Run.CompletedStages.Add(stage.Id);
            state.Run.CompletedStageOrder.Add(stage.Id);
            state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters;
            var session=new GameSession(state,content);
            var start=new DateTime(2026,10,29,0,0,0,DateTimeKind.Utc);
            session.MarkOfflineDeparture(start);
            var settlement=session.SettleOfflineReturn(start.AddHours(1),balance,new ZeroExpRewards());
            session=Reload(session);
            var offer=session.ReadAdvertisements().Offer;
            Assert.That(offer.Exp,Is.EqualTo(GameNumber.Zero));
            Assert.That(settlement.VirtualClears,Is.GreaterThan(0));
            Assert.That(Row(session,"C001").Counter,Is.Zero);
            Assert.That(session.Execute(new ClaimOfflineRewardCommand("zero-clear",session.ReadView().Revision,offer.Sequence)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(Row(session,"C001").Counter,Is.EqualTo(settlement.VirtualClears));
        }
        [Test] public void PendingAdSettlementPaysOldReceiptAndKeepsNewPeriod()
        {
            var state=State();
            var stage=content.Stages[state.Run.SelectedStageId];
            state.Run.CompletedStages.Add(stage.Id);
            state.Run.CompletedStageOrder.Add(stage.Id);
            state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters;
            var session=new GameSession(state,content);
            var start=new DateTime(2026,10,29,0,0,0,DateTimeKind.Utc);
            session.MarkOfflineDeparture(start);
            var first=session.SettleOfflineReturn(start.AddHours(1),balance,new Rewards());
            var oldOffer=session.ReadAdvertisements().Offer;
            Assert.That(session.Execute(new StartAdvertisementCommand("start-ad",session.ReadView().Revision,state.Account.ProfileId,state.Run.RunId,oldOffer.SettlementId,0)).Status,Is.EqualTo(CommandStatus.Applied));
            session.MarkOfflineDeparture(start.AddHours(1));
            var second=session.SettleOfflineReturn(start.AddHours(2),balance,new Rewards());
            session=Reload(session);
            var attempt=session.ReadAdvertisements().Attempt;
            Assert.That(session.Execute(new AdvertisementCommand("verified",session.ReadView().Revision,attempt.Id,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(first.ExpGranted.Add(first.ExpGranted)));
            var remaining=session.ReadAdvertisements().Offer;
            Assert.That(remaining.Exp,Is.EqualTo(second.ExpGranted));
            Assert.That(remaining.Batches.Sum(batch=>batch.Clears),Is.EqualTo(second.VirtualClears));
            Assert.That(session.Execute(new ClaimOfflineRewardCommand("new-claim",session.ReadView().Revision,remaining.Sequence)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(first.ExpGranted.Add(first.ExpGranted).Add(second.ExpGranted)));
        }
        [Test] public void RejectedRewardTransactionCannotCreditCollectionsOrQueue()
        {
            var s=Cleared(State());var bytes=Encode(s);var invalid=Named();invalid.InstanceId=77;
            Assert.Throws<InvalidOperationException>(()=>s.ResolveEncounterClear(new Rewards(Named(),invalid)));Assert.That(Encode(s),Is.EqualTo(bytes));
            var state=s.CaptureAtSafePoint();state.Run.CompletedStages.Add(state.Run.SelectedStageId);s=new GameSession(state,content);
            var now=new DateTime(2026,10,29,0,0,0,DateTimeKind.Utc);s.MarkOfflineDeparture(now);bytes=Encode(s);
            Assert.Throws<InvalidOperationException>(()=>s.SettleOfflineReturn(now.AddHours(1),balance,new Rewards(Named(),invalid)));Assert.That(Encode(s),Is.EqualTo(bytes));
        }
        [Test] public void ManualClaimsOrderReplayAndExactMultipliersSurviveCodec()
        {
            var state=State();state.Account.CollectionCounters[new ContentId("C001")]=1000;state.Account.CollectionCounters[new ContentId("C002")]=100;state.Account.CollectionCounters[new ContentId("C003")]=3;state.Account.CollectionCounters[new ContentId("C004")]=100;state.Account.CollectionCounters[new ContentId("C005")]=1;
            var s=new GameSession(state,content);Assert.That(s.ReadCollections().Available,Is.EqualTo(11));Assert.That(s.ReadCollections().Exp,Is.EqualTo(1));
            Assert.That(Claim(s,"C001",2).Status,Is.EqualTo(CommandStatus.Rejected));
            var single=new ClaimCollectionCommand("single",s.ReadView().Revision,"C001",1);Assert.That(s.Execute(single).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(s.Execute(single).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(Claim(s,"C001",1).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(Row(s,"C001").Claimed,Is.EqualTo(1));
            var all=new ClaimCollectionCommand("all",s.ReadView().Revision);Assert.That(s.Execute(all).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(s.Execute(all).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(s.Execute(new ClaimCollectionCommand("empty",s.ReadView().Revision)).Reason,Is.EqualTo("NoCollectionRewards"));
            s=Reload(s);Assert.That(s.ReadCollections().Available,Is.Zero);Assert.That(s.ReadCollections().Completed,Is.EqualTo(1));
            Assert.That(s.ReadCollections().Exp,Is.EqualTo(Math.Pow(1.01,9)).Within(1e-12));Assert.That(s.ReadCollections().Vitality,Is.EqualTo(Math.Pow(1.01,3)*1.1).Within(1e-12));
            Assert.That(s.CollectionResetMultiplier,Is.EqualTo(Math.Pow(1.02,3)).Within(1e-12));Assert.That(s.PortableEquipUnlocked,Is.True);
            Assert.That(Claim(s,"C005",1).Status,Is.EqualTo(CommandStatus.Rejected));
        }
        [Test] public void EveryTierHasOneRewardAndGuardUnlockDoesNotGrantVitality()
        {
            foreach(var definition in CollectionRules.All){Assert.That(definition.Rewards.Count,Is.EqualTo(definition.Thresholds.Count));Assert.That(definition.Rewards.All(r=>r!=null),Is.True);}
            var state=State();state.Account.CollectionCounters[new ContentId("C002")]=100;state.Account.CollectionClaims[new ContentId("C002")]=2;
            var session=new GameSession(state,content);double before=session.ReadCollections().Vitality;
            Assert.That(CollectionRules.Find("C002").Rewards[2].Bonus,Is.EqualTo(CollectionBonus.PortableEquip));
            Assert.That(Claim(session,"C002",3).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.PortableEquipUnlocked,Is.True);Assert.That(session.ReadCollections().Vitality,Is.EqualTo(before));
            Assert.That(CollectionRules.FactorNumber(session.CaptureAtSafePoint().Account,CollectionBonus.Vitality),Is.EqualTo(GameNumber.Create(1030301,-6)));
            var dto=GameSnapshotDto.FromState(session.CaptureAtSafePoint(),content.MechanicalHash);dto.collectionRulesVersion=1;
            Assert.Throws<IncompatibleSaveException>(()=>dto.ToState(content,versions));dto.collectionRulesVersion=CollectionRules.Version;
            var restored=new GameSession(dto.ToState(content,versions),content);
            Assert.That(restored.PortableEquipUnlocked,Is.True);Assert.That(Row(restored,"C002").Claimed,Is.EqualTo(3));Assert.That(restored.ReadCollections().Vitality,Is.EqualTo(before));
            Assert.That(Claim(restored,"C002",3).Status,Is.EqualTo(CommandStatus.Rejected));
            Assert.That(GameSnapshotDto.FromState(restored.CaptureAtSafePoint(),content.MechanicalHash).collectionRulesVersion,Is.EqualTo(CollectionRules.Version));
            Assert.Throws<ArgumentException>(()=>new CollectionTierReward(CollectionBonus.PortableEquip,1.01,GameNumber.Create(101,-2)));
        }
        [Test] public void LiveVitClaimRebasesCombatAndProductionExpUsesOnlyClaimedFactors()
        {
            var state=State();state.Account.CollectionCounters[new ContentId("C005")]=1;state.Account.CollectionCounters[new ContentId("C001")]=10;
            var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;var old= combat.Actors.Single(a=>a.IsHero);old.Hp=old.MaxHp.Divide(GameNumber.FromInt64(2));var hp=old.MaxHp;
            var s=new GameSession(new GameState(state.Account,state.Run,combat,versions,state.Random,state.Offline),content);
            var vitality=s.ReadHeroScreen(balance,1).PrimaryParameters[(int)PrimaryStatKind.Vitality].Value;
            Assert.That(Claim(s,"C005",1).Status,Is.EqualTo(CommandStatus.Applied));var hero=s.CaptureAtSafePoint().Combat.Actors.Single(a=>a.IsHero);
            Assert.That(hero.MaxHp.CompareTo(hp),Is.GreaterThan(0));Assert.That(hero.MaxHp,Is.EqualTo(new CatalogHeroStatSnapshotProvider(content,balance).Resolve(s.CaptureAtSafePoint()).MaxHp));
            Assert.That(s.ReadHeroScreen(balance,1).PrimaryParameters[(int)PrimaryStatKind.Vitality].Value,Is.EqualTo(vitality.Multiply(GameNumber.Create(11,-1))));
            Assert.That(hero.Hp,Is.EqualTo(hp.Divide(GameNumber.FromInt64(2))));
            var policy=new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance));var e=content.Encounters[content.Stages[content.StartingStageId].EncounterIds[0]];
            Assert.That(policy.Resolve(e,s.CaptureAtSafePoint(),new Pcg32(1,2)).ExpGranted,Is.EqualTo(e.ExpBudget));Claim(s,"C001",1);
            Assert.That(policy.Resolve(e,s.CaptureAtSafePoint(),new Pcg32(1,2)).ExpGranted,Is.EqualTo(e.ExpBudget.Multiply(GameNumber.Create(101,-2))));
        }
        [Test] public void ConfirmedResetConsumesPriorClaimsPreservesPendingAndDoesNotRediscoverRetainedGear()
        {
            var state=State();Set(state.Run,"HighestResetDepth",100);Set(state.Account,"ResetPoints",GameNumber.FromInt64(1000));
            state.Account.CollectionCounters[new ContentId("C002")]=100;state.Account.CollectionClaims[new ContentId("C002")]=3;
            state.Account.CollectionCounters[new ContentId("C003")]=3;state.Account.CollectionClaims[new ContentId("C003")]=1;
            state.Account.CollectionCounters[new ContentId("C001")]=100;state.Account.CollectionClaims[new ContentId("C001")]=1;
            // This fixture starts with five already claimed tiers with matching rewards receipts in the current profile.
            state.Account.Rewards.CollectionTiers=5;state.Account.Rewards.PaidCollections=3;state.Account.Rewards.Balance=30;
            state.Account.CollectionCounters[new ContentId("C004")]=2;state.Account.CollectionCounters[new ContentId("C005")]=1;
            var item=Named();item.InstanceId=1;item.SourceLocationId=new ContentId("location-01");state.Run.Inventory.Add(item);state.Run.EquippedItems.Add(content.Items[item.DefinitionId].Slot,1);
            var pending=Ordinary();pending.InstanceId=2;pending.SourceLocationId=new ContentId("location-01");state.Run.Inventory.Add(pending);state.Run.PendingEquipment.Add(2);state.Run.NextItemSequence=3;
            var s=Reload(new GameSession(state,content));Assert.That(ResetRules.Accessible(s.CaptureAtSafePoint().Account,ResetRules.Find("equipment")),Is.True);
            Assert.That(ResetRules.Level(s.CaptureAtSafePoint().Account,"equipment"),Is.Zero,"Collection unlock does not give a free level");
            Assert.That(s.Execute(new PurchaseResetUpgradeCommand("retention",s.ReadView().Revision,s.CaptureAtSafePoint().Run.RunId,"equipment",1,0),purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Applied));
            var purchased=s.CaptureAtSafePoint();purchased.Account.ResetUpgrades[new ContentId("equipment")]=40;purchased.Account.Shop.Carry=1;purchased.Run.CarrySelection.Add(1);s=Reload(new GameSession(purchased,content));
            var data=s.ReadResetPreparation(balance);Assert.That(data.Reward,Is.EqualTo(GameNumber.FromInt64(102)));var counters=s.CaptureAtSafePoint().Account.CollectionCounters.ToArray();var claims=s.CaptureAtSafePoint().Account.CollectionClaims.ToArray();int available=s.ReadCollections().Available;
            var command=new ConfirmResetCommand("confirmed",s.ReadView().Revision,data.RunId,data.ContextId,Array.Empty<ContentId>(),"after-reset",77,DateTime.UtcNow);
            Assert.That(s.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(s.Execute(command,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));s=Reload(s);
            Assert.That(s.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(GameNumber.FromInt64(102)));Assert.That(s.CaptureAtSafePoint().Account.CollectionCounters,Is.EqualTo(counters));Assert.That(s.CaptureAtSafePoint().Account.CollectionClaims,Is.EqualTo(claims));
            Assert.That(s.ReadCollections().Available,Is.EqualTo(available));Assert.That(Row(s,"C005").HasCopy,Is.True);Assert.That(s.ReadPendingEquipment(balance).Count,Is.Zero);Assert.That(s.CaptureAtSafePoint().Run.Inventory.Single().InstanceId,Is.EqualTo(1));
            Assert.That(Claim(s,"C003",1).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(Claim(s,"C003",2).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(Claim(s,"C005",1).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.ReadResetPreparation(balance).Reward,Is.EqualTo(GameNumber.Zero));Assert.That(Reload(s).ReadCollections().Available,Is.EqualTo(1));
        }
        [TestCase("C006","quarry-sigil","location-02.stage-08")]
        [TestCase("C007","scout-charm","location-03.stage-08")]
        [TestCase("C008","warden-heart","location-04.stage-08")]
        public void ExpansionSourcesAreImplementedButRequireTheirOwnDiscoveryBeforeClaim(string collection,string item,string stage)
        {
            var s=Cleared(State());s.ResolveEncounterClear(new Rewards(Named()));
            foreach(string id in new[]{"C006","C007","C008"})
            {
                Assert.That(Row(s,id).SourceImplemented,Is.True);
                Assert.That(Row(s,id).Counter,Is.Zero);Assert.That(Row(s,id).HasCopy,Is.False);
                Assert.That(Row(s,id).Available,Is.Zero);Assert.That(Claim(s,id,1).Status,Is.EqualTo(CommandStatus.Rejected));
            }
            s=Cleared(State(stage));s.ResolveEncounterClear(new Rewards(new ItemInstanceState{DefinitionId=new ContentId(item),ItemLevel=120}));
            Assert.That(Row(s,collection).Counter,Is.EqualTo(1));Assert.That(Row(s,collection).HasCopy,Is.True);
            Assert.That(Row(s,collection).Claimed,Is.Zero);Assert.That(Row(s,collection).Available,Is.EqualTo(1));
            Assert.That(Claim(s,collection,1).Status,Is.EqualTo(CommandStatus.Applied));s=Reload(s);
            Assert.That(Row(s,collection).Complete,Is.True);Assert.That(Row(s,collection).Counter,Is.EqualTo(1));
            Assert.That(Claim(s,collection,1).Status,Is.EqualTo(CommandStatus.Rejected));
        }
        [Test] public void LostNamedCopyKeepsDiscoveryAndCanBeClaimedAfterConfirmedResetAndReload()
        {
            var s=Cleared(State());s.ResolveEncounterClear(new Rewards(Named()));var queue=s.ReadPendingEquipment(balance);
            Assert.That(s.Execute(new ResolveEquipmentCommand("equip-named",s.ReadView().Revision,queue.RunId,queue.Candidate.InstanceId,false),Transition()).Status,Is.EqualTo(CommandStatus.Applied));
            var data=s.ReadResetPreparation(balance);Assert.That(data.Retention,Is.Zero);Assert.That(Row(s,"C005").Available,Is.EqualTo(1));
            Assert.That(s.Execute(new ConfirmResetCommand("lose",s.ReadView().Revision,data.RunId,data.ContextId,Array.Empty<ContentId>(),"no-copy-run",77,DateTime.UtcNow),purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Applied));
            s=Reload(s);Assert.That(s.CaptureAtSafePoint().Run.Inventory,Is.Empty);Assert.That(Row(s,"C005").HasCopy,Is.False);AssertCounters(s,1,1,0,1,1);
            Assert.That(Row(s,"C005").Available,Is.EqualTo(1));Assert.That(Claim(s,"C005",1).Status,Is.EqualTo(CommandStatus.Applied));
            s=Reload(s);Assert.That(s.ReadCollections().Vitality,Is.EqualTo(1.1).Within(1e-12));Assert.That(Row(s,"C005").Complete,Is.True);Assert.That(Claim(s,"C005",1).Status,Is.EqualTo(CommandStatus.Rejected));
        }
        [Test] public void UnfinishedAndLostBattlesDoNotGrantClearOrDiscovery()
        {
            var state=State();var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            var s=new GameSession(new GameState(state.Account,state.Run,combat,versions,state.Random,state.Offline),content);var bytes=Encode(s);
            Assert.Throws<InvalidOperationException>(()=>s.ResolveEncounterClear(new Rewards(Named())));Assert.That(Encode(s),Is.EqualTo(bytes));
            Set(combat,"Active",false);combat.Actors.Single(a=>a.IsHero).Life=ActorLifeState.Dead;
            s=new GameSession(new GameState(state.Account,state.Run,combat,versions,state.Random,state.Offline),content);bytes=Encode(s);
            Assert.Throws<InvalidOperationException>(()=>s.ResolveEncounterClear(new Rewards(Named())));Assert.That(Encode(s),Is.EqualTo(bytes));AssertCounters(s,0,0,0,0,0);
        }
        [Test] public void CompletionRequiresLastClaimAndLifetimeCountersContinuePastFinalThreshold()
        {
            var state=State();state.Account.CollectionCounters[new ContentId("C001")]=100005;var s=Cleared(state);s.ResolveEncounterClear(new Rewards());
            Assert.That(Row(s,"C001").Counter,Is.EqualTo(100006));Assert.That(Row(s,"C001").Earned,Is.EqualTo(5));Assert.That(Row(s,"C001").Complete,Is.False);
            Assert.That(s.Execute(new ClaimCollectionCommand("complete",s.ReadView().Revision),purchaseBalance:balance,primaryStatTransition:Transition()).Status,Is.EqualTo(CommandStatus.Applied));
            s=Reload(s);Assert.That(Row(s,"C001").Complete,Is.True);Assert.That(s.ReadCollections().Exp,Is.EqualTo(Math.Pow(1.01,15)).Within(1e-12));
            s=Cleared(s.CaptureAtSafePoint());s.ResolveEncounterClear(new Rewards());Assert.That(Row(s,"C001").Counter,Is.EqualTo(100007));Assert.That(Row(s,"C001").Available,Is.Zero);
        }
        [Test] public void OfflineAndRequiredChoiceRejectClaimWithoutChangingState()
        {
            var state=ClaimableState();var s=new GameSession(state,content);s.MarkOfflineDeparture(DateTime.UtcNow);var bytes=Encode(s);
            Assert.That(Claim(s,"C001",1).Reason,Is.EqualTo("OfflineSettlementRequired"));Assert.That(Encode(s),Is.EqualTo(bytes));
            var milestone=content.Locations.Values.SelectMany(l=>l.Milestones).First(m=>m.Kind==ProgressMilestoneKind.PowerChoice&&m.FixedOfferOptions.Count>0);
            state.Run.PendingPowerOffer.AddRange(milestone.FixedOfferOptions);Set(state.Run,"ActivePowerOfferMilestoneId",milestone.Id);state.Run.PendingPowerChoiceMilestones.Add(milestone.Id);
            s=new GameSession(state,content);bytes=Encode(s);Assert.That(Claim(s,"C001",1).Reason,Is.EqualTo("PendingPowerChoice"));Assert.That(Encode(s),Is.EqualTo(bytes));
        }
    }
}
