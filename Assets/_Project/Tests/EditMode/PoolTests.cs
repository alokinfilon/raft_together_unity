using System.Linq;
using Game.Core.Run;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>The bookkeeping of pools: who may take a slot, and what a late or repeated return does.</summary>
    public sealed class PoolTests
    {
        RecordingLog _log;

        [SetUp]
        public void SetUp() => _log = new RecordingLog();

        [Test]
        public void ARefusedRequestIsCountedAndLogged()
        {
            var pool = new SlotPool("hazards", 2, OverflowRule.RefuseAndLog, _log);
            Assert.That(pool.TryRent(out _, out _), Is.True);
            Assert.That(pool.TryRent(out _, out _), Is.True);
            Assert.That(pool.TryRent(out _, out _), Is.False);
            Assert.That(pool.Refusals, Is.EqualTo(1));
            Assert.That(_log.Lines.Count, Is.EqualTo(1));
            Assert.That(pool.Live, Is.EqualTo(2));
        }

        [Test]
        public void RecyclingTakesTheOldestSlotBack()
        {
            var pool = new SlotPool("effects", 2, OverflowRule.RecycleOldest, _log);
            pool.TryRent(out var first, out _);
            pool.TryRent(out _, out _);
            Assert.That(pool.TryRent(out var third, out var recycled), Is.True);
            Assert.That(recycled, Is.EqualTo(first.Slot));
            Assert.That(third.Slot, Is.EqualTo(first.Slot));
            Assert.That(pool.Recycles, Is.EqualTo(1));
            Assert.That(pool.Live, Is.EqualTo(2));
            Assert.That(pool.Return(first), Is.False, "the first user's handle is stale now");
        }

        [Test]
        public void GrowingIsLoggedAndCounted()
        {
            var pool = new SlotPool("new", 1, OverflowRule.GrowAndLog, _log);
            pool.TryRent(out _, out _);
            Assert.That(pool.TryRent(out _, out _), Is.True);
            Assert.That(pool.Capacity, Is.EqualTo(2));
            Assert.That(pool.Growths, Is.EqualTo(1));
            Assert.That(_log.Lines.Count, Is.EqualTo(1));
        }

        [Test]
        public void ADoubleOrStaleReturnIsRefusedAndLogged()
        {
            var pool = new SlotPool("p", 1, OverflowRule.RefuseAndLog, _log);
            pool.TryRent(out var handle, out _);
            Assert.That(pool.Return(handle), Is.True);
            Assert.That(pool.Return(handle), Is.False, "twice");
            pool.TryRent(out var again, out _);
            Assert.That(again.Slot, Is.EqualTo(handle.Slot));
            Assert.That(pool.Return(handle), Is.False, "the old use of a slot that is out again");
            Assert.That(pool.Live, Is.EqualTo(1));
            Assert.That(pool.Return(default), Is.False);
            Assert.That(_log.Lines.Count, Is.EqualTo(3));
        }

        [Test]
        public void ReturnAllGivesEverySlotBackAndKeepsTheHighWaterMark()
        {
            var pool = new SlotPool("p", 3, OverflowRule.RefuseAndLog, _log);
            for (var use = 0; use < 3; use++) pool.TryRent(out _, out _);
            pool.ReturnAll();
            Assert.That(pool.Live, Is.EqualTo(0));
            Assert.That(pool.HighWater, Is.EqualTo(3));
            Assert.That(pool.TryRent(out _, out _), Is.True);
        }

        [Test]
        public void TheLiveSlotsAreInTheOrderTheyWereRented()
        {
            var pool = new SlotPool("p", 3, OverflowRule.RefuseAndLog, _log);
            pool.TryRent(out var a, out _);
            pool.TryRent(out var b, out _);
            pool.Return(a);
            pool.TryRent(out var c, out _);
            Assert.That(pool.LiveSlots.ToArray(), Is.EqualTo(new[] { b.Slot, c.Slot }));
        }
    }
}
