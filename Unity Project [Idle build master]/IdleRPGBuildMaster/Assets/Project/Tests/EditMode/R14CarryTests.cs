using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Authoring;
using NUnit.Framework;
using UnityEngine;
namespace IBM.Tests.EditMode
{
    public sealed class R14CarryTests
    {
        BalanceCatalog balance;ContentCatalog content;
        [SetUp]public void Setup(){balance=R10Fixture.Balance();content=R10Fixture.Content(balance);}
        GameState State(int capacity=0,bool temporary=false,bool unlock=true,int level=0)
        {
            var s=R10Fixture.State(content,GameNumber.FromInt64(100));R10Fixture.Set(s.Account,"ResetUnlocked",true);R10Fixture.Set(s.Run,"HighestResetDepth",50);R10Fixture.Set(s.Account,"ResetPoints",GameNumber.FromInt64(30000000000));
            s.Account.Shop.Carry=capacity;s.Account.Rewards.Balance=10000;s.Account.ResetUpgrades[new ContentId("equipment")]=level;
            if(unlock){s.Account.CollectionCounters[new ContentId("C002")]=100;s.Account.CollectionClaims[new ContentId("C002")]=3;s.Account.Rewards.CollectionTiers=3;s.Account.Rewards.PaidCollections=3;}
            R10Fixture.Set(s.Run,"TemporaryCarry",temporary);int n=0;
            foreach(var def in content.Items.Values.Where(d=>d.Id.Value.StartsWith("procedural-",StringComparison.Ordinal)).OrderBy(d=>d.Slot,StringComparer.Ordinal).Take(6))
            {ulong id=(ulong)++n;s.Run.Inventory.Add(new ItemInstanceState{InstanceId=id,DefinitionId=def.Id,ItemLevel=10+n,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{new ContentId("affix.vitality")},SourceLocationId=new ContentId("location-01")});s.Run.EquippedItems[def.Slot]=id;}
            s.Run.NextItemSequence=(ulong)n+1;return s;
        }
        GameSession Session(int capacity=0,bool temporary=false,bool unlock=true,int level=0)=>new GameSession(State(capacity,temporary,unlock,level),content);
        CommandResult Select(GameSession s,ulong id,bool selected=true,string run=null)=>s.Execute(new CarrySelectionCommand(Guid.NewGuid().ToString(),-100,run??s.ReadResetPreparation(balance).RunId,id,selected));
        GameSession Reload(GameSession s){var codec=new UnityJsonSaveCodec();return new GameSession(codec.Decode(codec.Encode(s.CaptureAtSafePoint(),content),content,R10Fixture.Versions),content);}
        ConfirmResetCommand Reset(GameSession s,string op="reset"){var d=s.ReadResetPreparation(balance);return new ConfirmResetCommand(op,s.ReadView().Revision,d.RunId,d.ContextId,Array.Empty<ContentId>(),"next-run",777,DateTime.UtcNow);}
        [Test]public void FortyExactPricesTotalAndAuthoredDataAgree()
        {
            var d=ResetTuning.Baseline.Find("equipment");Assert.That(d.Cap,Is.EqualTo(40));BigInteger total=0;
            for(int n=0;n<40;n++){var numerator=1000*BigInteger.Pow(3,n);var divisor=BigInteger.Pow(2,n);var price=(numerator+divisor-1)/divisor;Assert.That(ResetRules.Price(d,n),Is.EqualTo(GameNumber.Create(price,0)),"level "+(n+1));total+=price;}
            Assert.That(total,Is.EqualTo(new BigInteger(22114662659L)));Assert.That(ResetRules.Price(d,39),Is.EqualTo(GameNumber.FromInt64(7371554881L)));
            Assert.That(ResetTuning.Compile(Resources.Load<BalanceTuningAsset>("ResetBalanceTuning").Compile()).Hash,Is.EqualTo(ResetTuning.Baseline.Hash));
        }
        [TestCase(0)][TestCase(1)][TestCase(10)][TestCase(20)][TestCase(40)]public void LinearChanceAndGate(int level)
        {var s=State(level:level);Assert.That(ResetRules.Retention(s.Account),Is.EqualTo(.02*level).Within(1e-12));var locked=State(unlock:false);Assert.That(ResetRules.Accessible(locked.Account,ResetTuning.Baseline.Find("equipment")),Is.False);Assert.That(ResetRules.Accessible(s.Account,ResetTuning.Baseline.Find("equipment")),Is.True);}
        [Test]public void BuyFortyThroughExistingCommandsAndRejectFortyFirst()
        {
            var s=Session();var original=s.CaptureAtSafePoint().Account.ResetPoints;
            for(int n=0;n<40;n++){var r=s.Execute(new PurchaseResetUpgradeCommand("buy"+n,s.ReadView().Revision,s.ReadResetPreparation(balance).RunId,"equipment",1,n));while(s.HasPendingResetPurchase)r=s.AdvanceResetPurchaseCalculation(16,null,balance)??r;Assert.That(r.Status,Is.EqualTo(CommandStatus.Applied),r.Reason);}
            Assert.That(s.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(original.Subtract(GameNumber.FromInt64(22114662659L))));var before=s.CaptureAtSafePoint().Account.ResetPoints;var result=s.Execute(new PurchaseResetUpgradeCommand("max",s.ReadView().Revision,s.ReadResetPreparation(balance).RunId,"equipment",1,40));Assert.That(result.Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(s.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(before));
        }
        [TestCase(0,false)][TestCase(1,false)][TestCase(2,false)][TestCase(2,true)]public void CapacityIdempotenceRemovalAndReload(int permanent,bool temporary)
        {
            var s=Session(permanent,temporary);int cap=permanent+(temporary?1:0);
            for(ulong i=1;i<=(ulong)cap;i++){Assert.That(Select(s,i).Status,Is.EqualTo(CommandStatus.Applied));Select(s,i);}
            Assert.That(Select(s,(ulong)cap+1).Reason,Is.EqualTo("CarryCapacityFull"));s=Reload(s);Assert.That(s.ReadResetPreparation(balance).CarrySelected.Count,Is.EqualTo(cap));Assert.That(s.ReadResetPreparation(balance).CarryCapacity,Is.EqualTo(cap));Assert.That(Select(s,1,run:"old").Reason,Is.EqualTo("StaleRun"));Assert.That(Select(s,99).Reason,Is.EqualTo("CarryItemNotEquipped"));if(cap>0){Select(s,1,false);Assert.That(Select(s,(ulong)cap+1).Status,Is.EqualTo(CommandStatus.Applied));}
        }
        [TestCase(true)][TestCase(false)]public void CandidateSalePreservesSelectionReplacementRemovesOnlyOld(bool sell)
        {
            var state=State(2);state.Run.CarrySelection.UnionWith(new ulong[]{1,2});var old=state.Run.Inventory.Single(i=>i.InstanceId==1);var candidate=old.Copy();candidate.InstanceId=7;state.Run.Inventory.Add(candidate);state.Run.PendingEquipment.Add(7);state.Run.NextItemSequence=8;var s=new GameSession(state,content);
            Assert.That(s.Execute(new ResolveEquipmentCommand("resolve",s.ReadView().Revision,state.Run.RunId,7,sell)).Status,Is.EqualTo(CommandStatus.Applied));CollectionAssert.AreEquivalent(sell?new ulong[]{1,2}:new ulong[]{2},s.ReadResetPreparation(balance).CarrySelected);Assert.That(s.ReadResetPreparation(balance).CarryCapacity,Is.EqualTo(2));
        }
        [TestCase(0)][TestCase(20)][TestCase(40)]public void GuaranteesSkipLotteryAndPreserveInstances(int level)
        {
            var state=State(2,true,level:level);state.Run.CarrySelection.UnionWith(new ulong[]{1,3});var s=new GameSession(state,content);var random=new Pcg32(RandomSeeds.Derive(state.Random.RootSeed,"reset.retention."+state.Run.RunId),RandomSeeds.Derive(state.Random.RootSeed,"reset.retention.sequence"));
            var expected=state.Run.EquippedItems.OrderBy(p=>p.Key,StringComparer.Ordinal).Where(p=>state.Run.CarrySelection.Contains(p.Value)||level>0&&random.NextUnitDouble()<.02*level).Select(p=>p.Value).ToArray();
            Assert.That(s.Execute(Reset(s),purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Applied));var next=s.CaptureAtSafePoint();CollectionAssert.AreEquivalent(expected,next.Run.EquippedItems.Values);Assert.That(next.Run.TemporaryCarry,Is.False);Assert.That(next.Run.CarrySelection,Is.Empty);Assert.That(next.Account.Shop.Carry,Is.EqualTo(2));Assert.That(next.Account.CollectionCounters,Is.EqualTo(state.Account.CollectionCounters));
            foreach(var item in next.Run.Inventory){var original=state.Run.Inventory.Single(i=>i.InstanceId==item.InstanceId);Assert.That(item.ItemLevel,Is.EqualTo(original.ItemLevel));Assert.That(item.DefinitionId,Is.EqualTo(original.DefinitionId));Assert.That(item.AffixIds,Is.EqualTo(original.AffixIds));Assert.That(item.SourceLocationId,Is.EqualTo(original.SourceLocationId));}
        }
        [TestCase(SaveWriteStage.BeforePublish)][TestCase(SaveWriteStage.AfterPublish)]public void ResetIsOneVerifiedGenerationIncludingEmptyTemporaryRight(SaveWriteStage fault)
        {
            string dir=Path.Combine(Path.GetTempPath(),"ibm-r14-"+Guid.NewGuid().ToString("N"));bool armed=false;
            try{var saves=new SaveCoordinator(new UnityJsonSaveCodec(),new FileSaveStore(dir,(stage,path)=>{if(armed&&stage==fault)throw new IOException();}),content,R10Fixture.Versions);var s=Session(2,true,level:40);saves.Save(s);var c=Reset(s);armed=true;
                if(fault==SaveWriteStage.BeforePublish){Assert.Throws<IOException>(()=>s.ExecutePersisted(c,saves.SaveSnapshot,balance));Assert.That(s.CaptureAtSafePoint().Run.TemporaryCarry,Is.True);}else Assert.That(s.ExecutePersisted(c,saves.SaveSnapshot,balance).Status,Is.EqualTo(CommandStatus.Applied));
                armed=false;s=new GameSession(saves.RestoreOrThrow(),content);s.ExecutePersisted(c,saves.SaveSnapshot,balance);var snapshot=s.CaptureAtSafePoint();Assert.That(snapshot.Run.RunId,Is.EqualTo("next-run"));Assert.That(snapshot.Run.TemporaryCarry,Is.False);Assert.That(snapshot.Account.CompletedRunCount,Is.EqualTo(1));var ids=snapshot.Run.EquippedItems.Values.ToArray();s.ExecutePersisted(c,saves.SaveSnapshot,balance);CollectionAssert.AreEquivalent(ids,s.CaptureAtSafePoint().Run.EquippedItems.Values);
            }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        sealed class Provider:IAdvertisementProvider
        {public bool Available=>true;public TaskCompletionSource<AdvertisementOutcome> Video=new TaskCompletionSource<AdvertisementOutcome>();public AdvertisementOutcome Outcome=AdvertisementOutcome.VerifiedSuccess;public Task<AdvertisementOutcome> Show(AdvertisementAttempt a)=>Video.Task;public Task<AdvertisementOutcome> Reconcile(AdvertisementAttempt a)=>Task.FromResult(Outcome);}
        [TestCase(0)][TestCase(1)][TestCase(2)]public async Task CarryAdAndPermanentPurchasesComposeInAnyOrder(int before)
        {
            var s=Session();void Buy(){var q=s.QuoteShop("carry");Assert.That(s.ExecutePersisted(new PurchaseShopCommand(Guid.NewGuid().ToString(),s.ReadView().Revision,q),_=>{},balance).Status,Is.EqualTo(CommandStatus.Applied));}
            for(int i=0;i<before;i++)Buy();var p=new Provider();var runtime=new AdvertisementRuntime(()=>s.ReadAdvertisements(),c=>s.ExecutePersisted(c,_=>{},balance),()=>s.ReadView().Revision,()=>0,_=>{},p);var task=runtime.Start(s.CaptureAtSafePoint().Account.ProfileId,s.CaptureAtSafePoint().Run.RunId,"reset.carry");Assert.That(s.ReadResetPreparation(balance).CanReset,Is.False);if(before==0)Buy();p.Video.SetResult(AdvertisementOutcome.VerifiedSuccess);await task;while(s.ReadShop().Carry<2)Buy();Assert.That(s.ReadResetPreparation(balance).CarryCapacity,Is.EqualTo(3));var id=s.ReadAdvertisements().Attempt.Id;s=Reload(s);await runtime.Start(s.CaptureAtSafePoint().Account.ProfileId,s.CaptureAtSafePoint().Run.RunId,"reset.carry");Assert.That(s.ReadAdvertisements().Attempt.Id,Is.EqualTo(id));Assert.That(s.ReadResetPreparation(balance).CarryCapacity,Is.EqualTo(3));
        }
        [Test]public async Task FirstResetAdDoesNotRequireCollectionAndOldRunCallbackCannotGrant()
        {
            var s=Session(unlock:false);var state=s.CaptureAtSafePoint();var p=new Provider();p.Video.SetResult(AdvertisementOutcome.VerifiedSuccess);var runtime=new AdvertisementRuntime(()=>s.ReadAdvertisements(),c=>s.ExecutePersisted(c,_=>{},balance),()=>s.ReadView().Revision,()=>0,_=>{},p);await runtime.Start(state.Account.ProfileId,state.Run.RunId,"reset.carry");Assert.That(s.ReadResetPreparation(balance).CarryCapacity,Is.EqualTo(1));var id=s.ReadAdvertisements().Attempt.Id;s.Execute(Reset(s),purchaseBalance:balance);for(int i=0;i<1025;i++)s.Execute(new SetAutoPushCommand("evict"+i,s.ReadView().Revision,false));s=Reload(s);s.Execute(new AdvertisementCommand("late",s.ReadView().Revision,id,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess));Assert.That(s.CaptureAtSafePoint().Run.TemporaryCarry,Is.False);
        }
        [Test]public async Task CheckingThresholdSurvivesReloadAndAbandonRejectsLateCarryGrant()
        {
            var s=Session(unlock:false);double now=0;var p=new Provider{Outcome=AdvertisementOutcome.Unknown};p.Video.SetResult(AdvertisementOutcome.Unknown);
            AdvertisementRuntime Runtime()=>new AdvertisementRuntime(()=>s.ReadAdvertisements(),c=>s.ExecutePersisted(c,_=>{},balance),()=>s.ReadView().Revision,()=>now,_=>{},p);
            var runtime=Runtime();await runtime.Start(s.CaptureAtSafePoint().Account.ProfileId,s.CaptureAtSafePoint().Run.RunId,"reset.carry");var id=s.ReadAdvertisements().Attempt.Id;now=29;runtime.Tick();Assert.That(s.ReadAdvertisements().Attempt.CanAbandon,Is.False);now=30;runtime.Tick();s=Reload(s);runtime=Runtime();await runtime.Reconcile();Assert.That(s.ReadAdvertisements().Attempt.CanAbandon,Is.True);runtime.Abandon();Assert.That(s.ReadAdvertisements().Pending,Is.False);
            for(int i=0;i<1025;i++)s.Execute(new SetAutoPushCommand("evict"+i,s.ReadView().Revision,false));s=Reload(s);s.Execute(new AdvertisementCommand("late",s.ReadView().Revision,id,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess));Assert.That(s.CaptureAtSafePoint().Run.TemporaryCarry,Is.False);
        }
        [Test]public async Task KnownCarrySuccessMustPersistBeforeAbandonAndNeverConsumesTwice()
        {
            var s=Session();bool fail=false;double now=0;var p=new Provider();var runtime=new AdvertisementRuntime(()=>s.ReadAdvertisements(),c=>s.ExecutePersisted(c,_=>{if(fail)throw new IOException();},balance),()=>s.ReadView().Revision,()=>now,_=>{},p);
            var task=runtime.Start(s.CaptureAtSafePoint().Account.ProfileId,s.CaptureAtSafePoint().Run.RunId,"reset.carry");fail=true;p.Video.SetResult(AdvertisementOutcome.VerifiedSuccess);await task;now=100;runtime.Abandon();Assert.That(s.ReadAdvertisements().Pending,Is.True);Assert.That(s.CaptureAtSafePoint().Run.TemporaryCarry,Is.False);fail=false;runtime.Abandon();Assert.That(s.ReadAdvertisements().Attempt.State,Is.EqualTo(AdvertisementState.Succeeded));Assert.That(s.ReadResetPreparation(balance).CarryCapacity,Is.EqualTo(1));runtime.Tick();Assert.That(s.ReadResetPreparation(balance).CarryCapacity,Is.EqualTo(1));
        }
        [Test]public async Task PlacementsSharePendingGuardButKeepSeparateRewards()
        {
            var state=State(1);state.Run.CarrySelection.Add(1);state.Account.Advertisements.SettlementSequence=1;state.Account.Advertisements.Offer=new OfflineRewardOffer{Sequence=1,SettlementId="offline",RunId=state.Run.RunId,AppliedCapSeconds=10800,Exp=GameNumber.FromInt64(40)};var s=new GameSession(state,content);var p=new Provider();var runtime=new AdvertisementRuntime(()=>s.ReadAdvertisements(),c=>s.ExecutePersisted(c,_=>{},balance),()=>s.ReadView().Revision,()=>0,_=>{},p);
            var video=runtime.Start(state.Account.ProfileId,state.Run.RunId,"reset.carry");string id=s.ReadAdvertisements().Attempt.Id;await runtime.Start(state.Account.ProfileId,state.Run.RunId);Assert.That(s.ReadAdvertisements().Attempt.Id,Is.EqualTo(id));Assert.That(s.Execute(Reset(s),purchaseBalance:balance).Reason,Is.EqualTo("AdPending"));
            p.Video.SetResult(AdvertisementOutcome.VerifiedSuccess);await video;Assert.That(s.ReadAdvertisements().Offer.SettlementId,Is.EqualTo("offline"));s=Reload(s);await runtime.Start(state.Account.ProfileId,state.Run.RunId);Assert.That(s.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.FromInt64(140)));Assert.That(s.ReadResetPreparation(balance).CarryCapacity,Is.EqualTo(2));Assert.That(s.ReadResetPreparation(balance).CarrySelected,Is.EqualTo(new ulong[]{1}));
        }
        [TestCase(0,SaveWriteStage.BeforePublish)][TestCase(0,SaveWriteStage.AfterPublish)][TestCase(1,SaveWriteStage.BeforePublish)]
        public void MigrationUsesVerifiedGenerationAndPreservesIncompatibleFiles(int level,SaveWriteStage fault)
        {
            string dir=Path.Combine(Path.GetTempPath(),"ibm-r14-"+Guid.NewGuid().ToString("N"));bool armed=false;
            try{var state=State(2,level:level);R10Fixture.Set(state.Account,"ResetTuningHash",ResetTuning.LegacyHash);var old=new GameState(state.Account,state.Run,state.Combat,new VersionStamp(5,2,2,1,state.Versions.Content),state.Random,state.Offline);var codec=new UnityJsonSaveCodec(new CarrySaveCompatibility(content));var bytes=codec.Encode(old,content);var store=new FileSaveStore(dir,(at,path)=>{if(armed&&at==fault)throw new IOException();});store.Commit(bytes);var saves=new SaveCoordinator(codec,store,content,R10Fixture.Versions);armed=true;
                if(level>0){Assert.Throws<IncompatibleSaveException>(()=>saves.RestoreOrThrow());Assert.That(store.ReadCandidatesNewestFirst().Count,Is.EqualTo(1));}
                else{if(fault==SaveWriteStage.BeforePublish)Assert.Throws<IOException>(()=>saves.RestoreOrThrow());else Assert.That(saves.RestoreOrThrow().Account.Shop.Carry,Is.EqualTo(2));armed=false;var loaded=saves.RestoreOrThrow();Assert.That(loaded.Versions.Rules,Is.EqualTo(3));Assert.That(loaded.Account.Rewards.Balance,Is.EqualTo(10000));}
                Assert.That(store.ReadCandidatesNewestFirst().Any(b=>b.SequenceEqual(bytes)),Is.True);
            }finally{if(Directory.Exists(dir))Directory.Delete(dir,true);}
        }
        [TestCase(3,0)][TestCase(4,0)][TestCase(5,0)][TestCase(3,1)][TestCase(4,1)][TestCase(5,94)]public void LegacyBoundaryPreservesRightsOrRejectsWithoutOverwriting(int schema,int level)
        {
            var state=State(capacity:2,level:level);R10Fixture.Set(state.Account,"ResetTuningHash",ResetTuning.LegacyHash);var old=new GameState(state.Account,state.Run,state.Combat,new VersionStamp(schema,2,2,1,state.Versions.Content),state.Random,state.Offline);var codec=new UnityJsonSaveCodec(new CarrySaveCompatibility(content));var bytes=codec.Encode(old,content);
            if(level>0){Assert.Throws<IncompatibleSaveException>(()=>codec.Decode(bytes,content,R10Fixture.Versions));return;}
            var restored=codec.Decode(bytes,content,R10Fixture.Versions);Assert.That(restored.RequiresVerifiedMigration,Is.True);Assert.That(restored.Run.RunId,Is.EqualTo(state.Run.RunId));Assert.That(restored.Account.Shop.Carry,Is.EqualTo(schema==5?2:0));Assert.That(restored.Account.Rewards.Balance,Is.EqualTo(schema==3?30:10000));Assert.That(restored.Account.ResetPoints,Is.EqualTo(state.Account.ResetPoints));Assert.DoesNotThrow(()=>new GameSession(restored,content));
        }
    }
}
