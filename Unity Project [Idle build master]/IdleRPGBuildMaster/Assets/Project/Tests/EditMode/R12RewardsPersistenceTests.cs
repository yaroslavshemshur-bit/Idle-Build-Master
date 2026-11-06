using System;
using System.IO;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using IBM.Presentation;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class R12RewardsPersistenceTests
    {
        string directory;BalanceCatalog balance;ContentCatalog content;UnityJsonSaveCodec codec;
        static readonly long Day=new DateTime(2026,10,31,12,0,0,DateTimeKind.Utc).Ticks;
        [SetUp]public void Setup(){directory=Path.Combine(Path.GetTempPath(),"ibm-r12-"+Guid.NewGuid().ToString("N"));balance=R10Fixture.Balance();content=R10Fixture.Content(balance);codec=new UnityJsonSaveCodec(new CarrySaveCompatibility(content));}
        [TearDown]public void Cleanup(){string full=Path.GetFullPath(directory);if(!full.StartsWith(Path.GetFullPath(Path.GetTempPath()),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(full).StartsWith("ibm-r12-"))throw new InvalidOperationException();if(Directory.Exists(full))Directory.Delete(full,true);}
        SaveCoordinator Coordinator(ISaveStore store=null)=>new SaveCoordinator(codec,store??new FileSaveStore(directory),content,R10Fixture.Versions);
        GameState State()=>R10Fixture.State(content,GameNumber.Create(1,1000));
        byte[] Old(int tiers=6,int numeric=2)
        {
            var s=State();s.Account.CollectionCounters[new ContentId("C001")]=1000000;s.Account.CollectionCounters[new ContentId("C002")]=1000000;
            if(tiers>=3)s.Account.CollectionClaims[new ContentId("C001")]=3;if(tiers>=6)s.Account.CollectionClaims[new ContentId("C002")]=3;
            R10Fixture.Set(s.Account,"CompletedRunCount",25L);R10Fixture.Set(s.Account,"ResetPoints",GameNumber.Create(1,1000));
            var old=new GameState(s.Account,s.Run,s.Combat,new VersionStamp(3,2,numeric,1,s.Versions.Content),s.Random,s.Offline);
            return codec.Encode(old,content);
        }
        [Test]public void LegacyRewardsProfileIsRejectedWithoutReplacingFiles()
        {
            var old=Old();var store=new FileSaveStore(directory);store.Commit(old);store.Commit(old);store.Commit(old);
            Assert.Throws<IncompatibleSaveException>(()=>Coordinator().RestoreOrThrow());
            var candidates=store.ReadCandidatesNewestFirst();Assert.That(candidates.Count,Is.EqualTo(3));
            foreach(var candidate in candidates)CollectionAssert.AreEqual(old,candidate);
        }
        [TestCase(SaveWriteStage.BeforePublish)][TestCase(SaveWriteStage.AfterPublish)]
        public void LegacyRewardsRejectionDoesNotStartMigrationWrite(SaveWriteStage fault)
        {
            var old=Old();new FileSaveStore(directory).Commit(old);
            var saves=Coordinator(new FileSaveStore(directory,(stage,path)=>{if(stage==fault)throw new IOException("migration fault");}));
            Assert.Throws<IncompatibleSaveException>(()=>saves.RestoreOrThrow());
            Assert.That(new FileSaveStore(directory).ReadCandidatesNewestFirst().Any(b=>b.SequenceEqual(old)),Is.True);
            Assert.Throws<IncompatibleSaveException>(()=>Coordinator().RestoreOrThrow());
        }
        [Test]public void NumericOneStillUnsupportedWithoutReplacingFiles()
        {var old=Old(0,1);new FileSaveStore(directory).Commit(old);Assert.Throws<IncompatibleSaveException>(()=>Coordinator().RestoreOrThrow());CollectionAssert.AreEqual(old,new FileSaveStore(directory).ReadCandidatesNewestFirst()[0]);}
        [TestCase(SaveWriteStage.BeforePublish)][TestCase(SaveWriteStage.AfterPublish)]
        public void DailyCommitFailureAndCommitThenException(SaveWriteStage fault)
        {
            bool armed=false;var store=new FileSaveStore(directory,(stage,path)=>{if(armed&&stage==fault)throw new IOException("daily fault");});var saves=Coordinator(store);
            var session=new GameSession(State(),content);saves.Save(session);armed=true;
            var command=new RewardTimeCommand("daily",session.ReadView().Revision,Day,Day,true,Day,1);
            if(fault==SaveWriteStage.BeforePublish){Assert.Throws<IOException>(()=>session.ExecutePersisted(command,saves.SaveSnapshot,balance));Assert.That(session.ReadRewards().Balance,Is.Zero);armed=false;}
            else Assert.That(session.ExecutePersisted(command,saves.SaveSnapshot,balance).Status,Is.EqualTo(CommandStatus.Applied));
            session.ExecutePersisted(command,saves.SaveSnapshot,balance);Assert.That(session.ReadRewards().Balance,Is.EqualTo(10));
            Assert.That(Coordinator().RestoreOrThrow().Account.Rewards.Balance,Is.EqualTo(10));
        }
        [TestCase(SaveWriteStage.BeforePublish)][TestCase(SaveWriteStage.AfterPublish)]
        public void DailyAdvertisementCommitFailureKeepsReceiptAtomic(SaveWriteStage fault)
        {
            bool armed=false;var store=new FileSaveStore(directory,(stage,path)=>{if(armed&&stage==fault)throw new IOException("daily ad fault");});var saves=Coordinator(store);
            var session=new GameSession(State(),content);
            session.ExecutePersisted(new RewardTimeCommand("clock",session.ReadView().Revision,Day,Day,true,Day),saves.SaveSnapshot,balance);
            var state=session.CaptureAtSafePoint();
            Assert.That(session.ExecutePersisted(new StartAdvertisementCommand("start",session.ReadView().Revision,state.Account.ProfileId,state.Run.RunId,session.ReadRewards().Period,0,"daily.crystals",utcTicks:Day),saves.SaveSnapshot,balance).Status,Is.EqualTo(CommandStatus.Applied));
            string attempt=session.ReadAdvertisements().Attempt.Id;
            var command=new AdvertisementCommand("resolve",session.ReadView().Revision,attempt,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess);
            armed=true;
            if(fault==SaveWriteStage.BeforePublish)
            {
                Assert.Throws<IOException>(()=>session.ExecutePersisted(command,saves.SaveSnapshot,balance));
                Assert.That(session.ReadRewards().Balance,Is.Zero);Assert.That(session.ReadRewards().ActiveClaimed,Is.False);
                var failed=Coordinator().RestoreOrThrow();Assert.That(failed.Account.Rewards.Balance,Is.Zero);
                session=new GameSession(failed,content);armed=false;
            }
            else Assert.That(session.ExecutePersisted(command,saves.SaveSnapshot,balance).Status,Is.EqualTo(CommandStatus.Applied));
            session.ExecutePersisted(command,saves.SaveSnapshot,balance);
            session=new GameSession(Coordinator().RestoreOrThrow(),content);
            Assert.That(session.ReadRewards().Balance,Is.EqualTo(10));Assert.That(session.ReadRewards().ActiveClaimed,Is.True);
            armed=false;
            session.ExecutePersisted(new AdvertisementCommand("repeat",session.ReadView().Revision,attempt,AdvertisementAction.Resolve,AdvertisementOutcome.VerifiedSuccess),saves.SaveSnapshot,balance);
            Assert.That(session.ReadRewards().Balance,Is.EqualTo(10));
        }
        [Test]public void CollectionClaimAllOwnEffectsAndThresholdsAreAtomic()
        {
            var state=State();state.Account.CollectionCounters[new ContentId("C001")]=1000;state.Account.CollectionCounters[new ContentId("C002")]=100;
            var session=new GameSession(state,content);var saves=Coordinator();saves.Save(session);
            var command=new ClaimCollectionCommand("all",session.ReadView().Revision);
            Assert.Throws<IOException>(()=>session.ExecutePersisted(command,_=>throw new IOException(),balance));
            Assert.That(session.CaptureAtSafePoint().Account.CollectionClaims,Is.Empty);Assert.That(session.ReadRewards().Balance,Is.Zero);
            Assert.That(session.ExecutePersisted(command,saves.SaveSnapshot,balance).Status,Is.EqualTo(CommandStatus.Applied));
            Assert.That(session.ReadRewards().CollectionTiers,Is.EqualTo(6));Assert.That(session.ReadRewards().Balance,Is.EqualTo(60));
            var restored=new GameSession(Coordinator().RestoreOrThrow(),content);for(int i=0;i<1025;i++)restored.Execute(new SetAutoPushCommand("evict"+i,restored.ReadView().Revision,false));
            Assert.That(restored.Execute(new ClaimCollectionCommand("new-id",restored.ReadView().Revision),purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(restored.ReadRewards().Balance,Is.EqualTo(60));
        }
        [Test]public void ActualResetTinyPayoutUsesPayoutNotRoundedBalance()
        {
            var s=State();R10Fixture.Set(s.Account,"CompletedRunCount",1L);R10Fixture.Set(s.Account,"ResetUnlocked",true);R10Fixture.Set(s.Account,"ResetPoints",GameNumber.Create(1,1000));R10Fixture.Set(s.Run,"HighestResetDepth",50);
            var session=new GameSession(s,content);var prep=session.ReadResetPreparation(balance);var saves=Coordinator();saves.Save(session);
            var c=new ConfirmResetCommand("reset",session.ReadView().Revision,prep.RunId,prep.ContextId,Array.Empty<ContentId>(),"next",123,new DateTime(Day,DateTimeKind.Utc));
            session.ExecutePersisted(c,saves.SaveSnapshot,balance);Assert.That(session.ReadRewards().PositiveResets,Is.EqualTo(1));Assert.That(session.ReadRewards().Balance,Is.EqualTo(10));Assert.That(session.CaptureAtSafePoint().Account.ResetPoints,Is.EqualTo(GameNumber.Create(1,1000)));
            session=new GameSession(Coordinator().RestoreOrThrow(),content);for(int i=0;i<1025;i++)session.Execute(new SetAutoPushCommand("reset-evict"+i,session.ReadView().Revision,false));
            var replay=new ConfirmResetCommand("new-reset-id",session.ReadView().Revision,prep.RunId,prep.ContextId,Array.Empty<ContentId>(),"third",123,new DateTime(Day,DateTimeKind.Utc));
            Assert.That(session.Execute(replay,purchaseBalance:balance).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(session.ReadRewards().Balance,Is.EqualTo(10));
        }
        [Test]public void LegacyBossRunCannotBeTransformedIntoCurrentSave()
        {
            var dto=GameSnapshotDto.FromState(State(),content.MechanicalHash);dto.schemaVersion=3;dto.rulesVersion=2;
            string boss=content.Stages.Values.First(s=>s.IsBossStage).Id.Value;dto.completedStages=new[]{boss};dto.completedStageOrder=new[]{boss};
            Assert.Throws<IncompatibleSaveException>(()=>new CarrySaveCompatibility(content).Transform(dto,R10Fixture.Versions,content.MechanicalHash));
        }
        [TestCase(SaveWriteStage.BeforePublish)][TestCase(SaveWriteStage.AfterPublish)]
        public void RewardIsVisibleImmediatelyAndPeriodicWriteRecovers(SaveWriteStage fault)
        {
            bool armed=false;var saves=Coordinator(new FileSaveStore(directory,(stage,path)=>{if(armed&&stage==fault)throw new IOException("UI fault");}));
            var session=new GameSession(State(),content);saves.Save(session);
            var go=new UnityEngine.GameObject("R12 isolated root");
            try
            {
                var root=go.AddComponent<GameRoot>();R10Fixture.Set(root,"Session",session);R10Fixture.Set(root,"Balance",balance);
                typeof(GameRoot).GetField("_saves",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(root,saves);
                int successes=0;root.ViewChanged+=_=>{successes++;Assert.That(root.ReadConfirmedRewards().Balance,Is.EqualTo(10));};
                R10Fixture.TickSave(root,0);
                armed=true;var result=root.Execute(new RewardTimeCommand("UI",session.ReadView().Revision,Day,Day,true,Day,1));
                Assert.That(result.Status, Is.EqualTo(CommandStatus.Applied));
                Assert.That(successes, Is.EqualTo(1));
                Assert.That(Coordinator().RestoreOrThrow().Account.Rewards.Balance, Is.Zero);
                R10Fixture.TickSave(root,5);
                Assert.That(Coordinator().RestoreOrThrow().Account.Rewards.Balance,
                    Is.EqualTo(fault == SaveWriteStage.AfterPublish ? 10 : 0));
                armed = false;
                R10Fixture.TickSave(root,10);
                Assert.That(Coordinator().RestoreOrThrow().Account.Rewards.Balance, Is.EqualTo(10));
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void LifecycleExclusionsComposeWithoutPausingCombat()
        {
            var go=new UnityEngine.GameObject("R12 isolated lifecycle");
            try
            {
                var r=go.AddComponent<RewardsRuntime>();Assert.That(r.Active,Is.True);r.SetAdvertisementActive(true);Assert.That(r.Active,Is.False);
                var focus=typeof(RewardsRuntime).GetMethod("OnApplicationFocus",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                focus.Invoke(r,new object[]{false});r.SetAdvertisementActive(false);Assert.That(r.Active,Is.False);focus.Invoke(r,new object[]{true});Assert.That(r.Active,Is.True);
                var pause=typeof(RewardsRuntime).GetMethod("SetApplicationPaused",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                pause.Invoke(r,new object[]{true});Assert.That(r.Active,Is.False);pause.Invoke(r,new object[]{false});Assert.That(r.Active,Is.True);
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        [Test]public void StorageFailureBeforeAdvertisementDoesNotCreditExcludedGapOnRetry()
        {
            var saves=Coordinator(new FileSaveStore(directory));
            var session=new GameSession(State(),content);saves.Save(session);
            var go=new UnityEngine.GameObject("R12 review lifecycle storage");go.SetActive(false);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            try
            {
                var root=go.AddComponent<GameRoot>();R10Fixture.Set(root,"Session",session);R10Fixture.Set(root,"Balance",balance);
                typeof(GameRoot).GetField("_saves",flags).SetValue(root,saves);
                var runtime=go.AddComponent<RewardsRuntime>();
                void Set(string name,object value)=>typeof(RewardsRuntime).GetField(name,flags).SetValue(runtime,value);
                long Mono()=> (long)typeof(RewardsRuntime).GetMethod("Mono",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,null);
                var clock=(RewardTime)typeof(RewardsRuntime).GetField("clock",flags).GetValue(runtime);
                long mono=Mono();Assert.That(clock.Accept(clock.Begin(mono),Day+10*TimeSpan.TicksPerSecond,mono,0,null),Is.True);
                Set("root",root);Set("startUtc",Day);Set("lastUtc",Day);Set("lastMono",mono);Set("segmentActive",true);
                typeof(GameRoot).GetField("_saves",flags).SetValue(root,null);runtime.SetAdvertisementActive(true);
                Assert.That(runtime.Error,Is.EqualTo("SaveUnavailable"));Assert.That(runtime.Active,Is.False);
                // Advance only the trusted test clock; no sleep/network or user save is involved.
                mono=Mono();Set("lastMono",mono);
                Assert.That(clock.Accept(clock.Begin(mono),Day+610*TimeSpan.TicksPerSecond,mono,0,null),Is.True);
                typeof(GameRoot).GetField("_saves",flags).SetValue(root,saves);runtime.SetAdvertisementActive(false);
                typeof(RewardsRuntime).GetMethod("Pump",flags).Invoke(runtime,null);
                Assert.That(session.ReadRewards().ActiveTicks,Is.LessThan(11*TimeSpan.TicksPerSecond),"The 600-second excluded gap must not become active after retry.");
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        static System.Collections.Generic.IEnumerable<TestCaseData> RetryCases()
        {foreach(string mode in new[]{"ad","focus","pause"})foreach(bool repeated in new[]{false,true})foreach(bool lost in new[]{false,true})foreach(bool threshold in new[]{false,true})yield return new TestCaseData(mode,repeated,lost,threshold);}
        [TestCaseSource(nameof(RetryCases))]
        public void RuntimeRetryDiscardsBlockedGapAndResumesNewActivity(string mode,bool repeated,bool lost,bool threshold)
        {
            var saves=Coordinator(new FileSaveStore(directory));
            var state=State();
            if(threshold){var rewards=state.Account.Rewards;rewards.Period=AccountRewards.Day(Day);rewards.ActivityThroughUtcTicks=Day;rewards.ActiveTicks=895*TimeSpan.TicksPerSecond;rewards.ActiveDays=2;rewards.LoginEligible=true;}
            var session=new GameSession(state,content);saves.Save(session);
            var go=new UnityEngine.GameObject("R12 retry matrix");go.SetActive(false);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            try
            {
                var root=go.AddComponent<GameRoot>();R10Fixture.Set(root,"Session",session);R10Fixture.Set(root,"Balance",balance);typeof(GameRoot).GetField("_saves",flags).SetValue(root,saves);
                var runtime=go.AddComponent<RewardsRuntime>();
                void Set(string name,object value)=>typeof(RewardsRuntime).GetField(name,flags).SetValue(runtime,value);
                object Call(string name,params object[] args)=>typeof(RewardsRuntime).GetMethod(name,flags).Invoke(runtime,args);
                long Mono()=>(long)typeof(RewardsRuntime).GetMethod("Mono",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).Invoke(null,null);
                var clock=(RewardTime)typeof(RewardsRuntime).GetField("clock",flags).GetValue(runtime);
                void Anchor(int seconds){long now=Mono();Assert.That(clock.Accept(clock.Begin(now),Day+seconds*TimeSpan.TicksPerSecond,now,0,null),Is.True);Set("lastMono",now);}
                void Exclude(bool value){if(mode=="ad")runtime.SetAdvertisementActive(value);else if(mode=="focus")Call("OnApplicationFocus",!value);else Call("SetApplicationPaused",value);}
                Anchor(10);Set("root",root);Set("busy",true);Set("startUtc",Day);Set("lastUtc",Day);Set("segmentActive",true);
                typeof(GameRoot).GetField("_saves",flags).SetValue(root,null);Exclude(true);Assert.That(runtime.Error,Is.EqualTo("SaveUnavailable"));
                Anchor(610);if(lost)Set("lastMono",Mono()-6*TimeSpan.TicksPerSecond);
                typeof(GameRoot).GetField("_saves",flags).SetValue(root,repeated?null:saves);Exclude(false);
                if(repeated){Assert.That(runtime.Error,Is.EqualTo("SaveUnavailable"));Call("Pump");Assert.That(Call("Flush",0L,0),Is.EqualTo(false));typeof(GameRoot).GetField("_saves",flags).SetValue(root,saves);Assert.That(Call("Flush",0L,0),Is.EqualTo(true));}
                Call("Pump");
                if(threshold){Assert.That(session.ReadRewards().ActiveTicks,Is.EqualTo(AccountRewards.RequiredTicks));Assert.That(session.ReadRewards().ActiveDays,Is.EqualTo(3));Assert.That(session.ReadRewards().Balance,Is.EqualTo(10));}
                else Assert.That(session.ReadRewards().ActiveTicks,Is.InRange(10*TimeSpan.TicksPerSecond,11*TimeSpan.TicksPerSecond-1));
                if(mode=="pause"||lost){Assert.That(clock.Trusted,Is.False);Call("Pump");Anchor(1210);Call("Pump");}
                int resumed=(mode=="pause"||lost)?1210:610;
                Anchor(resumed+35);Call("Pump");Call("Flush",0L,0);
                var r=session.ReadRewards();if(threshold)Assert.That(r.ActiveTicks,Is.EqualTo(AccountRewards.RequiredTicks));else Assert.That(r.ActiveTicks,Is.InRange(44*TimeSpan.TicksPerSecond,46*TimeSpan.TicksPerSecond));Assert.That(r.ActiveDays,Is.EqualTo(threshold?3:0));Assert.That(r.Balance,Is.EqualTo(threshold?10:0));
                long before=r.ActiveTicks;Call("Flush",0L,0);Assert.That(session.ReadRewards().ActiveTicks,Is.EqualTo(before));
                R10Fixture.TickSave(root,0);R10Fixture.TickSave(root,5);
                Assert.That(Coordinator().RestoreOrThrow().Account.Rewards.ActiveTicks,Is.EqualTo(before));
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
        sealed class BossReward:IEncounterRewardPolicy
        {public EncounterRewardPlan Resolve(EncounterDefinition e,GameState s,IRandomStream rng){rng.NextUInt32();return new EncounterRewardPlan(GameNumber.One,Array.Empty<ItemInstanceState>());}}
        [TestCase(false)][TestCase(true)]public void RewardedBossUsesCurrentRunReceipt(bool priorBossInRun)
        {
            var state=State();var boss=content.Stages.Values.First(s=>s.IsBossStage);R10Fixture.Set(state.Run,"SelectedStageId",boss.Id);
            if(priorBossInRun){state.Account.Rewards.BossRunId=state.Run.RunId;state.Account.Rewards.BossRuns=1;state.Account.Rewards.PaidBosses=1;state.Account.Rewards.Balance=10;}
            var combat=new CatalogEncounterFactory(content,balance,0,1).Prepare(state).Combat;
            foreach(var actor in combat.Actors)if(!actor.IsHero){actor.Hp=GameNumber.Zero;actor.Life=ActorLifeState.Dead;}
            R10Fixture.Set(combat,"Active",false);
            var session=new GameSession(new GameState(state.Account,state.Run,combat,state.Versions,state.Random,state.Offline),content);
            Assert.That(session.ResolveEncounterClear(new BossReward()).Applied,Is.True);
            Assert.That(session.ReadRewards().BossRuns,Is.EqualTo(1));Assert.That(session.ReadRewards().Balance,Is.EqualTo(10));
            var saves=Coordinator();saves.Save(session);session=new GameSession(saves.RestoreOrThrow(),content);
            Assert.That(session.ResolveEncounterClear(new BossReward()).Applied,Is.False);Assert.That(session.ReadRewards().BossRuns,Is.EqualTo(1));
        }
    }
}
