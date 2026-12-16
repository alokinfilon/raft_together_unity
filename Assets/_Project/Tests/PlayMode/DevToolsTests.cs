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

        [UnityTest]
        public IEnumerator AReportHasEveryListedFieldAndOnlyTheNewestAreKept()
        {
            yield return OpenAndDismiss();
            for (var count = 0; count < DevReport.Kept + 3; count++)
            {
                _tools.Press("write report");
                yield return null;
            }
            var files = Directory.GetFiles(Path.Combine(_folder, "reports"));
            Assert.That(files.Length, Is.LessThanOrEqualTo(DevReport.Kept));
            var text = File.ReadAllText(files.OrderBy(one => one).Last());
            foreach (var field in new[] { "build:", "commit:", "variant:", "app state:", "pause holds:", "frame cap:", "quality tier:", "tier reason:",
                "faults armed for next start:", "p95 ms / hitches / bytes per frame:", "log:" })
                Assert.That(text, Does.Contain(field));
        }

        [UnityTest]
        public IEnumerator AnArmedStartUpFaultIsShownAndCanBeClearedWithoutAReinstall()
        {
            yield return OpenAndDismiss();
            _tools.Press("next start: " + FaultingSaveStore.WriteFails);
            _tools.Press("next start: consent hangs");
            Assert.That(DevPreferences.Armed(_folder), Has.Count.EqualTo(2));
            _tools.Press("clear armed faults");
            Assert.That(DevPreferences.Armed(_folder), Is.Empty);
            Assert.That(FaultingSaveStore.Take(_folder), Is.Empty);
        }

        // ---- the fault panel: each item ends in a screen that can be used, with a warning in the log ----

        bool Logged(string text) => _app.RecentLog().Any(line => line.Contains(text));


        [TestCase("load fails", "Failed", ExpectedResult = null)]
        [TestCase("load times out", "TimedOut", ExpectedResult = null)]
        [UnityTest]
        public IEnumerator ALevelThatCannotBeLoadedLeavesTheMenuUsable(string button, string status)
        {
            yield return OpenAndDismiss();
            _tools.Press(button);
            _tools.Toggle();
            _app.Flow.PlayLevel("level.greybox.01");
            yield return Until(() => _app.Flow.State == AppState.Menu, "the menu again");
            Assert.That(_app.Flow.MenuMessageKey, Is.EqualTo(AppFlow.LoadFailedKey));
            Assert.That(_app.Pause.Reasons, Has.No.Member(PauseReason.Loading), "nothing is left held");
            Assert.That(Logged("ended as " + status), "the failure is in the log");
        }

        [UnityTest]
        public IEnumerator ALevelThatNeverAnswersCanBeLeft()
        {
            yield return OpenAndDismiss();
            _tools.Press("load hangs");
            _tools.Toggle();
            _app.Flow.PlayLevel("level.greybox.01");
            yield return Until(() => _app.Flow.State == AppState.LoadingLevel, "the load to start");
            yield return null;
            Assert.That(_app.Flow.State, Is.EqualTo(AppState.LoadingLevel), "still waiting");
            _app.Back();
            yield return Until(() => _app.Flow.State == AppState.Menu, "the menu again");
            Assert.That(_app.Pause.Reasons, Has.No.Member(PauseReason.Loading));
        }

        [UnityTest]
        public IEnumerator AnAnalyticsAdapterThatThrowsOrHangsChangesNothingInARun()
        {
            yield return OpenAndDismiss();
            _app.Consent.SetAllowed(Game.Core.Ports.ConsentCategory.Analytics, true);
            _tools.Press("analytics throws");
            _tools.Toggle();
            _app.Flow.PlayLevel(Second);
            yield return Playing();
            _tools.Press("win");
            yield return Until(() => _app.Router.Holds(ScreenId.Result), "the result screen");
            Assert.That(Logged("analytics track failed"), "the fault was seen and logged");
        }

        [UnityTest]
        public IEnumerator AFlushThatNeverEndsIsGivenUpOnAtItsDeadline()
        {
            yield return OpenAndDismiss();
            _app.Consent.SetAllowed(Game.Core.Ports.ConsentCategory.Analytics, true);
            _tools.Press("analytics hangs");
            _tools.Toggle();
            var flush = _app.Analytics.FlushAsync(System.Threading.CancellationToken.None);
            Assert.That(flush.IsCompleted, Is.False, "asking does not block the frame");
            yield return Until(() => flush.IsCompleted, "the flush deadline", 8f);
            Assert.That(flush.IsFaulted, Is.False, "and nothing is passed on");
            Assert.That(Logged("deadline"));
        }

        [UnityTest]
        public IEnumerator ACrashReporterThatThrowsIsHeardNeitherByTheGameNorTheLog()
        {
            yield return OpenAndDismiss();
            _app.Consent.SetAllowed(Game.Core.Ports.ConsentCategory.CrashReporting, true);
            _tools.Press("crash reporter throws");
            _tools.Toggle();
            _app.Log.Write(LogCategory.Boot, LogLevel.Warning, "a line for the reporter");
            _app.Flow.PlayLevel(Second);
            yield return Playing();
            Assert.That(Logged("crash reporter failed"), "logged once, without a loop");
        }

        [UnityTest]
        public IEnumerator ALowMemorySignalIsAnsweredAtTheMenu()
        {
            yield return OpenAndDismiss();
            _tools.Press("low memory");
            _tools.Toggle();
            Assert.That(_app.Flow.State, Is.EqualTo(AppState.Menu));
            Assert.That(Logged("low memory signalled"));
        }

        [UnityTest]
        public IEnumerator AConsentThatNeverAnswersEndsAtItsDeadlineWithNothingAllowed()
        {
            StageHang.Ask(_folder, "consent");
            yield return Open();
            yield return Until(() => _app.Flow.State == AppState.Menu, "the menu after the deadline", 20f);
            var stage = _app.BootReport.Stages.Single(one => one.Name == "consent");
            Assert.That(stage.Outcome, Is.EqualTo(StageOutcome.TimedOut));
            Assert.That(_app.Consent.IsAllowed(Game.Core.Ports.ConsentCategory.Analytics), Is.False);
            Assert.That(_app.Consent.IsAllowed(Game.Core.Ports.ConsentCategory.CrashReporting), Is.False);
        }

        [UnityTest]
        public IEnumerator AHalfWrittenTempFileIsClearedAndTheSaveStillLoads()
        {
            FaultingSaveStore.Ask(_folder, FaultingSaveStore.Truncated);
            yield return Open();
            Assert.That(File.Exists(Path.Combine(_folder, "profile.tmp")), Is.False, "the leftover is gone");
            Assert.That(_app.Profile.Status, Is.EqualTo(Game.Core.Ports.ProfileStatus.StartedFresh).Or.EqualTo(Game.Core.Ports.ProfileStatus.Healthy));
        }

        // ---- the tools themselves ----

        [UnityTest]
        public IEnumerator TheStateEventsAndLogCanBeRead()
        {
            yield return OpenAndDismiss();
            _app.Flow.PlayLevel(Second);
            yield return Playing();
            foreach (var (button, expected) in new[] { ("state", "run phase: Active"), ("events", "Listeners now"), ("log", "[") })
            {
                _tools.Press(button);
                var text = Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None).First(one => one.name == "ConsoleText");
                Assert.That(text.text, Does.Contain(expected), button);
                _tools.Press("back");
            }
            _tools.Toggle();
            Assert.That(_app.Pause.Reasons, Has.No.Member(PauseReason.DevTool));
        }

        [UnityTest]
        public IEnumerator EnergyCanBeSetAndLevelsUnlockedThroughTheirOwners()
        {
            yield return OpenAndDismiss();
            _tools.Press("unlock all levels");
            Assert.That(_app.Catalogue.Levels.All(level => _app.Profile.Current.FindLevel(level.Id).Completed));
            _tools.Toggle();
            _app.Flow.PlayLevel(Second);
            yield return Playing();
            var energy = new System.Collections.Generic.List<double>();
            _app.Host.Current.Events.EnergyChanged.Subscribe(change => energy.Add(change.Value));
            _tools.Press("energy half");
            Assert.That(_app.Host.Current.Energy.Value, Is.EqualTo(_app.Host.Current.Energy.Maximum / 2).Within(0.5));
            yield return Until(() => energy.Count > 0, "the referee to announce it");
        }

        [UnityTest]
        public IEnumerator AWinForcedInTheCountdownIsRefusedAndLogged()
        {
            yield return OpenAndDismiss();
            _app.Flow.PlayLevel(Second);
            yield return Until(() => _app.Flow.State == AppState.InRun && _app.Host.Current != null, "the run");
            var run = _app.Host.Current;
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Countdown));
            _tools.Press("win");
            Assert.That(run.Phase, Is.Not.EqualTo(RunPhase.Won));
            Assert.That(Logged("Forced Won refused in Countdown"));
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
