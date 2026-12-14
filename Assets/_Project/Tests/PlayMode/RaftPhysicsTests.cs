using System.Collections;
using System.Collections.Generic;
using Game.Boot.Root;
using Game.Core.Common;
using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Run;
using Game.Gameplay.Vehicle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Game.Tests.PlayMode
{
    /// <summary>The real raft prefab in a physics world, stepped by hand. Outcomes and tolerances
    /// only, never exact positions.</summary>
    public sealed class RaftPhysicsTests
    {
        const float Dt = 0.02f;
        /// <summary>So wide that only the test about leaving the world meets its edge.</summary>
        static readonly Bounds Anywhere = new Bounds(Vector3.zero, new Vector3(1000f, 10f, 1000f));

        sealed class Quiet : ILog
        {
            public bool IsEnabled(LogCategory category, LogLevel level) => true;
            public void Write(LogCategory category, LogLevel level, string message) { }
        }

        sealed class Heard : IContactSink
        {
            public readonly List<ContactKind> Kinds = new List<ContactKind>();
            public void Report(ContactReport contact) => Kinds.Add(contact.Kind);
        }

        sealed class Steady : IIntentSource
        {
            public RaftIntent Intent;
            public RaftIntent Sample(int tick) => Intent;
            public void Reset() { }
        }

        readonly List<Object> _made = new List<Object>();
        SimulationMode _mode;

        [SetUp]
        public void SetUp()
        {
            _mode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
        }

        [TearDown]
        public void TearDown()
        {
            Physics.simulationMode = _mode;
            foreach (var one in _made)
                if (one != null) Object.DestroyImmediate(one);
            _made.Clear();
        }

        RaftDefinition Definition()
        {
            var definition = ScriptableObject.CreateInstance<RaftDefinition>();
            _made.Add(definition);
            return definition;
        }

        RaftMotor Raft(Vector3 at, RaftDefinition definition = null, IContactSink sink = null)
        {
#if UNITY_EDITOR
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Raft.prefab");
#else
            GameObject prefab = null;
#endif
            var raft = Object.Instantiate(prefab, at, Quaternion.identity).GetComponent<RaftMotor>();
            _made.Add(raft.gameObject);
            raft.Construct(definition != null ? definition : Definition(), at, new Quiet(), sink, Anywhere);
            return raft;
        }

        void Wall(Vector3 at, Vector3 size, float yaw = 0f)
        {
            var wall = new GameObject("wall");
            _made.Add(wall);
            wall.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            wall.AddComponent<BoxCollider>().size = size;
            Physics.SyncTransforms();
        }

        static void Drive(RaftMotor raft, RaftIntent intent, int ticks)
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                raft.Apply(intent, Dt);
                Physics.Simulate(Dt);
            }
        }

        [Test]
        public void WithoutInputTheRaftStaysPut()
        {
            var raft = Raft(Vector3.zero);
            Drive(raft, default, 100);
            Assert.Less(raft.transform.position.magnitude, 0.05f);
        }

        [Test]
        public void ThrustDrivesForwardAndTheRaftGlidesWhenReleased()
        {
            var raft = Raft(Vector3.zero);
            var body = raft.GetComponent<Rigidbody>();
            Drive(raft, new RaftIntent(0f, true), 60);
            Assert.Greater(body.position.z, 2f, "forward is +Z");
            Assert.Less(Mathf.Abs(body.position.x), 0.2f, "straight");
            Assert.IsTrue(raft.GrantedThrust);
            var speed = raft.Velocity.magnitude;
            Drive(raft, default, 60);
            Assert.That(raft.Velocity.magnitude, Is.InRange(speed * 0.3f, speed * 0.75f), "glides and slows");
        }

        [Test]
        public void SteerMovesTheRiderAndTheRaftGoesTheOppositeWay([Values(1f, -1f)] float side)
        {
            var raft = Raft(Vector3.zero);
            var body = raft.GetComponent<Rigidbody>();
            Drive(raft, new RaftIntent(side), 30);
            Assert.AreEqual(side, Mathf.Sign(raft.RiderAngle));
            Assert.Less(body.position.magnitude, 0.05f, "moving the rider alone does not move the raft");
            var stayed = raft.RiderAngle;
            Drive(raft, default, 20);
            Assert.AreEqual(stayed, raft.RiderAngle, "stays put without input");
            Drive(raft, new RaftIntent(0f, true), 30);
            Assert.AreEqual(-side, Mathf.Sign(body.position.x), "pushed away");
            Assert.Less(Quaternion.Angle(body.rotation, Quaternion.identity), 0.5f, "never turns");
        }

        [Test]
        public void ExtremeThrustNeverPassesTheCap()
        {
            var definition = Definition();
            definition.thrustForce = 100000f;
            var raft = Raft(Vector3.zero, definition);
            var fastest = 0f;
            for (var tick = 0; tick < 50; tick++)
            {
                Drive(raft, new RaftIntent(0f, true), 1);
                fastest = Mathf.Max(fastest, raft.Velocity.magnitude);
            }
            Assert.That(fastest, Is.InRange(definition.maxSpeed - 0.5f, definition.maxSpeed + 0.05f));
            raft.GetComponent<Rigidbody>().linearVelocity = new Vector3(0f, 0f, 500f);
            Drive(raft, default, 2);
            Assert.LessOrEqual(raft.Velocity.magnitude, definition.maxSpeed + 0.05f, "an outside push too");
        }

        [Test]
        public void AHardHitBouncesBackAndAGlancingOneSpinsTheRaft()
        {
            var head = Raft(Vector3.zero);
            Wall(new Vector3(0f, 1f, 10f), new Vector3(40f, 3f, 1f));
            head.Teleport(Vector3.zero, new Vector3(0f, 0f, 10f));
            var back = 0f;
            for (var tick = 0; tick < 80; tick++)
            {
                Drive(head, default, 1);
                back = Mathf.Min(back, head.Velocity.z);
            }
            Assert.Less(back, -1f, "came back off the wall");

            var glancing = Raft(new Vector3(30f, 0f, 0f));
            Wall(new Vector3(36f, 1f, 0f), new Vector3(1f, 3f, 60f));
            glancing.Teleport(new Vector3(30f, 0f, 0f), new Vector3(7f, 0f, 7f));
            var turned = 0f;
            var out_ = 0f;
            for (var tick = 0; tick < 80; tick++)
            {
                Drive(glancing, default, 1);
                turned = Mathf.Max(turned, Mathf.Abs(glancing.Spin));
                out_ = Mathf.Min(out_, glancing.Velocity.x);
            }
            Assert.Less(out_, -0.5f, "came back off the side");
            Assert.That(turned, Is.InRange(RaftBounce.MinSpin, RaftBounce.MaxSpin), "turned");
            Assert.Less(Quaternion.Angle(glancing.GetComponent<Rigidbody>().rotation, Quaternion.identity), 0.5f,
                "the body itself never turns");
            Assert.Greater(Mathf.Abs(glancing.RiderAngle), 0.3f, "the rider is carried round");
        }

        [Test]
        public void WallsHoldAtTheCapHeadOnAndAtAShallowAngle()
        {
            Wall(new Vector3(0f, 1f, 10f), new Vector3(400f, 3f, 1f));
            var rafts = new List<RaftMotor>();
            for (var index = 0; index < 6; index++)
            {
                var raft = Raft(new Vector3(index * 12f - 30f, 0f, 0f));
                var yaw = index < 3 ? 0f : 75f;
                // not applied: nothing but the wall may stop them
                raft.GetComponent<Rigidbody>().linearVelocity =
                    Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (12f * (1f + 0.25f * (index % 3)));
                rafts.Add(raft);
            }
            for (var tick = 0; tick < 150; tick++)
            {
                Physics.Simulate(Dt);
                foreach (var raft in rafts) Assert.Less(raft.GetComponent<Rigidbody>().position.z, 9.5f);
            }
        }

        [Test]
        public void TenSecondsPressedIntoAWall()
        {
            Wall(new Vector3(0f, 1f, 5f), new Vector3(40f, 3f, 1f));
            var raft = Raft(Vector3.zero);
            var body = raft.GetComponent<Rigidbody>();
            var furthest = 0f;
            for (var tick = 0; tick < 500; tick++)
            {
                raft.SetRiderAngle(0, 0f); // the hit turns the raft; the rider goes on pushing
                Drive(raft, new RaftIntent(0f, true), 1);
                furthest = Mathf.Max(furthest, body.position.z);
            }
            Assert.Less(furthest, 3f, "did not sink into the wall");
            Assert.Less(Mathf.Abs(body.position.y), 0.01f, "did not climb");
            Assert.Less(raft.Velocity.magnitude, 0.5f, "resting against it");
        }

        [Test]
        public void HeightAndTiltSurviveRandomInput()
        {
            Wall(new Vector3(0f, 1f, 12f), new Vector3(200f, 3f, 1f));
            var rafts = new List<RaftMotor>();
            for (var index = 0; index < 12; index++) rafts.Add(Raft(new Vector3(index * 5f - 30f, 0f, 0f)));
            var dice = new System.Random(8);
            var intents = new RaftIntent[rafts.Count];
            for (var tick = 0; tick < 250; tick++)
            {
                for (var index = 0; index < rafts.Count; index++)
                {
                    if (tick % 25 == 0)
                        intents[index] = new RaftIntent((float)dice.NextDouble() * 2f - 1f, dice.NextDouble() < 0.8);
                    rafts[index].Apply(intents[index], Dt);
                }
                Physics.Simulate(Dt);
            }
            foreach (var raft in rafts)
            {
                var body = raft.GetComponent<Rigidbody>();
                Assert.Less(body.position.z, 12f, "kept by the wall");
                Assert.Less(Mathf.Abs(body.position.y), 0.01f);
                Assert.Less(Quaternion.Angle(body.rotation, Quaternion.identity), 0.5f);
            }
        }

        [Test]
        public void ARaftOutsideTheWorldIsReturnedAndReportedOnce()
        {
            foreach (var (position, velocity) in new[]
                { (new Vector3(0f, 0f, 500f), Vector3.zero), (new Vector3(0f, 0f, -200f), Vector3.zero) })
            {
                var heard = new Heard();
                var raft = Raft(Vector3.zero, null, heard);
                raft.Construct(Definition(), Vector3.zero, new Quiet(), heard); // the default bounds
                raft.Teleport(position, velocity);
                Physics.SyncTransforms();
                Drive(raft, default, 5);
                Assert.Less(raft.GetComponent<Rigidbody>().position.magnitude, 0.05f, "home");
                CollectionAssert.AreEqual(new[] { ContactKind.OutOfBounds }, heard.Kinds);
                Object.DestroyImmediate(raft.gameObject);
            }
        }

        [Test]
        public void RidersOnOppositeSidesCancelAndNeighboursAddUp()
        {
            var raft = Raft(Vector3.zero);
            var body = raft.GetComponent<Rigidbody>();
            raft.Construct(Definition(), Vector3.zero, new Quiet(), null, Anywhere, new[] { 0f, Mathf.PI });
            var push = new RaftIntent(0f, true);
            for (var tick = 0; tick < 40; tick++)
            {
                raft.Apply(new[] { push, push }, Dt);
                Physics.Simulate(Dt);
            }
            Assert.Less(body.position.magnitude, 0.05f, "they push against each other");
            raft.Construct(Definition(), Vector3.zero, new Quiet(), null, Anywhere, new[] { 0f, -Mathf.PI / 2f });
            for (var tick = 0; tick < 40; tick++)
            {
                raft.Apply(new[] { push, push }, Dt);
                Physics.Simulate(Dt);
            }
            Assert.Greater(body.position.x, 1f, "back and left riders drive it forward and right");
            Assert.Greater(body.position.z, 1f);
        }

        [Test]
        public void TheRaftIsHeldDuringTheCountdown()
        {
            var raft = Raft(Vector3.zero);
            var log = new Quiet();
            var rules = new RunRules { CountdownSeconds = 0.5, ThrustDrainPerSecond = 0 };
            var events = new RunEvents(log);
            var machine = new RunStateMachine(events, log);
            var referee = new RunReferee(rules, new EnergyModel(rules), machine, events,
                new RunId(new byte[] { 1 }), "level.test", log);
            var host = new GameObject("ticker");
            _made.Add(host);
            var ticker = host.AddComponent<RunTicker>();
            var source = new Steady { Intent = new RaftIntent(1f, true) };
            ticker.Construct(machine, referee, raft, new IIntentSource[] { source });
            machine.TryMove(RunPhase.Countdown);
            for (var tick = 0; tick < 20; tick++)
            {
                ticker.Step(Dt);
                Physics.Simulate(Dt);
            }
            Assert.AreEqual(RunPhase.Countdown, machine.Phase);
            Assert.Less(raft.GetComponent<Rigidbody>().position.magnitude, 0.05f, "held");
            for (var tick = 0; tick < 40; tick++)
            {
                ticker.Step(Dt);
                Physics.Simulate(Dt);
            }
            Assert.AreEqual(RunPhase.Active, machine.Phase);
            Assert.Greater(raft.GetComponent<Rigidbody>().position.magnitude, 1f, "released");
        }

        [UnityTest]
        public IEnumerator TheTestCourseStartsAndTheRaftDrives()
        {
            Physics.simulationMode = SimulationMode.FixedUpdate;
            SceneManager.LoadScene("Play");
            yield return null;
            var run = Object.FindAnyObjectByType<RaftTestRun>();
            Assert.IsNotNull(run.Motor);
            yield return new WaitForSeconds(1.5f);
            run.Controls.Collector.Thrust("test", true);
            yield return new WaitForSeconds(1f);
            Assert.Greater(run.Motor.transform.position.z, 2f);
            Assert.Greater(Camera.main.transform.position.z, -9f, "the camera follows");
            _made.Add(run.gameObject);
            _made.Add(run.Motor.gameObject);
        }
    }
}
