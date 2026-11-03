using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class CE12WorldTests
    {
        CE12Fixture f;
        static ContentId Id(string s)=>CE12Fixture.Id(s);
        [SetUp] public void Setup()=>f=new CE12Fixture();

        [TestCase(1,false)][TestCase(1,true)][TestCase(2,false)][TestCase(2,true)]
        [TestCase(3,false)][TestCase(3,true)][TestCase(4,false)][TestCase(4,true)]
        [TestCase(5,false)][TestCase(5,true)][TestCase(6,false)][TestCase(6,true)]
        [TestCase(7,false)][TestCase(7,true)][TestCase(8,false)][TestCase(8,true)]
        public void ActualBossKillTraversesOrRetainsCompletedSnapshotAndPaysOnce(int location,bool autoPush)
        {
            var s=f.BossReady(location,autoPush);f.Strong(s);var session=new GameSession(s,f.Catalog);var loop=f.Loop(session);var boss=Id("location-0"+location+".boss");
            for(int i=0;i<15&&!session.CaptureAtSafePoint().Run.CompletedStages.Contains(boss);i++){
                loop.Advance(SimDuration.FromSeconds(1));var killed=session.CaptureAtSafePoint();
                if(!killed.Combat.Active&&!killed.Combat.EncounterRewardClaimed)session.ResolveEncounterClear(f.Rewards);
            }
            s=f.Reload(session.CaptureAtSafePoint());Assert.That(s.Run.CompletedStages.Contains(boss),Is.True);Assert.That(s.Account.DefeatedBosses.Contains(boss),Is.True);Assert.That(s.Combat.Active,Is.False);Assert.That(s.Combat.EncounterRewardClaimed,Is.True);Assert.That(s.Combat.Actors.Single(a=>!a.IsHero).Life,Is.EqualTo(ActorLifeState.Dead));
            var bossEncounter=f.Catalog.Encounters[f.Catalog.Stages[boss].EncounterIds[0]];
            Assert.That(s.Run.Exp,Is.EqualTo(bossEncounter.ExpBudget));Assert.That(s.Run.Inventory.Count,Is.EqualTo(1));Assert.That(s.Run.Inventory.Single().ItemLevel,Is.EqualTo(70*location));Assert.That(CollectionRules.Counter(s.Account,"C003"),Is.EqualTo(location==1?1:0));
            Assert.That(s.Run.SelectedStageId,Is.EqualTo(autoPush&&location<8?Id("location-0"+(location+1)+".stage-01"):boss));Assert.That(s.Run.AutoPush,Is.EqualTo(autoPush&&location<8));
            session=new GameSession(s,f.Catalog);var bytes=f.Encode(s);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            if(location<8){Assert.That(f.Accessible(session,"location-0"+(location+1)+".stage-01"),Is.True);loop=f.Loop(session);loop.Advance(SimDuration.FromSeconds(0));var next=session.CaptureAtSafePoint();Assert.That(next.Combat.Active,Is.EqualTo(autoPush));Assert.That(next.Run.Exp,Is.EqualTo(s.Run.Exp));Assert.That(next.Run.Inventory.Count,Is.EqualTo(s.Run.Inventory.Count));f.Reload(next);return;}
            loop=f.Loop(session);for(int i=0;i<5;i++){Assert.That(loop.Advance(SimDuration.FromSeconds(3600)),Is.Null);Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));}
            Assert.That(f.Catalog.Locations.Count,Is.EqualTo(8));
            Assert.That(session.Execute(new FarmStageCommand("terminal-farm",s.Revision,s.Run.RunId,s.Run.SelectedStageId.Value,Id("location-08.stage-08")),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));
            s=f.Reload(session.CaptureAtSafePoint());Assert.That(s.Combat.Active,Is.True);Assert.That(s.Combat.EncounterId,Is.EqualTo(Id("location-08.encounter-080")));
            Assert.That(session.Execute(f.Reset(session),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));s=f.Reload(session.CaptureAtSafePoint());Assert.That(s.Run.SelectedStageId,Is.EqualTo(f.Catalog.StartingStageId));
            foreach(var amp in new[]{"amp.str","amp.vit","amp.agi","amp.dex"}){Assert.That(ResetRules.Accessible(s.Account,ResetRules.Find(amp)),Is.True);Assert.That(ResetRules.Level(s.Account,amp),Is.Zero);}
        }
        [TestCase(2)][TestCase(3)][TestCase(4)]
        public void ResetAndReloadKeepDiscoveryButRequireAllPreviousBossesInCurrentRun(int location)
        {
            var session=new GameSession(f.Cleared(f.Prepare(f.BossReady(4))),f.Catalog);session.ResolveEncounterClear(f.Rewards);
            Assert.That(session.Execute(f.Reset(session),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));var s=f.Reload(session.CaptureAtSafePoint());session=new GameSession(s,f.Catalog);
            var target=Id("location-0"+location+".stage-01");Assert.That(f.Accessible(session,target.Value),Is.False);var bytes=f.Encode(s);
            Assert.That(session.Execute(new SelectStageCommand("skip",s.Revision,target)).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(session.Execute(new FarmStageCommand("farm-skip",s.Revision,s.Run.RunId,s.Run.SelectedStageId.Value,target),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(session.Execute(new SelectOfflineTargetCommand("offline-skip",s.Revision,target)).Status,Is.EqualTo(CommandStatus.Rejected));Assert.That(f.Encode(session.CaptureAtSafePoint()),Is.EqualTo(bytes));
            // Explicit ordinary prerequisites, followed by the real mandatory boss clear transaction.
            for(int l=1;l<location;l++){
                foreach(var id in f.Catalog.Locations[Id("location-0"+l)].StageIds){var stage=f.Catalog.Stages[id];if(stage.IsBossStage)continue;if(s.Run.CompletedStages.Add(id))s.Run.CompletedStageOrder.Add(id);s.Run.StageRequiredClears[id]=10;s.Run.StageEncounterRequirements[id]=10;}
                CE12Fixture.Set(s.Run,"SelectedStageId",Id("location-0"+l+".boss"));s=f.Cleared(f.Prepare(s));session=new GameSession(s,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.True);s=f.Reload(session.CaptureAtSafePoint());
                Assert.That(f.Accessible(session,"location-0"+(l+1)+".stage-01"),Is.True);
            }
            Assert.That(f.Accessible(session,target.Value),Is.True);Assert.That(f.Accessible(session,"location-0"+location+".boss"),Is.False);
        }
        [TestCase(1)][TestCase(2)][TestCase(3)][TestCase(4)]
        public void RealOverkillStopsBeforeEveryMandatoryBoss(int location)
        {
            var s=f.BossReady(location);var stage=Id("location-0"+location+".stage-10");s.Run.CompletedStages.Remove(stage);s.Run.CompletedStageOrder.Remove(stage);s.Run.StageRequiredClears[stage]=9;CE12Fixture.Set(s.Run,"SelectedStageId",stage);
            s.Account.DefeatedBosses.UnionWith(Enumerable.Range(1,4).Select(i=>Id("location-0"+i+".boss")));s.Account.ResetUpgrades[Id("overkill")]=299;s.Account.ResetUpgrades[Id("limit")]=98;f.Strong(s);
            var source=f.Catalog.Stages[stage].EncounterIds.Last();var rng=Pcg32.Restore(s.Random.Loot.State,s.Random.Loot.Increment);var reward=f.Rewards.Resolve(f.Catalog.Encounters[source],s,rng);
            var session=new GameSession(s,f.Catalog);var loop=f.Loop(session);CombatTimelineResult result=null;
            for(int i=0;i<15&&session.ReadView().SelectedStageId==stage;i++)result=loop.Advance(SimDuration.FromSeconds(1));
            s=f.Reload(session.CaptureAtSafePoint());var boss=Id("location-0"+location+".boss");Assert.That(s.Run.SelectedStageId,Is.EqualTo(boss));Assert.That(s.Run.CompletedStages.Contains(boss),Is.False);Assert.That(s.Combat.EncounterId,Is.EqualTo(source));Assert.That(s.Combat.Active,Is.False);Assert.That(result.OverkillPacket,Is.EqualTo(GameNumber.Zero));
            Assert.That(s.Run.Exp,Is.EqualTo(f.Catalog.Encounters[source].ExpBudget));Assert.That(s.Run.Inventory.Count,Is.EqualTo(reward.Items.Count));Assert.That(s.Random.Loot.State,Is.EqualTo(rng.State));Assert.That(CollectionRules.Counter(s.Account,"C003"),Is.Zero);
        }
        [TestCase(1,0,7)][TestCase(3,0,7)][TestCase(10,0,7)][TestCase(1,1,6)]
        public void TransactionTraversalTo280PreservesChoicesSourceRewardsAndUnlockWithoutOwnership(int required,int priorRuns,int choices)
        {
            var s=f.State();CE12Fixture.Set(s.Account,"CompletedRunCount",(long)priorRuns);if(required!=10){s.Account.DefeatedBosses.Add(Id("location-02.boss"));s.Account.ResetUpgrades[Id("compression")]=10-required;}
            var session=new GameSession(s,f.Catalog);var expected=GameNumber.Zero;int items=0;
            for(int l=1;l<=4;l++)foreach(var stage in f.Catalog.Locations[Id("location-0"+l)].StageIds){int count=f.Catalog.Stages[stage].IsBossStage?1:required;for(int c=1;c<=count;c++){
                var before=session.CaptureAtSafePoint();Assert.That(before.Run.SelectedStageId,Is.EqualTo(stage));var prepared=new CatalogEncounterFactory(f.Catalog,f.Balance,0,3).Prepare(before);var encounter=f.Catalog.Encounters[prepared.Combat.EncounterId];var rng=Pcg32.Restore(before.Random.Loot.State,before.Random.Loot.Increment);var plan=f.Rewards.Resolve(encounter,before,rng);expected=expected.Add(encounter.ExpBudget);items+=plan.Items.Count;
                session.BeginEncounter(prepared.Combat,new EffectLifetimeController(f.Catalog,2));session=new GameSession(f.Cleared(session.CaptureAtSafePoint()),f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.True);s=session.CaptureAtSafePoint();Assert.That(s.Run.Exp,Is.EqualTo(expected));Assert.That(s.Random.Loot.State,Is.EqualTo(rng.State));Assert.That(s.Run.OwnedPowers,Is.Empty);
            }session=new GameSession(f.Reload(session.CaptureAtSafePoint()),f.Catalog);}
            s=session.CaptureAtSafePoint();Assert.That(s.Run.SelectedStageId,Is.EqualTo(Id("location-05.stage-01")));Assert.That(s.Run.AutoPush,Is.True);Assert.That(s.Run.CompletedStages.Count,Is.EqualTo(44));Assert.That(s.Run.PendingPowerChoiceMilestones.Count,Is.EqualTo(choices));Assert.That(s.Run.Inventory.Count,Is.EqualTo(items));Assert.That(s.Run.HighestResetDepth,Is.EqualTo(280));Assert.That(s.Account.UnlockedPowers.IsSupersetOf(new[]{Id("P011"),Id("P012"),Id("P013")}),Is.True);
            Assert.That(s.Account.UnlockedPowers.Contains(Id("P014")),Is.False,"CE13 observation remains opt-in");Assert.That(s.Account.CumulativeDamageTaken,Is.EqualTo(GameNumber.Zero));
        }
    }
}
