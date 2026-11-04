using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class CE10GateTests
    {
        [TestCase(false)][TestCase(true)] public void Location03EntryOpensAfterCurrentRunBoss2Clear(bool autoPush)
        {
            using(var f=new CE10Fixture())
            {
                var s=f.State();CE10Fixture.Set(s.Run,"AutoPush",autoPush);s.Run.CompletedStages.Remove(CE10Fixture.Id("location-02.boss"));s.Run.CompletedStageOrder.Remove(CE10Fixture.Id("location-02.boss"));CE10Fixture.Set(s.Run,"SelectedStageId",CE10Fixture.Id("location-02.boss"));
                var session=new GameSession(s,f.Catalog);Assert.That(session.Execute(new SelectStageCommand("before",session.ReadView().Revision,CE10Fixture.Id("location-03.stage-01"))).Status,Is.EqualTo(CommandStatus.Rejected));
                s=f.Cleared(f.Prepare(session.CaptureAtSafePoint()));session=new GameSession(s,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.True);
                Assert.That(session.ReadView().SelectedStageId,Is.EqualTo(CE10Fixture.Id(autoPush?"location-03.stage-01":"location-02.stage-10")));Assert.That(session.ReadView().EncounterActive,Is.False);
                Assert.That(session.Execute(new SelectStageCommand("after",session.ReadView().Revision,CE10Fixture.Id("location-03.stage-01"))).Status,Is.EqualTo(CommandStatus.Applied),"Boss2 clear must open Location03 in this run");
            }
        }
        [TestCase(false)][TestCase(true)] public void Boss3ClearOpensNextLocationBoundaryWitness(bool autoPush)
        {
            using(var f=new CE10Fixture(true))
            {
                var s=f.BossReady();CE10Fixture.Set(s.Run,"AutoPush",autoPush);var session=new GameSession(s,f.Catalog);Assert.That(session.Execute(new SelectStageCommand("before",session.ReadView().Revision,CE10Fixture.Id("fixture.ce10.next-stage"))).Status,Is.EqualTo(CommandStatus.Rejected));
                s=f.Cleared(f.Prepare(session.CaptureAtSafePoint()));session=new GameSession(s,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.True);
                Assert.That(session.ReadView().SelectedStageId,Is.EqualTo(CE10Fixture.Id(autoPush?"fixture.ce10.next-stage":"location-03.stage-10")));Assert.That(session.ReadView().EncounterActive,Is.False);
                Assert.That(session.Execute(new SelectStageCommand("after",session.ReadView().Revision,CE10Fixture.Id("fixture.ce10.next-stage"))).Status,Is.EqualTo(CommandStatus.Applied),"Boss3 clear must open the next location, no CE11 content is authored by this witness");
            }
        }
        private static ContentId Id(string s)=>CE10Fixture.Id(s);
        private static byte[] Encode(GameState s,CE10Fixture f)=>new UnityJsonSaveCodec().Encode(s,f.Catalog);
        private static GameState Reload(GameState s,CE10Fixture f)
        {var b=Encode(s,f);var loaded=new UnityJsonSaveCodec().Decode(b,f.Catalog,f.Versions);Assert.That(Encode(loaded,f),Is.EqualTo(b));return loaded;}
        private static bool Accessible(GameSession s,string stage)=>s.ReadWorldScreen().Locations.SelectMany(l=>l.Stages).Single(x=>x.Id==stage).Accessible;
        [TestCase(false)][TestCase(true)]
        public void PermanentDiscoveryDoesNotBypassCurrentRunBossBeforeOrAfterReset(bool reset)
        {
            using(var f=new CE10Fixture(true))
            {
                var s=f.BossReady();s.Account.DiscoveredStages.Add(Id("fixture.ce10.next-stage"));s.Account.DefeatedBosses.Add(Id("location-03.boss"));
                var session=new GameSession(s,f.Catalog);
                if(reset)
                {
                    s=f.Cleared(f.Prepare(session.CaptureAtSafePoint()));session=new GameSession(s,f.Catalog);session.ResolveEncounterClear(f.Rewards);s=Reload(session.CaptureAtSafePoint(),f);session=new GameSession(s,f.Catalog);
                    var p=session.ReadResetPreparation(f.Balance);var command=new ConfirmResetCommand("gate-reset",s.Revision,p.RunId,p.ContextId,Array.Empty<ContentId>(),"ce10-reset-gates",910,new DateTime(2026,11,2,0,0,0,DateTimeKind.Utc));Assert.That(session.Execute(command,purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));
                    s=Reload(session.CaptureAtSafePoint(),f);session=new GameSession(s,f.Catalog);Assert.That(s.Account.DefeatedBosses.Contains(Id("location-03.boss")),Is.True);Assert.That(s.Account.DiscoveredStages.Contains(Id("fixture.ce10.next-stage")),Is.True);Assert.That(Accessible(session,"location-03.stage-01"),Is.False);
                }
                Assert.That(Accessible(session,"fixture.ce10.next-stage"),Is.False);s=session.CaptureAtSafePoint();var bytes=Encode(s,f);
                Assert.That(session.Execute(new SelectStageCommand("discovered-skip",s.Revision,Id("fixture.ce10.next-stage"))).Reason,Is.EqualTo("StageNotAccessible"));
                Assert.That(session.Execute(new FarmStageCommand("farm-skip",s.Revision,s.Run.RunId,s.Run.SelectedStageId.Value,Id("fixture.ce10.next-stage")),purchaseBalance:f.Balance).Reason,Is.EqualTo("StageNotAccessible"));
                Assert.That(session.Execute(new SelectOfflineTargetCommand("offline-skip",s.Revision,Id("fixture.ce10.next-stage"))).Reason,Is.EqualTo("OfflineTargetNotEligible"));Assert.That(Encode(session.CaptureAtSafePoint(),f),Is.EqualTo(bytes));
                if(reset)
                {
                    // Supply completed ordinary prerequisites for a real new-run Boss1 clear.
                    foreach(var id in f.Catalog.Locations.Values.Where(l=>l.Id.CompareTo(Id("location-03"))<0).SelectMany(l=>l.StageIds)){var stage=f.Catalog.Stages[id];if(id==Id("location-02.boss"))continue;s.Run.CompletedStages.Add(id);s.Run.CompletedStageOrder.Add(id);if(!stage.IsBossStage){s.Run.StageRequiredClears[id]=10;s.Run.StageEncounterRequirements[id]=10;}}
                    CE10Fixture.Set(s.Run,"SelectedStageId",Id("location-02.boss"));s=f.Cleared(f.Prepare(s));session=new GameSession(s,f.Catalog);session.ResolveEncounterClear(f.Rewards);
                    session=new GameSession(Reload(session.CaptureAtSafePoint(),f),f.Catalog);Assert.That(Accessible(session,"location-03.stage-01"),Is.True);Assert.That(Accessible(session,"fixture.ce10.next-stage"),Is.False);Assert.That(session.CaptureAtSafePoint().Account.DefeatedBosses.Contains(Id("location-03.boss")),Is.True);
                }
            }
        }
        [TestCase(false)][TestCase(true)]
        public void ManualFarmEntryAndSavedAvailabilityUseTheSameBossGate(bool boss3)
        {
            using(var f=new CE10Fixture(true))
            {
                var s=boss3?f.BossReady():f.State();if(!boss3){s.Run.CompletedStages.Remove(Id("location-02.boss"));s.Run.CompletedStageOrder.Remove(Id("location-02.boss"));CE10Fixture.Set(s.Run,"SelectedStageId",Id("location-02.boss"));}CE10Fixture.Set(s.Run,"AutoPush",false);
                string target=boss3?"fixture.ce10.next-stage":"location-03.stage-01";var session=new GameSession(s,f.Catalog);Assert.That(Accessible(session,target),Is.False);
                s=f.Cleared(f.Prepare(session.CaptureAtSafePoint()));session=new GameSession(s,f.Catalog);var clear=session.ResolveEncounterClear(f.Rewards);s=Reload(session.CaptureAtSafePoint(),f);session=new GameSession(s,f.Catalog);Assert.That(Accessible(session,target),Is.True);
                var before=Encode(s,f);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.False);Assert.That(Encode(session.CaptureAtSafePoint(),f),Is.EqualTo(before));
                Assert.That(session.Execute(new FarmStageCommand("farm-entry",s.Revision,s.Run.RunId,s.Run.SelectedStageId.Value,Id(target)),purchaseBalance:f.Balance).Status,Is.EqualTo(CommandStatus.Applied));s=Reload(session.CaptureAtSafePoint(),f);Assert.That(s.Run.SelectedStageId,Is.EqualTo(Id(target)));Assert.That(s.Combat.Active,Is.True);Assert.That(s.Run.AutoPush,Is.False);Assert.That(s.Run.Exp,Is.EqualTo(clear.ExpGranted));
            }
        }
        [Test] public void LastCatalogBossKeepsTerminalSnapshotWithoutInventingNextLocation()
        {
            using(var f=new CE10Fixture())
            {
                var s=f.Cleared(f.Prepare(f.BossReady()));var session=new GameSession(s,f.Catalog);session.ResolveEncounterClear(f.Rewards);s=Reload(session.CaptureAtSafePoint(),f);Assert.That(s.Run.SelectedStageId,Is.EqualTo(Id("location-03.stage-10")));Assert.That(s.Run.AutoPush,Is.False);Assert.That(s.Combat.Active,Is.False);Assert.That(f.Catalog.Locations.Count,Is.EqualTo(3));
            }
        }
    }
}
