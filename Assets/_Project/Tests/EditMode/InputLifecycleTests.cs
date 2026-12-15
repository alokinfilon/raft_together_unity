using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using Game.Systems.Input;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>G-11: thrust held when the app is sent away is not held when it comes back.</summary>
    public sealed class InputLifecycleTests
    {
        [TestCase(LifecycleState.Background)]
        [TestCase(LifecycleState.Interrupted)]
        public void HeldThrustIsLetGoWhenTheAppLeavesAndStaysSoUntilANewPress(LifecycleState leaving)
        {
            var log = new RecordingLog();
            var pause = new PauseService(_ => { }, new AppEvents(log), log);
            var source = new IntentCollector();
            var handler = new SuspendHandler(pause, () => true, () => { }, source.Reset, () => { });
            source.Thrust("touch", true);
            source.Steer("touch", 1f);
            Assert.That(source.Sample(1).Thrust, Is.True);

            handler.Handle(leaving);
            Assert.That(source.Sample(2).Thrust, Is.False);
            Assert.That(source.Sample(2).Steer, Is.Zero);
            handler.Handle(LifecycleState.Foreground);
            Assert.That(source.Sample(3).Thrust, Is.False, "a finger that was down before the break does not count");

            source.Thrust("touch", true);
            Assert.That(source.Sample(4).Thrust, Is.True, "a new press does");
            log.AssertNoErrors();
        }
    }
}
