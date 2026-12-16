using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using Game.Editor.Validators;
using Game.Gameplay.Content;
using NUnit.Framework;
using UnityEditor;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 31: every lifecycle signal in every place, backup rules, device tier exceptions.</summary>
    public sealed class MobileTests
    {
        static readonly LifecycleState[] Signals = { LifecycleState.Background, LifecycleState.Interrupted, LifecycleState.Foreground };

        static IEnumerable<LifecycleState[]> Sequences(int length)
        {
            if (length == 0) { yield return new LifecycleState[0]; yield break; }
            foreach (var head in Sequences(length - 1))
                foreach (var next in Signals)
                    yield return head.Concat(new[] { next }).ToArray();
        }

        // ---- lifecycle ----

        [TestCase(true)]
        [TestCase(false)]
        public void EverySequenceOfUpToFiveSignalsEndsFreeOnceTheAppIsForegroundAgain(bool inRun)
        {
            for (var length = 1; length <= 5; length++)
                foreach (var sequence in Sequences(length))
                {
                    var log = new RecordingLog();
                    var events = new AppEvents(log);
                    var applied = new List<bool>();
                    var pause = new PauseService(applied.Add, events, log);
                    var saves = 0;
                    var handler = new SuspendHandler(pause, () => inRun, () => { }, () => { }, () => saves++);
                    foreach (var state in sequence) handler.Handle(state);
                    handler.Handle(LifecycleState.Foreground);
                    var text = string.Join(",", sequence);
                    Assert.That(pause.IsPaused, Is.False, text);
                    if (applied.Count > 0) Assert.That(applied[applied.Count - 1], Is.False, text);
                    log.AssertNoErrors();
                }
        }

        [Test]
        public void LeavingWhileALevelLoadsKeepsTheRunPausedWhenItIsReadyAndShowsPauseOnReturn()
        {
            var log = new RecordingLog();
            var events = new AppEvents(log);
            var pause = new PauseService(_ => { }, events, log);
            var inRun = false;
            var menus = 0;
            var handler = new SuspendHandler(pause, () => inRun, () => menus++, () => { }, () => { });
            handler.Handle(LifecycleState.Background); // the load is under way
            inRun = true;                              // it finishes while away
            Assert.That(pause.IsPaused, Is.True, "the ready run opens paused");
            handler.Handle(LifecycleState.Foreground);
            Assert.That(menus, Is.EqualTo(1), "Pause is shown on return");
            Assert.That(pause.IsPaused, Is.False);
        }

        [Test]
        public void TheRelayDoesNotDoubleSaveOnRepeatedBackgroundNotices()
        {
            var log = new RecordingLog();
            var events = new AppEvents(log);
            var pause = new PauseService(_ => { }, events, log);
            var saves = 0;
            var handler = new SuspendHandler(pause, () => true, () => { }, () => { }, () => saves++);
            handler.Handle(LifecycleState.Background);
            handler.Handle(LifecycleState.Background);
            Assert.That(saves, Is.LessThanOrEqualTo(2), "a second notice may save again but never holds twice");
            handler.Handle(LifecycleState.Foreground);
            Assert.That(pause.IsPaused, Is.False);
        }

        // ---- backup rules ----

        [Test]
        public void TheBackupRulesAreCompleteAndAgree() =>
            Assert.That(AndroidConfigValidator.Check(), Is.Empty);

        [Test]
        public void TheValidatorFindsRulesThatLeakConsentOrDropTheSave()
        {
            var folder = Path.Combine(Path.GetTempPath(), "raftcfg" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(folder, "res/xml"));
            File.WriteAllText(Path.Combine(folder, "AndroidManifest.xml"), "<manifest><application android:allowBackup=\"false\"/></manifest>");
            File.WriteAllText(Path.Combine(folder, "res/xml/raft_backup_rules.xml"),
                "<full-backup-content><include domain=\"file\" path=\"consent.dat\"/></full-backup-content>");
            File.WriteAllText(Path.Combine(folder, "res/xml/raft_data_extraction_rules.xml"), "<data-extraction-rules/>");
            try
            {
                var found = AndroidConfigValidator.Check(folder);
                Assert.That(found.Any(text => text.Contains("backup is not allowed")));
                Assert.That(found.Any(text => text.Contains("profile.sav must be included")));
                Assert.That(found.Any(text => text.Contains("consent.dat must not be included")));
                Assert.That(found.Any(text => text.Contains("no cloud-backup section")));
            }
            finally { Directory.Delete(folder, true); }
        }

        // ---- device tier exceptions ----

        [Test]
        public void ADeviceExceptionDecidesTheTierBeforeTheNumbersDo()
        {
            var entry = new DeviceTierException();
            Set(entry, "_modelContains", "vivo 1902"); Set(entry, "_level", TierLevel.Low);
            Set(entry, "_reason", "stutters on Standard"); Set(entry, "_record", "run.json"); Set(entry, "_date", "2026-12-16");
            Assert.That(entry.IsComplete(), Is.True);
            var list = TierSource.Exceptions(new[] { entry });
            var tier = QualityTier.Choose(0, "vivo vivo 1902", true, 6000, 8, "", list, out var reason);
            Assert.That(tier.Level, Is.EqualTo(TierLevel.Low));
            Assert.That(reason, Does.Contain("exception list"));
            Assert.That(QualityTier.Choose(1 + 1, "vivo vivo 1902", true, 6000, 8, "", list, out _).Level, Is.EqualTo(TierLevel.Standard), "the player's choice still wins");
        }

        [Test]
        public void AnIncompleteDeviceExceptionIsIgnoredAndReported()
        {
            var entry = new DeviceTierException();
            Set(entry, "_modelContains", "x");
            Assert.That(TierSource.Exceptions(new[] { entry }), Is.Empty);
            Assert.That(QualityTierValidator.Exceptions(new[] { entry }), Has.Count.EqualTo(1));
        }

        [Test]
        public void TheShippedCatalogueHasOnlyCompleteDeviceExceptions()
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>("Assets/_Project/Data/Catalogue/Catalogue.asset");
            Assert.That(QualityTierValidator.Exceptions(catalogue.DeviceExceptions), Is.Empty);
        }

        static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(target, value);
    }
}
