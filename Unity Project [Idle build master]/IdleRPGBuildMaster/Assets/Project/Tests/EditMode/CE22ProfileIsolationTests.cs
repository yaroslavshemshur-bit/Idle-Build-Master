using System;
using System.IO;
using IBM.Presentation;
using NUnit.Framework;

namespace IBM.Tests.EditMode
{
    public sealed class CE22ProfileIsolationTests
    {
        [TestCase("")]
        [TestCase("relative/saves")]
        [TestCase("C:relative")]
        public void RefusesAmbiguousTestDirectories(string value)
        { Assert.Throws<ArgumentException>(() => LocalSaveLocation.ValidateOverride(value)); }

        [Test]
        public void RefusesFilesystemRoot()
        { Assert.Throws<ArgumentException>(() => LocalSaveLocation.ValidateOverride(Path.GetPathRoot(Path.GetTempPath()))); }

        [Test]
        public void ExplicitTestProfileNeverCreatesOrChangesFiles()
        {
            string path = Path.Combine(Path.GetTempPath(), "ibm-profile-" + Guid.NewGuid().ToString("N"));
            Assert.That(LocalSaveLocation.ValidateOverride(path), Is.EqualTo(Path.GetFullPath(path)));
            Assert.That(Directory.Exists(path), Is.False);
        }

        [Test]
        public void DefaultPathReturnsWhenTestOverrideIsRemoved()
        {
            string before = Environment.GetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY");
            string isolated = Path.Combine(Path.GetTempPath(), "ibm-profile-" + Guid.NewGuid().ToString("N"));
            try
            {
                Environment.SetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY", isolated);
                Assert.That(LocalSaveLocation.Resolve("unused"), Is.EqualTo(isolated));
                Environment.SetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY", null);
                Assert.That(LocalSaveLocation.Resolve("normal"), Is.EqualTo(Path.Combine("normal", "saves-power-review-nov09-v3")));
            }
            finally { Environment.SetEnvironmentVariable("IBM_TEST_SAVE_DIRECTORY", before); }
        }
    }
}
