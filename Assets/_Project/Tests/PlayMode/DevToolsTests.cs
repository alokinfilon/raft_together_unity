using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Run;
using Game.DevTools;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    /// <summary>The developer tools in the scene that ships.</summary>
    public sealed class DevToolsTests
    {
        const string Second = "level.greybox.02";

        string _folder;
        AppRoot _app;
        DevPanel _tools;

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
            // the root composes itself in its first Start, and hands over to the tools there
            yield return null;
            _tools = _app.GetComponent<DevPanel>();
            Assert.That(_tools, Is.Not.Null, "the tools attach themselves");
            yield return null;
        }

        /// <summary>A first launch greets the player, and a run would wait behind it.</summary>
        IEnumerator OpenAndDismiss()
        {
            yield return Open();
            _app.Prompts.Answer(true);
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

        IEnumerator Playing() => Until(() => _app.Flow.State == AppState.InRun
            && _app.Host.Current.Phase == RunPhase.Active, "the run to start");

        static IEnumerator Until(Func<bool> done, string what, float seconds = 15f)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(end), "waited for " + what);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator ALockedLevelIsJumpedToAndCheatedThrough()
        {
            yield return OpenAndDismiss();
            _tools.Press("go to " + Second);
            yield return Playing();
            Assert.That(_app.Host.Current.Level.name, Does.Contain("02"));

            _tools.Toggle();
            Assert.That(_app.Pause.Reasons, Has.Member(PauseReason.DevTool));
            Assert.That(Time.timeScale, Is.Zero);
            _tools.Toggle();
            Assert.That(_app.Pause.Reasons, Has.No.Member(PauseReason.DevTool));

            _tools.Press("hit");
            yield return Until(() => _app.Host.Current.Referee.HitCount == 1, "the hit");
            _tools.Press("energy 0");
            Assert.That(_app.Host.Current.Energy.Value, Is.Zero);
            yield return Playing(); // a hit is followed by a moment of recovery
            _tools.Press("win");
            yield return Until(() => _app.Router.Holds(ScreenId.Result), "the result screen");
        }

        [UnityTest]
        public IEnumerator AReportNamesNoFolder()
        {
            yield return OpenAndDismiss();
            _tools.Press("go to " + Second);
            yield return Playing();
            _tools.Press("write report");

            var file = Directory.GetFiles(Path.Combine(_folder, "reports")).Single();
            var text = File.ReadAllText(file);
            Assert.That(text, Does.Contain("run phase: Active"));
            Assert.That(text, Does.Not.Contain(_folder));
            Assert.That(text, Does.Not.Contain(Application.dataPath));
        }

        [TestCase(FaultingSaveStore.Recovered, "save.recovered", ExpectedResult = null)]
        [TestCase(FaultingSaveStore.Fresh, "save.started_fresh", ExpectedResult = null)]
        [TestCase(FaultingSaveStore.Newer, "save.newer_version", ExpectedResult = null)]
        [UnityTest]
        public IEnumerator ASaveProblemCanBeShownWithoutTouchingTheSave(string fault, string message)
        {
            FaultingSaveStore.Ask(_folder, fault);
            // the game reports a save it cannot use as an error
            if (fault != FaultingSaveStore.Recovered) LogAssert.Expect(LogType.Error, new Regex("Save. profile"));
            yield return Open();
            Assert.That(_app.Prompts.Showing, Is.EqualTo(message));
            Assert.That(Directory.GetFiles(_folder), Is.Empty);
        }
    }
}
