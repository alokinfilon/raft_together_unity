using System.Collections.Generic;
using System.Linq;
using Game.Core.Common;
using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Contacts;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using Game.Gameplay.Run;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.PlayMode
{
    /// <summary>The imported levels, run for real and stepped by hand. The counts are those of the
    /// Godot levels they came from.</summary>
    public sealed class LevelTests
    {
        const float Dt = 0.02f;
        /// <summary>500 s of play: longer than any level should take.</summary>
        const int TickLimit = 25000;
        /// <summary>Taken off the ball hitboxes for the bot only. On greybox_01 its line passes one
        /// ball within a centimetre, which Godot's physics called a miss and PhysX calls a hit.</summary>
        const float Graze = 0.02f;

        sealed class Quiet : ILog
        {
            public bool IsEnabled(LogCategory category, LogLevel level) => true;
            public void Write(LogCategory category, LogLevel level, string message) { }
        }

        sealed class Still : IIntentSource
        {
            public RaftIntent Sample(int tick) => default;
            public void Reset() { }
        }

        SimulationMode _mode;
        RunScope _run;
        readonly List<Object> _made = new List<Object>();

        [SetUp]
        public void SetUp()
        {
            _mode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
        }

        [TearDown]
        public void TearDown()
        {
            Close();
            Physics.simulationMode = _mode;
            foreach (var one in _made)
                if (one != null) Object.DestroyImmediate(one);
            _made.Clear();
        }

        void Close()
        {
            _run?.Dispose();
            _run = null;
        }

        static LevelDefinition Level(string id) =>
            Resources.Load<GameCatalogue>(GameCatalogue.Path).levels.Single(level => level.id == "level." + id.Replace('_', '.'));

        RunScope Open(string id, IIntentSource intent = null)
        {
            Close();
            _run = RunComposer.Compose(new RunRequest { Level = Level(id), Intent = intent ?? new Still(), Log = new Quiet() });
            Assert.That(_run, Is.Not.Null, id + " composes");
            _run.Begin();
            return _run;
        }

        void Tick(int count = 1)
        {
            for (var index = 0; index < count; index++)
            {
                _run.Ticker.Step(Dt);
                Physics.Simulate(Dt);
            }
        }

        void Play()
        {
            for (var index = 0; index < 500 && _run.Phase != RunPhase.Active; index++) Tick();
            Assert.That(_run.Phase, Is.EqualTo(RunPhase.Active));
        }

        /// <summary>Puts the raft on a zone, as if it had got there.</summary>
        void PutOn(ContactZone zone)
        {
            var at = zone.GetComponentInChildren<Collider>().bounds.center;
            at.y = 0f;
            _run.Motor.Teleport(at);
        }

        [TestCase("greybox_01", 4, 69, 65, 15, 126)]
        [TestCase("greybox_02", 4, 78, 68, 18, 130)]
        [TestCase("greybox_03", 4, 93, 62, 20, 136)]
        [TestCase("demo_wheel", 2, 6, 11, 6, 35)]
        [TestCase("demo_swing", 2, 9, 11, 2, 35)]
        public void EveryLevelArrivedWhole(string id, int checkpoints, int hazards, int pickups, int movers, int waypoints)
        {
            var prefab = Resources.Load<LevelRoot>(Level(id).prefabPath);
            Assert.That(prefab.Problems(), Is.Empty);
            Assert.That(
                new[] { prefab.checkpoints.Count, prefab.hazards.Count, prefab.pickups.Count, prefab.movers.Count, prefab.waypoints.Count },
                Is.EqualTo(new[] { checkpoints, hazards, pickups, movers, waypoints }));
        }

        [TestCase("greybox_01")]
        [TestCase("greybox_02")]
        [TestCase("greybox_03")]
        [TestCase("demo_wheel")]
        [TestCase("demo_swing")]
        public void TheRiverHasItsSurroundings(string id)
        {
            var prefab = Resources.Load<LevelRoot>(Level(id).prefabPath);
            var pieces = prefab.GetComponentsInChildren<SceneryPiece>(true);
            Assert.That(pieces.Count(piece => piece.solid != null), Is.GreaterThan(5), "land and buildings");
            Assert.That(pieces.Sum(piece => piece.places.Length), Is.GreaterThan(100), "trees and plants");
            Assert.That(pieces.Where(piece => piece.places.Length > 0)
                .All(piece => piece.mesh != null && piece.material != null && piece.material.enableInstancing));
            Assert.That(prefab.GetComponentsInChildren<Collider>(true)
                .Where(collider => collider.GetComponentInParent<SceneryPiece>() != null), Is.Empty, "looks only");
        }

        [TestCase("greybox_01")]
        [TestCase("greybox_02")]
        [TestCase("greybox_03")]
        [TestCase("demo_wheel")]
        [TestCase("demo_swing")]
        public void TheBotFinishesTheLevel(string id)
        {
            var bot = new BotIntentSource();
            Open(id, bot);
            foreach (var ball in _run.Level.GetComponentsInChildren<SphereCollider>()) ball.radius -= Graze;
            var results = new List<RunResult>();
            _run.Bag.Add(_run.Events.RunFinished.Subscribe(results.Add));
            while (_run.Phase != RunPhase.Won && _run.Phase != RunPhase.Lost && _run.Ticker.Tick < TickLimit) Tick();
            Assert.That(_run.Phase, Is.EqualTo(RunPhase.Won),
                $"tick {_run.Ticker.Tick}, aiming for point {bot.Next}, raft at {_run.Motor.Position}, hits {_run.Referee.HitCount}");
            Tick(10);
            Assert.That(results.Count, Is.EqualTo(1), "one result");
            TestContext.WriteLine($"{id}: {results[0].Seconds:0.0} s, {results[0].HitCount} hits, {results[0].PickupCount} coins");
        }

        [Test]
        public void ACoinIsTakenOnce()
        {
            Open("greybox_01");
            Play();
            var coin = _run.Level.pickups[0];
            PutOn(coin);
            Tick(3);
            Assert.That(coin.gameObject.activeSelf, Is.False, "it has left the water");
            var taken = _run.Referee.PickupCount;
            Assert.That(taken, Is.EqualTo(_run.Level.pickups.Count(one => !one.gameObject.activeSelf)));
            PutOn(coin);
            Tick(3);
            Assert.That(_run.Referee.PickupCount, Is.EqualTo(taken), "and is not taken again");
        }

        [Test]
        public void AHazardCostsATryAndStartsARecovery()
        {
            Open("greybox_01");
            Play();
            var hazard = _run.Level.hazards.First(one => !one.definition.blasts && one.definition.energyDelta < 0f);
            PutOn(hazard);
            Tick(3);
            Assert.That(_run.Referee.HitCount, Is.EqualTo(1));
            Assert.That(_run.Phase, Is.EqualTo(RunPhase.Recovering));
        }

        [Test]
        public void LeavingTheWorldPutsTheRaftBackAtTheLastCheckpoint()
        {
            Open("greybox_01");
            Play();
            var marker = _run.Level.checkpoints[1];
            PutOn(marker);
            Tick(3);
            Assert.That(_run.Referee.CheckpointIndex, Is.EqualTo(marker.index));

            _run.Motor.Teleport(new Vector3(5000f, 0f, 0f));
            Tick(3);
            var back = _run.Motor.Position - marker.transform.position;
            back.y = 0f;
            Assert.That(back.magnitude, Is.LessThan(0.5f), "at the checkpoint");
            Assert.That(Vector3.Angle(_run.Motor.Forward, marker.transform.forward), Is.LessThan(1f), "facing down the course");
        }

        [Test]
        public void ReachingTheFinishWins()
        {
            Open("demo_swing");
            Play();
            PutOn(_run.Level.finish);
            Tick(3);
            Assert.That(_run.Phase, Is.EqualTo(RunPhase.Won));
        }

        [Test]
        public void MoversRepeatOnEveryAttempt()
        {
            Quaternion[] Poses()
            {
                Open("greybox_03");
                Tick(137);
                return _run.Level.movers.SelectMany(mover => mover.GetComponentsInChildren<Transform>())
                    .Select(part => part.rotation).ToArray();
            }

            var first = Poses();
            var second = Poses();
            Assert.That(second.Length, Is.EqualTo(first.Length));
            for (var index = 0; index < first.Length; index++)
                Assert.That(Quaternion.Angle(first[index], second[index]), Is.LessThan(0.01f));
        }

        [Test]
        public void DisposingARunLeavesNothingListening()
        {
            var run = Open("demo_wheel");
            var level = run.Level.gameObject;
            var raft = run.Motor.gameObject;
            Close();
            Assert.That(run.Events.SubscriberCount, Is.Zero);
            Assert.That(level.activeSelf || raft.activeSelf, Is.False);
        }

        [Test]
        public void ContactsAreKeptOncePerTickAndHazardsNeverCrowdedOut()
        {
            var contacts = new ContactResolver();
            contacts.Report(new ContactReport(ContactKind.Pickup, 1));
            contacts.Report(new ContactReport(ContactKind.Pickup, 1));
            Assert.That(contacts.Waiting.Count, Is.EqualTo(1));
            for (var id = 2; id <= ContactResolver.Capacity; id++) contacts.Report(new ContactReport(ContactKind.Pickup, id));
            contacts.Report(new ContactReport(ContactKind.Hazard, 99));
            Assert.That(contacts.Waiting.Count, Is.EqualTo(ContactResolver.Capacity));
            Assert.That(contacts.Waiting.Any(contact => contact.Kind == ContactKind.Hazard), Is.True);
        }

        [Test]
        public void ASpawnerReusesItsPoolAndForgetsWhatLeaves()
        {
            var actor = new GameObject("actor");
            _made.Add(actor);
            actor.AddComponent<HazardZone>();
            var node = new GameObject("spawner");
            _made.Add(node);
            var spawner = node.AddComponent<Spawner>();
            spawner.actor = actor;
            spawner.maxLive = 2;
            spawner.firstAfterSeconds = 1f;
            spawner.everySeconds = 1f;
            spawner.lifetimeSeconds = 10f;
            var lastId = 0;
            var known = new HashSet<ContactZone>();
            spawner.Construct(zone => { zone.EntityId = ++lastId; known.Add(zone); }, zone => known.Remove(zone), 7);
            var made = node.transform.childCount;

            for (var second = 1; second <= 4; second++) spawner.Tick(second);
            Assert.That(spawner.LiveCount, Is.EqualTo(2), "no more than the maximum");
            Assert.That(known.Count, Is.EqualTo(2));
            spawner.Tick(20f);
            spawner.ReturnAll();
            Assert.That(known, Is.Empty);
            Assert.That(node.transform.childCount, Is.EqualTo(made), "nothing made during play");
        }
    }
}
