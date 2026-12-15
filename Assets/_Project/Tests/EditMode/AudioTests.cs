using System.Linq;
using Game.Core.App;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>The rules of sound that need no speakers: which sound gets a voice, how often a cue may
    /// repeat and when a loop that nobody holds ends.</summary>
    public sealed class AudioTests
    {
        [Test]
        public void EveryCueHasItsPlayRules() =>
            Assert.That(AudioCues.All.Where(cue => !CueSpecs.Has(cue)), Is.Empty);

        [Test]
        public void ASoundTakesAFreeVoiceThenStealsTheWeakestOldest()
        {
            var pool = new VoicePool(2);
            Assert.That(pool.Take(1, 0.0, 10.0), Is.EqualTo(0));
            Assert.That(pool.Take(2, 0.1, 10.0), Is.EqualTo(1));
            // full: a stronger sound takes the weaker voice
            Assert.That(pool.Take(3, 0.2, 10.0), Is.EqualTo(0));
            // a weaker one than everything playing is dropped
            Assert.That(pool.Take(1, 0.3, 10.0), Is.EqualTo(-1));
            // an equal one steals the oldest of the weakest
            Assert.That(pool.Take(2, 0.4, 10.0), Is.EqualTo(1));
        }

        [Test]
        public void AVoiceIsFreeOnceItsSoundIsOver()
        {
            var pool = new VoicePool(1);
            pool.Take(5, 0.0, 1.0);
            Assert.That(pool.Busy(0.5), Is.EqualTo(1));
            Assert.That(pool.Take(1, 1.5, 1.0), Is.EqualTo(0), "a free voice is taken whatever the priority");
        }

        [Test]
        public void ThePoolsNeverSoundMoreThanTheirVoices()
        {
            var pool = new VoicePool(16);
            var played = 0;
            for (var hit = 0; hit < 100; hit++)
                if (pool.Take(2, hit * 0.01, 0.4) >= 0) played++;
            Assert.That(pool.Busy(0.99), Is.LessThanOrEqualTo(16));
            Assert.That(played, Is.EqualTo(100), "equal sounds steal the oldest instead of dropping");
        }

        [Test]
        public void AHundredHitsASecondMakeAtMostTheCuesGap()
        {
            var limiter = new CueLimiter();
            var allowed = 0;
            for (var hit = 0; hit < 100; hit++)
                if (limiter.Allow(AudioCues.HazardBlock, hit * 0.01, CueSpecs.Of(AudioCues.HazardBlock).MinGapSeconds)) allowed++;
            Assert.That(allowed, Is.LessThanOrEqualTo(10));
            Assert.That(allowed, Is.GreaterThan(0));
        }

        [Test]
        public void ALoopEndsByItselfWhenNotHeld()
        {
            var clock = new SustainClock(0.25);
            clock.Hold(1.0);
            Assert.That(clock.IsActive(1.2), Is.True);
            Assert.That(clock.IsActive(1.3), Is.False, "forgotten, so it ends");
            clock.Hold(2.0);
            clock.Stop();
            Assert.That(clock.IsActive(2.0), Is.False);
        }

        [Test]
        public void AnUnknownCueFallsBackToPlainRules() =>
            Assert.That(CueSpecs.Of("no.such.cue").Bus, Is.EqualTo(AudioBus.Sfx));
    }
}
