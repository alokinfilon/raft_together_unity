using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Profile;
using Game.Core.Run;
using Game.Systems.Persistence;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 26: which levels are open, and that the flow refuses a locked or unknown one.</summary>
    public sealed class UnlockTests
    {
        static readonly LevelEntry[] Five =
        {
            new LevelEntry("l1"), new LevelEntry("l2"), new LevelEntry("l3"), new LevelEntry("l4"), new LevelEntry("l5"),
        };

        RecordingLog _log;
        AppEvents _events;
        ProfileRepository _profile;

        [SetUp]
        public void SetUp()
        {
            _log = new RecordingLog();
            _events = new AppEvents(_log);
            _profile = new ProfileRepository(new MemorySaveStore(), new JsonProfileSerializer(), new ProfileMigrator(),
                new ManualClock(), _events, _log);
            _profile.Load();
        }

        static int _next;

        static RunResult Win(string level)
        {
            var bytes = new byte[16];
            BitConverter.GetBytes(++_next).CopyTo(bytes, 0);
            return new RunResult { RunId = new RunId(bytes), LevelId = level, Outcome = RunOutcome.Won, Seconds = 30, Stars = 1 };
        }

        [Test]
        public void OnlyTheFirstLevelIsOpenOnAFreshProfile()
        {
            var order = new LevelOrder(Five, _profile);
            Assert.That(Five.Select(one => order.IsOpen(one.Id)), Is.EqualTo(new[] { true, false, false, false, false }));
        }

        [Test]
        public void FinishingALevelOpensTheNextOnly()
        {
            var order = new LevelOrder(Five, _profile);
            _profile.ApplyRunResult(Win("l1"));
            Assert.That(order.IsOpen("l2"), Is.True);
            Assert.That(order.IsOpen("l3"), Is.False);
        }

        [Test]
        public void ALostRunOpensNothing()
        {
            var order = new LevelOrder(Five, _profile);
            var lost = Win("l1");
            lost.Outcome = RunOutcome.Lost;
            _profile.ApplyRunResult(lost);
            Assert.That(order.IsOpen("l2"), Is.False);
        }

        [Test]
        public void AFinishedLevelStaysOpenEvenWhenTheOneBeforeIsNot()
        {
            var order = new LevelOrder(Five, _profile);
            _profile.ApplyRunResult(Win("l4")); // a record of l4 with l3 not finished (a restored or older save)
            Assert.That(order.IsOpen("l3"), Is.False);
            Assert.That(order.IsOpen("l4"), Is.True, "its own record keeps it open");
            Assert.That(order.IsOpen("l5"), Is.True, "and it opens the one after");
        }

        [Test]
        public void ResettingLeavesOnlyTheFirstLevelOpen()
        {
            var order = new LevelOrder(Five, _profile);
            foreach (var one in Five) _profile.ApplyRunResult(Win(one.Id));
            Assert.That(Five.All(one => order.IsOpen(one.Id)), Is.True);
            Assert.That(_profile.Reset(), Is.True);
            Assert.That(Five.Select(one => order.IsOpen(one.Id)), Is.EqualTo(new[] { true, false, false, false, false }));
        }

        [Test]
        public void AnUnknownIdIsNeverOpenAndTheLastLevelHasNoFollowing()
        {
            var order = new LevelOrder(Five, _profile);
            Assert.That(order.IsOpen("nope"), Is.False);
            Assert.That(order.Contains("nope"), Is.False);
            Assert.That(order.Contains("l3"), Is.True);
            Assert.That(order.Following("l5"), Is.Empty, "the result screen shows no Next after the last level");
        }

        // ---- the flow ----

        sealed class Host : IRunHost
        {
            public readonly List<string> Loaded = new List<string>();
            public void Load(string levelId, Action<OpStatus> done) { Loaded.Add(levelId); done(OpStatus.Succeeded); }
            public void Reload(Action<OpStatus> done) => done(OpStatus.Succeeded);
            public void CancelLoad() { }
            public void Begin() { }
            public void Leave() { }
            public void Unload(Action done) => done();
        }

        AppFlow Flow(Host host, Func<string, bool> canPlay)
        {
            var paused = new List<bool>();
            var pause = new PauseService(paused.Add, _events, _log);
            var order = new LevelOrder(Five, _profile);
            var flow = new AppFlow(host, pause, _events, order.Following, _log) { Profile = _profile, CanPlay = canPlay };
            flow.EnterMenu();
            return flow;
        }

        [Test]
        public void TheFlowRefusesALockedLevelWithAWarning()
        {
            var order = new LevelOrder(Five, _profile);
            var host = new Host();
            var flow = Flow(host, order.IsOpen);
            flow.PlayLevel("l3");
            Assert.That(flow.State, Is.EqualTo(AppState.Menu));
            Assert.That(host.Loaded, Is.Empty);
            Assert.That(_log.Lines.Any(line => line.Contains("PlayLevel refused") && line.Contains("l3")), Is.True);
        }

        [Test]
        public void TheFlowRefusesAnUnknownIdAndPlaysAnOpenOne()
        {
            var order = new LevelOrder(Five, _profile);
            var host = new Host();
            var flow = Flow(host, order.IsOpen);
            flow.PlayLevel("nope");
            flow.PlayLevel("");
            Assert.That(host.Loaded, Is.Empty);
            flow.PlayLevel("l1");
            Assert.That(host.Loaded, Is.EqualTo(new[] { "l1" }));
        }
    }
}
