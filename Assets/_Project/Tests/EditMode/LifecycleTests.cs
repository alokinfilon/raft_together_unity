using System.Collections.Generic;
using System.Reflection;
using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Leaving and coming back: every order the phone can say it in, in and out of a run.</summary>
    public sealed class LifecycleTests
    {
        RecordingLog _log;
        AppEvents _events;
        PauseService _pause;
        readonly List<bool> _applied = new List<bool>();
        int _saves, _released, _menus;

        [SetUp]
        public void SetUp()
        {
            _log = new RecordingLog();
            _events = new AppEvents(_log);
            _applied.Clear();
            _saves = _released = _menus = 0;
            _pause = new PauseService(_applied.Add, _events, _log);
        }

        SuspendHandler Handler(bool inRun) =>
            new SuspendHandler(_pause, () => inRun, () => _menus++, () => _released++, () => _saves++);

        [TestCase(false)]
        [TestCase(true)]
        public void EverySequenceEndsWithNoHoldAndTheEngineRunning(bool inRun)
        {
            var sequences = new[]
            {
                new[] { LifecycleState.Background, LifecycleState.Foreground },
                new[] { LifecycleState.Background, LifecycleState.Background, LifecycleState.Foreground },
                new[] { LifecycleState.Interrupted, LifecycleState.Foreground },
                new[] { LifecycleState.Interrupted, LifecycleState.Background, LifecycleState.Foreground },
                new[] { LifecycleState.Background, LifecycleState.Interrupted, LifecycleState.Foreground },
                new[] { LifecycleState.Interrupted, LifecycleState.Interrupted, LifecycleState.Background,
                    LifecycleState.Background, LifecycleState.Foreground, LifecycleState.Foreground },
            };
            foreach (var sequence in sequences)
            {
                var handler = Handler(inRun);
                foreach (var state in sequence) handler.Handle(state);
                Assert.That(_pause.IsPaused, Is.False, string.Join(",", sequence));
                Assert.That(_applied[_applied.Count - 1], Is.False, "time and sound back on");
            }
        }

        [Test]
        public void LeavingSavesAndLetsGoOfInputAtOnce()
        {
            var handler = Handler(true);
            handler.Handle(LifecycleState.Background);
            Assert.That(_saves, Is.EqualTo(1));
            Assert.That(_released, Is.EqualTo(1));
            Assert.That(_pause.Reasons, Does.Contain(PauseReason.AppBackground));
        }

        [Test]
        public void ComingBackInARunShowsThePauseMenuBeforeTheHoldsGo()
        {
            var order = new List<string>();
            var handler = new SuspendHandler(_pause, () => true, () => order.Add("menu paused: " + _pause.IsPaused),
                () => { }, () => { });
            handler.Handle(LifecycleState.Background);
            handler.Handle(LifecycleState.Foreground);
            Assert.That(order, Is.EqualTo(new[] { "menu paused: True" }), "still held when the menu takes its own hold");
        }

        [Test]
        public void ComingBackOnTheMenuOpensNothing()
        {
            var handler = Handler(false);
            handler.Handle(LifecycleState.Background);
            handler.Handle(LifecycleState.Foreground);
            Assert.That(_menus, Is.EqualTo(0));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TwoHoldsGoInEitherOrderAndTheEngineIsToldOnce(bool firstFirst)
        {
            var a = _pause.Acquire(PauseReason.UserMenu);
            var b = _pause.Acquire(PauseReason.AppBackground);
            if (firstFirst) { a.Dispose(); b.Dispose(); } else { b.Dispose(); a.Dispose(); }
            Assert.That(_applied, Is.EqualTo(new[] { true, false }));
        }

        // ---- the relay: duplicates and either order reduce to the real state ----

        static void Say(LifecycleRelay relay, string message, bool value) =>
            typeof(LifecycleRelay).GetMethod(message, BindingFlags.NonPublic | BindingFlags.Instance)
                .Invoke(relay, new object[] { value });

        [Test]
        public void TheRelayTellsOnlyChangesWhateverOrderTheNoticesCome()
        {
            var host = new GameObject("relay");
            try
            {
                var relay = host.AddComponent<LifecycleRelay>();
                relay.Events = _events;
                var told = new List<LifecycleState>();
                relay.Handler = told.Add;
                Say(relay, "OnApplicationFocus", false);
                Say(relay, "OnApplicationFocus", false);
                Say(relay, "OnApplicationPause", true);
                Say(relay, "OnApplicationPause", true);
                Say(relay, "OnApplicationPause", false);
                Say(relay, "OnApplicationFocus", true);
                Assert.That(told, Is.EqualTo(new[]
                    { LifecycleState.Interrupted, LifecycleState.Background, LifecycleState.Foreground }));
            }
            finally { Object.DestroyImmediate(host); }
        }

        [Test]
        public void ResumingWithoutAFocusNoticeStillComesBack()
        {
            var host = new GameObject("relay");
            try
            {
                var relay = host.AddComponent<LifecycleRelay>();
                relay.Events = _events;
                Say(relay, "OnApplicationFocus", false);
                Say(relay, "OnApplicationPause", true);
                Say(relay, "OnApplicationPause", false);
                Assert.That(relay.State, Is.EqualTo(LifecycleState.Foreground));
            }
            finally { Object.DestroyImmediate(host); }
        }
    }
}
