using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Editor.Build;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>The asset folders: what must not be in them, and what must be said about what is.</summary>
    public sealed class AssetTests
    {
        string _folder;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "assets-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_folder, true);

        [Test]
        public void TheProjectsAssetsPassEveryRule() => Assert.That(AssetChecks.All(), Is.Empty);

        [Test]
        public void ABrokenScriptReferenceIsFound()
        {
            File.WriteAllText(Path.Combine(_folder, "a.prefab"), "MonoBehaviour:\n  m_Script: {fileID: 0}\n");
            File.WriteAllText(Path.Combine(_folder, "b.prefab"), "MonoBehaviour:\n  m_Script: {fileID: 11500000, guid: abc, type: 3}\n");
            var found = AssetChecks.MissingScripts(_folder);
            Assert.That(found.Count, Is.EqualTo(1));
            Assert.That(found[0], Does.Contain("a.prefab"));
        }

        [Test]
        public void AResourcesFolderIsFound()
        {
            Directory.CreateDirectory(Path.Combine(_folder, "Deep", "Resources"));
            Assert.That(AssetChecks.ResourcesFolders(_folder).Count, Is.EqualTo(1));
        }

        [Test]
        public void AFolderOfSomeoneElseMustBeInTheRegister()
        {
            Directory.CreateDirectory(Path.Combine(_folder, "_Project"));
            Directory.CreateDirectory(Path.Combine(_folder, "SomeAsset"));
            Assert.That(AssetChecks.UnregisteredFolders(_folder, "nothing here").Count, Is.EqualTo(1));
            Assert.That(AssetChecks.UnregisteredFolders(_folder, "| SomeAsset | 1.0 |"), Is.Empty);
        }

        [Test]
        public void APictureWithNoRowInTheRegisterIsFound()
        {
            var art = Path.Combine(_folder, "Art");
            Directory.CreateDirectory(Path.Combine(art, "Known"));
            Directory.CreateDirectory(Path.Combine(art, "Stray"));
            File.WriteAllText(Path.Combine(art, "Known", "a.png"), "x");
            File.WriteAllText(Path.Combine(art, "Stray", "b.png"), "x");
            var register = $"| `{art.Replace('\\', '/')}/Known` | here | mine |\n";
            var found = AssetChecks.Unlicensed(art, register);
            Assert.That(found.Count, Is.EqualTo(1));
            Assert.That(found[0], Does.Contain("b.png"));
        }

        [Test]
        public void ThePathsTheCodeUsesForAssetsAreInTheirFolders() =>
            Assert.That(new[] { ProjectSetup.BootScene, RaftSceneSetup.PlayScene }.Where(path => !File.Exists(path)), Is.Empty);
    }
}
