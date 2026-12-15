using System.IO;
using Game.Core.Intent;
using Game.Systems.Input;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>The input contract: one press is one action at any frame rate, a consumer that starts
    /// late fires nothing old, and the actions asset has the maps the code looks for.</summary>
    public sealed class InputTests
    {
        const string Actions = "Assets/_Project/Settings/Input/InputActions.inputactions";

        [Test]
        public void TheActionsAssetHasTheRunAndUiMapsTheCodeAsksFor()
        {
            var asset = JObject.Parse(File.ReadAllText(Actions));
            JToken Map(string name) => asset["maps"].SelectToken($"[?(@.name=='{name}')]");
            foreach (var action in new[] { "Steer", "Thrust", "Action" })
                Assert.That(Map(DeviceControls.RunMap).SelectToken($"actions[?(@.name=='{action}')]"), Is.Not.Null, action);
            Assert.That(Map(DeviceControls.UiMap).SelectToken("actions[?(@.name=='Cancel')]"), Is.Not.Null);
            Assert.That(File.ReadAllText(Actions), Does.Contain("<Keyboard>/escape"));
        }

        [TestCase(20)]
        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void OnePressIsOneActionAtAnyFrameRate(int framesPerSecond)
        {
            var source = new IntentCollector();
            var trigger = new ActionTrigger();
            trigger.Rebase(source.Sample(0).ActionSerial);
            var fired = 0;
            var ticks = framesPerSecond; // one second
            for (var tick = 1; tick <= ticks; tick++)
            {
                if (tick == ticks / 2) source.PressAction();
                if (trigger.Poll(source.Sample(tick).ActionSerial)) fired++;
            }
            Assert.AreEqual(1, fired);
        }

        [Test]
        public void ALateConsumerTakesTheFirstSerialAsABaseline()
        {
            var trigger = new ActionTrigger();
            trigger.Rebase(37);
            Assert.IsFalse(trigger.Poll(37));
            Assert.IsTrue(trigger.Poll(38));
            Assert.IsFalse(trigger.Poll(38));
        }

        [Test]
        public void TheTriggerSeesTheWrapFrom255To0()
        {
            var trigger = new ActionTrigger();
            trigger.Rebase(255);
            Assert.IsTrue(trigger.Poll(0));
            Assert.IsFalse(trigger.Poll(0));
        }

        [Test]
        public void TheDeadZoneAndCurveCanBeTunedFromSettings()
        {
            var source = new IntentCollector();
            source.Steer("keys", 0.3f);
            Assert.Greater(source.Sample(1).Steer, 0f);
            source.Tune(() => 0.5f, () => 2f);
            Assert.AreEqual(0f, source.Sample(2).Steer);
            source.Steer("keys", 1f);
            Assert.AreEqual(1f, source.Sample(3).Steer, 1e-4f);
            source.Steer("keys", 0.75f);
            Assert.AreEqual(0.25f, source.Sample(4).Steer, 1e-4f); // ((0.75-0.5)/0.5)^2
        }

        [Test]
        public void SamplingDoesNotAllocate()
        {
            var source = new IntentCollector();
            source.Steer("keys", 0.6f);
            source.Thrust("keys", true);
            source.Sample(0);
            var before = System.GC.GetAllocatedBytesForCurrentThread();
            for (var tick = 1; tick <= 1000; tick++) source.Sample(tick);
            Assert.AreEqual(0, System.GC.GetAllocatedBytesForCurrentThread() - before);
        }
    }
}
