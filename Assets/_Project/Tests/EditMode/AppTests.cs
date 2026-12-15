using System;
using System.Collections.Generic;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Profile;
using Game.Core.Run;
using Game.Systems.Persistence;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class AppTests
    {
        sealed class FakeHost : IRunHost
        {
            public readonly List<string> Did = new List<string>();
            /// <summary>Held until the test answers.</summary>
            public Action<OpStatus> Pending;
            public void Load(string levelId, Action<OpStatus> done) { Did.Add("load " + levelId); Pending = done; }
            public void Reload(Action<OpStatus> done) { Did.Add("reload"); Pending = done; }
            public void CancelLoad() => Answer(OpStatus.Cancelled);
            public void Begin() => Did.Add("begin");
            public void Leave() => Did.Add("leave");
            public void Unload(Action done) { Did.Add("unload"); done?.Invoke(); }

            public void Answer(OpStatus status)
            {
                var done = Pending;
                Pending = null;
                done(status);
            }
        }

        sealed class FakeScreen : IScreen
        {
            public ScreenLayer Layer { get; set; }
            public BackBehaviour Back { get; set; }
            public bool Shows = true, Visible, Entered;
            public ScreenLayer Placed;
            public int Backs;
            public bool Enter() { Entered = Shows; return Shows; }
            public void Exit() => Entered = false;
            public void HandleBack() => Backs++;
            public void Place(ScreenLayer layer) => Placed = layer;
            public void BringToFront() { }
            public void SetVisible(bool visible) => Visible = visible;
        }

        RecordingLog _log;
        AppEvents _events;
        PauseService _pause;
        FakeHost _host;
        MemorySaveStore _store;
        ProfileRepository _profile;
        readonly List<bool> _paused = new List<bool>();

        static readonly LevelEntry[] Levels = { new LevelEntry("a"), new LevelEntry("b"), new LevelEntry("c", true) };

        [SetUp]
        public void SetUp()
        {
            _log = new RecordingLog();
            _events = new AppEvents(_log);
            _paused.Clear();
            _pause = new PauseService(_paused.Add, _events, _log);
            _host = new FakeHost();
            _store = new MemorySaveStore();
            _profile = new ProfileRepository(_store, new JsonProfileSerializer(), new ProfileMigrator(),
                new ManualClock(), _events, _log);
            _profile.Load();
        }

        AppFlow Flow()
        {
            var flow = new AppFlow(_host, _pause, _events, new LevelOrder(Levels, _profile).Following, _log)
            {
                Profile = _profile,
            };
            flow.EnterMenu();
            return flow;
        }

        static RunResult Result(string levelId, byte id = 1, RunOutcome outcome = RunOutcome.Won) => new RunResult
        {
            RunId = new RunId(new[] { id }),
            LevelId = levelId,
            Outcome = outcome,
            Seconds = 12.5,
        };

        ScreenRouter Router(out Dictionary<ScreenId, FakeScreen> screens)
        {
            var made = screens = new Dictionary<ScreenId, FakeScreen>();
            var router = new ScreenRouter(_log);
            foreach (ScreenId id in Enum.GetValues(typeof(ScreenId)))
            {
                var popup = id == ScreenId.Confirm || id == ScreenId.Notice || id == ScreenId.Pause || id == ScreenId.Result;
                made[id] = new FakeScreen
                {
                    Layer = popup ? ScreenLayer.Popups : ScreenLayer.Screens,
                    Back = popup ? BackBehaviour.Custom : BackBehaviour.Pop,
                };
                var screen = made[id];
                router.Register(id, () => screen);
            }
            return router;
        }

        [Test]
        public void ThePauseLastsWhileAnyoneHoldsIt()
        {
            var one = _pause.Acquire(PauseReason.UserMenu);
            var two = _pause.Acquire(PauseReason.AppBackground);
            one.Dispose();
            one.Dispose();
            Assert.That(_pause.IsPaused, Is.True);
            two.Dispose();
            Assert.That(_paused, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void APlayedLevelLoadsPausedAndBeginsWhenReady()
        {
            var flow = Flow();
            flow.PlayLevel("a");
            Assert.That(flow.State, Is.EqualTo(AppState.LoadingLevel));
            Assert.That(_pause.IsPaused, Is.True);
            flow.PlayLevel("b"); // a second tap
            _host.Answer(OpStatus.Succeeded);
            Assert.That(flow.State, Is.EqualTo(AppState.InRun));
            Assert.That(_pause.IsPaused, Is.False);
            Assert.That(_host.Did, Is.EqualTo(new[] { "load a", "begin" }));
        }

        [TestCase(OpStatus.Failed, AppFlow.LoadFailedKey)]
        [TestCase(OpStatus.TimedOut, AppFlow.LoadFailedKey)]
        [TestCase(OpStatus.Cancelled, "")]
        public void ALoadThatDoesNotSucceedEndsAtTheMenu(OpStatus status, string message)
        {
            var flow = Flow();
            flow.PlayLevel("a");
            _host.Answer(status);
            Assert.That(flow.State, Is.EqualTo(AppState.Menu));
            Assert.That(flow.MenuMessageKey, Is.EqualTo(message));
            Assert.That(_pause.IsPaused, Is.False);
        }

        [Test]
        public void RetryNextAndHome()
        {
            var flow = Flow();
            flow.PlayLevel("b");
            _host.Answer(OpStatus.Succeeded);
            flow.Retry();
            _host.Answer(OpStatus.Succeeded);
            flow.Next();
            _host.Answer(OpStatus.Succeeded);
            flow.Next(); // after the last, the menu
            Assert.That(flow.State, Is.EqualTo(AppState.Menu));
            Assert.That(_host.Did, Is.EqualTo(new[]
                { "load b", "begin", "leave", "reload", "begin", "leave", "load c", "begin", "leave", "unload" }));
        }

        [Test]
        public void AResultIsAppliedAndWrittenOnceBeforeItIsShown()
        {
            var flow = Flow();
            var shown = 0;
            flow.PresentResult = _ =>
            {
                shown++;
                Assert.That(_store.Writes, Is.EqualTo(1), "written first");
            };
            flow.ApplyResult(Result("a"));
            flow.ApplyResult(Result("a"));
            Assert.That(shown, Is.EqualTo(1));
            Assert.That(_profile.Current.FindLevel("a").Attempts, Is.EqualTo(1));
        }

        [Test]
        public void LevelsOpenOneAfterAnother()
        {
            var order = new LevelOrder(Levels, _profile);
            Assert.That(new[] { order.IsOpen("a"), order.IsOpen("b"), order.IsOpen("c") },
                Is.EqualTo(new[] { true, false, true }));
            _profile.ApplyRunResult(Result("a", 1, RunOutcome.Lost));
            Assert.That(order.IsOpen("b"), Is.False, "losing opens nothing");
            _profile.ApplyRunResult(Result("a", 2));
            Assert.That(order.IsOpen("b"), Is.True);
            Assert.That(order.Following("c"), Is.Empty);
        }

        [Test]
        public void APopupStaysOverAScreenPushedUnderIt()
        {
            var router = Router(out var screens);
            var modal = new List<bool>();
            router.ModalChanged.Subscribe(modal.Add);
            router.Push(ScreenId.Notice);
            router.PushUnder(ScreenId.Home);
            Assert.That(router.Top, Is.EqualTo(ScreenId.Notice));
            Assert.That(screens[ScreenId.Home].Visible, Is.True, "seen behind the popup");
            Assert.That(router.Push(ScreenId.Home), Is.False, "one of each");
            router.Back();
            Assert.That(screens[ScreenId.Notice].Backs, Is.EqualTo(1));
            router.Remove(ScreenId.Notice);
            router.Push(ScreenId.Settings);
            Assert.That(screens[ScreenId.Home].Visible, Is.False, "covered by a full screen");
            router.Back();
            Assert.That(router.Top, Is.EqualTo(ScreenId.Home));
            Assert.That(modal, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void QuestionsWaitTheirTurnAndErasingTakesTwoYeses()
        {
            var router = Router(out _);
            var prompts = new ScreenPrompts(router);
            var reset = new ResetProgressFlow(_profile, prompts);
            _profile.ApplyRunResult(Result("a"));
            _profile.Commit(CommitReason.RunEnd);
            reset.Start();
            prompts.Notice("later");
            Assert.That(prompts.Showing, Is.EqualTo("reset.first"));
            prompts.Answer(true);
            Assert.That(prompts.Showing, Is.EqualTo("later"));
            prompts.Answer(true);
            Assert.That(prompts.Showing, Is.EqualTo("reset.second"));
            Assert.That(_profile.Current.FindLevel("a"), Is.Not.Null, "not yet");
            prompts.Answer(true);
            Assert.That(_profile.Current.FindLevel("a"), Is.Null);
            Assert.That(prompts.IsAsking, Is.False);
        }

        [Test]
        public void TheWelcomeIsSaidOnce()
        {
            var prompts = new ScreenPrompts(Router(out _));
            var notices = new ProfileNotices(_profile, prompts);
            notices.ShowDue();
            Assert.That(prompts.Showing, Is.EqualTo("welcome.message"));
            prompts.Answer(true);
            Assert.That(_profile.Current.HasMilestone(Milestones.WelcomeSeen), Is.True);
            Assert.That(_store.Writes, Is.EqualTo(1));
            notices.ShowDue();
            Assert.That(prompts.IsAsking, Is.False);
        }

        [Test]
        public void LeavingTheAppPausesAndSavesAndTheMenuIsUpBeforeTheHoldsGo()
        {
            var did = new List<string>();
            var inRun = true;
            var suspend = new SuspendHandler(_pause, () => inRun,
                () => did.Add("menu while " + (_pause.IsPaused ? "paused" : "running")),
                () => did.Add("release"), () => did.Add("save"));
            suspend.Handle(LifecycleState.Interrupted);
            suspend.Handle(LifecycleState.Background);
            Assert.That(_pause.IsPaused, Is.True);
            suspend.Handle(LifecycleState.Foreground);
            Assert.That(_pause.IsPaused, Is.False);
            Assert.That(did, Is.EqualTo(new[] { "release", "release", "save", "menu while paused" }));
        }

        [Test]
        public void TheTextTableReadsQuotesAndCommas()
        {
            var texts = new TextTable("keys,en\r\nplain,Play\r\nquoted,\"One, \"\"two\"\"\"\r\n", _log);
            Assert.That(texts.Text("plain"), Is.EqualTo("Play"));
            Assert.That(texts.Text("quoted"), Is.EqualTo("One, \"two\""));
            Assert.That(texts.Text("absent"), Is.EqualTo("absent"));
        }
    }
}
