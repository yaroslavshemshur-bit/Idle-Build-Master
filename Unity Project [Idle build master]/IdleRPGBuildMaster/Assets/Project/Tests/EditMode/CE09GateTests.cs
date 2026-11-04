using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class CE09GateTests
    {
        [TestCase(false)][TestCase(true)] public void Location02EntryOpensAfterCurrentRunBoss1Clear(bool autoPush)
        {
            using(var f=new CE09Fixture())
            {
                var s=f.State();CE09Fixture.Set(s.Run,"AutoPush",autoPush);s.Run.CompletedStages.Remove(CE09Fixture.Id("location-01.boss"));s.Run.CompletedStageOrder.Remove(CE09Fixture.Id("location-01.boss"));CE09Fixture.Set(s.Run,"SelectedStageId",CE09Fixture.Id("location-01.boss"));
                var session=new GameSession(s,f.Catalog);Assert.That(session.Execute(new SelectStageCommand("before",session.ReadView().Revision,CE09Fixture.Id("location-02.stage-01"))).Status,Is.EqualTo(CommandStatus.Rejected));
                s=f.Cleared(f.Prepare(session.CaptureAtSafePoint()));session=new GameSession(s,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.True);
                Assert.That(session.ReadView().SelectedStageId,Is.EqualTo(CE09Fixture.Id(autoPush?"location-02.stage-01":"location-01.stage-10")));Assert.That(session.ReadView().EncounterActive,Is.False);
                Assert.That(session.Execute(new SelectStageCommand("after",session.ReadView().Revision,CE09Fixture.Id("location-02.stage-01"))).Status,Is.EqualTo(CommandStatus.Applied),"Boss1 clear must open Location02 in this run");
            }
        }
        [TestCase(false)][TestCase(true)] public void Boss2ClearOpensNextLocationBoundaryWitness(bool autoPush)
        {
            using(var f=new CE09Fixture(true))
            {
                var s=f.BossReady();CE09Fixture.Set(s.Run,"AutoPush",autoPush);var session=new GameSession(s,f.Catalog);Assert.That(session.Execute(new SelectStageCommand("before",session.ReadView().Revision,CE09Fixture.Id("fixture.ce09.next-stage"))).Status,Is.EqualTo(CommandStatus.Rejected));
                s=f.Cleared(f.Prepare(session.CaptureAtSafePoint()));session=new GameSession(s,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.True);
                Assert.That(session.ReadView().SelectedStageId,Is.EqualTo(CE09Fixture.Id(autoPush?"fixture.ce09.next-stage":"location-02.stage-10")));Assert.That(session.ReadView().EncounterActive,Is.False);
                Assert.That(session.Execute(new SelectStageCommand("after",session.ReadView().Revision,CE09Fixture.Id("fixture.ce09.next-stage"))).Status,Is.EqualTo(CommandStatus.Applied),"Boss2 clear must open the next location, no CE10 content is authored by this witness");
            }
        }
        private static ContentId Id(string s)=>CE09Fixture.Id(s);
        private static byte[] Encode(GameState s,CE09Fixture f)=>new UnityJsonSaveCodec().Encode(s,f.Catalog);
        private static GameState Reload(GameState s,CE09Fixture f)
        {var b=Encode(s,f);var loaded=new UnityJsonSaveCodec().Decode(b,f.Catalog,f.Versions);Assert.That(Encode(loaded,f),Is.EqualTo(b));return loaded;}
        private static bool Accessible(GameSession s,string stage)=>s.ReadWorldScreen().Locations.SelectMany(l=>l.Stages).Single(x=>x.Id==stage).Accessible;
        [TestCase(false)][TestCase(true)]
        public void PermanentDiscoveryDoesNotBypassCurrentRunBossBeforeOrAfterReset(bool reset)
        {
            using(var f=new CE09Fixture(true))
            {
                var s=f.BossReady();s.Account.DiscoveredStages.Add(Id("fixture.ce09.next-stage"));s.Account.DefeatedBosses.Add(Id("location-02.boss"));
                var session=new GameSession(s,f.Catalog);
                if(reset)
                {
                    s=f.Cleared(f.Prepare(session.CaptureAtSafePoint()));session=new GameSession(s,f.Catalog);session.ResolveEncounterClear(f.Rewards);s=Reload(session.CaptureAtSafePoint(),f);session=new GameSession(s,f.Catalog);
                    var p=session.ReadResetPreparation(f.Balance);var command=new ConfirmResetCommand("gate-reset",s.Revision,p.RunId,p.ContextId,Array.Empty<ContentId>(),"ce09-reset-gates",910,new DateTime(2026,11,2,0,0,0,DateTimeKind.Utc));Assert.That(session.Execute(command,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));
                    s=Reload(session.CaptureAtSafePoint(),f);session=new GameSession(s,f.Catalog);Assert.That(s.Account.DefeatedBosses.Contains(Id("location-02.boss")),Is.True);Assert.That(s.Account.DiscoveredStages.Contains(Id("fixture.ce09.next-stage")),Is.True);Assert.That(Accessible(session,"location-02.stage-01"),Is.False);
                }
                Assert.That(Accessible(session,"fixture.ce09.next-stage"),Is.False);s=session.CaptureAtSafePoint();var bytes=Encode(s,f);
                Assert.That(session.Execute(new SelectStageCommand("discovered-skip",s.Revision,Id("fixture.ce09.next-stage"))).Reason,Is.EqualTo("StageNotAccessible"));
                Assert.That(session.Execute(new FarmStageCommand("farm-skip",s.Revision,s.Run.RunId,s.Run.SelectedStageId.Value,Id("fixture.ce09.next-stage")),purchaseBalance:f.Balance).Reason,Is.EqualTo("StageNotAccessible"));
                Assert.That(session.Execute(new SelectOfflineTargetCommand("offline-skip",s.Revision,Id("fixture.ce09.next-stage"))).Reason,Is.EqualTo("OfflineTargetNotEligible"));Assert.That(Encode(session.CaptureAtSafePoint(),f),Is.EqualTo(bytes));
                if(reset)
                {
                    // Supply completed ordinary prerequisites for a real new-run Boss1 clear.
                    foreach(var id in f.Catalog.Locations[Id("location-01")].StageIds){var stage=f.Catalog.Stages[id];if(stage.IsBossStage)continue;s.Run.CompletedStages.Add(id);s.Run.CompletedStageOrder.Add(id);s.Run.StageRequiredClears[id]=10;s.Run.StageEncounterRequirements[id]=10;}
                    CE09Fixture.Set(s.Run,"SelectedStageId",Id("location-01.boss"));s=f.Cleared(f.Prepare(s));session=new GameSession(s,f.Catalog);session.ResolveEncounterClear(f.Rewards);
                    session=new GameSession(Reload(session.CaptureAtSafePoint(),f),f.Catalog);Assert.That(Accessible(session,"location-02.stage-01"),Is.True);Assert.That(Accessible(session,"fixture.ce09.next-stage"),Is.False);Assert.That(session.CaptureAtSafePoint().Account.DefeatedBosses.Contains(Id("location-02.boss")),Is.True);
                }
            }
        }
        [TestCase(false)][TestCase(true)]
        public void ManualFarmEntryAndSavedAvailabilityUseTheSameBossGate(bool boss2)
        {
            using(var f=new CE09Fixture(true))
            {
                var s=boss2?f.BossReady():f.State();if(!boss2){s.Run.CompletedStages.Remove(Id("location-01.boss"));s.Run.CompletedStageOrder.Remove(Id("location-01.boss"));CE09Fixture.Set(s.Run,"SelectedStageId",Id("location-01.boss"));}CE09Fixture.Set(s.Run,"AutoPush",false);
                string target=boss2?"fixture.ce09.next-stage":"location-02.stage-01";var session=new GameSession(s,f.Catalog);Assert.That(Accessible(session,target),Is.False);
                s=f.Cleared(f.Prepare(session.CaptureAtSafePoint()));session=new GameSession(s,f.Catalog);var clear=session.ResolveEncounterClear(f.Rewards);s=Reload(session.CaptureAtSafePoint(),f);session=new GameSession(s,f.Catalog);Assert.That(Accessible(session,target),Is.True);
                var before=Encode(s,f);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(Encode(session.CaptureAtSafePoint(),f),Is.EqualTo(before));
                Assert.That(session.Execute(new FarmStageCommand("farm-entry",s.Revision,s.Run.RunId,s.Run.SelectedStageId.Value,Id(target)),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));s=Reload(session.CaptureAtSafePoint(),f);Assert.That(s.Run.SelectedStageId,Is.EqualTo(Id(target)));Assert.That(s.Combat.Active,Is.True);Assert.That(s.Run.AutoPush,Is.False);Assert.That(s.Run.Exp,Is.EqualTo(clear.ExpGranted));
            }
        }
        [Test] public void LastCatalogBossKeepsTerminalSnapshotWithoutInventingNextLocation()
        {
            using(var f=new CE09Fixture())
            {
                var s=f.Cleared(f.Prepare(f.BossReady()));var session=new GameSession(s,f.Catalog);session.ResolveEncounterClear(f.Rewards);s=Reload(session.CaptureAtSafePoint(),f);Assert.That(s.Run.SelectedStageId,Is.EqualTo(Id("location-02.stage-10")));Assert.That(s.Run.AutoPush,Is.False);Assert.That(s.Combat.Active,Is.False);Assert.That(f.Catalog.Locations.Count,Is.EqualTo(2));
            }
        }
    }
}
