using System;
using System.Linq;
using IBM.Application;
using IBM.Domain;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class CE09GateTests
    {
        [Test] public void Location02EntryOpensAfterCurrentRunBoss1Clear()
        {
            using(var f=new CE09Fixture())
            {
                var s=f.State();s.Run.CompletedStages.Remove(CE09Fixture.Id("location-01.boss"));s.Run.CompletedStageOrder.Remove(CE09Fixture.Id("location-01.boss"));CE09Fixture.Set(s.Run,"SelectedStageId",CE09Fixture.Id("location-01.boss"));
                var session=new GameSession(s,f.Catalog);Assert.That(session.Execute(new SelectStageCommand("before",session.ReadView().Revision,CE09Fixture.Id("location-02.stage-01"))).Status,Is.EqualTo(CommandStatus.Rejected));
                s=f.Cleared(f.Prepare(session.CaptureAtSafePoint()));session=new GameSession(s,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.True);
                Assert.That(session.Execute(new SelectStageCommand("after",session.ReadView().Revision,CE09Fixture.Id("location-02.stage-01"))).Status,Is.EqualTo(CommandStatus.Applied),"Boss1 clear must open Location02 in this run");
            }
        }
        [Test] public void Boss2ClearOpensNextLocationBoundaryWitness()
        {
            using(var f=new CE09Fixture(true))
            {
                var s=f.BossReady();var session=new GameSession(s,f.Catalog);Assert.That(session.Execute(new SelectStageCommand("before",session.ReadView().Revision,CE09Fixture.Id("fixture.ce09.next-stage"))).Status,Is.EqualTo(CommandStatus.Rejected));
                s=f.Cleared(f.Prepare(session.CaptureAtSafePoint()));session=new GameSession(s,f.Catalog);Assert.That(session.ResolveEncounterClear(f.Rewards).Applied,Is.True);
                Assert.That(session.Execute(new SelectStageCommand("after",session.ReadView().Revision,CE09Fixture.Id("fixture.ce09.next-stage"))).Status,Is.EqualTo(CommandStatus.Applied),"Boss2 clear must open the next location, no CE10 content is authored by this witness");
            }
        }
    }
}
