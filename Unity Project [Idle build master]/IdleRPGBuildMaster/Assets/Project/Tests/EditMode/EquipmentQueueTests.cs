using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
using UnityEditor;
using IBM.Presentation.UI;
using UnityEngine.EventSystems;

namespace IBM.Tests.EditMode
{
    public sealed class EquipmentQueueTests
    {
        ContentCatalog content;BalanceCatalog balance;VersionStamp versions;
        [SetUp] public void Setup()
        {
            var asset=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            content=asset.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,asset.contentVersion);
        }
        GameState State(ContentId? stageId=null)
        {
            var selected=stageId??content.StartingStageId;
            var account=new AccountState("queue-test");account.DiscoveredStages.Add(selected);
            return new GameState(account,new RunState("queue-run",selected),new CombatState(),versions,SessionRandomState.Create(55),new OfflineAccountingState());
        }
        ItemInstanceState Item(ulong id,int level=70,string definition="procedural-head")=>new ItemInstanceState
        {InstanceId=id,DefinitionId=new ContentId(definition),ItemLevel=level,Procedural=true,Rarity=ItemRarity.Common,
            AffixIds=new[]{new ContentId("affix.vitality")},SourceLocationId=content.Stages[content.StartingStageId].LocationId};
        GameSession Pending(int count=3)
        {
            var state=State();
            for(ulong i=1;i<=(ulong)count;i++){state.Run.Inventory.Add(Item(i,(int)i*10));state.Run.PendingEquipment.Add(i);}
            state.Run.NextItemSequence=(ulong)count+1;return new GameSession(state,content);
        }
        ResolveEquipmentCommand Decision(GameSession session,ulong id,bool sell,string operation=null,string run=null,long? revision=null)=>
            new ResolveEquipmentCommand(operation??Guid.NewGuid().ToString(),revision??session.ReadView().Revision,run??session.ReadPendingEquipment(balance).RunId,id,sell);
        [Test] public void OldestFirstQuoteAndReadDoNotMutateStateOrRng()
        {
            var session=Pending();var codec=new UnityJsonSaveCodec();var before=codec.Encode(session.CaptureAtSafePoint(),content);
            var read=session.ReadPendingEquipment(balance);
            Assert.That(read.Count,Is.EqualTo(3));Assert.That(read.Candidate.InstanceId,Is.EqualTo(1));
            Assert.That(read.SaleExp,Is.EqualTo(GameNumber.FromInt64(10)));
            Assert.That(read.Candidate.SourceLocationId,Is.EqualTo(content.Stages[content.StartingStageId].LocationId.Value));
            Assert.That(codec.Encode(session.CaptureAtSafePoint(),content),Is.EqualTo(before));
        }
        [Test] public void SaleIsAtomicDeduplicatedAndNeverChangesEquippedGear()
        {
            var session=Pending();var state=session.CaptureAtSafePoint();state.Run.Inventory.Add(Item(10));state.Run.NextItemSequence=11;state.Run.EquippedItems["Head"]=10;
            session=new GameSession(state,content);var command=Decision(session,1,true,"sale");
            Assert.That(session.Execute(command).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.Execute(command).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            Assert.That(session.Execute(Decision(session,1,false)).Status,Is.EqualTo(CommandStatus.Rejected));
            var after=session.CaptureAtSafePoint();Assert.That(after.Run.Exp,Is.EqualTo(GameNumber.FromInt64(10)));
            Assert.That(after.Run.EquippedItems["Head"],Is.EqualTo(10));Assert.That(after.Run.Inventory.Any(x=>x.InstanceId==1),Is.False);
            Assert.That(session.ReadPendingEquipment(balance).Candidate.InstanceId,Is.EqualTo(2));
        }
        [TestCase(false)]
        [TestCase(true)]
        public void ExpCreditWithReservePowerRebasesTheLiveHeroAndCanBeSaved(bool developmentGrant)
        {
            var state = Pending().CaptureAtSafePoint();
            var power = new ContentId("N53");
            state.Run.OwnedPowers.Add(power);
            state.Account.UnlockedPowers.Add(power);
            var combat = new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            var hero = combat.Actors.Single(actor=>actor.IsHero);
            var two = GameNumber.FromInt64(2);
            hero.Hp = hero.MaxHp.Divide(two);
            state = new GameState(state.Account,state.Run,combat,versions,state.Random,state.Offline);
            var session = new GameSession(state,content);
            var stats = new CatalogHeroStatSnapshotProvider(content,balance);
            var transition = new CombatBuildTransition(stats,new RelativeCombatClockAdjustment(balance,0,1));
            GameCommand command = developmentGrant
                ? (GameCommand)new DevelopmentGrantCommand("credit",state.Revision,false,10)
                : Decision(session,1,true,"credit");
            Assert.That(session.Execute(command).Status,Is.EqualTo(CommandStatus.Rejected));
            Assert.That(session.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.Zero));

            Assert.That(session.Execute(command,transition).Status,Is.EqualTo(CommandStatus.Applied));
            var after = session.CaptureAtSafePoint();
            var updatedHero = after.Combat.Actors.Single(actor=>actor.IsHero);
            Assert.That(after.Run.Exp,Is.EqualTo(GameNumber.FromInt64(10)));
            Assert.That(updatedHero.MaxHp,Is.EqualTo(stats.Resolve(after).MaxHp));
            Assert.That(updatedHero.MaxHp.CompareTo(hero.MaxHp),Is.GreaterThan(0));
            Assert.That(updatedHero.Hp,Is.EqualTo(updatedHero.MaxHp.Divide(two)));
            Assert.That(updatedHero.RegenAnchorHp,Is.EqualTo(updatedHero.Hp));

            var codec = new UnityJsonSaveCodec();
            Assert.That(codec.Decode(codec.Encode(after,content),content,versions).Combat.Actors.Single(actor=>actor.IsHero).MaxHp,
                Is.EqualTo(updatedHero.MaxHp));
        }
        [Test] public void EquipRemovesOldInstanceAndQueueEntryWithoutSalePayment()
        {
            var session=Pending();var state=session.CaptureAtSafePoint();state.Run.Inventory.Add(Item(10));state.Run.NextItemSequence=11;state.Run.EquippedItems["Head"]=10;
            session=new GameSession(state,content);Assert.That(session.Execute(Decision(session,1,false)).Status,Is.EqualTo(CommandStatus.Applied));
            var after=session.CaptureAtSafePoint();Assert.That(after.Run.EquippedItems["Head"],Is.EqualTo(1));
            Assert.That(after.Run.Inventory.Any(x=>x.InstanceId==10),Is.False);Assert.That(after.Run.PendingEquipment,Is.EqualTo(new ulong[]{2,3}));
            Assert.That(after.Run.Exp,Is.EqualTo(GameNumber.Zero));Assert.That(session.Execute(Decision(session,1,true)).Status,Is.EqualTo(CommandStatus.Rejected));
        }
        [Test] public void StaleRunRevisionAndDirectPendingEquipAreRejectedWithoutMutation()
        {
            var session=Pending();long revision=session.ReadView().Revision;
            Assert.That(session.Execute(Decision(session,3,true,run:"old-run")).Reason,Is.EqualTo("StaleRun"));
            Assert.That(session.Execute(Decision(session,3,true,revision:revision+1)).Reason,Is.EqualTo("StaleRevision"));
            Assert.That(session.Execute(Decision(session,3,true)).Reason,Is.EqualTo("CandidateNoLongerCurrent"));
            Assert.That(session.Execute(new EquipItemCommand("bypass",revision,3)).Reason,Is.EqualTo("UsePendingEquipmentDecision"));
            Assert.That(session.Execute(new SetItemLockCommand("lock",revision,3,true)).Reason,Is.EqualTo("ItemLockUnavailable"));
            Assert.That(session.Execute(new UnequipItemCommand("stash",revision,"Head")).Reason,Is.EqualTo("UnequipStorageUnavailable"));
            Assert.That(session.ReadView().Revision,Is.EqualTo(revision));Assert.That(session.ReadPendingEquipment(balance).Count,Is.EqualTo(3));
        }
        [Test] public void SaveLoadKeepsUnfinishedQueueOrderProvenanceAndCombat()
        {
            var session=Pending();var state=session.CaptureAtSafePoint();
            state=new GameState(state.Account,state.Run,new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat,state.Versions,state.Random,state.Offline);
            var codec=new UnityJsonSaveCodec();var loaded=codec.Decode(codec.Encode(state,content),content,versions);
            Assert.That(loaded.Run.PendingEquipment,Is.EqualTo(state.Run.PendingEquipment));
            Assert.That(loaded.Run.Inventory.Select(x=>x.SourceLocationId),Is.EqualTo(state.Run.Inventory.Select(x=>x.SourceLocationId)));
            Assert.That(loaded.Combat.EncounterId,Is.EqualTo(state.Combat.EncounterId));Assert.That(loaded.Combat.PendingEvents,Is.EqualTo(state.Combat.PendingEvents));
            var resumed=new GameSession(loaded,content);Assert.That(resumed.ReadPendingEquipment(balance).Candidate.InstanceId,Is.EqualTo(1));
        }
        sealed class Rewards:IEncounterRewardPolicy
        {
            readonly ItemInstanceState item;public Rewards(ItemInstanceState value){item=value;}
            public EncounterRewardPlan Resolve(EncounterDefinition encounter,GameState state,IRandomStream rng)=>new EncounterRewardPlan(GameNumber.One,new[]{item.Copy()});
        }
        [Test] public void OnlineRewardCreditsOnePendingDropWithSourceOnlyOnce()
        {
            // The starting Stage has no loot profile. Select an authored Stage
            // with a Stage-end reward so the fixture exercises the drop path.
            var stage=content.Stages.Values.First(s=>!s.IsBossStage&&
                content.RewardProfiles.ContainsKey(s.EncounterIds[s.EncounterIds.Count-1]));
            var state=State(stage.Id);
            state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters-1;
            var prepared=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            Assert.That(content.RewardProfiles.ContainsKey(prepared.EncounterId)||
                !string.IsNullOrEmpty(content.Encounters[prepared.EncounterId].LootTableId.Value),Is.True);
            foreach(var actor in prepared.Actors)if(!actor.IsHero){actor.Hp=GameNumber.Zero;actor.Life=ActorLifeState.Dead;}
            Set(prepared,"Active",false);
            state=new GameState(state.Account,state.Run,prepared,versions,state.Random,state.Offline);
            var session=new GameSession(state,content);var policy=new Rewards(Item(0));
            var result=session.ResolveEncounterClear(policy);Assert.That(result.ItemsGranted.Count,Is.EqualTo(1));
            Assert.That(session.ReadPendingEquipment(balance).Count,Is.EqualTo(1));
            Assert.That(result.ItemsGranted[0].SourceLocationId,Is.EqualTo(stage.LocationId));
            Assert.That(session.ReadPendingEquipment(balance).Candidate.SourceLocationId,Is.EqualTo(stage.LocationId.Value));
            Assert.That(session.ResolveEncounterClear(policy).Applied,Is.False);
            var counters=new Dictionary<ContentId,long>(session.CaptureAtSafePoint().Account.CollectionCounters);
            session.Execute(Decision(session,1,true));Assert.That(session.CaptureAtSafePoint().Account.CollectionCounters,Is.EqualTo(counters));
        }
        [Test] public void OfflineDropsAreOldestFirstAndSecondSettlementIsNoOp()
        {
            var state=State();var stage=content.Stages[content.StartingStageId];
            state.Run.CompletedStages.Add(stage.Id);state.Run.CompletedStageOrder.Add(stage.Id);state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters;
            var session=new GameSession(state,content);
            Assert.That(session.Execute(new SelectOfflineTargetCommand("target",0,stage.Id)).Status,Is.EqualTo(CommandStatus.Applied));
            var departure=new DateTime(2026,10,29,0,0,0,DateTimeKind.Utc);session.MarkOfflineDeparture(departure);
            var result=session.SettleOfflineReturn(departure.AddHours(1),balance,new Rewards(Item(0)));
            Assert.That(result.ItemsGranted,Is.GreaterThan(1));
            Assert.That(session.ReadPendingEquipment(balance).Count,Is.Zero);
            var offer=session.ReadAdvertisements().Offer;
            Assert.That(offer.Batches[0].Items.Count,Is.EqualTo(result.ItemsGranted));
            Assert.That(session.Execute(new ClaimOfflineRewardCommand("claim-queue",session.ReadView().Revision,offer.Sequence)).Status,Is.EqualTo(CommandStatus.Applied));
            var read=session.ReadPendingEquipment(balance);
            Assert.That(read.Candidate.InstanceId,Is.EqualTo(1));
            Assert.That(session.SettleOfflineReturn(departure.AddHours(1),balance,new Rewards(Item(0))).Applied,Is.False);
            Assert.That(session.ReadPendingEquipment(balance).Count,Is.EqualTo(read.Count));
        }
        [Test] public void NewRunDeletesPendingDecisionsAndOldRunIdCannotResolveNewIds()
        {
            var session=Pending();Assert.That(session.Execute(new StartNewRunCommand("reset",0,"new-run",77,DateTime.UtcNow)).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadPendingEquipment(balance).Count,Is.Zero);Assert.That(session.CaptureAtSafePoint().Run.Inventory,Is.Empty);
            Assert.That(session.Execute(Decision(session,1,true,run:"queue-run")).Reason,Is.EqualTo("StaleRun"));
        }
        [Test] public void PendingPowerChoiceDoesNotStopCombatAndLiveEquipRebasesHp()
        {
            var state=State();var first=content.Locations.Values.SelectMany(x=>x.Milestones).First(x=>x.Kind==ProgressMilestoneKind.PowerChoice&&x.FixedOfferOptions.Count>0);
            state.Account.UnlockedPowers.UnionWith(first.FixedOfferOptions);state.Run.TriggeredMilestones.Add(first.Id);state.Run.PendingPowerChoiceMilestones.Add(first.Id);
            state.Run.Inventory.Add(Item(1));state.Run.PendingEquipment.Add(1);state.Run.NextItemSequence=2;
            var session=new GameSession(state,content);var loop=new CatalogGameplayLoop(session,content,balance,new NearestCombatTargetPolicy(),new WeightedPowerOfferPolicy(content,balance),
                new CatalogEncounterRewardPolicy(content,new ProceduralGearGenerator(content,balance)),HeroDownedAttackClockPolicy.AttackImmediatelyOnRevive,0,1,2,3,10000);
            loop.Advance(SimDuration.FromSeconds(.1));Assert.That(session.CombatMicroseconds,Is.GreaterThan(0));
            Assert.That(session.ReadHeroScreen(balance,1).PowerOffer.Count,Is.GreaterThan(0));
            var hp=session.CaptureAtSafePoint().Combat.Actors.Single(x=>x.IsHero).MaxHp;
            var transition=new CombatBuildTransition(new CatalogHeroStatSnapshotProvider(content,balance),new RelativeCombatClockAdjustment(balance,0,1));
            Assert.That(session.Execute(Decision(session,1,false),transition).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.CaptureAtSafePoint().Combat.Actors.Single(x=>x.IsHero).MaxHp.CompareTo(hp),Is.GreaterThan(0));
            long before=session.CombatMicroseconds;loop.Advance(SimDuration.FromSeconds(.1));Assert.That(session.CombatMicroseconds,Is.GreaterThan(before));
        }
        [Test] public void EveryRarityUsesApprovedAffixCount()
        {
            var generator=new ProceduralGearGenerator(content,balance);
            for(int rarity=1;rarity<=6;rarity++)
            {
                var weights=Enumerable.Range(1,6).Select(i=>i==rarity?1d:0d).ToArray();
                var roll=new RewardRollDefinition(new ContentId("test-roll"),1,1,70,true,weights);
                var item=generator.Generate(new ContentId("procedural-head"),roll,new Pcg32(55,7));
                Assert.That(item.AffixIds.Length,Is.EqualTo(new[]{1,1,2,2,3,3}[rarity-1]));
            }
        }
        sealed class FailedTransition:IEquipmentTransitionPolicy
        {public void Apply(GameState before,GameState after,string slot)=>throw new InvalidOperationException("Injected transition failure");}
        [Test] public void FailedLiveTransitionLeavesTheWholeDecisionUnapplied()
        {
            var source=Pending(1).CaptureAtSafePoint();var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(source).Combat;
            var session=new GameSession(new GameState(source.Account,source.Run,combat,versions,source.Random,source.Offline),content);
            var codec=new UnityJsonSaveCodec();var before=codec.Encode(session.CaptureAtSafePoint(),content);
            Assert.Throws<InvalidOperationException>(()=>session.Execute(Decision(session,1,false),new FailedTransition()));
            Assert.That(codec.Encode(session.CaptureAtSafePoint(),content),Is.EqualTo(before));
        }
        [Test] public void RebindingBetweenPointerDownAndClickCannotResolveAnotherCard()
        {
            var prefab=PrefabUtility.LoadPrefabContents("Assets/Project/Prefabs/UI/EquipmentSwap/EquipmentSwapPanel.prefab");
            try
            {
                var panel=prefab.GetComponent<EquipmentSwapPresenter>();var guard=panel.equip.gameObject.AddComponent<EquipmentDecisionGuard>();guard.owner=panel;
                var first=new EquippedItemData("Head","procedural-head",1,10,ItemRarity.Common,true,Array.Empty<EquipmentStatData>(),Array.Empty<string>());
                var next=new EquippedItemData("Head","procedural-head",2,20,ItemRarity.Common,true,Array.Empty<EquipmentStatData>(),Array.Empty<string>());
                panel.Bind(new EquipmentSwapData(null,first,GameNumber.FromInt64(10)));
                guard.OnPointerDown(new PointerEventData(null){button=PointerEventData.InputButton.Left});
                panel.Bind(new EquipmentSwapData(null,next,GameNumber.FromInt64(20)));Assert.That(guard.Accept(),Is.False);
                guard.OnPointerDown(new PointerEventData(null){button=PointerEventData.InputButton.Left});Assert.That(guard.Accept(),Is.True);
            }
            finally{PrefabUtility.UnloadPrefabContents(prefab);}
        }
        [Test] public void DevelopmentEpochClearsOldGenerationsOnceWithoutDeletingOtherFiles()
        {
            string path=Path.Combine(Path.GetTempPath(),"ibm-queue-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(path);
            try
            {
                var store=new FileSaveStore(path);store.Commit(new byte[]{1});File.WriteAllText(Path.Combine(path,"other.txt"),"keep");
                store.PrepareDevelopmentSchema(3);Assert.That(store.ReadCandidatesNewestFirst(),Is.Empty);
                Assert.That(File.ReadAllText(Path.Combine(path,"other.txt")),Is.EqualTo("keep"));
                store.Commit(new byte[]{2});store.PrepareDevelopmentSchema(3);Assert.That(store.ReadCandidatesNewestFirst().Single(),Is.EqualTo(new byte[]{2}));
            }
            finally{foreach(var file in Directory.GetFiles(path))File.Delete(file);Directory.Delete(path);}
        }
        static void Set(object value,string property,object data)=>value.GetType().GetProperty(property,BindingFlags.Public|BindingFlags.Instance).SetValue(value,data);
    }
}
