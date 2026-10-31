using System;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class R103RewardTests
    {
        BalanceCatalog balance; ContentCatalog content; readonly UnityJsonSaveCodec codec=new UnityJsonSaveCodec();
        [SetUp] public void Setup(){balance=R10Fixture.Balance();content=R10Fixture.Content(balance);}
        GameState State()
        {
            var s=R10Fixture.State(content,GameNumber.Create(1,1000));
            R10Fixture.Set(s.Account,"ResetPoints",GameNumber.Create(1,1000));
            R10Fixture.Set(s.Account,"CompletedRunCount",1L);R10Fixture.Set(s.Account,"ResetUnlocked",true);
            return s;
        }
        byte[] Bytes(GameSession s)=>codec.Encode(s.CaptureAtSafePoint(),content);
        GameSession Load(GameSession s)=>new GameSession(codec.Decode(Bytes(s),content,R10Fixture.Versions),content);
        void Evict(GameSession s){for(int i=0;i<1025;i++)s.Execute(new SetAutoPushCommand("r103-reward-fill-"+i,s.ReadView().Revision,false));}
        sealed class TinyReward:IEncounterRewardPolicy
        {
            public EncounterRewardPlan Resolve(EncounterDefinition encounter,GameState snapshot,IRandomStream random)
            {random.NextUInt32();return new EncounterRewardPlan(GameNumber.One,Array.Empty<ItemInstanceState>());}
        }
        [Test]
        public void TinyEncounterRewardKeepsDurableMarkerAndCannotReplay()
        {
            var state=State();var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            foreach(var actor in combat.Actors)if(!actor.IsHero){actor.Hp=GameNumber.Zero;actor.Life=ActorLifeState.Dead;}
            R10Fixture.Set(combat,"Active",false);
            var s=new GameSession(new GameState(state.Account,state.Run,combat,state.Versions,state.Random,state.Offline),content);
            var reward=new TinyReward();Assert.That(s.ResolveEncounterClear(reward).Applied,Is.True);
            Assert.That(s.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.Create(1,1000)));
            Assert.That(s.CaptureAtSafePoint().Combat.EncounterRewardClaimed,Is.True);
            Assert.That(s.ResolveEncounterClear(reward).Applied,Is.False);
            s=Load(s);Evict(s);s=Load(s);var before=Bytes(s);
            Assert.That(s.ResolveEncounterClear(reward).Applied,Is.False);CollectionAssert.AreEqual(before,Bytes(s));
        }
        [Test]
        public void TinyOfflineRewardKeepsPaidBoundaryAcrossEvictionAndClockRollback()
        {
            var state=State();var stage=content.Stages[content.StartingStageId];
            state.Run.CompletedStages.Add(stage.Id);state.Run.CompletedStageOrder.Add(stage.Id);state.Run.StageRequiredClears[stage.Id]=stage.BaseRequiredEncounters;
            var s=new GameSession(state,content);s.Execute(new SelectOfflineTargetCommand("r103-offline-target",s.ReadView().Revision,stage.Id));
            var start=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);s.MarkOfflineDeparture(start);
            var reward=new TinyReward();var paid=s.SettleOfflineReturn(start.AddHours(1),balance,reward);
            Assert.That(paid.VirtualClears,Is.Positive);Assert.That(paid.ExpGranted.Coefficient.Sign,Is.Positive);
            Assert.That(s.CaptureAtSafePoint().Run.Exp,Is.EqualTo(GameNumber.Create(1,1000)));
            Assert.That(s.SettleOfflineReturn(start.AddHours(1),balance,reward).Applied,Is.False);
            s=Load(s);Evict(s);s=Load(s);var before=Bytes(s);
            Assert.That(s.SettleOfflineReturn(start.AddHours(1),balance,reward).Applied,Is.False);CollectionAssert.AreEqual(before,Bytes(s));
            ulong rng=s.CaptureAtSafePoint().Random.Offline.State;
            s.MarkOfflineDeparture(start);var duplicate=s.SettleOfflineReturn(start.AddHours(1),balance,reward);
            Assert.That(duplicate.VirtualClears,Is.Zero);Assert.That(s.CaptureAtSafePoint().Random.Offline.State,Is.EqualTo(rng));
        }
        [Test]
        public void TinyResetRewardKeepsReceiptAndRunGuardAfterOperationEviction()
        {
            var state=State();R10Fixture.Set(state.Run,"HighestResetDepth",50);
            var s=new GameSession(state,content);var data=s.ReadResetPreparation(balance);
            var c=new ConfirmResetCommand("r103-reset-reward",s.ReadView().Revision,data.RunId,data.ContextId,Array.Empty<ContentId>(),
                "r103-paid-run",123,new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc));
            Assert.That(s.Execute(c,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(s.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(GameNumber.Create(1,1000)));
            Assert.That(s.CaptureAtSafePoint().Account.LastReset.Reward.Coefficient.Sign,Is.Positive);
            Assert.That(s.Execute(c,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.AlreadyApplied));
            s=Load(s);Evict(s);s=Load(s);var before=Bytes(s);
            Assert.That(s.Execute(c,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Rejected));
            var stale=new ConfirmResetCommand("r103-stale-reset",s.ReadView().Revision,c.RunId,c.ContextId,c.SelectedPowers,
                "r103-should-not-exist",123,c.StartedAtUtc);
            Assert.That(s.Execute(stale,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Rejected));
            CollectionAssert.AreEqual(before,Bytes(s));
        }
    }
}
