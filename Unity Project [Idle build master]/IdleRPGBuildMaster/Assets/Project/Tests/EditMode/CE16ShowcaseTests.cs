using System;
using System.IO;
using IBM.Infrastructure;
using NUnit.Framework;
namespace IBM.Tests.EditMode
{
    public sealed class CE16ShowcaseTests
    {
        [TestCase("boss2")] [TestCase("boss3")] [TestCase("boss4")] [TestCase("swarm")]
        public void VisualFixtureHasARealStrictReadableSaveAndExplicitProvenance(string variant)
        {
            string directory=CE16ShowcaseProfiles.Create(variant);
            try
            {
                var f=new CE12Fixture();var bytes=new FileSaveStore(directory).ReadCandidatesNewestFirst()[0];
                var state=f.Binding.Codec.Decode(bytes,f.Catalog,f.Versions);
                Assert.That(state.Account.UnlockedPowers.Count,Is.EqualTo(100));
                Assert.That(state.Combat.Active,Is.True);Assert.That(state.Combat.Actors.Count,Is.EqualTo(variant=="swarm"?4:2));
                Assert.That(File.ReadAllText(Path.Combine(directory,"CONTROLLED_VISUAL_FIXTURE.txt")),Does.Contain("Not natural progression"));
            }
            finally
            {
                string absolute=Path.GetFullPath(directory),temp=Path.GetFullPath(Path.GetTempPath());
                if(!absolute.StartsWith(temp,StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(absolute).StartsWith("IBM-CE22-Showcase-",StringComparison.Ordinal))throw new InvalidOperationException("Unexpected fixture cleanup path.");
                Directory.Delete(absolute,true);
            }
        }
    }
}
