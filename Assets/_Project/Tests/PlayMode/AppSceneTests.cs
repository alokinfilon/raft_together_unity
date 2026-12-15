using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Run;
using Game.Gameplay.Level;
using Game.Systems.Audio;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    /// <summary>The scene that ships, driven through its own buttons on real frames. Anything
    /// logged as an error fails it.</summary>
    public sealed class AppSceneTests
    {
        const string First = "level.greybox.01";
        const string Second = "level.greybox.02";

        string _folder;
        AppRoot _app;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "raft-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            SceneManager.sceneLoaded += PointAtTheFolder;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            yield return Close();
            SceneManager.sceneLoaded -= PointAtTheFolder;
            Time.timeScale = 1f;
            Directory.Delete(_folder, true);
        }

        /// <summary>Between the scene waking and the root composing itself, which is the moment the
        /// root accepts its settings.</summary>
        void PointAtTheFolder(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var app = root.GetComponentInChildren<AppRoot>();
                if (app != null) app.Dev.DataFolder = _folder;
            }
        }

        IEnumerator Open()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/Bootstrap.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            _app = Object.FindAnyObjectByType<AppRoot>();
            Assert.That(_app, Is.Not.Null);
            _app.ResultDelaySeconds = 0.1f;
            yield return null;
        }

        IEnumerator Close()
        {
            if (_app == null) yield break;
            _app = null;
            // the application first, which takes its run down while the play scene is still there
            yield return SceneManager.UnloadSceneAsync("Bootstrap");
            var play = SceneManager.GetSceneByName("Play");
            if (play.isLoaded) yield return SceneManager.UnloadSceneAsync(play);
        }

        static Button Find(string name) => Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
            .FirstOrDefault(button => button.name == name && button.isActiveAndEnabled);

        static void Press(string name)
        {
            var button = Find(name);
            Assert.That(button, Is.Not.Null, "no button " + name);
            Assert.That(button.interactable, Is.True, name + " is off");
            button.onClick.Invoke();
        }

        static IEnumerator Until(Func<bool> done, string what, float seconds = 15f)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "waited for " + what);
                yield return null;
            }
        }

        IEnumerator Playing() => Until(() => _app.Flow.State == AppState.InRun
            && _app.Host.Current.Phase == RunPhase.Active, "the run to start");

        /// <summary>Nothing is loaded by name, so a reference left empty would only show on the screen
        /// that needs it. All of them are named here.</summary>
        [UnityTest]
        public IEnumerator EverythingTheGameReadsIsReachableFromTheRoot()
        {
            yield return Open();
            foreach (var (name, reference) in new (string, Object)[]
            {
                ("catalogue", _app.Catalogue), ("texts", _app.TextTableAsset), ("buildStamp", _app.BuildStamp),
                ("backdrop", _app.Backdrop), ("markDone", _app.MarkDone), ("markLocked", _app.MarkLocked),
                ("placeholderThumbnail", _app.PlaceholderThumbnail),
                ("particleMaterial", _app.ParticleMaterial), ("rippleMaterial", _app.RippleMaterial),
                ("inputActions", _app.InputActions),
            })
                Assert.That(reference != null, Is.True, "AppRoot." + name + " is empty");
            Assert.That(_app.Catalogue.Levels, Is.Not.Empty);
            foreach (var level in _app.Catalogue.Levels)
                Assert.That(level.Prefab != null, Is.True, level.Id + " has no prefab");
        }

        [UnityTest]
        public IEnumerator TheScriptedPerformanceRunWritesItsRecord()
        {
            yield return Open();
            Press("common.ok");
            var run = _app.gameObject.AddComponent<Game.DevTools.PerformanceRun>();
            run.RetryCount = 2;
            run.SecondsPerLevel = 1f;
            run.MaxLevels = 1;
            run.Begin(_app);
            yield return Until(() => run.Finished, "the performance run", 90f);
            Assert.That(run.RecordPath, Is.Not.Empty);
            var text = File.ReadAllText(run.RecordPath);
            foreach (var field in new[] { "\"p95Ms\"", "\"hitches\"", "\"bytesPerFrame\"", "\"retrySeconds\"", "\"memoryMb\"", "\"bootStagesMs\"" })
                Assert.That(text, Does.Contain(field));
            Assert.That(_app.Flow.State, Is.EqualTo(AppState.Menu));
            Object.Destroy(run);
        }

        [UnityTest]
        public IEnumerator LowMemoryInTheMenuAndInARunLeavesTheGamePlayable()
        {
            yield return Open();
            Press("common.ok");
            Press("settings.title");
            _app.Back();
            Assert.That(_app.Router.ScreenOf(ScreenId.Settings), Is.Not.Null);
            _app.Events.LowMemory.Publish(MemoryPressure.Low);
            yield return null;
            Assert.That(_app.Router.ScreenOf(ScreenId.Settings), Is.Null, "a hidden screen is dropped");
            Press("settings.title");
            Assert.That(_app.Router.Top, Is.EqualTo(ScreenId.Settings), "and made again when wanted");
            _app.Back();

            Press("menu.play");
            Press(First);
            yield return Playing();
            _app.Events.LowMemory.Publish(MemoryPressure.Low);
            for (var frame = 0; frame < 5; frame++) yield return null;
            Assert.That(_app.Host.Current.Phase, Is.EqualTo(RunPhase.Active));
            Assert.That(_app.Host.Current.Effects.ParticleScale, Is.LessThanOrEqualTo(0.5f));
        }

        [UnityTest]
        public IEnumerator ASteadyRunAllocatesLittlePerFrame()
        {
            yield return Open();
            Press("common.ok");
            Press("menu.play");
            Press(First);
            yield return Playing();
            for (var frame = 0; frame < 30; frame++) yield return null; // the first frames warm things up
            var before = GC.GetAllocatedBytesForCurrentThread();
            const int frames = 120;
            for (var frame = 0; frame < frames; frame++) yield return null;
            var perFrame = (GC.GetAllocatedBytesForCurrentThread() - before) / (double)frames;
            TestContext.WriteLine("allocated per frame: " + perFrame.ToString("F1") + " B");
            // 0 B was measured here; the small margin is for the editor. The phone figure comes from
            // the scripted performance run
            Assert.That(perFrame, Is.LessThan(64.0));
        }

        [UnityTest]
        public IEnumerator EveryScreenIdHasAScreenAndTheActionsAssetHasItsMaps()
        {
            yield return Open();
            foreach (ScreenId id in Enum.GetValues(typeof(ScreenId)))
                Assert.That(_app.Router.IsRegistered(id), Is.True, id + " has no screen");
            Assert.That(_app.InputActions.FindActionMap("Run"), Is.Not.Null);
            Assert.That(_app.InputActions.FindActionMap("UI").FindAction("Cancel"), Is.Not.Null);
        }

        /// <summary>Puts the raft on the finish and waits for the result screen.</summary>
        IEnumerator Win()
        {
            var at = _app.Host.Current.Level.Finish.GetComponentInChildren<Collider>().bounds.center;
            at.y = 0f;
            _app.Host.Current.Motor.Teleport(at);
            yield return Until(() => _app.Router.Holds(ScreenId.Result), "the result screen");
        }

        [UnityTest]
        public IEnumerator ALevelIsPickedWonAndRemembered()
        {
            yield return Open();
            Assert.That(_app.Prompts.Showing, Is.EqualTo("welcome.message"));
            Press("common.ok");
            Press("menu.play");
            Assert.That(Find(First).interactable, Is.True);
            Assert.That(Find(Second).interactable, Is.False, "locked until the first is won");

            Press(First);
            yield return Playing();
            Assert.That(_app.Router.Top, Is.Null, "nothing over the run");
            yield return Win();
            Assert.That(_app.Pause.IsPaused, Is.True);
            Assert.That(_app.Profile.Current.FindLevel(First).Completed, Is.True);
            Assert.That(_app.Profile.Current.FindLevel(First).Stars, Is.EqualTo(3), "no hits and fast");
            Assert.That(_app.Profile.Current.Coins, Is.EqualTo(Game.Core.Profile.Economy.WinBonus + 3 * Game.Core.Profile.Economy.CoinPerNewStar));
            Assert.That(File.Exists(Path.Combine(_folder, "profile.sav")), Is.True);

            Press("result.next");
            yield return Playing();
            Assert.That(_app.Host.Current.Level.name, Does.StartWith("level_greybox_02"));
            Assert.That(Object.FindObjectsByType<LevelRoot>(FindObjectsSortMode.None).Length, Is.EqualTo(1),
                "the first level is gone");
            Assert.That(_app.Pause.IsPaused, Is.False);

            // a new start of the game finds what was kept
            yield return Close();
            yield return Open();
            Assert.That(_app.Prompts.IsAsking, Is.False, "welcomed once");
            Press("menu.play");
            Assert.That(Find(Second).interactable, Is.True);
        }

        static Button CardButton(string item) => Object.FindObjectsByType<Image>(FindObjectsSortMode.None)
            .Where(card => card.name == item && card.isActiveAndEnabled)
            .SelectMany(card => card.GetComponentsInChildren<Button>()).FirstOrDefault(button => button.name == "Action");

        [UnityTest]
        public IEnumerator TheShopSellsAndTheNewLookIsWornInTheNextRun()
        {
            yield return Open();
            Press("common.ok");
            var bytes = new byte[16];
            bytes[0] = 7;
            _app.Profile.ApplyRunResult(new RunResult
            {
                RunId = new RunId(bytes), LevelId = First, Outcome = RunOutcome.Won, Stars = 3, PickupCount = 50, Seconds = 30,
            });
            Press("menu.shop");
            yield return null;
            Assert.That(_app.Router.Holds(ScreenId.Shop), Is.True);
            var coins = _app.Profile.Current.Coins;
            Assert.That(coins, Is.EqualTo(85));

            CardButton("tube.night").onClick.Invoke(); // 90 coins: too dear
            Assert.That(_app.Shop.Owns("tube.night"), Is.False);
            Assert.That(_app.Profile.Current.Coins, Is.EqualTo(coins));

            CardButton("tube.sunset").onClick.Invoke(); // 40 coins
            Assert.That(_app.Shop.Owns("tube.sunset"), Is.True);
            Assert.That(_app.Shop.Worn("tube"), Is.EqualTo("tube.sunset"));
            Assert.That(_app.Profile.Current.Coins, Is.EqualTo(coins - 40));
            Assert.That(CardButton("tube.sunset").interactable, Is.False, "already worn");

            Press("tab.hat");
            yield return null;
            Assert.That(CardButton("hat.none").interactable, Is.False, "bare-headed is what is worn");

            Press("shop.back");
            Press("menu.play");
            Press(First);
            yield return Playing();
            var block = new MaterialPropertyBlock();
            var tube = _app.Host.Current.Motor.GetComponentInChildren<Game.Gameplay.Vehicle.RaftBob>().Tube.GetComponentInChildren<Renderer>();
            tube.GetPropertyBlock(block);
            var wanted = _app.Catalogue.Cosmetic("tube.sunset").Tint;
            Assert.That(block.GetColor("_BaseColor").g, Is.EqualTo(wanted.g).Within(0.001f));
            Assert.That(_app.Host.Current.Motor.RiderCount, Is.EqualTo(1 + AppRoot.CrewMates), "the crew is on by default");
        }

        [UnityTest]
        public IEnumerator PauseRetryAndLeave()
        {
            yield return Open();
            Press("common.ok");
            Press("menu.play");
            Press(First);
            yield return Playing();

            _app.Back();
            Assert.That(_app.Router.Top, Is.EqualTo(ScreenId.Pause));
            Assert.That(Time.timeScale, Is.Zero);
            var tick = _app.Host.Current.Ticker.Tick;
            for (var frame = 0; frame < 10; frame++) yield return null;
            Assert.That(_app.Host.Current.Ticker.Tick, Is.EqualTo(tick), "nothing moves while paused");

            Press("pause.resume");
            yield return Until(() => !_app.Pause.IsPaused, "the count to finish");

            _app.Back();
            var before = _app.Host.Current;
            Press("pause.retry");
            yield return Playing();
            Assert.That(before.IsDisposed, Is.True);
            Assert.That(_app.Host.Current, Is.Not.SameAs(before));

            _app.Back();
            Press("pause.home");
            Press("common.yes");
            yield return Until(() => _app.Flow.State == AppState.Menu, "the menu");
            Assert.That(_app.Host.Current, Is.Null);
            Assert.That(_app.Router.Top, Is.EqualTo(ScreenId.LevelSelect), "back where the run was picked");
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            // back steps out of the list, then asks before closing
            var closed = false;
            _app.Quit = () => closed = true;
            _app.Back();
            Assert.That(_app.Router.Top, Is.EqualTo(ScreenId.Home));
            _app.Back();
            Assert.That(_app.Prompts.Showing, Is.EqualTo("confirm.quit"));
            Press("common.yes");
            Assert.That(closed, Is.True);
        }

        /// <summary>A run made and ended ten times leaves nothing of itself on the long-lived events.</summary>
        [UnityTest]
        public IEnumerator TenRetriesLeaveTheAppEventsAsTheyWere()
        {
            yield return Open();
            Press("common.ok");
            Press("menu.play");
            Press(First);
            yield return Playing();
            var baseline = _app.Events.SubscriberCount;
            for (var attempt = 0; attempt < 10; attempt++)
            {
                _app.Back();
                Press("pause.retry");
                yield return Playing();
            }
            Assert.That(_app.Events.SubscriberCount, Is.EqualTo(baseline), _app.Events.DescribeSubscribers());
        }

        [UnityTest]
        public IEnumerator EveryEventOfARunIsHeard()
        {
            yield return Open();
            var heard = new List<string>();
            _app.Audio.Sounded = heard.Add;
            Assert.That(_app.Audio.Music, Is.EqualTo(AudioCues.MenuMusic));
            // a click may not repeat inside its gap, so the presses are spaced like a finger would
            yield return new WaitForSecondsRealtime(0.2f);
            Press("common.ok");
            yield return new WaitForSecondsRealtime(0.2f);
            Press("menu.play");
            Assert.That(heard, Does.Contain(AudioCues.UiClick));
            Press(First);
            yield return Playing();
            Assert.That(_app.Audio.Music, Is.EqualTo(AudioCues.RunMusic));
            Assert.That(heard, Does.Contain(AudioCues.Go));

            var run = _app.Host.Current;
            yield return new WaitForSecondsRealtime(0.6f);
            heard.Clear();
            run.Events.PickupCollected.Publish(new PickupCollected(run.Level.Pickups[0].EntityId, 0, 1));
            run.Events.HazardHit.Publish(new HazardHit(run.Level.Hazards[0].EntityId, 1, 0));
            run.Events.ActionUsed.Publish(1);
            Assert.That(heard, Is.EqualTo(new[]
                { run.Level.Pickups[0].Definition.Cue, run.Level.Hazards[0].Definition.Cue, AudioCues.Go }));

            heard.Clear();
            yield return Win();
            Assert.That(heard, Does.Contain(AudioCues.Win));
            Press("result.home");
            yield return Until(() => _app.Flow.State == AppState.Menu, "the menu");
            Assert.That(_app.Audio.Music, Is.EqualTo(AudioCues.MenuMusic));
            Assert.That(_app.Audio.Thrusting, Is.False);
        }

        [Test]
        public void EverySoundIsMade()
        {
            using (var bank = new SoundBank())
                foreach (var cue in AudioCues.All)
                    Assert.That(bank.Clip(cue), Is.Not.Null, cue);
        }

        [UnityTest]
        public IEnumerator SettingsAreKeptAndEveryLevelStarts()
        {
            yield return Open();
            Press("common.ok");
            Press("settings.title");
            Press("settings.mute");
            Press("settings.high_fps");
            Assert.That(AudioListener.volume, Is.Zero);
            Assert.That(Application.targetFrameRate, Is.EqualTo(60));
            Press("settings.back");
            Press("privacy.title");
            Press("privacy.back");
            yield return Close();
            yield return Open();
            Assert.That(_app.Settings.Get(SettingKeys.AudioMute), Is.True);
            Assert.That(_app.Settings.Get(SettingKeys.HighFps), Is.True);
            _app.Settings.Set(SettingKeys.AudioMute, false);

            foreach (var level in _app.Catalogue.Levels)
            {
                _app.Flow.PlayLevel(level.Id);
                yield return Playing();
                _app.Flow.GoHome();
                yield return null;
                Assert.That(_app.Flow.State, Is.EqualTo(AppState.Menu), level.Id);
            }
        }
    }
}
