using Game.Editor.Build;
using Game.Gameplay.Cameras;
using Game.Gameplay.Vehicle;
using Game.Systems.Input;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>The raft's bounce, floating looks, rider and camera, with no physics world.</summary>
    public sealed class RaftTests
    {
        GameObject _made;

        T Make<T>() where T : Component
        {
            _made = new GameObject("t");
            return _made.AddComponent<T>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_made != null) Object.DestroyImmediate(_made);
        }

        [Test]
        public void AHitIsReflectedAndAGlancingOneTurnsTheRaft()
        {
            // a wall on the right, facing left, met while going forward and to the right
            var before = new Vector3(5f, 0f, 5f);
            var spin = 0f;
            var after = RaftBounce.Resolve(Vector3.left, new Vector3(0f, 0f, 5f), ref before, ref spin);
            Assert.AreEqual(-5f * RaftBounce.Bounce, after.x, 1e-4f, "comes back out");
            Assert.AreEqual(5f, after.z, 1e-4f, "keeps going along");
            Assert.That(Mathf.Abs(spin), Is.InRange(RaftBounce.MinSpin, RaftBounce.MaxSpin));
            Assert.Less(spin, 0f, "the side that touched is dragged back");
            Assert.AreEqual(after, RaftBounce.Resolve(Vector3.left, after, ref before, ref spin), "one hit counts once");
        }

        [Test]
        public void ATouchDoesNothing()
        {
            var before = new Vector3(1f, 0f, 5f);
            var spin = 0f;
            var velocity = new Vector3(0f, 0f, 5f);
            Assert.AreEqual(velocity, RaftBounce.Resolve(Vector3.left, velocity, ref before, ref spin));
            Assert.AreEqual(0f, spin);
        }

        [Test]
        public void AStillRaftStillMovesOnTheWater()
        {
            var bob = Make<RaftBob>();
            float lowest = 0f, highest = 0f;
            for (var frame = 0; frame < 600; frame++)
            {
                bob.Step(1f / 60f, Vector2.zero, 0f);
                lowest = Mathf.Min(lowest, bob.transform.localPosition.y);
                highest = Mathf.Max(highest, bob.transform.localPosition.y);
            }
            Assert.Greater(highest - lowest, 0.1f);
        }

        [Test]
        public void TheFrontLiftsWithSpeed()
        {
            var bob = Make<RaftBob>();
            // forward is -y, and a rider at angle 0 is at the back
            for (var frame = 0; frame < 240; frame++) bob.Step(1f / 60f, new Vector2(0f, -9f), 0f);
            Assert.Less(bob.Lean.y, -5f * Mathf.Deg2Rad);
            // a raised front is a point ahead lifted by the rotation
            Serialized.Set(bob, "_swellDegrees", 0f);
            bob.Step(1f / 60f, new Vector2(0f, -9f), 0f);
            Assert.Greater((bob.transform.localRotation * Vector3.forward).y, 0f);
        }

        [Test]
        public void OneLongFrameDoesNotThrowItOver()
        {
            var bob = Make<RaftBob>();
            bob.Step(1f, new Vector2(12f, -12f), 1f);
            bob.Step(1f, new Vector2(float.NaN, 0f), 1f);
            Assert.Less(bob.Lean.magnitude, 20f * Mathf.Deg2Rad);
        }

        [Test]
        public void TheRiderGoesWhereTheMotorSaysAndStaysInTheWater()
        {
            var rider = Make<RiderMotion>();
            foreach (var wanted in new[] { 0f, Mathf.PI * 0.5f, -Mathf.PI * 0.5f, Mathf.PI })
            {
                for (var step = 0; step < 100; step++) rider.Step(0.02f, wanted);
                var at = new Vector3(Mathf.Sin(wanted), 0f, -Mathf.Cos(wanted)) * rider.RingRadius
                    + Vector3.up * rider.RingHeight;
                Assert.Less(Vector3.Distance(rider.transform.localPosition, at), 0.01f, "at " + wanted);
                var facing = rider.transform.localRotation * Vector3.forward;
                var inward = -new Vector3(at.x, 0f, at.z).normalized;
                Assert.Greater(Vector3.Dot(facing, inward), 0.99f, "faces the tube at " + wanted);
            }
            Assert.That(rider.RingRadius, Is.InRange(1.95f, 2.15f), "against the tube");
        }

        [Test]
        public void TheCameraSitsBehindShakesAndLetsGo()
        {
            var camera = Make<FollowCamera>();
            var target = new GameObject("target");
            camera.Bind(target.transform);
            var rest = camera.transform.position;
            Assert.Less(rest.z, 0f, "behind");
            Assert.Greater(rest.y, 0f, "above");
            camera.AddShake(0.6f, 0.3f);
            camera.Step(0.05f);
            Assert.AreNotEqual(rest, camera.transform.position, "shaken");
            camera.Step(0.5f);
            camera.Step(0.5f);
            Assert.Less(Vector3.Distance(rest, camera.transform.position), 0.01f, "settled");
            target.transform.position = new Vector3(0f, 0f, 20f);
            camera.Step(2f);
            Assert.Greater(camera.transform.position.z, rest.z + 19f, "followed");
            camera.Unbind();
            Assert.IsFalse(camera.IsBound);
            Object.DestroyImmediate(target);
        }
    }

    public sealed class IntentCollectorTests
    {
        [Test]
        public void LettingGoOfOneKeyKeepsTheOtherHolding()
        {
            var source = new IntentCollector();
            source.Thrust("w", true);
            source.Thrust("space", true);
            source.Thrust("space", false);
            source.Steer("a", -1f);
            source.Steer("left", -1f);
            source.Steer("left", 0f);
            source.Sample(1);
            var held = source.Sample(2);
            Assert.IsTrue(held.Thrust && held.Steer < 0f);
            source.Thrust("w", false);
            source.Steer("a", 0f);
            var released = source.Sample(3);
            Assert.IsTrue(!released.Thrust && released.Steer == 0f);
        }

        [Test]
        public void SteeringHasADeadZoneAndAClamp()
        {
            foreach (var (raw, wanted) in new[] { (0f, 0f), (0.15f, 0f), (-0.1f, 0f), (1f, 1f), (3f, 1f),
                (-3f, -1f), (0.575f, 0.5f), (-0.575f, -0.5f) })
                Assert.AreEqual(wanted, InputConditioning.Steer(raw), 1e-4f, raw.ToString());
        }

        [Test]
        public void ATapShorterThanATickIsSeenOnce()
        {
            var source = new IntentCollector();
            source.Thrust("screen", true);
            source.Thrust("screen", false);
            Assert.IsTrue(source.Sample(1).Thrust);
            Assert.IsFalse(source.Sample(2).Thrust);
        }

        [Test]
        public void TheActionSerialChangesOncePerPressAndWraps()
        {
            var source = new IntentCollector();
            for (var press = 0; press < 255; press++) source.PressAction();
            Assert.AreEqual(255, source.Sample(1).ActionSerial);
            Assert.AreEqual(255, source.Sample(2).ActionSerial);
            source.PressAction();
            Assert.AreEqual(0, source.Sample(3).ActionSerial);
        }

        [Test]
        public void ResetIsNeutralUntilNewInputAndKeepsTheSerial()
        {
            var source = new IntentCollector();
            source.Thrust("w", true);
            source.Steer("d", 1f);
            source.PressAction();
            source.Reset();
            var after = source.Sample(1);
            Assert.IsTrue(!after.Thrust && after.Steer == 0f);
            Assert.AreEqual(1, after.ActionSerial);
        }

        [Test]
        public void OpposingKeysCancel()
        {
            var source = new IntentCollector();
            source.Steer("d", 1f);
            Assert.AreEqual(1f, source.Sample(1).Steer, 1e-4f);
            source.Steer("a", -1f);
            Assert.AreEqual(0f, source.Sample(2).Steer);
        }
    }
}
