using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Profile;
using Game.Editor.Validators;
using Game.Gameplay.Content;
using Game.Systems.Persistence;
using NUnit.Framework;
using UnityEditor;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 38: every released save fixture migrates to the current schema and is never edited; every
    /// released content id stays in the catalogue or on the retired list.</summary>
    public sealed class ReleasedUpgradeTests
    {
        const string Folder = "Assets/_Project/Tests/EditMode/Fixtures";

        static string[] Fixtures() => Directory.GetFiles(Folder, "profile_*.sav").OrderBy(path => path).ToArray();

        static Dictionary<string, string> Locked() =>
            File.ReadAllLines(Path.Combine(Folder, "fixtures.sha256")).Where(line => line.Trim().Length > 0 && !line.StartsWith("#"))
                .Select(line => line.Split(' ')).ToDictionary(part => part[0], part => part[1]);

        static string Hash(string path)
        {
            using (var sha = SHA256.Create()) return string.Concat(sha.ComputeHash(File.ReadAllBytes(path)).Select(one => one.ToString("x2")));
        }

        [Test]
        public void EveryFixtureIsListedAndUnchanged()
        {
            var locked = Locked();
            Assert.That(Fixtures().Select(Path.GetFileName).Except(locked.Keys), Is.Empty, "a fixture is not in fixtures.sha256");
            foreach (var pair in locked)
                Assert.That(Hash(Path.Combine(Folder, pair.Key)), Is.EqualTo(pair.Value), pair.Key + " was edited; a released fixture is never changed");
        }

        [Test]
        public void EveryReleasedFixtureLoadsAtTheCurrentSchemaAndWritesBack()
        {
            foreach (var path in Fixtures())
            {
                var log = new RecordingLog();
                var store = new MemorySaveStore();
                store.Files[SaveFile.Primary] = File.ReadAllBytes(path);
                var repository = new ProfileRepository(store, new JsonProfileSerializer(), new ProfileMigrator(), new ManualClock(), new AppEvents(log), log);
                Assert.That(repository.Load(), Is.EqualTo(ProfileStatus.Healthy), path);
                Assert.That(repository.Commit(CommitReason.Milestone), Is.True, path);
                var again = new ProfileRepository(store, new JsonProfileSerializer(), new ProfileMigrator(), new ManualClock(), new AppEvents(log), log);
                Assert.That(again.Load(), Is.EqualTo(ProfileStatus.Healthy), path + " after being written by this version");
                log.AssertNoErrors();
            }
        }

        [Test]
        public void ARemovedLevelOrCosmeticInASaveIsKeptAndTolerated()
        {
            // the old fixture names a level that no longer exists in the catalogue
            var log = new RecordingLog();
            var store = new MemorySaveStore();
            store.Files[SaveFile.Primary] = File.ReadAllBytes(Path.Combine(Folder, "profile_v1.sav"));
            var repository = new ProfileRepository(store, new JsonProfileSerializer(), new ProfileMigrator(), new ManualClock(), new AppEvents(log), log);
            repository.Load();
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>("Assets/_Project/Data/Catalogue/Catalogue.asset");
            Assert.That(catalogue.Level("level.river.01"), Is.Null);
            Assert.That(repository.Current.FindLevel("level.river.01"), Is.Not.Null, "the record is kept");
        }

        // ---- released ids ----

        [Test]
        public void TheShippedSnapshotPassesAndIsEmptyBeforeTheFirstRelease()
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>("Assets/_Project/Data/Catalogue/Catalogue.asset");
            Assert.That(ReleasedIdValidator.CheckProject(catalogue), Is.Empty);
        }

        [Test]
        public void AVanishedRepurposedOrMalformedReleasedIdIsFound()
        {
            var current = new List<(string id, string type)> { ("level.a", "level"), ("tuning.a", "tuning") };
            var retired = new[] { "level.old" };
            Assert.That(ReleasedIdValidator.Check("1.0.0 | level.a | level\n1.0.0 | level.old | level\n", current, retired), Is.Empty);
            Assert.That(ReleasedIdValidator.Check("1.0.0 | level.gone | level", current, retired), Has.Count.EqualTo(1));
            Assert.That(ReleasedIdValidator.Check("1.0.0 | tuning.a | level", current, retired), Has.Count.EqualTo(1));
            Assert.That(ReleasedIdValidator.Check("1.0.0 | level.a", current, retired), Has.Count.EqualTo(1));
        }
    }
}
