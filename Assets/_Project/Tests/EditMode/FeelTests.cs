using System;
using System.IO;
using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Run;
using Game.Systems.Input;
using Game.Systems.Persistence;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>What the player can set and feel: the settings, the buzz, the volumes, the calmer screen.</summary>
    public sealed class FeelTests
    {
        // ---- the settings ----

        [Test]
        public void EveryNewSettingHasItsDefaultAndRange()
        {
            Assert.That(SettingKeys.Vibration.Default, Is.True);
            Assert.That(SettingKeys.ReduceShake.Default, Is.False);
            Assert.That(SettingKeys.Sensitivity.Default, Is.EqualTo(1.0));
            Assert.That(SettingKeys.MusicVolume.Default, Is.EqualTo(0.8));
            Assert.That(SettingKeys.SfxVolume.Default, Is.EqualTo(1.0));
            Assert.That(SettingKeys.UiVolume.Default, Is.EqualTo(1.0));
            foreach (var key in new[] { SettingKeys.MusicVolume, SettingKeys.SfxVolume, SettingKeys.UiVolume })
            {
                Assert.That(key.Accepts(0.0) && key.Accepts(1.0), key.Name);
                Assert.That(key.Accepts(-0.1) || key.Accepts(1.1), Is.False, key.Name);
            }
            Assert.That(SettingKeys.Sensitivity.Accepts(0.5) && SettingKeys.Sensitivity.Accepts(1.5), Is.True);
            Assert.That(SettingKeys.Sensitivity.Accepts(0.4) || SettingKeys.Sensitivity.Accepts(1.6), Is.False);
        }

        [Test]
        public void ANewSettingSurvivesARestartAndABadOneGivesTheDefault()
        {
            var folder = Path.Combine(Path.GetTempPath(), "feel-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var log = new RecordingLog();
                var path = Path.Combine(folder, "settings.json");
                var store = new JsonSettingsStore(path, new AppEvents(log), log);
                store.Open();
                store.Set(SettingKeys.Vibration, false);
                store.Set(SettingKeys.MusicVolume, 0.35);
                store.Set(SettingKeys.Sensitivity, 1.25);
                store.Set(SettingKeys.UiVolume, 7.0); // out of range: refused
                Assert.That(store.Flush(), Is.True);
                var again = new JsonSettingsStore(path, new AppEvents(log), log);
                Assert.That(again.Open(), Is.True);
                Assert.That(again.Get(SettingKeys.Vibration), Is.False);
                Assert.That(again.Get(SettingKeys.MusicVolume), Is.EqualTo(0.35));
                Assert.That(again.Get(SettingKeys.Sensitivity), Is.EqualTo(1.25));
                Assert.That(again.Get(SettingKeys.UiVolume), Is.EqualTo(1.0));
            }
            finally { Directory.Delete(folder, true); }
        }

        [Test]
        public void SensitivityScalesSteeringAndNeverPastFull()
        {
            var source = new IntentCollector();
            source.Tune(() => 0f, () => 1f, () => 0.5f);
            source.Steer("a", 0.8f);
            Assert.That(source.Sample(1).Steer, Is.EqualTo(0.4f).Within(1e-4f));
            source.Tune(() => 0f, () => 1f, () => 1.5f);
            Assert.That(source.Sample(2).Steer, Is.EqualTo(1f).Within(1e-4f));
        }

        // ---- the buzz ----

        [Test]
        public void NothingBuzzesWithVibrationOffAndATooQuickSecondPulseIsDropped()
        {
            var inner = new RecordingHaptics();
            var on = true;
            var now = 10.0;
            var gate = new GatedHaptics(inner, () => on, () => now);
            gate.Pulse(HapticKind.Light);
            now += 0.05;
            gate.Pulse(HapticKind.Heavy);
            now += 0.06;
            gate.Pulse(HapticKind.Medium);
            on = false;
            now += 1;
            gate.Pulse(HapticKind.Heavy);
            Assert.That(inner.Pulses, Is.EqualTo(new[] { HapticKind.Light, HapticKind.Medium }));
        }

        [Test]
        public void ADeviceThatCannotBuzzNeverHarmsTheCaller()
        {
            var inner = new RecordingHaptics { Throws = true };
            var gate = new GatedHaptics(inner, () => true, () => 1.0);
            Assert.DoesNotThrow(() => gate.Pulse(HapticKind.Light));
        }

        [Test]
        public void TheRunBuzzesForTheMomentsAndNotAfterItIsLetGo()
        {
            var log = new RecordingLog();
            var events = new RunEvents(log);
            var haptics = new RecordingHaptics();
            var run = new RunHaptics(haptics);
            run.Bind(events);
            events.PickupCollected.Publish(new PickupCollected(1, 5, 1));
            events.CheckpointReached.Publish(new CheckpointReached(0, 2, 2));
            events.HazardHit.Publish(new HazardHit(3, 1, -10));
            events.PhaseChanged.Publish(new PhaseChange(RunPhase.Countdown, RunPhase.Active));
            events.PhaseChanged.Publish(new PhaseChange(RunPhase.Active, RunPhase.Won));
            Assert.That(haptics.Pulses, Is.EqualTo(new[]
                { HapticKind.Light, HapticKind.Light, HapticKind.Medium, HapticKind.Heavy }));
            run.Unbind();
            events.HazardHit.Publish(new HazardHit(3, 2, -10));
            Assert.That(haptics.Pulses.Count, Is.EqualTo(4));
            Assert.That(events.SubscriberCount, Is.Zero, events.DescribeSubscribers());
            log.AssertNoErrors();
        }

        // ---- the volumes ----

        [Test]
        public void EachBusKeepsItsOwnVolumeAndBadValuesAreHeld()
        {
            var volumes = new BusVolumes();
            volumes.Set(AudioBus.Music, 0.4f);
            volumes.Set(AudioBus.Sfx, 2f);
            volumes.Set(AudioBus.Ui, -1f);
            Assert.That(volumes.Effective(AudioBus.Music), Is.EqualTo(0.4f));
            Assert.That(volumes.Effective(AudioBus.Sfx), Is.EqualTo(1f));
            Assert.That(volumes.Effective(AudioBus.Ui), Is.EqualTo(0f));
            volumes.Set(AudioBus.Music, float.NaN);
            Assert.That(volumes.Effective(AudioBus.Music), Is.EqualTo(1f));
        }

        [Test]
        public void ASliderIsALinearGainAndMinusEightyDecibelsAtTheFloor()
        {
            Assert.That(BusVolumes.Decibels(1f), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(BusVolumes.Decibels(0.5f), Is.EqualTo(-6.02f).Within(0.01f));
            Assert.That(BusVolumes.Decibels(0f), Is.EqualTo(BusVolumes.FloorDecibels));
        }

        [Test]
        public void OverlappingDucksTakeTheDeepestAndEachEndsOnItsOwn()
        {
            var volumes = new BusVolumes();
            var changes = 0;
            volumes.Changed = () => changes++;
            volumes.Set(AudioBus.Music, 0.8f);
            var shallow = volumes.Duck(0.25f);
            var deep = volumes.Duck(0.5f);
            Assert.That(volumes.Effective(AudioBus.Music), Is.EqualTo(0.4f).Within(1e-4f));
            Assert.That(volumes.Effective(AudioBus.Sfx), Is.EqualTo(1f), "only music ducks");
            deep.Dispose();
            deep.Dispose(); // twice is harmless
            Assert.That(volumes.Effective(AudioBus.Music), Is.EqualTo(0.6f).Within(1e-4f));
            shallow.Dispose();
            Assert.That(volumes.Effective(AudioBus.Music), Is.EqualTo(0.8f).Within(1e-4f));
            Assert.That(changes, Is.GreaterThan(0));
        }
    }
}
