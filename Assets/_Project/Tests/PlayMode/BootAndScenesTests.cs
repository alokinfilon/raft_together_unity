using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Run;
using Game.Gameplay.Cameras;
using Game.Gameplay.Level;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    /// <summary>How the application starts, and how the play scene comes and goes around a run.</summary>
    public sealed class BootAndScenesTests
    {
        /// <summary>A store that cannot be read until the test says so.</summary>
        sealed class SometimesUnreadable : ISaveStore
        {
            readonly ISaveStore _real;
            public bool Unreadable = true;
            public SometimesUnreadable(ISaveStore real) { _real = real; }
            public void DiscardUnfinished() => _real.DiscardUnfinished();
            public SaveReadResult Read(SaveFile file) =>
                Unreadable ? new SaveReadResult(SaveReadStatus.IoError, null) : _real.Read(file);
            public bool WriteAtomic(byte[] data, Func<byte[], bool> verify) => _real.WriteAtomic(data, verify);
            public bool Quarantine(SaveFile file) => _real.Quarantine(file);
            public bool DeleteAll() => _real.DeleteAll();
        }

        /// <summary>A play scene that never answers, or answers as told.</summary>
        sealed class ScriptedScenes : ISceneFlow
        {
            public readonly TaskCompletionSource<OpStatus> Load = new TaskCompletionSource<OpStatus>();
            public int Unloads;
            public bool Busy => false;
            public PlaySceneAnchor Anchor => null;
            public Task<OpStatus> LoadRunAsync() => Load.Task;
            public Task<OpStatus> ReloadRunAsync() => Load.Task;
            public Task<OpStatus> UnloadRunAsync()
            {
                Unloads++;
                return Task.FromResult(OpStatus.Succeeded);
            }
        }

        string _folder;
        AppRoot _app;
        SometimesUnreadable _store;
        bool _unreadable;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "raft-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _store = null;
            _unreadable = false;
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

        void PointAtTheFolder(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var app = root.GetComponentInChildren<AppRoot>();
                if (app == null) continue;
                app.Dev.DataFolder = _folder;
                if (_unreadable) app.Dev.Wrap<ISaveStore>(real => _store = new SometimesUnreadable(real));
            }
        }

        IEnumerator Open()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/Bootstrap.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            _app = Object.FindAnyObjectByType<AppRoot>();
            Assert.That(_app, Is.Not.Null);
            yield return null;
            // a first launch greets the player, and a run would wait behind it
            if (_app.Prompts != null && _app.Prompts.IsAsking) _app.Prompts.Answer(true);
        }

        IEnumerator Close()
        {
            if (_app == null) yield break;
            _app = null;
            yield return SceneManager.UnloadSceneAsync("Bootstrap");
            var play = SceneManager.GetSceneByName("Play");
            if (play.isLoaded) yield return SceneManager.UnloadSceneAsync(play);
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

        IEnumerator Playing(string level)
        {
            _app.Flow.PlayLevel(level);
            yield return Until(() => _app.Flow.State == AppState.InRun && _app.Host.Current.Phase == RunPhase.Active,
                "the run to start");
        }

        static bool PlayIsLoaded => SceneManager.GetSceneByName("Play").isLoaded;

        // ---- starting ----

        [UnityTest]
        public IEnumerator EveryStageOfTheStartIsReportedAndTheAppIsAtTheMenu()
        {
            yield return Open();
            Assert.That(_app.BootReport.Succeeded, Is.True);
            Assert.That(_app.BootReport.Stages.Select(stage => stage.Name),
                Is.EqualTo(new[] { "diagnostics", "shell", "settings", "platform", "profile", "consent", "services", "crash reporter", "lifecycle" }));
            Assert.That(_app.BootReport.Stages.Select(stage => stage.Outcome), Is.All.EqualTo(StageOutcome.Done));
            Assert.That(_app.BootReport.Stages.Where(stage => stage.Required).Select(stage => stage.Name),
                Is.EqualTo(new[] { "shell", "profile" }), "only the shell and the profile are required");
            Assert.That(_app.Flow.State, Is.EqualTo(AppState.Menu));
            Assert.That(_app.Consent.IsAllowed(ConsentCategory.Analytics), Is.False, "nothing is allowed until asked");
            Assert.That(PlayIsLoaded, Is.False, "the play scene waits for a run");
            Assert.That(Object.FindObjectsByType<AppRoot>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator TheToolsCannotBeRegisteredAfterTheRootHasComposed()
        {
            yield return Open();
            Assert.That(_app.Dev.Sealed, Is.True);
            Assert.Throws<InvalidOperationException>(() => _app.Dev.Wrap<ISaveStore>(real => real));
        }

        [UnityTest]
        public IEnumerator AProfileThatCannotBeReadStopsTheStartUntilItCan()
        {
            _unreadable = true;
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"\[Boot\] profile"));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"Stage profile \(required\): Failed"));
            yield return Open();
            Assert.That(_app.BootReport.Succeeded, Is.False);
            Assert.That(_app.BootReport.FailedStage, Is.EqualTo("profile"));
            Assert.That(_app.Flow.State, Is.EqualTo(AppState.Booting));
            var retry = Object.FindObjectsByType<Button>(FindObjectsSortMode.None)
                .FirstOrDefault(button => button.name == "common.retry" && button.isActiveAndEnabled);
            Assert.That(retry, Is.Not.Null, "the error panel offers another try");

            _store.Unreadable = false;
            retry.onClick.Invoke();
            yield return Until(() => _app.Flow.State == AppState.Menu, "the second start");
            Assert.That(_app.BootReport.Succeeded, Is.True);
        }

        // ---- the play scene around a run ----

        [UnityTest]
        public IEnumerator ThePlaySceneComesForARunAndGoesAtHome()
        {
            yield return Open();
            var menuCamera = _app.MenuCamera;
            Assert.That(menuCamera.enabled, Is.True);
            yield return Playing("level.greybox.01");

            Assert.That(PlayIsLoaded, Is.True);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Play"));
            Assert.That(_app.Scenes.Anchor, Is.Not.Null);
            Assert.That(_app.Host.Current.Level.gameObject.scene.name, Is.EqualTo("Play"), "the level is made in it");
            Assert.That(_app.Host.Current.Level.transform.parent, Is.SameAs(_app.Scenes.Anchor.LevelSlot));
            Assert.That(menuCamera.enabled, Is.False, "one camera at a time");
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<AppRoot>(FindObjectsSortMode.None).Length, Is.EqualTo(1));

            _app.Flow.GoHome();
            yield return Until(() => _app.Flow.State == AppState.Menu, "the menu");
            yield return null;
            Assert.That(PlayIsLoaded, Is.False);
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Bootstrap"));
            Assert.That(_app.Scenes.Anchor, Is.Null);
            Assert.That(menuCamera.enabled, Is.True);
            Assert.That(Object.FindObjectsByType<LevelRoot>(FindObjectsSortMode.None), Is.Empty);
        }

        [UnityTest]
        public IEnumerator EveryLevelLoadsRetriesAndGoesHomeLeavingNothingBehind()
        {
            yield return Open();
            foreach (var level in _app.Catalogue.Levels)
            {
                yield return Playing(level.Id);
                Assert.That(Object.FindObjectsByType<LevelRoot>(FindObjectsSortMode.None).Length, Is.EqualTo(1), level.Id);
                _app.Flow.Retry();
                yield return Until(() => _app.Flow.State == AppState.InRun && _app.Host.Current.Phase == RunPhase.Active,
                    "the retry");
                Assert.That(PlayIsLoaded, Is.True, "a retry keeps the scene");
                Assert.That(Object.FindObjectsByType<LevelRoot>(FindObjectsSortMode.None).Length, Is.EqualTo(1), level.Id);
                _app.Flow.GoHome();
                yield return Until(() => _app.Flow.State == AppState.Menu, "the menu");
                yield return null;
                Assert.That(PlayIsLoaded, Is.False, level.Id);
                Assert.That(Object.FindObjectsByType<LevelRoot>(FindObjectsSortMode.None), Is.Empty, level.Id);
                Assert.That(_app.Pause.IsPaused, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator ASecondRequestWhileOneIsUnderWayIsAnsweredUnavailable()
        {
            yield return Open();
            var first = _app.Scenes.LoadRunAsync();
            Assert.That(_app.Scenes.Busy, Is.True);
            var second = _app.Scenes.LoadRunAsync();
            var third = _app.Scenes.UnloadRunAsync();
            Assert.That(second.IsCompleted && third.IsCompleted, Is.True);
            Assert.That(second.Result, Is.EqualTo(OpStatus.Unavailable));
            Assert.That(third.Result, Is.EqualTo(OpStatus.Unavailable));
            yield return Until(() => first.IsCompleted, "the first load");
            Assert.That(first.Result, Is.EqualTo(OpStatus.Succeeded));
            Assert.That(_app.Scenes.Busy, Is.False);
            var again = _app.Scenes.LoadRunAsync();
            yield return Until(() => again.IsCompleted, "the second load");
            Assert.That(again.Result, Is.EqualTo(OpStatus.Succeeded), "loaded already");
        }


        [UnityTest]
        public IEnumerator ALoadThatNeverAnswersEndsAtTheMenuAndALateAnswerIsDiscarded()
        {
            yield return Open();
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"load timed out"));
            var scenes = new ScriptedScenes();
            _app.Host.Scenes = scenes;
            _app.Host.loadDeadlineSeconds = 0.3f;
            _app.Flow.PlayLevel("level.greybox.01");
            Assert.That(_app.Flow.State, Is.EqualTo(AppState.LoadingLevel));
            yield return Until(() => _app.Flow.State == AppState.Menu, "the menu after the deadline");
            Assert.That(_app.Flow.MenuMessageKey, Is.EqualTo(AppFlow.LoadFailedKey));
            Assert.That(scenes.Unloads, Is.EqualTo(1), "what was half made is taken away");
            Assert.That(_app.Pause.IsPaused, Is.False);

            // the answer that comes too late changes nothing
            scenes.Load.SetResult(OpStatus.Succeeded);
            yield return null;
            yield return null;
            Assert.That(_app.Flow.State, Is.EqualTo(AppState.Menu));
            Assert.That(_app.Host.Current, Is.Null);
        }

        /// <summary>G-09: quitting while the run is being prepared or loaded ends at the menu with
        /// nothing held and nothing half made left behind.</summary>
        [UnityTest]
        public IEnumerator QuittingWhileALoadIsUnderWayEndsAtTheMenuWithNothingLeft()
        {
            yield return Open();
            var scenes = new ScriptedScenes();
            _app.Host.Scenes = scenes;
            _app.Flow.PlayLevel("level.greybox.01");
            Assert.That(_app.Flow.State, Is.EqualTo(AppState.LoadingLevel));
            _app.Flow.CancelLoad();
            yield return Until(() => _app.Flow.State == AppState.Menu, "the menu after quitting");
            Assert.That(_app.Pause.IsPaused, Is.False);
            Assert.That(_app.Host.Current, Is.Null);
            Assert.That(scenes.Unloads, Is.EqualTo(1), "what was half made is taken away");
            scenes.Load.SetResult(OpStatus.Succeeded); // an answer that comes late changes nothing
            yield return null;
            yield return null;
            Assert.That(_app.Flow.State, Is.EqualTo(AppState.Menu));
        }

        [UnityTest]
        public IEnumerator QuittingTheRealLoadAtOnceLeavesNoPlaySceneAndNoHold()
        {
            yield return Open();
            _app.Flow.PlayLevel("level.greybox.01");
            _app.Flow.CancelLoad();
            yield return Until(() => _app.Flow.State == AppState.Menu, "the menu");
            yield return Until(() => !PlayIsLoaded, "the play scene to go");
            Assert.That(_app.Pause.IsPaused, Is.False);
            Assert.That(_app.Host.Current, Is.Null);
        }

        [UnityTest]
        public IEnumerator ALoadThatFailsEndsAtTheMenuWithAMessage()
        {
            yield return Open();
            var scenes = new ScriptedScenes();
            scenes.Load.SetResult(OpStatus.Failed);
            _app.Host.Scenes = scenes;
            _app.Flow.PlayLevel("level.greybox.01");
            yield return Until(() => _app.Flow.State == AppState.Menu, "the menu");
            Assert.That(_app.Flow.MenuMessageKey, Is.EqualTo(AppFlow.LoadFailedKey));
        }

        // ---- the scene as it ships ----

        [UnityTest]
        public IEnumerator ThePlaySceneAsItShipsFollowsTheRules()
        {
            yield return Open();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/Play.unity",
                new LoadSceneParameters(LoadSceneMode.Additive));
            var scene = SceneManager.GetSceneByName("Play");
            Assert.That(PlaySceneRules.Problems(scene.GetRootGameObjects()), Is.Empty);
        }

        [Test]
        public void TheRulesNameWhatDoesNotBelongInThePlayScene()
        {
            var stray = new GameObject("Stray", typeof(Canvas), typeof(AudioListener), typeof(Camera));
            try
            {
                var problems = PlaySceneRules.Problems(new[] { stray });
                Assert.That(problems, Does.Contain("holds a canvas"));
                Assert.That(problems, Does.Contain("holds an audio listener"));
                Assert.That(problems.Any(one => one.Contains("anchors")), Is.True);
            }
            finally { Object.DestroyImmediate(stray); }
        }
    }
}
