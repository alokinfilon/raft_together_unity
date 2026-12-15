using System;
using Game.Core.Common;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    public sealed class DeadlineTests
    {
        [Test]
        public void ItPassesOnceTheTimeIsUsed()
        {
            var deadline = new Deadline(2.0);
            Assert.That(deadline.Advance(1.5), Is.False);
            Assert.That(deadline.RemainingSeconds, Is.EqualTo(0.5).Within(1e-9));
            Assert.That(deadline.Advance(0.5), Is.True);
            Assert.That(deadline.Passed, Is.True);
            Assert.That(deadline.RemainingSeconds, Is.EqualTo(0.0));
        }

        [Test]
        public void TimeGoingBackwardsOrStandingStillCountsForNothing()
        {
            var deadline = new Deadline(1.0);
            deadline.Advance(-5.0);
            deadline.Advance(0.0);
            Assert.That(deadline.ElapsedSeconds, Is.EqualTo(0.0));
        }

        [TestCase(0.0)]
        [TestCase(-1.0)]
        [TestCase(double.NaN)]
        public void ALimitThatCannotBeMetIsRefused(double limit) =>
            Assert.Throws<ArgumentOutOfRangeException>(() => new Deadline(limit));
    }
}
