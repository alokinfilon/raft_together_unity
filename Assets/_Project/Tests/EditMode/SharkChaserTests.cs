using Game.Gameplay.Level;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Utils;

namespace Game.Tests.EditMode
{
    public sealed class SharkChaserTests
    {
        [Test]
        public void TheSharkWantsToBeBehindTheRaftAndWithinItsGaps()
        {
            for (var z = -10f; z < 960f; z += 3.7f)
            {
                var raft = new Vector3(1.5f, 0f, z);
                var at = SharkChaser.TargetFor(raft, 7f, 12f, 3.5f);
                Assert.That(raft.z - at.z, Is.InRange(7f - 1e-3f, 12f + 1e-3f), "gap at z " + z);
                Assert.That(Mathf.Abs(at.x - raft.x), Is.LessThanOrEqualTo(3.5f + 1e-3f), "sway at z " + z);
                Assert.That(at.y, Is.Zero);
            }
        }

        [Test]
        public void ItsPlaceDependsOnTheRaftAlone() =>
            Assert.That(SharkChaser.TargetFor(new Vector3(0.4f, 0f, 123f), 7f, 12f, 3.5f),
                Is.EqualTo(SharkChaser.TargetFor(new Vector3(0.4f, 9f, 123f), 7f, 12f, 3.5f)).Using(Vector3EqualityComparer.Instance));
    }
}
