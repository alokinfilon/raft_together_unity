using Game.Gameplay.Contacts;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>The physics facts that levels are authored against, as written in
    /// <c>docs/physics-settings.md</c>. A change to one is a decision, not an accident.</summary>
    public sealed class PhysicsSettingsTests
    {
        [Test]
        public void TheFixedRateAndTheCatchUpLimitAreAsRecorded()
        {
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(0.02f).Within(1e-6f));
            Assert.That(Time.maximumDeltaTime, Is.EqualTo(0.1f).Within(1e-6f));
        }

        [Test]
        public void GravityAndTheSolverAreAsRecorded()
        {
            Assert.That(Physics.gravity, Is.EqualTo(new Vector3(0f, -9.81f, 0f)));
            Assert.That(Physics.defaultSolverIterations, Is.EqualTo(6));
            Assert.That(Physics.defaultContactOffset, Is.EqualTo(0.01f).Within(1e-6f));
            Assert.That(Physics.autoSyncTransforms, Is.False);
        }

        /// <summary>The committed table: every pair, written out. Layers 6 to 10 are the game's.</summary>
        [Test]
        public void EveryPairOfLayersTouchesOnlyIfTheTableSaysSo()
        {
            var touching = new[] { (0, GameLayers.Raft), (GameLayers.Raft, GameLayers.Raft),
                (GameLayers.Raft, GameLayers.Hazard), (GameLayers.Raft, GameLayers.Pickup),
                (GameLayers.Raft, GameLayers.Checkpoint), (GameLayers.Raft, GameLayers.Finish) };
            for (var a = 0; a < GameLayers.Count; a++)
                for (var b = a; b < GameLayers.Count; b++)
                {
                    var expected = System.Array.Exists(touching, pair => pair == (a, b) || pair == (b, a));
                    Assert.That(GameLayers.MayTouch(a, b), Is.EqualTo(expected), $"layers {a} and {b}");
                }
        }
    }
}
