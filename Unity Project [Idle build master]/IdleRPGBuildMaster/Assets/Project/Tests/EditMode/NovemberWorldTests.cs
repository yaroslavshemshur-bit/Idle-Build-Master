using IBM.Application;
using IBM.Domain;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class NovemberWorldTests
    {
        [TestCase(5,35)][TestCase(6,42)][TestCase(7,49)][TestCase(8,56)]
        public void NewBossDepthAndProgressAwardsSurviveCurrentVersionSave(int location,int tier)
        {
            var fixture=new CE12Fixture();
            var state=fixture.Cleared(fixture.Prepare(fixture.BossReady(location,false)));
            var session=fixture.Binding.CreateSession(state);
            var clear=session.ResolveEncounterClear(fixture.Rewards);
            Assert.That(clear.Applied,Is.True);
            var saved=fixture.Encode(session.CaptureAtSafePoint());
            var restored=fixture.Binding.Codec.Decode(saved,fixture.Catalog,fixture.Versions);
            Assert.That(fixture.Encode(restored),Is.EqualTo(saved));
            Assert.That(restored.Run.HighestResetDepth,Is.EqualTo(location*70));
            Assert.That(restored.Account.ProgressExpTier,Is.EqualTo(tier));
            Assert.That(restored.Run.CompletedStages.Contains(new ContentId("location-0"+location+".boss")),Is.True);
            Assert.That(fixture.Binding.CreateSession(restored).ResolveEncounterClear(fixture.Rewards).Applied,Is.False);
        }
    }
}
