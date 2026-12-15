using System.Collections.Generic;
using Game.Editor.Validators;
using Game.Gameplay.Cameras;
using Game.Gameplay.Level;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 21: the camera's arithmetic and behaviour, without a scene.</summary>
    public sealed class CameraTests
    {
        readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var one in _made) if (one != null) Object.DestroyImmediate(one);
            _made.Clear();
        }

        FollowCamera Rig(out Transform target, float aspect = 16f / 9f)
        {
            var camera = new GameObject("camera");
            camera.AddComponent<Camera>().aspect = aspect;
            var follow = camera.AddComponent<FollowCamera>();
            target = new GameObject("raft").transform;
            _made.Add(camera);
            _made.Add(target.gameObject);
            return follow;
        }

        // ---- framing ----

        [TestCase(4f / 3f)]
        [TestCase(16f / 9f)]
        [TestCase(19.5f / 9f)]
        [TestCase(21f / 9f)]
        public void Framing_EachAspect_KeepsMinimumHalfWidth(float aspect)
        {
            var vertical = CameraFraming.VerticalFov(75f, aspect, 95f, 100f);
            Assert.That(CameraFraming.HorizontalFov(vertical, aspect), Is.GreaterThanOrEqualTo(95f - 0.01f));
            Assert.That(vertical, Is.GreaterThanOrEqualTo(75f), "a wide screen never narrows the height");
        }

        [Test]
        public void ANarrowScreenWidensTheHeightAndAWideOneLeavesIt()
        {
            Assert.That(CameraFraming.VerticalFov(75f, 4f / 3f, 95f, 100f), Is.GreaterThan(75f));
            Assert.That(CameraFraming.VerticalFov(75f, 21f / 9f, 95f, 100f), Is.EqualTo(75f));
            Assert.That(CameraFraming.VerticalFov(75f, 0.4f, 95f, 100f), Is.EqualTo(100f), "capped when very narrow");
            Assert.That(CameraFraming.VerticalFov(75f, 0f, 95f, 100f), Is.EqualTo(75f), "a bad aspect changes nothing");
        }

        [Test]
        public void TheSameMotionAtAnyFrameRateEndsInTheSamePlace()
        {
            float Settle(int steps)
            {
                var position = 0f;
                for (var index = 0; index < steps; index++)
                    position += (10f - position) * CameraFraming.Weight(5f, 1f / steps * 1f);
                return position;
            }
            Assert.That(Settle(30), Is.EqualTo(Settle(60)).Within(0.01f));
            Assert.That(Settle(60), Is.EqualTo(Settle(120)).Within(0.01f));
        }

        [Test]
        public void TheHeadingFollowsTheCourseByItsShare()
        {
            var course = new List<Vector3> { Vector3.zero, new Vector3(0, 0, 10), new Vector3(10, 0, 10) };
            Assert.That(CameraFraming.CourseYaw(course, new Vector3(0, 0, 2), out var yaw), Is.True);
            Assert.That(yaw, Is.EqualTo(0f).Within(0.01f), "along +z");
            Assert.That(CameraFraming.CourseYaw(course, new Vector3(5, 0, 10), out yaw), Is.True);
            Assert.That(yaw, Is.EqualTo(90f).Within(0.01f), "along +x");
            Assert.That(CameraFraming.Heading(0f, 90f, 0.4f), Is.EqualTo(36f).Within(0.01f));
            Assert.That(CameraFraming.CourseYaw(null, Vector3.zero, out _), Is.False, "no course falls back to the raft");
            Assert.That(CameraFraming.CourseYaw(new List<Vector3> { Vector3.zero }, Vector3.zero, out _), Is.False);
        }

        // ---- shake ----

        [Test]
        public void ShakeAddsUpToACapAndDecaysToNothing()
        {
            var shake = new CameraShake();
            shake.Add(0.8f, 0.3f);
            shake.Add(0.8f, 0.3f);
            shake.Step(0.01f);
            Assert.That(shake.Offset().magnitude, Is.LessThanOrEqualTo(1.2f), "capped at one");
            shake.Step(0.5f);
            Assert.That(shake.IsShaking, Is.False);
            Assert.That(shake.Offset(), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void ShakeFreezesWithTheTimeItIsGivenAndIsZeroWhenReducedToNothing()
        {
            var shake = new CameraShake();
            shake.Add(0.5f, 0.4f);
            shake.Step(0.05f);
            var before = shake.Offset();
            shake.Step(0f); // a paused game gives it no time
            Assert.That(shake.Offset(), Is.EqualTo(before));
            shake.Factor = 0f;
            Assert.That(shake.Offset(), Is.EqualTo(Vector2.zero), "exactly zero");
            shake.Factor = 0.5f;
            Assert.That(shake.Offset().magnitude, Is.EqualTo(before.magnitude * 0.5f).Within(1e-5f));
        }

        [Test]
        public void ABadImpulseIsIgnored()
        {
            var shake = new CameraShake();
            shake.Add(float.NaN, 1f);
            shake.Add(1f, 0f);
            shake.Add(-1f, 1f);
            Assert.That(shake.IsShaking, Is.False);
        }

        // ---- the component ----

        [Test]
        public void ACalmScreenMovesNothingOnAHit()
        {
            var follow = Rig(out var raft);
            follow.Bind(raft);
            follow.ShakeAllowed = false;
            var rest = follow.transform.position;
            follow.AddShake(1f, 0.5f);
            follow.Step(0.05f);
            Assert.That(follow.transform.position, Is.EqualTo(rest));
        }

        [Test]
        public void ANarrowScreenGivesAWiderViewThanAWideOne()
        {
            var narrow = Rig(out var a, 4f / 3f);
            narrow.Bind(a);
            var wide = Rig(out var b, 21f / 9f);
            wide.Bind(b);
            Assert.That(narrow.FramedFov, Is.GreaterThan(wide.FramedFov));
        }

        [Test]
        public void ARespawnSnapsInsteadOfSweeping()
        {
            var follow = Rig(out var raft);
            follow.Bind(raft);
            raft.position = new Vector3(0, 0, 200f);
            follow.Step(0.02f);
            Assert.That(follow.transform.position.z, Is.GreaterThan(200f - 15f), "there at once, not one frame of a long sweep");
        }

        [Test]
        public void AShortFollowIsStillAFollow()
        {
            var follow = Rig(out var raft);
            follow.Bind(raft);
            raft.position = new Vector3(0, 0, 5f);
            follow.Step(0.02f);
            Assert.That(follow.transform.position.z, Is.LessThan(5f - 9f + 3f), "smoothed, not snapped");
        }

        [Test]
        public void TheOpeningShotStartsBackAndEndsOnTheFollowPose()
        {
            var follow = Rig(out var raft);
            follow.Bind(raft);
            var rest = follow.transform.position;
            follow.Play(ShotKind.Opening, 3f);
            follow.Step(0.001f);
            Assert.That(Vector3.Distance(follow.transform.position, rest), Is.GreaterThan(3f), "starts away");
            follow.Step(3f);
            Assert.That(follow.Shot, Is.EqualTo(ShotKind.None), "over when its time is");
            Assert.That(Vector3.Distance(follow.transform.position, rest), Is.LessThan(0.05f));
            follow.Play(ShotKind.Opening, 0f);
            Assert.That(follow.Shot, Is.EqualTo(ShotKind.None), "a zero countdown snaps");
        }

        [Test]
        public void TheFinishOrbitsUnlessTheScreenIsCalm()
        {
            Vector3 After(bool calm)
            {
                var follow = Rig(out var raft);
                follow.Bind(raft);
                follow.ShakeAllowed = !calm;
                follow.Play(ShotKind.Won, 1f);
                follow.Step(1f);
                return follow.transform.position;
            }
            var orbit = After(false);
            var calm = After(true);
            Assert.That(Mathf.Abs(orbit.x), Is.GreaterThan(1f), "swung to the side");
            Assert.That(Mathf.Abs(calm.x), Is.LessThan(0.01f), "a plain pull-back");
            Assert.That(calm.z, Is.LessThan(-10f));
        }

        [Test]
        public void ARetryStartsWithACleanCamera()
        {
            var follow = Rig(out var raft);
            follow.Bind(raft);
            follow.AddShake(1f, 1f);
            follow.Play(ShotKind.Won, 1f);
            follow.Unbind();
            follow.Bind(raft);
            Assert.That(follow.Shot, Is.EqualTo(ShotKind.None));
            var rest = follow.transform.position;
            follow.Step(0.02f);
            Assert.That(follow.transform.position, Is.EqualTo(rest).Using(new Vector3Comparer(0.001f)));
        }

        [Test]
        public void ASolidBetweenTheRaftAndTheCameraPullsItIn()
        {
            var follow = Rig(out var raft);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _made.Add(wall);
            wall.layer = 11;
            wall.transform.position = new Vector3(0, 3f, -5f);
            wall.transform.localScale = new Vector3(8, 8, 1);
            Physics.SyncTransforms();
            follow.Bind(raft);
            var free = follow.transform.position;
            follow.Rig.Occluders = 1 << 11;
            for (var index = 0; index < 5; index++) follow.Step(0.02f);
            Assert.That(follow.WasPulledIn, Is.True);
            Assert.That(Vector3.Distance(follow.transform.position, raft.position), Is.LessThan(Vector3.Distance(free, raft.position)));
        }

        // ---- the corridor ----

        [Test]
        public void ATallPillarInTheCorridorIsFlaggedAndALowBankIsNot()
        {
            var level = new GameObject("level").AddComponent<LevelRoot>();
            _made.Add(level.gameObject);
            var points = new List<Transform>();
            foreach (var z in new[] { 0f, 40f })
            {
                var point = new GameObject("w").transform;
                point.SetParent(level.transform);
                point.position = new Vector3(0, 0, z);
                points.Add(point);
            }
            typeof(LevelRoot).GetField("_waypoints", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .SetValue(level, points);
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pillar.transform.SetParent(level.transform);
            pillar.name = "pillar";
            pillar.transform.position = new Vector3(2f, 5f, 20f);
            pillar.transform.localScale = new Vector3(1, 10, 1);
            var bank = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bank.transform.SetParent(level.transform);
            bank.name = "bank";
            bank.transform.position = new Vector3(2f, 0.5f, 10f);
            bank.transform.localScale = new Vector3(1, 1, 1);
            var far = GameObject.CreatePrimitive(PrimitiveType.Cube);
            far.transform.SetParent(level.transform);
            far.name = "far tree";
            far.transform.position = new Vector3(60f, 5f, 20f);
            far.transform.localScale = new Vector3(1, 10, 1);
            var found = CameraCorridorValidator.Check(level);
            Assert.That(found, Has.Some.Contain("pillar"));
            Assert.That(found, Has.None.Contain("bank"));
            Assert.That(found, Has.None.Contain("far tree"));
        }

        sealed class Vector3Comparer : IEqualityComparer<Vector3>
        {
            readonly float _tolerance;
            public Vector3Comparer(float tolerance) { _tolerance = tolerance; }
            public bool Equals(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= _tolerance;
            public int GetHashCode(Vector3 value) => 0;
        }
    }
}
