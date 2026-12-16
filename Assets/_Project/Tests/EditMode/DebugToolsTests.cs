using System.IO;
using System.Linq;
using Game.Editor.Validators;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 32: nothing of the development tools or the tests can be in a release scene or prefab.</summary>
    public sealed class DebugToolsTests
    {
        [Test]
        public void TheShippedScenesAndPrefabsHoldNoDevelopmentOrTestScript() =>
            Assert.That(ReleaseSceneScan.CheckProject(), Is.Empty);

        [Test]
        public void TheScanFindsASeededDevelopmentScriptInAScene()
        {
            var forbidden = ReleaseSceneScan.ForbiddenGuids();
            Assert.That(forbidden.Count, Is.GreaterThan(5), "the DevTools and test scripts were found");
            var one = forbidden.First();
            var path = Path.Combine(Path.GetTempPath(), "seeded-" + System.Guid.NewGuid().ToString("N") + ".unity");
            File.WriteAllText(path, "--- !u!114 &1\nMonoBehaviour:\n  m_Script: {fileID: 11500000, guid: " + one + ", type: 3}\n");
            var clean = Path.Combine(path + ".clean.unity");
            File.WriteAllText(clean, "--- !u!114 &1\nMonoBehaviour:\n  m_Script: {fileID: 11500000, guid: 0123456789abcdef0123456789abcdef, type: 3}\n");
            try
            {
                Assert.That(ReleaseSceneScan.Scan(new[] { path }, forbidden), Has.Count.EqualTo(1));
                Assert.That(ReleaseSceneScan.Scan(new[] { clean }, forbidden), Is.Empty);
            }
            finally { File.Delete(path); File.Delete(clean); }
        }
    }
}
