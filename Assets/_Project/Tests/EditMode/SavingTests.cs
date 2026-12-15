using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Profile;
using Game.Core.Run;
using Game.Systems.Persistence;
using Newtonsoft.Json;
using NUnit.Framework;
using Map = System.Collections.Generic.Dictionary<string, object>;
using List = System.Collections.Generic.List<object>;

namespace Game.Tests.EditMode
{
    /// <summary>The save record, the load table, the files and preferences (U-12 to U-18).</summary>
    public sealed class SavingTests
    {
        readonly JsonProfileSerializer _serializer = new JsonProfileSerializer();
        ManualClock _clock;
        RecordingLog _log;
        string _folder;

        [SetUp]
        public void SetUp()
        {
            _clock = new ManualClock();
            _log = new RecordingLog();
            _folder = Path.Combine(Path.GetTempPath(), "raft-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_folder, true);

        ProfileRepository Repository(ISaveStore store, ProfileMigrator migrator = null, AppEvents events = null) =>
            new ProfileRepository(store, _serializer, migrator ?? new ProfileMigrator(), _clock,
                events ?? new AppEvents(_log), _log);

        static RunResult Result(string level, bool won, double seconds, int id = 1)
        {
            var bytes = new byte[16];
            BitConverter.GetBytes(id).CopyTo(bytes, 0);
            return new RunResult
            {
                RunId = new RunId(bytes),
                LevelId = level,
                Outcome = won ? RunOutcome.Won : RunOutcome.Lost,
                Seconds = seconds,
            };
        }

        byte[] Bytes(Map payload, int version = 1) => _serializer.Encode(version, 0, payload);

        byte[] Won(int times) => Bytes(new Map
        {
            { "levels", new Map { { "a", new Map { { "completed", true }, { "bestTimeMs", 5L }, { "attempts", (long)times } } } } },
        });

        static long Attempts(ProfileRepository repository) => repository.Current.FindLevel("a")?.Attempts ?? 0;

        static byte[] Text(string text) => Encoding.UTF8.GetBytes(text);

        [Test]
        public void ValuesOfTheWrongTypeAreNotErrors()
        {
            Assert.IsNull(_serializer.TryDecode(Text("{\"schemaVersion\":1,\"checksum\":5,\"payload\":\"{}\"}")));
            var store = new MemorySaveStore();
            store.Files[SaveFile.Primary] = Bytes(new Map
            {
                { "levels", new Map { { "a", new Map { { "completed", "yes" }, { "attempts", "many" }, { "bestTimeMs", new List() } } } } },
                { "milestones", 4L },
                { "cosmetics", new Map { { "selected", new Map { { "hat", 2L } } } } },
            });
            var repository = Repository(store);
            Assert.AreEqual(ProfileStatus.Healthy, repository.Load());
            var record = repository.Current.FindLevel("a");
            Assert.IsFalse(record.Completed);
            Assert.AreEqual(0, record.Attempts);
            Assert.AreEqual(-1, record.BestTimeMs);
            Assert.AreEqual("", repository.Current.SelectedCosmetic("hat"));
            Assert.IsTrue(repository.ApplyRunResult(Result("a", true, 1)));
        }

        [Test]
        public void UnknownFieldsSurviveBeingWrittenAgain()
        {
            var store = new MemorySaveStore();
            store.Files[SaveFile.Primary] = Bytes(new Map
            {
                { "levels", new Map { { "level.gone", new Map { { "attempts", 2L }, { "extra", 7L } } } } },
                { "mystery", new List { 1L, 2.5, "é", null } },
            });
            var repository = Repository(store);
            repository.Load();
            repository.ApplyRunResult(Result("a", true, 2));
            Assert.IsTrue(repository.Commit(CommitReason.RunEnd));
            var written = _serializer.TryDecode(store.Files[SaveFile.Primary]).Payload;
            var gone = (Map)((Map)written["levels"])["level.gone"];
            Assert.AreEqual(7L, gone["extra"]);
            CollectionAssert.AreEqual(new object[] { 1L, 2.5, "é", null }, (List)written["mystery"]);
        }

        [Test]
        public void ADamagedPrimaryFallsBackToTheBackup(
            [Values("truncated", "empty", "bit flipped", "not json", "missing")] string damage)
        {
            var good = Won(4);
            var flipped = (byte[])good.Clone();
            flipped[flipped.Length - 8] ^= 1;
            var store = new MemorySaveStore();
            if (damage == "truncated") store.Files[SaveFile.Primary] = good.Take(good.Length / 2).ToArray();
            if (damage == "empty") store.Files[SaveFile.Primary] = new byte[0];
            if (damage == "bit flipped") store.Files[SaveFile.Primary] = flipped;
            if (damage == "not json") store.Files[SaveFile.Primary] = Text("hello");
            store.Files[SaveFile.Backup] = good;
            var repository = Repository(store);
            Assert.AreEqual(ProfileStatus.RecoveredFromBackup, repository.Load());
            Assert.AreEqual(4, Attempts(repository));
            Assert.IsFalse(store.Files.ContainsKey(SaveFile.Primary), "the bad file is out of the way");
            repository.Commit(CommitReason.Quit);
            Assert.AreEqual(ProfileStatus.Healthy, Repository(store).Load(), "not told again");
        }

        [Test]
        public void BothDamagedStartsFreshAndKeepsTheFiles()
        {
            var store = new MemorySaveStore();
            store.Files[SaveFile.Primary] = Text("x");
            store.Files[SaveFile.Backup] = new byte[0];
            Assert.AreEqual(ProfileStatus.StartedFresh, Repository(store).Load());
            CollectionAssert.AreEqual(new[] { SaveFile.Primary, SaveFile.Backup }, store.Quarantined);
        }

        [Test]
        public void AFirstStartIsHealthyAndWritesNothing()
        {
            var store = new MemorySaveStore();
            var repository = Repository(store);
            Assert.AreEqual(ProfileStatus.Healthy, repository.Load());
            Assert.IsTrue(repository.Commit(CommitReason.Suspend));
            Assert.AreEqual(0, store.Writes);
        }

        [Test]
        public void ANewerSchemaIsNeverTouched([Values(true, false)] bool primaryIsNewer)
        {
            var newer = _serializer.Encode(2, 0, new Map { { "levels", new Map { { "a", new Map { { "attempts", 1L } } } } } });
            var store = new MemorySaveStore();
            store.Files[SaveFile.Primary] = primaryIsNewer ? newer : Text("bad");
            store.Files[SaveFile.Backup] = primaryIsNewer ? Won(9) : newer;
            var before = new Dictionary<SaveFile, byte[]>(store.Files);
            var repository = Repository(store);
            Assert.AreEqual(ProfileStatus.ReadOnly, repository.Load());
            repository.ApplyRunResult(Result("a", true, 1));
            Assert.IsFalse(repository.Commit(CommitReason.RunEnd));
            Assert.IsFalse(repository.Reset());
            Assert.AreEqual(1, Attempts(repository), "play goes on in memory");
            CollectionAssert.AreEquivalent(before, store.Files);
        }

        [Test]
        public void UnreadableStorageIsNotDamage()
        {
            var store = new MemorySaveStore();
            store.Files[SaveFile.Primary] = Won(2);
            store.Unreadable = true;
            var repository = Repository(store);
            Assert.AreEqual(ProfileStatus.Unavailable, repository.Load());
            repository.MarkMilestone("m");
            Assert.AreEqual(0, store.Writes + store.Quarantined.Count);
            store.Unreadable = false;
            Assert.AreEqual(ProfileStatus.Healthy, repository.Load());
            Assert.AreEqual(2, Attempts(repository));
        }

        [Test]
        public void AResultCountsOnceAndBestTimeOnlyImproves()
        {
            var repository = Repository(new MemorySaveStore());
            repository.Load();
            Assert.IsTrue(repository.ApplyRunResult(Result("a", false, 9, 1)));
            Assert.IsFalse(repository.ApplyRunResult(Result("a", false, 9, 1)), "the same run again");
            Assert.AreEqual(-1, repository.Current.FindLevel("a").BestTimeMs, "a loss has no time");
            repository.ApplyRunResult(Result("a", true, 30, 2));
            repository.ApplyRunResult(Result("a", true, 20.5, 3));
            repository.ApplyRunResult(Result("a", true, 25, 4));
            repository.ApplyRunResult(Result("a", false, 1, 5));
            var record = repository.Current.FindLevel("a");
            Assert.AreEqual(5, record.Attempts);
            Assert.AreEqual(20500, record.BestTimeMs);
            Assert.IsTrue(record.Completed);
            for (var id = 10; id < 50; id++) repository.ApplyRunResult(Result("b", true, 1, id));
            repository.Commit(CommitReason.RunEnd);
            Assert.AreEqual(40, repository.Current.FindLevel("b").Attempts);
        }

        [Test]
        public void FailedWritesKeepTheChangesAndAreAnnounced()
        {
            var store = new MemorySaveStore();
            var events = new AppEvents(_log);
            var told = new List<(bool, CommitReason)>();
            events.ProfileSaved.Subscribe(info => told.Add((info.Success, info.Reason)));
            var repository = Repository(store, events: events);
            repository.Load();
            store.Unwritable = true;
            repository.ApplyRunResult(Result("a", true, 1));
            for (var attempt = 0; attempt < 3; attempt++) Assert.IsFalse(repository.Commit(CommitReason.RunEnd));
            Assert.AreEqual(3, repository.FailedInARow);
            Assert.IsTrue(repository.HasChanges);
            store.Unwritable = false;
            Assert.IsTrue(repository.Commit(CommitReason.Suspend));
            Assert.AreEqual(0, repository.FailedInARow);
            Assert.AreEqual((true, CommitReason.Suspend), told[told.Count - 1]);
            Assert.AreEqual(4, told.Count);
        }

        [Test]
        public void MilestonesAreWrittenAtOnceAndChoicesAtTheNextPoint()
        {
            var store = new MemorySaveStore();
            var repository = Repository(store);
            repository.Load();
            repository.SelectCosmetic("hat", "red");
            Assert.AreEqual(0, store.Writes);
            repository.MarkMilestone("first");
            Assert.AreEqual(1, store.Writes);
            var again = Repository(store);
            again.Load();
            Assert.IsTrue(again.Current.HasMilestone("first"));
            Assert.AreEqual("red", again.Current.SelectedCosmetic("hat"));
        }

        [Test]
        public void ResetDoesNotComeBack()
        {
            var repository = Repository(new FileSaveStore(_folder, _clock));
            repository.Load();
            for (var id = 0; id < 3; id++)
            {
                repository.ApplyRunResult(Result("a", true, 1, id));
                Assert.IsTrue(repository.Commit(CommitReason.RunEnd));
            }
            Assert.IsTrue(repository.Reset());
            var again = Repository(new FileSaveStore(_folder, _clock));
            Assert.AreEqual(ProfileStatus.Healthy, again.Load());
            Assert.AreEqual(0, Attempts(again));
            Assert.IsFalse(File.Exists(Path.Combine(_folder, "profile.bak")));
        }

        [Test]
        public void AKillAtAnyStepLeavesTheOldOrTheNew([Values(0, 1, 2, 3)] int steps)
        {
            var store = new KilledStore(_folder, _clock);
            var repository = Repository(store);
            repository.Load();
            for (var id = 0; id < 2; id++)
            {
                repository.ApplyRunResult(Result("a", true, 1, id));
                repository.Commit(CommitReason.RunEnd);
            }
            store.StepsLeft = steps; // 3 is past the last disk step, so the write completes
            repository.ApplyRunResult(Result("a", true, 1, 2));
            repository.Commit(CommitReason.RunEnd);
            var again = Repository(new FileSaveStore(_folder, _clock));
            var status = again.Load();
            Assert.IsTrue(status == ProfileStatus.Healthy || status == ProfileStatus.RecoveredFromBackup, status.ToString());
            Assert.AreEqual(steps == 3 ? 3 : 2, Attempts(again));
            Assert.IsFalse(File.Exists(Path.Combine(_folder, "profile.tmp")));
        }

        [Test]
        public void QuarantineKeepsTheNewestThree()
        {
            var store = new FileSaveStore(_folder, _clock);
            for (var round = 0; round < 5; round++)
            {
                File.WriteAllText(Path.Combine(_folder, "profile.sav"), round.ToString());
                _clock.Advance(1);
                Assert.IsTrue(store.Quarantine(SaveFile.Primary));
            }
            var kept = Directory.GetFiles(Path.Combine(_folder, "quarantine")).OrderBy(name => name).ToArray();
            Assert.AreEqual(3, kept.Length);
            Assert.AreEqual("2", File.ReadAllText(kept[0]));
        }

        [Test]
        public void OnlyTheExpectedFieldsAreWritten()
        {
            var store = new MemorySaveStore();
            var repository = Repository(store);
            repository.Load();
            repository.ApplyRunResult(Result("a", true, 1));
            repository.Commit(CommitReason.RunEnd);
            CollectionAssert.AreEquivalent(new[] { "appliedRunIds", "cosmetics", "levels", "milestones", "wallet" },
                _serializer.TryDecode(store.Files[SaveFile.Primary]).Payload.Keys);
        }

        [Test]
        public void TheStoredSaveFromTheGodotVersionStillLoads()
        {
            var store = new MemorySaveStore();
            store.Files[SaveFile.Primary] = File.ReadAllBytes("Assets/_Project/Tests/EditMode/Fixtures/profile_v1.sav");
            var repository = Repository(store);
            Assert.AreEqual(ProfileStatus.Healthy, repository.Load());
            var record = repository.Current.FindLevel("level.river.01");
            Assert.IsTrue(record.Completed);
            Assert.AreEqual(71200, record.BestTimeMs);
            Assert.AreEqual(3, record.Attempts);
            Assert.IsTrue(repository.Current.HasMilestone("sample.milestone"));
        }

        sealed class Rename : IProfileMigration
        {
            readonly string _old, _new;
            public Rename(int from, string oldKey, string newKey) { FromVersion = from; _old = oldKey; _new = newKey; }
            public int FromVersion { get; }
            public Map Apply(Map input)
            {
                if (!input.TryGetValue(_old, out var value)) return null;
                input.Remove(_old);
                input[_new] = value;
                return input;
            }
        }

        [Test]
        public void MigrationStepsRunInOrderAndBeforeDefaults()
        {
            var migrator = new ProfileMigrator(new IProfileMigration[] { new Rename(1, "marks", "stamps"), new Rename(2, "stamps", "milestones") }, 3);
            var store = new MemorySaveStore();
            store.Files[SaveFile.Primary] = Bytes(new Map { { "marks", new List { "kept" } } });
            var repository = Repository(store, migrator);
            Assert.AreEqual(ProfileStatus.Healthy, repository.Load());
            Assert.IsTrue(repository.Current.HasMilestone("kept"));
            Assert.IsTrue(repository.HasChanges);
        }

        [Test]
        public void ABrokenMigrationChainLeavesTheFilesAlone()
        {
            Assert.IsFalse(new ProfileMigrator(new IProfileMigration[] { new Rename(2, "a", "b") }, 2).Valid);
            Assert.IsFalse(new ProfileMigrator(null, 2).Valid);
            Assert.IsTrue(new ProfileMigrator().Valid);
            var store = new MemorySaveStore();
            var bytes = Bytes(new Map());
            store.Files[SaveFile.Primary] = bytes;
            var repository = Repository(store, new ProfileMigrator(new IProfileMigration[] { new Rename(1, "absent", "b") }, 2));
            Assert.AreEqual(ProfileStatus.ReadOnly, repository.Load());
            repository.MarkMilestone("m");
            Assert.AreSame(bytes, store.Files[SaveFile.Primary]);
            Assert.AreEqual(0, store.Writes + store.Quarantined.Count);
        }

        [Test]
        public void ASettingSurvivesARestartAndIsAnnouncedOnce()
        {
            var path = Path.Combine(_folder, "settings.json");
            var events = new AppEvents(_log);
            var told = new List<string>();
            events.SettingsChanged.Subscribe(change => told.Add(change.Key));
            var store = new JsonSettingsStore(path, events, _log);
            store.Open();
            Assert.IsFalse(store.Get(SettingKeys.AudioMute));
            store.Set(SettingKeys.AudioMute, true);
            store.Set(SettingKeys.AudioMute, true);
            store.Set(SettingKeys.ControlsScale, 1.25);
            Assert.IsTrue(store.Flush());
            CollectionAssert.AreEqual(new[] { "settings.audio.mute", "settings.controls.scale" }, told);
            var again = new JsonSettingsStore(path, events, _log);
            Assert.IsTrue(again.Open());
            Assert.IsTrue(again.Get(SettingKeys.AudioMute));
            Assert.AreEqual(1.25, again.Get(SettingKeys.ControlsScale));
        }

        [Test]
        public void SettingsThatAreNotAllowedOrReadableGiveTheDefault()
        {
            var path = Path.Combine(_folder, "settings.json");
            File.WriteAllText(path, "{\"settings.audio.mute\":7,\"settings.controls.scale\":3.5}");
            var store = new JsonSettingsStore(path, new AppEvents(_log), _log);
            Assert.IsTrue(store.Open());
            Assert.IsFalse(store.Get(SettingKeys.AudioMute), "wrong type");
            Assert.AreEqual(1.0, store.Get(SettingKeys.ControlsScale), "out of range");
            store.Set(SettingKeys.ControlsScale, 9.0);
            Assert.AreEqual(1.0, store.Get(SettingKeys.ControlsScale), "refused");
            File.WriteAllText(path, "[x\n%%%= =\n");
            var broken = new JsonSettingsStore(path, new AppEvents(_log), _log);
            Assert.IsFalse(broken.Open());
            Assert.IsFalse(broken.Get(SettingKeys.AudioMute));
        }

        [Test]
        public void ConsentIsKeptAndUnreadableMeansDenied()
        {
            var path = Path.Combine(_folder, "consent.json");
            var consent = new ConsentService(path);
            var changes = 0;
            consent.Changed.Subscribe(_ => changes++);
            consent.SetAllowed(ConsentCategory.Analytics, true);
            consent.SetAllowed(ConsentCategory.Analytics, true);
            Assert.AreEqual(1, changes);
            Assert.IsTrue(new ConsentService(path).IsAllowed(ConsentCategory.Analytics));
            Assert.IsFalse(new ConsentService(path).IsAllowed(ConsentCategory.CrashReporting));
            foreach (var damaged in new[] { "", "{not json", "[]", "{\"policyVersion\":99,\"allowed\":[\"Analytics\"]}",
                "{\"policyVersion\":1,\"allowed\":\"Analytics\"}", "{\"policyVersion\":\"1\",\"allowed\":[\"Analytics\"]}" })
            {
                File.WriteAllText(path, damaged);
                Assert.IsFalse(new ConsentService(path).IsAllowed(ConsentCategory.Analytics), damaged);
            }
        }

        sealed class Spy : IAnalytics
        {
            public int Count;
            public void Track(in AnalyticsEvent evt) => Count++;
            public System.Threading.Tasks.Task FlushAsync(System.Threading.CancellationToken ct) => System.Threading.Tasks.Task.CompletedTask;
        }

        [Test]
        public void DeniedAnalyticsIsDroppedAndNeverReplayed()
        {
            var consent = new ConsentService();
            var spy = new Spy();
            var gated = new ConsentGatedAnalytics(spy, consent);
            gated.Track(new AnalyticsEvent(AnalyticsKind.AppReady));
            consent.SetAllowed(ConsentCategory.Analytics, true);
            Assert.AreEqual(0, spy.Count);
            gated.Track(new AnalyticsEvent(AnalyticsKind.AppReady));
            Assert.AreEqual(1, spy.Count);
        }
    }
}
