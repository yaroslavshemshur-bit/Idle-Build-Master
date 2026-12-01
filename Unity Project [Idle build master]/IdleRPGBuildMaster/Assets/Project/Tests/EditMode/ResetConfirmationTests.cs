using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEditor;
namespace IBM.Tests.EditMode
{
    public sealed partial class ResetConfirmationTests
    {
        ContentCatalog content;BalanceCatalog balance;VersionStamp versions;
        [SetUp] public void Setup()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            content=source.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,source.contentVersion);
        }
        static void Set(object target,string property,object value)=>target.GetType().GetProperty(property).SetValue(target,value);
        GameState State(int gear=0,int retention=0,int capacity=0,ulong seed=55)
        {
            var account=new AccountState("reset-confirm-test");account.DiscoveredStages.Add(content.StartingStageId);
            account.UnlockedPowers.UnionWith(new[]{new ContentId("P001"),new ContentId("P002"),new ContentId("P003")});
            Set(account,"ResetUnlocked",true);Set(account,"ResetPoints",GameNumber.FromInt64(7));
            account.ResetUpgrades[new ContentId("equipment")]=retention;account.ResetUpgrades[new ContentId("powers")]=capacity;
            var run=new RunState("before-reset",content.StartingStageId);Set(run,"HighestResetDepth",50);Set(run,"Exp",GameNumber.FromInt64(999));
            run.OwnedPowers.Add(new ContentId("P001"));run.OwnedPowers.Add(new ContentId("P002"));
            run.PurchasedStats[PrimaryStatProgression.Id(PrimaryStatKind.Vitality)]=20;
            int i=0;
            foreach(var def in content.Items.Values.Where(x=>x.Id.Value.StartsWith("procedural-",StringComparison.Ordinal)).OrderBy(x=>x.Slot,StringComparer.Ordinal).Take(gear))
            {
                ulong id=(ulong)++i;
                run.Inventory.Add(new ItemInstanceState{InstanceId=id,DefinitionId=def.Id,ItemLevel=15+i,Procedural=true,Rarity=ItemRarity.Common,
                    AffixIds=new[]{new ContentId("affix.vitality")},SourceLocationId=new ContentId("location-01")});
                run.EquippedItems.Add(def.Slot,id);
            }
            run.NextItemSequence=(ulong)i+1;
            return new GameState(account,run,new CombatState(),versions,SessionRandomState.Create(seed),new OfflineAccountingState());
        }
        byte[] Encode(GameSession session)=>new UnityJsonSaveCodec().Encode(session.CaptureAtSafePoint(),content);
        ConfirmResetCommand Command(GameSession session,IEnumerable<string> powers=null,string operation="confirmed",string next="after-reset",ulong seed=777)
        {
            var data=session.ReadResetPreparation(balance);
            return new ConfirmResetCommand(operation,session.ReadView().Revision,data.RunId,data.ContextId,
                (powers??Array.Empty<string>()).Select(x=>new ContentId(x)),next,seed,new DateTime(2026,10,29,10,0,0,DateTimeKind.Utc));
        }
        CommandResult Confirm(GameSession session,ConfirmResetCommand command)=>session.Execute(command,purchaseBalance:balance);
        [Test] public void PreparationIsReadOnlyAndHpTimeExpDoNotInvalidateConsequences()
        {
            var s=new GameSession(State(6,13,2),content);var before=Encode(s);var data=s.ReadResetPreparation(balance);
            Assert.That(data.Capacity,Is.EqualTo(2));Assert.That(data.Retention,Is.EqualTo(.26).Within(1e-12));
            Assert.That(data.Equipment.Count,Is.EqualTo(6));Assert.That(data.Powers.Select(p=>p.Id),Is.EqualTo(new[]{"P001","P002"}));
            Assert.That(Encode(s),Is.EqualTo(before));Assert.That(s.ReadResetPreparation(balance),Is.SameAs(data));
            var state=s.CaptureAtSafePoint();Set(state.Run,"Exp",GameNumber.FromInt64(1000));Set(state.Combat,"Time",new SimTime(12345));
            Assert.That(new GameSession(state,content).ReadResetPreparation(balance).ContextId,Is.EqualTo(data.ContextId));
            Assert.Throws<NotSupportedException>(()=>((IList<PowerDescriptionData>)data.Powers).Clear());
        }
        [Test] public void FirstResetPaysOnceUnlocksP004AndPreservesPermanentState()
        {
            var state=State();state.Account.CollectionCounters[new ContentId("C001")]=100;state.Account.CollectionClaims[new ContentId("C001")]=1;
            state.Account.CollectionCounters[new ContentId("C002")]=100;state.Account.CollectionClaims[new ContentId("C002")]=3;
            state.Account.DefeatedBosses.Add(new ContentId("location-01.boss"));
            var s=new GameSession(state,content);var data=s.ReadResetPreparation(balance);var command=Command(s);
            Assert.That(Confirm(s,command).Status,Is.EqualTo(CommandStatus.Applied));var next=s.CaptureAtSafePoint();
            Assert.That(next.Account.ResetPoints,Is.EqualTo(GameNumber.FromInt64(17)));Assert.That(next.Account.CompletedRunCount,Is.EqualTo(1));
            Assert.That(next.Account.UnlockedPowers.Contains(new ContentId("P004")),Is.True);Assert.That(next.Run.OwnedPowers,Is.Empty);
            Assert.That(next.Account.CollectionCounters,Is.EqualTo(state.Account.CollectionCounters));Assert.That(next.Account.CollectionClaims,Is.EqualTo(state.Account.CollectionClaims));
            Assert.That(next.Account.ResetUpgrades,Is.EqualTo(state.Account.ResetUpgrades));Assert.That(next.Account.DefeatedBosses,Is.EqualTo(state.Account.DefeatedBosses));
            Assert.That(next.Account.HighestResetDepth,Is.EqualTo(50));Assert.That(next.Run.HighestResetDepth,Is.Zero);
            Assert.That(next.Run.SelectedStageId,Is.EqualTo(content.StartingStageId));Assert.That(next.Run.Exp.IsZero,Is.True);Assert.That(next.Run.PurchasedStats,Is.Empty);
            Assert.That(next.Run.CompletedStages,Is.Empty);Assert.That(next.Run.PendingEquipment,Is.Empty);Assert.That(next.Combat.Actors,Is.Empty);
            Assert.That(Confirm(s,command).Status,Is.EqualTo(CommandStatus.AlreadyApplied));Assert.That(s.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(next.Account.ResetPoints));
            var receipt=s.ReadResetResult(balance).Receipt;Assert.That(receipt.Reward,Is.EqualTo(data.Reward));Assert.That(receipt.IronConstitutionUnlocked,Is.True);
        }
        [TestCase(false)] [TestCase(true)]
        public void EquipmentZeroAndGuaranteedPreserveExactInstancesWithoutNewAcquisition(bool guaranteed)
        {
            int kept=guaranteed?3:0;var state=State(6,0,2);if(guaranteed){state.Account.Shop.Carry=2;Set(state.Run,"TemporaryCarry",true);state.Run.CarrySelection.UnionWith(new ulong[]{1,2,3});}var s=new GameSession(state,content);Confirm(s,Command(s,new[]{"P001"}));var next=s.CaptureAtSafePoint();
            Assert.That(next.Run.Inventory.Count,Is.EqualTo(kept));Assert.That(next.Run.EquippedItems.Count,Is.EqualTo(kept));
            Assert.That(next.Account.CollectionCounters,Is.EqualTo(state.Account.CollectionCounters));Assert.That(next.Run.NextItemSequence,Is.EqualTo(state.Run.NextItemSequence));
            foreach(var item in next.Run.Inventory)
            {var original=state.Run.Inventory.Single(x=>x.InstanceId==item.InstanceId);Assert.That(item.DefinitionId,Is.EqualTo(original.DefinitionId));Assert.That(item.ItemLevel,Is.EqualTo(original.ItemLevel));Assert.That(item.AffixIds,Is.EqualTo(original.AffixIds));Assert.That(item.SourceLocationId,Is.EqualTo(original.SourceLocationId));}
            Assert.That(s.ReadResetResult(balance).Kept.Count,Is.EqualTo(kept));Assert.That(s.ReadResetResult(balance).Lost.Count,Is.EqualTo(6-kept));
            Assert.That(next.Run.OwnedPowers,Is.EqualTo(new[]{new ContentId("P001")}));
            Assert.That(s.ReadResetPreparation(balance).RememberedPowers, Is.EqualTo(new[] { "P001" }));
            Assert.That(next.Run.CarrySelection.Count, Is.EqualTo(guaranteed ? 2 : 0));
            Assert.That(next.Run.CarrySelection.IsSubsetOf(state.Run.CarrySelection), Is.True);
        }
        [Test] public void IntermediateRetentionIsDeterministicIndependentAndDoesNotUseNewSeed()
        {
            bool mixed=false;var keptBySlot=new Dictionary<string,int>();
            for(ulong seed=1;seed<=100;seed++)
            {
                var state=State(6,5,0,seed);var a=new GameSession(state,content);var b=new GameSession(state,content);
                Confirm(a,Command(a,seed:123));Confirm(b,Command(b,seed:456));
                var left=a.ReadResetResult(balance).Receipt.Equipment;var right=b.ReadResetResult(balance).Receipt.Equipment;
                Assert.That(left.Select(x=>x.Kept),Is.EqualTo(right.Select(x=>x.Kept)));
                mixed|=left.Any(x=>x.Kept)&&left.Any(x=>!x.Kept);
                foreach(var item in left)if(item.Kept)keptBySlot[item.Slot]=keptBySlot.TryGetValue(item.Slot,out int n)?n+1:1;
            }
            Assert.That(mixed,Is.True);Assert.That(keptBySlot.Count,Is.EqualTo(6));
            Assert.That(keptBySlot.Values.All(n=>n>0&&n<30),Is.True,"Seeded component check, not a balance forecast");
        }
        [Test] public void InvalidSelectionStaleSummaryAndClosedGateAreAtomicNoOps()
        {
            var s=new GameSession(State(6,13,1),content);var bytes=Encode(s);
            foreach(var pair in new[]{new[]{"P001","P002"},new[]{"P003"},new[]{"P001","P001"}})
            {Assert.That(Confirm(s,Command(s,pair)).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(Encode(s),Is.EqualTo(bytes));}
            var command=Command(s);var state=s.CaptureAtSafePoint();Set(state.Run,"HighestResetDepth",100);s=new GameSession(state,content);
            Assert.That(Confirm(s,command).Reason,Is.EqualTo("StaleResetSummary"));
            state=State();Set(state.Account,"ResetUnlocked",false);Set(state.Run,"HighestResetDepth",0);s=new GameSession(state,content);
            Assert.That(Confirm(s,Command(s)).Reason,Is.EqualTo("ResetLocked"));
            state=State();state.Offline.Suspended=true;s=new GameSession(state,content);Assert.That(Confirm(s,Command(s)).Reason,Is.EqualTo("OfflineSettlementRequired"));
        }
        [Test] public void EmptyCarrySlotsAreAllowedAndOwnedPowersStayExcludedFromFixedOffers()
        {
            var state=State(0,0,3);state.Run.OwnedPowers.Add(new ContentId("P003"));var s=new GameSession(state,content);
            Confirm(s,Command(s,new[]{"P001","P002","P003"}));state=s.CaptureAtSafePoint();
            var first=content.Locations.Values.SelectMany(x=>x.Milestones).First(x=>x.FixedOfferOptions.Count>0);
            state.Run.TriggeredMilestones.Add(first.Id);state.Run.PendingPowerChoiceMilestones.Add(first.Id);
            state.Account.CollectionCounters[new ContentId("W1")]=15;s=new GameSession(state,content);
            Assert.That(s.GenerateNextPowerOffer(new WeightedPowerOfferPolicy(content,balance)).Generated,Is.False);
            Assert.That(s.Execute(new ClaimCollectionCommand("claim-after-carry",s.ReadView().Revision,"W1",1),purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Applied),"Dormant carried starter credit must not block the game");
            state=State(0,0,3);s=new GameSession(state,content);Assert.That(Confirm(s,Command(s)).Status,Is.EqualTo(CommandStatus.Applied));Assert.That(s.CaptureAtSafePoint().Run.OwnedPowers,Is.Empty);
        }
        [Test] public void PendingDropsAreDiscardedWhileNamedEquipmentUsesSameRetentionAndCollectionRecord()
        {
            var state=State(0,40,0);state.Run.Inventory.Add(new ItemInstanceState{InstanceId=1,DefinitionId=new ContentId("hobgoblin-bulwark"),ItemLevel=56,SourceLocationId=new ContentId("location-01")});
            state.Run.EquippedItems.Add("Accessory",1);state.Account.Shop.Carry=1;state.Run.CarrySelection.Add(1);state.Account.CollectionCounters[new ContentId("C005")]=1;
            state.Run.Inventory.Add(new ItemInstanceState{InstanceId=2,DefinitionId=new ContentId("procedural-head"),ItemLevel=10,Procedural=true,Rarity=ItemRarity.Common,AffixIds=new[]{new ContentId("affix.vitality")},SourceLocationId=new ContentId("location-01")});
            state.Run.PendingEquipment.Add(2);state.Run.NextItemSequence=3;var s=new GameSession(state,content);Confirm(s,Command(s));
            Assert.That(s.CaptureAtSafePoint().Run.PendingEquipment,Is.Empty);Assert.That(s.CaptureAtSafePoint().Run.Inventory.Select(x=>x.InstanceId),Is.EqualTo(new ulong[]{1}));
            Assert.That(s.ReadResetResult(balance).Receipt.PendingDiscarded,Is.EqualTo(1));Assert.That(CollectionRules.Counter(s.CaptureAtSafePoint().Account,"C005"),Is.EqualTo(1));
        }
        [Test] public void SaveFailureRollsBackEverythingAndSuccessfulCodecRestoreCannotReplayOrReroll()
        {
            var s=new GameSession(State(6,13,2),content);var before=Encode(s);var command=Command(s,new[]{"P001"});
            Assert.Throws<System.IO.IOException>(()=>s.ExecutePersisted(command,_=>throw new System.IO.IOException("isolated store failure"),balance));
            Assert.That(Encode(s),Is.EqualTo(before));byte[] persisted=null;
            Assert.That(s.ExecutePersisted(command,snapshot=>persisted=new UnityJsonSaveCodec().Encode(snapshot,content),balance).Status,Is.EqualTo(CommandStatus.Applied));
            var loaded=new GameSession(new UnityJsonSaveCodec().Decode(persisted,content,versions),content);var bytes=Encode(loaded);
            Assert.That(Confirm(loaded,command).Status,Is.EqualTo(CommandStatus.AlreadyApplied));Assert.That(Encode(loaded),Is.EqualTo(bytes));
            Assert.That(loaded.ReadResetResult(balance).Receipt.Equipment.Select(x=>x.Kept),Is.EqualTo(s.ReadResetResult(balance).Receipt.Equipment.Select(x=>x.Kept)));
            var receipt=loaded.ReadResetResult(balance).Receipt;loaded.Execute(new AcknowledgeResetResultCommand("close-result",loaded.ReadView().Revision,receipt.OperationId));
            loaded=new GameSession(new UnityJsonSaveCodec().Decode(Encode(loaded),content,versions),content);Assert.That(loaded.ReadResetResult(balance),Is.Null);
        }
        [Test] public void NewRunHasFreshCombatClocksValidOfflineFallbackAndWorksWithCarriedBuild()
        {
            var s=new GameSession(State(6,40,2),content);Confirm(s,Command(s,new[]{"P001"}));
            Assert.That(OfflineCalculator.ChooseTarget(s.CaptureAtSafePoint().Run,content),Is.EqualTo(default(ContentId)));
            var loop=new CatalogGameplayLoop(s,content,balance,new NearestCombatTargetPolicy(),new WeightedPowerOfferPolicy(content,balance),
                new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance)),HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,0,1,2,3,1000);
            var result=loop.Advance(SimDuration.FromSeconds(.1));Assert.That(result.Combat.Active,Is.True);Assert.That(result.Combat.Time.Microseconds,Is.EqualTo(100000));
            Assert.That(result.Combat.Actors.Single(x=>x.IsHero).Hp.CompareTo(GameNumber.Zero),Is.GreaterThan(0));
            Assert.That(s.ReadHeroScreen(balance,1).Purchases.Count,Is.EqualTo(4));Assert.That(s.ReadEquipmentScreen(balance).Count,Is.EqualTo(4));
        }
        [Test] public void UnchosenCreditAllowsResetAndLaterZeroRewardResetIsLegal()
        {
            var state=State();var first=content.Locations.Values.SelectMany(x=>x.Milestones).First(x=>x.FixedOfferOptions.Count>0);
            state.Run.TriggeredMilestones.Add(first.Id);state.Run.PendingPowerChoiceMilestones.Add(first.Id);var s=new GameSession(state,content);
            Assert.That(s.ReadResetPreparation(balance).CanReset,Is.True);
            Assert.That(Confirm(s,Command(s)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.CaptureAtSafePoint().Run.PendingPowerChoiceMilestones,Is.Empty);
            s=new GameSession(State(),content);Confirm(s,Command(s));var balanceBefore=s.CaptureAtSafePoint().Account.ResetPoints;
            Assert.That(s.ReadResetPreparation(balance).Reward.IsZero,Is.True);Assert.That(Confirm(s,Command(s,operation:"zero-award",next:"third-run")).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(balanceBefore));Assert.That(s.CaptureAtSafePoint().Account.CompletedRunCount,Is.EqualTo(2));
            Assert.That(s.ReadResetResult(balance).Receipt.IronConstitutionUnlocked,Is.False);
        }
        [Test] public void CompressionIsSampledAtNewRunAndDuplicateSelectionIsRejectedWithinCapacity()
        {
            var state=State(0,0,2);state.Account.ResetUpgrades[new ContentId("compression")]=9;var s=new GameSession(state,content);var bytes=Encode(s);
            Assert.That(Confirm(s,Command(s,new[]{"P001","P001"})).Reason,Is.EqualTo("InvalidPortablePower"));Assert.That(Encode(s),Is.EqualTo(bytes));
            Assert.That(Confirm(s,Command(s,new[]{"P001"})).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.CaptureAtSafePoint().Run.StageEncounterRequirements[content.StartingStageId],Is.EqualTo(1));
            var loaded=new GameSession(new UnityJsonSaveCodec().Decode(Encode(s),content,versions),content);Assert.That(loaded.ReadHeroScreen(balance,1).Required,Is.EqualTo(1));
        }
        [Test] public void ReceiptCopiesAreIndependentAndMalformedReceiptCannotReplaceAValidSave()
        {
            var s=new GameSession(State(6,40,1),content);Confirm(s,Command(s,new[]{"P001"}));var receipt=s.ReadResetResult(balance).Receipt;
            var item=receipt.Equipment[0].CopyItem();int level=item.ItemLevel;item.ItemLevel=999;item.AffixIds[0]=new ContentId("not-an-affix");
            Assert.That(receipt.Equipment[0].CopyItem().ItemLevel,Is.EqualTo(level));
            var dto=GameSnapshotDto.FromState(s.CaptureAtSafePoint(),content.MechanicalHash);dto.lastReset.powers=new[]{"P001","P001"};
            Assert.Throws<InvalidOperationException>(()=>dto.ToState(content,versions));
            dto=GameSnapshotDto.FromState(s.CaptureAtSafePoint(),content.MechanicalHash);dto.lastReset.kept=Array.Empty<bool>();
            Assert.Throws<InvalidOperationException>(()=>dto.ToState(content,versions));
        }
        [Test] public void PublishingSaveSucceedsEvenWhenOldGenerationCannotBePruned()
        {
            string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"ibm-reset-commit-"+Guid.NewGuid().ToString("N"));
            try
            {
                var store=new FileSaveStore(folder);store.Commit(new byte[]{1});store.Commit(new byte[]{2});store.Commit(new byte[]{3});
                var oldest=System.IO.Directory.GetFiles(folder,"save-*.bin").OrderBy(x=>x,StringComparer.Ordinal).First();
                using(var locked=new System.IO.FileStream(oldest,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.None))
                    Assert.DoesNotThrow(()=>store.Commit(new byte[]{4}));
                Assert.That(store.ReadCandidatesNewestFirst()[0],Is.EqualTo(new byte[]{4}));
            }
            finally
            {
                string absolute=System.IO.Path.GetFullPath(folder),temp=System.IO.Path.GetFullPath(System.IO.Path.GetTempPath());
                if(!absolute.StartsWith(temp,StringComparison.OrdinalIgnoreCase)||!System.IO.Path.GetFileName(absolute).StartsWith("ibm-reset-commit-",StringComparison.Ordinal))throw new InvalidOperationException("Unexpected test cleanup path.");
                if(System.IO.Directory.Exists(absolute))System.IO.Directory.Delete(absolute,true);
            }
        }
        [Test] public void BeforeFirstResetCodecUsesExplicitAbsenceMarkerForUnityEmptyNestedObjects()
        {
            var s=new GameSession(State(),content);var decoded=new UnityJsonSaveCodec().Decode(Encode(s),content,versions);
            Assert.That(decoded.Account.LastReset,Is.Null);Assert.That(new GameSession(decoded,content).ReadResetResult(balance),Is.Null);
            var dto=GameSnapshotDto.FromState(s.CaptureAtSafePoint(),content.MechanicalHash);dto.lastReset=new ResetReceiptDto();
            Assert.That(dto.hasResetReceipt,Is.False);Assert.That(dto.ToState(content,versions).Account.LastReset,Is.Null);
            dto.hasResetReceipt=true;Assert.Throws<InvalidOperationException>(()=>dto.ToState(content,versions));
        }
    }
}
