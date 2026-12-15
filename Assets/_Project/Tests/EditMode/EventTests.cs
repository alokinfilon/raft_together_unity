using System;
using System.Collections.Generic;
using Game.Core.Common;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>The event hubs: what a development build can see of them, what a release build pays
    /// for them, and how they report a handler that fails.</summary>
    public sealed class EventTests
    {
        sealed class Seen : IEventObserver
        {
            public readonly List<string> Lines = new List<string>();
            public void Published(string signal, string payload, int subscribers) =>
                Lines.Add($"{signal} {payload} {subscribers}");
        }

        [Test]
        public void AnObserverIsToldOfEveryPublicationWithItsPayloadAndAudience()
        {
            var events = new AppEvents(new RecordingLog());
            var seen = new Seen();
            events.Observe(seen);
            events.PauseChanged.Subscribe(_ => { });
            events.PauseChanged.Subscribe(_ => { });
            events.PauseChanged.Publish(true);
            events.SettingsChanged.Publish(new SettingChange("a.b"));
            Assert.That(seen.Lines[0], Is.EqualTo("pause_changed True 2"));
            Assert.That(seen.Lines[1], Does.StartWith("settings_changed"));
            Assert.That(seen.Lines, Has.Count.EqualTo(2));
        }

        [Test]
        public void WithNoObserverPublishingAllocatesNothing()
        {
            var signal = new EventSignal<int>("t");
            var total = 0;
            signal.Subscribe(value => total += value);
            signal.Subscribe(value => total -= value);
            signal.Publish(1); // anything lazy is done by now
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (var round = 0; round < 1000; round++) signal.Publish(round);
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        }

        [Test]
        public void AFailingHandlerIsNamedByItsOwnerAndTheOthersStillRun()
        {
            var log = new RecordingLog();
            var signal = new EventSignal<int>("t", log);
            var ran = 0;
            signal.Subscribe(Fails);
            signal.Subscribe(_ => ran++);
            signal.Publish(1);
            Assert.That(ran, Is.EqualTo(1));
            Assert.That(log.Lines, Has.Some.Contains("EventTests.Fails"));
        }

        static void Fails(int value) => throw new InvalidOperationException("boom");

        [Test]
        public void TheAppHubCountsEveryHandlerOnItsSignals()
        {
            var events = new AppEvents(new RecordingLog());
            Assert.That(events.SubscriberCount, Is.Zero);
            var bag = new SubscriptionBag();
            bag.Add(events.PauseChanged.Subscribe(_ => { }));
            bag.Add(events.AppStateChanged.Subscribe(_ => { }));
            bag.Add(events.ProfileSaved.Subscribe(_ => { }));
            Assert.That(events.SubscriberCount, Is.EqualTo(3));
            Assert.That(events.DescribeSubscribers(), Does.Contain("pause 1"));
            bag.Dispose();
            Assert.That(events.SubscriberCount, Is.Zero);
        }
    }
}
