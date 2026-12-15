using System.Collections.Generic;
using Map = System.Collections.Generic.Dictionary<string, object>;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Profile;
using Game.Systems.Persistence;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>What the screens do, driven with fake views and the real pause service.</summary>
    public sealed class UiTests
    {
        sealed class FakePauseView : IPauseView
        {
            public readonly List<string> Shown = new List<string>();
            public void ShowMenu() => Shown.Add("menu");
            public void ShowCount(int number) => Shown.Add("count " + number);
        }

        sealed class FakeCommands : IAppCommands
        {
            public readonly List<string> Did = new List<string>();
            public void PlayLevel(string levelId) => Did.Add("play " + levelId);
            public void Retry() => Did.Add("retry");
            public void Next() => Did.Add("next");
            public void GoHome() => Did.Add("home");
        }

        RecordingLog _log;
        PauseService _pause;
        FakePauseView _view;
        int _closed;

        [SetUp]
        public void SetUp()
        {
            _log = new RecordingLog();
            _pause = new PauseService(_ => { }, new AppEvents(_log), _log);
            _view = new FakePauseView();
            _closed = 0;
        }

        PausePresenter Pause(float seconds) => new PausePresenter(_pause, _view, () => _closed++, seconds);

        [Test]
        public void ThePauseMenuHoldsThePauseFromEnterToExit()
        {
            var presenter = Pause(3f);
            presenter.Enter();
            Assert.That(_pause.Reasons, Is.EqualTo(new[] { PauseReason.UserMenu }));
            presenter.Exit();
            Assert.That(_pause.IsPaused, Is.False);
        }

        [Test]
        public void ResumeCountsDownThenCloses()
        {
            var presenter = Pause(3f);
            presenter.Enter();
            presenter.Resume();
            Assert.That(_view.Shown.Last(), Is.EqualTo("count 3"));
            for (var frame = 0; frame < 12; frame++) presenter.Tick(0.09f);
            Assert.That(_view.Shown.Last(), Is.EqualTo("count 2"));
            for (var frame = 0; frame < 30; frame++) presenter.Tick(0.09f);
            Assert.That(_closed, Is.EqualTo(1));
            Assert.That(presenter.IsCounting, Is.False);
        }

        [Test]
        public void ALongStallDoesNotSwallowTheCount()
        {
            var presenter = Pause(3f);
            presenter.Enter();
            presenter.Resume();
            presenter.Tick(5f);
            Assert.That(_closed, Is.EqualTo(0));
            Assert.That(presenter.IsCounting, Is.True);
        }

        [Test]
        public void BackStopsACountAndOtherwiseResumes()
        {
            var presenter = Pause(3f);
            presenter.Enter();
            presenter.Resume();
            presenter.HandleBack();
            Assert.That(presenter.IsCounting, Is.False);
            Assert.That(_view.Shown.Last(), Is.EqualTo("menu"));
            presenter.HandleBack();
            Assert.That(presenter.IsCounting, Is.True);
        }

        [Test]
        public void WithNoCountResumeClosesAtOnce()
        {
            var presenter = Pause(0f);
            presenter.Enter();
            presenter.Resume();
            Assert.That(_closed, Is.EqualTo(1));
        }

        [Test]
        public void TheResultHoldsThePauseAndBackGoesHome()
        {
            var commands = new FakeCommands();
            var has = false;
            var presenter = new ResultPresenter(_pause, commands, () => has);
            Assert.That(presenter.Enter(), Is.False, "nothing to show");
            Assert.That(_pause.IsPaused, Is.False);
            has = true;
            Assert.That(presenter.Enter(), Is.True);
            Assert.That(_pause.Reasons, Is.EqualTo(new[] { PauseReason.Result }));
            presenter.HandleBack();
            Assert.That(commands.Did, Is.EqualTo(new[] { "home" }));
            presenter.Exit();
            Assert.That(_pause.IsPaused, Is.False);
        }

        [Test]
        public void ATextTakesItsArguments()
        {
            var table = new TextTable("keys,text\nhud.stars,\"{0} of {1}\"\nbad,{2}\n", _log);
            Assert.That(table.Text("hud.stars", 2, 3), Is.EqualTo("2 of 3"));
            Assert.That(table.Text("bad", 1), Is.EqualTo("{2}"), "does not fit, comes back unfilled");
            Assert.That(table.Text("hud.stars"), Is.EqualTo("{0} of {1}"));
        }

        ScreenRouter RouterOfFakes()
        {
            var router = new ScreenRouter(_log);
            foreach (ScreenId id in System.Enum.GetValues(typeof(ScreenId)))
            {
                var screen = new UiFakeScreen(id == ScreenId.Notice || id == ScreenId.Confirm ? ScreenLayer.Popups : ScreenLayer.Screens);
                router.Register(id, () => screen);
            }
            return router;
        }

        [Test]
        public void TwoRapidRequestsShowOnePopupThenTheOther()
        {
            var prompts = new ScreenPrompts(RouterOfFakes());
            prompts.Notice("first.message");
            prompts.Notice("second.message");
            Assert.That(prompts.Showing, Is.EqualTo("first.message"));
            prompts.Answer(true);
            Assert.That(prompts.Showing, Is.EqualTo("second.message"));
            prompts.Answer(true);
            Assert.That(prompts.IsAsking, Is.False);
        }

        [Test]
        public void AskingTheSameQuestionTwiceCountsOnceAndAnswersOnce()
        {
            var prompts = new ScreenPrompts(RouterOfFakes());
            var yes = 0;
            prompts.Confirm("quit.question", () => yes++);
            prompts.Confirm("quit.question", () => yes++);
            prompts.Answer(true);
            prompts.Answer(true); // a second tap on the button finds nothing to answer
            Assert.That(yes, Is.EqualTo(1));
            Assert.That(prompts.IsAsking, Is.False);
        }

        [Test]
        public void ANoLeavesTheQuestionUnanswered()
        {
            var prompts = new ScreenPrompts(RouterOfFakes());
            var yes = 0;
            prompts.Confirm("quit.question", () => yes++);
            prompts.Answer(false);
            Assert.That(yes, Is.Zero);
            Assert.That(prompts.IsAsking, Is.False);
        }

        ProfileRepository LoadedProfile(bool newerSchema)
        {
            var serializer = new JsonProfileSerializer();
            var store = new MemorySaveStore();
            store.Files[SaveFile.Primary] = serializer.Encode(newerSchema ? 99 : 1, 0, new Map
            {
                { "levels", new Map { { "a", new Map { { "completed", true }, { "bestTimeMs", 5L }, { "attempts", 3L } } } } },
            });
            var repository = new ProfileRepository(store, serializer, new ProfileMigrator(), new ManualClock(),
                new AppEvents(_log), _log);
            repository.Load();
            return repository;
        }

        [Test]
        public void ErasingProgressNeedsTwoYesesAndEitherNoKeepsIt()
        {
            var profile = LoadedProfile(false);
            var prompts = new ScreenPrompts(RouterOfFakes());
            var flow = new ResetProgressFlow(profile, prompts);
            flow.Start();
            Assert.That(prompts.Showing, Is.EqualTo("reset.first"));
            prompts.Answer(false);
            Assert.That(profile.Current.FindLevel("a").Attempts, Is.EqualTo(3));
            flow.Start();
            prompts.Answer(true);
            Assert.That(prompts.Showing, Is.EqualTo("reset.second"));
            prompts.Answer(false);
            Assert.That(profile.Current.FindLevel("a")?.Attempts, Is.EqualTo(3L), "the second no keeps it too");
            flow.Start();
            prompts.Answer(true);
            prompts.Answer(true);
            Assert.That(profile.Current.FindLevel("a"), Is.Null.Or.Property("Attempts").EqualTo(0L));
        }

        [Test]
        public void ANewerSaveIsNeverOfferedForErasing()
        {
            var profile = LoadedProfile(true);
            var prompts = new ScreenPrompts(RouterOfFakes());
            var flow = new ResetProgressFlow(profile, prompts);
            Assert.That(profile.Status, Is.EqualTo(ProfileStatus.ReadOnly));
            Assert.That(flow.IsOffered, Is.False);
            flow.Start();
            Assert.That(prompts.IsAsking, Is.False);
        }

        [Test]
        public void TheRouterTellsTheTopScreenAndWhetherAPopupIsUp()
        {
            var router = new ScreenRouter(_log);
            var made = new Dictionary<ScreenId, UiFakeScreen>();
            foreach (ScreenId id in System.Enum.GetValues(typeof(ScreenId)))
            {
                var screen = new UiFakeScreen(id == ScreenId.Notice ? ScreenLayer.Popups : ScreenLayer.Screens);
                made[id] = screen;
                router.Register(id, () => screen);
            }
            var tops = new List<ScreenId?>();
            var modal = new List<bool>();
            router.ScreenChanged.Subscribe(tops.Add);
            router.ModalChanged.Subscribe(modal.Add);
            router.Push(ScreenId.Home);
            router.Push(ScreenId.Notice);
            router.Back();
            Assert.That(tops, Is.EqualTo(new ScreenId?[] { ScreenId.Home, ScreenId.Notice, ScreenId.Home }));
            Assert.That(modal, Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void EveryScreenCanBeReachedByItsId()
        {
            var router = new ScreenRouter(_log);
            foreach (ScreenId id in System.Enum.GetValues(typeof(ScreenId)))
            {
                Assert.That(router.IsRegistered(id), Is.False);
                router.Register(id, () => new UiFakeScreen(ScreenLayer.Screens));
                Assert.That(router.Push(id), Is.True, id.ToString());
                Assert.That(router.Holds(id), Is.True);
                router.Remove(id);
            }
        }

        sealed class UiFakeScreen : IScreen
        {
            public UiFakeScreen(ScreenLayer layer) { Layer = layer; }
            public ScreenLayer Layer { get; }
            public BackBehaviour Back => BackBehaviour.Pop;
            public bool Enter() => true;
            public void Exit() { }
            public void HandleBack() { }
            public void Place(ScreenLayer layer) { }
            public void BringToFront() { }
            public void SetVisible(bool visible) { }
        }

        // ---- the code of the screens ----

        [Test]
        public void NoScreenShowsAWordOfItsOwn()
        {
            var literal = new Regex(@"(\.text\s*=|SetText\s*\()\s*""[^""]*[A-Za-z]");
            var offenders = Directory.GetFiles("Assets/_Project/Scripts/UI", "*.cs")
                .Where(path => literal.IsMatch(Regex.Replace(File.ReadAllText(path), @"//[^\r\n]*", "")))
                .ToList();
            Assert.That(offenders, Is.Empty, "words belong in the text table");
        }

        [Test]
        public void NoScreenWritesTheEnginesTimeOrSound() =>
            Assert.That(Directory.GetFiles("Assets/_Project/Scripts/UI", "*.cs")
                .Where(path => Regex.IsMatch(File.ReadAllText(path), @"timeScale\s*=[^=]|AudioListener\s*\.\s*pause\s*=[^=]")), Is.Empty);
    }
}
