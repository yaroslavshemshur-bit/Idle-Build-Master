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
    public sealed class WorldCommandTests
    {
        ContentCatalog content;BalanceCatalog balance;VersionStamp versions;
        [SetUp] public void Setup()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameContentAsset>("Assets/Project/Content/Authoring/GameContent.asset");
            balance=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>("Assets/Project/Content/Authoring/Tuning/BalanceTuning.asset").Compile();
            content=source.Compile(new HashSet<EffectOperation>((EffectOperation[])Enum.GetValues(typeof(EffectOperation))),balance);
            versions=new VersionStamp(GameSnapshotDto.CurrentSchemaVersion,1,1,Pcg32.AlgorithmVersion,source.contentVersion);
        }
        GameState State()=>new GameState(new AccountState("world-test"),new RunState("world-run",content.StartingStageId),new CombatState(),versions,SessionRandomState.Create(55),new OfflineAccountingState());
        byte[] Encode(GameSession s)=>new UnityJsonSaveCodec().Encode(s.CaptureAtSafePoint(),content);
        FarmStageCommand Farm(GameSession s,string target=null,string run=null,string current=null)=>new FarmStageCommand(Guid.NewGuid().ToString("N"),s.ReadView().Revision,run??"world-run",current??content.StartingStageId.Value,new ContentId(target??content.StartingStageId.Value));
        [Test] public void ProjectionNeverChangesSnapshot()
        {var s=new GameSession(State(),content);var before=Encode(s);for(int i=0;i<8;i++)s.ReadWorldScreen();CollectionAssert.AreEqual(before,Encode(s));Assert.AreEqual(content.Locations.Count,s.ReadWorldScreen().Locations.Count);Assert.AreEqual(11,s.ReadWorldScreen().Locations[0].Stages.Count);}
        [Test] public void SuccessfulFarmStartsFreshEncounterAndTurnsOffAutoPush()
        {var s=new GameSession(State(),content);Assert.AreEqual(CommandStatus.Applied,s.Execute(Farm(s),purchaseBalance:balance).Status);var state=s.CaptureAtSafePoint();Assert.IsFalse(state.Run.AutoPush);Assert.IsTrue(state.Combat.Active);Assert.IsNotEmpty(state.Combat.PendingEvents);}
        [Test] public void InaccessibleFarmLeavesAllStateUnchanged()
        {var s=new GameSession(State(),content);var before=Encode(s);Assert.AreEqual("StageNotAccessible",s.Execute(Farm(s,"location-01.stage-03"),purchaseBalance:balance).Reason);CollectionAssert.AreEqual(before,Encode(s));}
        [Test] public void UnknownTargetRejectedWithoutMutation()
        {var s=new GameSession(State(),content);var before=Encode(s);Assert.AreEqual("UnknownStage",s.Execute(Farm(s,"not-authored"),purchaseBalance:balance).Reason);CollectionAssert.AreEqual(before,Encode(s));}
        [Test] public void PreviousStageMustBeCompleted()
        {
            var state=State();state.Run.CompletedStages.Add(content.StartingStageId);
            var s=new GameSession(state,content);
            Assert.AreEqual(CommandStatus.Applied,s.Execute(Farm(s),purchaseBalance:balance).Status);
            var next=s.ReadWorldScreen().Locations[0].Stages[1];
            Assert.IsTrue(next.Accessible&&next.EnablesAutoPush);
            Assert.AreEqual(CommandStatus.Applied,s.Execute(Farm(s,next.Id),purchaseBalance:balance).Status);
            Assert.IsTrue(s.ReadWorldScreen().AutoPush);
            Assert.AreEqual(CommandStatus.Applied,s.Execute(Farm(s,content.StartingStageId.Value,current:next.Id),purchaseBalance:balance).Status);
            Assert.IsFalse(s.ReadWorldScreen().AutoPush);
        }
        [Test] public void StaleRunRejected()
        {var s=new GameSession(State(),content);var before=Encode(s);Assert.AreEqual("StaleWorldTarget",s.Execute(Farm(s,run:"discarded-run"),purchaseBalance:balance).Reason);CollectionAssert.AreEqual(before,Encode(s));}
        [Test] public void StaleCurrentTargetRejected()
        {var s=new GameSession(State(),content);Assert.AreEqual("StaleWorldTarget",s.Execute(Farm(s,current:"location-01.stage-02"),purchaseBalance:balance).Reason);}
        [Test] public void MandatoryChoiceRejectsFarm()
        {var state=State();state.Run.PendingPowerOffer.Add(content.Powers.Keys.First());var s=new GameSession(state,content);Assert.AreEqual("PowerChoiceRequired",s.Execute(Farm(s),purchaseBalance:balance).Reason);Assert.IsTrue(s.CaptureAtSafePoint().Run.AutoPush);}
        [Test] public void BossRequiresStageTenAndCannotBeFarmedAfterClear()
        {var state=State();var s=new GameSession(state,content);Assert.AreEqual("StageNotAccessible",s.Execute(Farm(s,"location-01.boss"),purchaseBalance:balance).Reason);state.Run.CompletedStages.Add(new ContentId("location-01.stage-10"));s=new GameSession(state,content);Assert.AreEqual(CommandStatus.Applied,s.Execute(Farm(s,"location-01.boss"),purchaseBalance:balance).Status);state.Run.CompletedStages.Add(new ContentId("location-01.boss"));s=new GameSession(state,content);Assert.AreEqual("BossAlreadyCompleted",s.Execute(Farm(s,"location-01.boss"),purchaseBalance:balance).Reason);}
        [Test] public void PersistedFarmRestoresTargetAutoPushAndFreshCombat()
        {var s=new GameSession(State(),content);byte[] saved=null;Assert.AreEqual(CommandStatus.Applied,s.ExecutePersisted(Farm(s),snapshot=>saved=new UnityJsonSaveCodec().Encode(snapshot,content),balance).Status);var restored=new GameSession(new UnityJsonSaveCodec().Decode(saved,content,versions),content);Assert.IsFalse(restored.CaptureAtSafePoint().Run.AutoPush);Assert.IsTrue(restored.CaptureAtSafePoint().Combat.Active);Assert.AreEqual(s.ReadWorldScreen().CurrentStageId,restored.ReadWorldScreen().CurrentStageId);}
        [Test] public void PersistenceFailureRollsBackCombatAndAutoPush()
        {var s=new GameSession(State(),content);var before=Encode(s);Assert.Throws<System.IO.IOException>(()=>s.ExecutePersisted(Farm(s),_=>throw new System.IO.IOException("test"),balance));CollectionAssert.AreEqual(before,Encode(s));}
        [Test] public void AlreadyEarnedRewardsRemainAndAbandonedFightPaysNothing()
        {var state=State();state.Run.CompletedStages.Add(content.StartingStageId);state.Run.StageRequiredClears[content.StartingStageId]=10;var s=new GameSession(state,content);s.Execute(Farm(s),purchaseBalance:balance);var prior=s.CaptureAtSafePoint();s.Execute(Farm(s,"location-01.stage-02"),purchaseBalance:balance);var after=s.CaptureAtSafePoint();Assert.AreEqual(prior.Run.Exp,after.Run.Exp);CollectionAssert.AreEquivalent(prior.Run.CompletedStages,after.Run.CompletedStages);Assert.AreEqual(0,after.Run.PendingEquipment.Count);Assert.AreNotEqual(prior.Combat.EncounterId,after.Combat.EncounterId);}
        [Test] public void NamedFindsAreHiddenUntilActuallyDiscovered()
        {var state=State();var s=new GameSession(state,content);var row=s.ReadWorldScreen().Locations[0].Stages[0];Assert.IsTrue(row.UnknownFinds);Assert.IsEmpty(row.KnownFinds);state.Account.CollectionHistory.NamedItems.Add(new ContentId("hobgoblin-bulwark"));s=new GameSession(state,content);row=s.ReadWorldScreen().Locations[0].Stages[0];CollectionAssert.Contains(row.KnownFinds,"hobgoblin-bulwark");state.Account.CollectionHistory.NamedItems.UnionWith(content.Items.Keys);s=new GameSession(state,content);Assert.IsFalse(s.ReadWorldScreen().Locations[0].Stages[0].UnknownFinds);}
        [Test] public void DuplicateOperationCannotRestartEncounterAgain()
        {var s=new GameSession(State(),content);var command=Farm(s);s.Execute(command,purchaseBalance:balance);var before=Encode(s);Assert.AreEqual(CommandStatus.AlreadyApplied,s.Execute(command,purchaseBalance:balance).Status);CollectionAssert.AreEqual(before,Encode(s));}
    }
}
