using System.Collections.Generic;
using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>What the game does when memory is short.</summary>
    public sealed class MemoryTests
    {
        RecordingLog _log;
        AppEvents _events;
        AppState _state;
        int _trimmed, _lightened, _unloaded;
        MemoryResponder _responder;

        [SetUp]
        public void SetUp()
        {
            _log = new RecordingLog();
            _events = new AppEvents(_log);
            _trimmed = _lightened = _unloaded = 0;
            _responder = new MemoryResponder(_events, () => _state, () => "level.x",
                () => { _trimmed++; return 2; }, () => _lightened++, () => _unloaded++, _log);
        }

        [TearDown]
        public void TearDown() => _responder.Dispose();

        [TestCase(AppState.Menu, 1)]
        [TestCase(AppState.LoadingLevel, 1)]
        [TestCase(AppState.InRun, 0)]
        [TestCase(AppState.Unloading, 0)]
        [TestCase(AppState.Booting, 0)]
        public void AssetsAreUnloadedOnlyWhereItCannotStallARun(AppState state, int unloads)
        {
            _state = state;
            _events.LowMemory.Publish(MemoryPressure.Low);
            Assert.That(_unloaded, Is.EqualTo(unloads));
            Assert.That(_trimmed, Is.EqualTo(1), "hidden screens are dropped in any state");
            Assert.That(_lightened, Is.EqualTo(1), "effects thin out in any state");
        }

        [Test]
        public void TheWarningLeavesABreadcrumbWithTheStateAndLevel()
        {
            _state = AppState.InRun;
            _events.LowMemory.Publish(MemoryPressure.Low);
            Assert.That(string.Join("\n", _log.Lines), Does.Contain("InRun").And.Contain("level.x"));
        }

        [Test]
        public void AfterDisposeTheWarningIsIgnored()
        {
            _responder.Dispose();
            _events.LowMemory.Publish(MemoryPressure.Low);
            Assert.That(_trimmed, Is.EqualTo(0));
        }

        sealed class FakeScreen : IScreen, System.IDisposable
        {
            public bool Disposed;
            public ScreenLayer Layer => ScreenLayer.Screens;
            public BackBehaviour Back => BackBehaviour.Pop;
            public bool Enter() => true;
            public void Exit() { }
            public void HandleBack() { }
            public void Place(ScreenLayer layer) { }
            public void BringToFront() { }
            public void SetVisible(bool visible) { }
            public void Dispose() => Disposed = true;
        }

        [Test]
        public void OnlyHiddenRebuildableScreensAreDropped()
        {
            var router = new ScreenRouter(_log);
            var made = new Dictionary<ScreenId, FakeScreen>();
            foreach (var id in new[] { ScreenId.Home, ScreenId.Settings, ScreenId.Shop })
            {
                var screen = made[id] = new FakeScreen();
                router.Register(id, () => screen, id != ScreenId.Shop);
                router.Push(id);
            }
            router.Remove(ScreenId.Shop);
            router.Remove(ScreenId.Settings);
            Assert.That(router.TrimHidden(), Is.EqualTo(1), "Home is on the stack, Shop is not rebuildable");
            Assert.That(made[ScreenId.Settings].Disposed, Is.True);
            Assert.That(made[ScreenId.Home].Disposed, Is.False);
            Assert.That(made[ScreenId.Shop].Disposed, Is.False);
            Assert.That(router.ScreenOf(ScreenId.Settings), Is.Null);
        }
    }
}
