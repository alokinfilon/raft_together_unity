using Game.Core.Common;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class FrameStatsTests
    {
        [Test]
        public void PercentilesHitchesAndTheWorstFrameAreCounted()
        {
            var stats = new FrameStats(1000);
            for (var frame = 1; frame <= 100; frame++) stats.Add(frame);
            Assert.That(stats.Count, Is.EqualTo(100));
            Assert.That(stats.Percentile(0.5), Is.EqualTo(50f));
            Assert.That(stats.Percentile(0.95), Is.EqualTo(95f));
            Assert.That(stats.MaxMilliseconds, Is.EqualTo(100f));
            Assert.That(stats.Hitches, Is.EqualTo(50), "frames over 50 ms");
        }

        [Test]
        public void AddingAllocatesNothingAndOldFramesAreForgotten()
        {
            var stats = new FrameStats(10);
            stats.Add(1f);
            var before = System.GC.GetAllocatedBytesForCurrentThread();
            for (var frame = 0; frame < 1000; frame++) stats.Add(frame % 7);
            Assert.That(System.GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
            Assert.That(stats.Count, Is.EqualTo(1001));
            Assert.That(stats.Percentile(1.0), Is.LessThanOrEqualTo(6f));
        }

        [Test]
        public void NothingAddedGivesZero() => Assert.That(new FrameStats().Percentile(0.95), Is.EqualTo(0f));

        [Test]
        public void TheBudgetFileNamesTheBudgetsTheCodeEnforces()
        {
            var text = System.IO.File.ReadAllText("docs/performance-budgets.md");
            foreach (var row in new[] { "Hitches over 50 ms", "Live particles", "Save commit", "Level load / retry", "Download" })
                Assert.That(text, Does.Contain(row));
        }
    }
}
