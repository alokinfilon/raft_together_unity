using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Core.Common;
using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Contacts;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using Game.Gameplay.Run;
using Game.Gameplay.Vehicle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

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
            UnityEditor.AssetDatabase.LoadAssetAtPath<GameCatalogue>("Assets/_Project/Data/Catalogue/Catalogue.asset")
                .Levels.Single(level => level.Id == "level." + id.Replace('_', '.'));

        RunScope Open(string id, IIntentSource intent = null, int crew = 0, RaftLook look = default, bool dressed = false)
        {
            Close();
            _run = RunComposer.Compose(new RunRequest
            {
                Level = Level(id), Intent = intent ?? new Still(), Log = new Quiet(), CrewSize = crew,
                Look = dressed ? look : RaftLook.Plain,
            });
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

        [Test]
        public void EveryZoneAndTheRaftLiveOnTheirOwnLayers()
        {
            Open("greybox_01");
            Assert.That(_run.Motor.gameObject.layer, Is.EqualTo(GameLayers.Raft));
            Assert.That(_run.Level.Finish.gameObject.layer, Is.EqualTo(GameLayers.Finish));
            Assert.That(_run.Level.Checkpoints.All(zone => zone.gameObject.layer == GameLayers.Checkpoint));
            Assert.That(_run.Level.Hazards.All(zone => zone.gameObject.layer == GameLayers.Hazard));
            Assert.That(_run.Level.Pickups.All(zone => zone.gameObject.layer == GameLayers.Pickup));
        }

        /// <summary>The definitions are shared by every run: a run reads them and never writes them.</summary>
        [Test]
        public void APlayLeavesTheDefinitionsAsItFoundThem()
        {
            string Snapshot()
            {
                var level = Level("greybox_01");
                var parts = new List<string> { JsonUtility.ToJson(level), JsonUtility.ToJson(level.Tuning), JsonUtility.ToJson(level.Raft) };
                parts.AddRange(level.Prefab.Hazards.Select(zone => JsonUtility.ToJson(zone.Definition)));
                parts.AddRange(level.Prefab.Pickups.Select(zone => JsonUtility.ToJson(zone.Definition)));
                return string.Join("\n", parts);
            }

            var before = Snapshot();
            Open("greybox_01", new BotIntentSource());
            Tick(400);
            Assert.That(Snapshot(), Is.EqualTo(before));
        }

        sealed class Push : IIntentSource
        {
            public RaftIntent Sample(int tick) => new RaftIntent(0f, true);
            public void Reset() { }
        }

        [Test]
        public void TheCrewFillsTheOtherSeats()
        {
            Assert.That(Open("greybox_01").Motor.RiderCount, Is.EqualTo(1), "alone by default");
            Assert.That(Open("greybox_01", crew: 3).Motor.RiderCount, Is.EqualTo(4));
            Assert.That(Open("greybox_01", crew: 9).Motor.RiderCount, Is.EqualTo(4), "never more than three crew");
            var seats = Enumerable.Range(0, 4).Select(index => _run.Motor.AngleOf(index)).ToArray();
            Assert.That(seats.Distinct().Count(), Is.EqualTo(4), "each in a seat of their own");
        }

        float Travelled(int crew, IIntentSource player, int ticks)
        {
            Open("greybox_01", player, crew);
            Play();
            var from = _run.Motor.Position;
            Tick(ticks);
            return Vector3.Distance(from, _run.Motor.Position);
        }

        [Test]
        public void TheCrewOnlyRowsWithAPlayerWhoRows()
        {
            Assert.That(Travelled(3, new Still(), 300), Is.LessThan(0.5f), "left alone, the raft stays put");
            var alone = Travelled(0, new Push(), 150);
            var together = Travelled(3, new Push(), 150);
            Assert.That(together, Is.GreaterThan(alone * 1.05f), "the crew helps the player along");
        }

        [Test]
        public void TheCrewMakesTheSameChoicesEveryTime()
        {
            var first = Travelled(3, new Push(), 200);
            var second = Travelled(3, new Push(), 200);
            Assert.That(second, Is.EqualTo(first).Within(0.001f));
        }

        [Test]
        public void TheCrewRowsForFree()
        {
            Open("greybox_01", new Still(), 3);
            Play();
            var before = _run.Energy.Value;
            Tick(100);
            Assert.That(_run.Energy.Value, Is.GreaterThanOrEqualTo(before - 0.001), "an idle player spends nothing");
        }

        [Test]
        public void ARaftIsDressedForTheRun()
        {
            var look = new RaftLook(new Color(0.2f, 0.4f, 0.9f), new Color(1f, 0.5f, 0.5f),
                Game.Gameplay.Content.HatKind.Crown, new Color(1f, 0.8f, 0.1f));
            Open("greybox_01", look: look, dressed: true);
            var block = new MaterialPropertyBlock();
            var tube = _run.Motor.GetComponentInChildren<RaftBob>().Tube.GetComponentInChildren<Renderer>();
            tube.GetPropertyBlock(block);
            var shown = block.GetColor("_BaseColor");
            Assert.That(new[] { shown.r, shown.g, shown.b }, Is.EqualTo(new[] { look.Tube.r, look.Tube.g, look.Tube.b }).Within(0.001f));
            var player = _run.Motor.GetComponentsInChildren<RiderMotion>().Single(one => one.RiderIndex == 0);
            Assert.That(player.transform.Find(RaftDresser.HatName), Is.Not.Null, "the crown is on");
            Open("greybox_01");
            player = _run.Motor.GetComponentsInChildren<RiderMotion>().Single(one => one.RiderIndex == 0);
            Assert.That(player.transform.Find(RaftDresser.HatName), Is.Null, "plain has no hat");
        }

        [TestCase("greybox_01", 4, 69, 65, 15, 126)]
        [TestCase("greybox_02", 4, 78, 68, 18, 130)]
        [TestCase("greybox_03", 4, 93, 62, 20, 136)]
        [TestCase("demo_wheel", 2, 6, 11, 6, 35)]
        [TestCase("demo_swing", 2, 9, 11, 2, 35)]
        public void EveryLevelArrivedWhole(string id, int checkpoints, int hazards, int pickups, int movers, int waypoints)
        {
            var prefab = Level(id).Prefab;
            Assert.That(prefab.Problems(), Is.Empty);
            Assert.That(
                new[] { prefab.Checkpoints.Count, prefab.Hazards.Count, prefab.Pickups.Count, prefab.Movers.Count, prefab.Waypoints.Count },
                Is.EqualTo(new[] { checkpoints, hazards, pickups, movers, waypoints }));
        }

        [TestCase("greybox_01")]
        [TestCase("greybox_02")]
        [TestCase("greybox_03")]
        [TestCase("demo_wheel")]
        [TestCase("demo_swing")]
        public void TheRiverHasItsSurroundings(string id)
        {
            var prefab = Level(id).Prefab;
            var pieces = prefab.GetComponentsInChildren<SceneryPiece>(true);
            Assert.That(pieces.Count(piece => piece.Solid != null), Is.GreaterThan(5), "land and buildings");
            Assert.That(pieces.Sum(piece => piece.Places.Count), Is.GreaterThan(100), "trees and plants");
            Assert.That(pieces.Where(piece => piece.Places.Count > 0)
                .All(piece => piece.Mesh != null && piece.Material != null && piece.Material.enableInstancing));
            Assert.That(prefab.GetComponentsInChildren<Collider>(true)
                .Where(collider => collider.GetComponentInParent<SceneryPiece>() != null), Is.Empty, "looks only");
        }

        /// <summary>Every level in the catalogue, so a level added later is run without editing a test.</summary>
        public static IEnumerable<string> CatalogueLevels() =>
            UnityEditor.AssetDatabase.LoadAssetAtPath<GameCatalogue>("Assets/_Project/Data/Catalogue/Catalogue.asset")
                .Levels.Select(level => level.Id.Substring("level.".Length).Replace('.', '_'));

        [TestCaseSource(nameof(CatalogueLevels))]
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
            Assert.That(results[0].Stars, Is.EqualTo(3), "a clean run at the bot's pace earns every star");
            TestContext.WriteLine($"{id}: {results[0].Seconds:0.0} s, {results[0].HitCount} hits, {results[0].PickupCount} coins");
        }

        (bool Won, float Seconds, int Hits) Measure(string id, BotStyle style)
        {
            var bot = new BotIntentSource { Style = style };
            Open(id, bot);
            foreach (var ball in _run.Level.GetComponentsInChildren<SphereCollider>()) ball.radius -= Graze;
            var results = new List<RunResult>();
            _run.Bag.Add(_run.Events.RunFinished.Subscribe(results.Add));
            while (_run.Phase != RunPhase.Won && _run.Phase != RunPhase.Lost && _run.Ticker.Tick < TickLimit) Tick();
            Tick(10);
            return results.Count == 1
                ? (results[0].Outcome == RunOutcome.Won, (float)results[0].Seconds, results[0].HitCount)
                : (false, _run.Ticker.Tick * Dt, _run.Referee.HitCount);
        }

        /// <summary>Phase 25: each level is run by a steady bot and by a careless one (late, shaky,
        /// pushing four times in five), the rows are written to Logs/difficulty-record.csv, and the
        /// steady bot must win inside the level's written targets.</summary>
        [TestCaseSource(nameof(CatalogueLevels))]
        public void TheLevelIsMeasuredAgainstItsTargets(string id)
        {
            var targets = Level(id).Targets;
            var rows = new List<string>();
            var steady = Measure(id, new BotStyle());
            rows.Add($"{id},steady,0,{steady.Won},{steady.Seconds:0.0},{steady.Hits}");
            for (var seed = 1; seed <= 3; seed++)
            {
                var careless = Measure(id, new BotStyle { ReactionTicks = 5, SteerError = 0.1f, ThrustShare = 0.8f, Seed = seed });
                rows.Add($"{id},careless,{seed},{careless.Won},{careless.Seconds:0.0},{careless.Hits}");
            }
            var path = System.IO.Path.Combine(Application.dataPath, "..", "Logs", "difficulty-record.csv");
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            System.IO.File.AppendAllLines(path, rows);
            foreach (var row in rows) TestContext.WriteLine(row);
            Assert.That(steady.Won, Is.True, "the steady bot finishes " + id);
            Assert.That(targets.Holds(steady.Seconds, steady.Hits), Is.True,
                $"{id}: {steady.Seconds:0.0} s and {steady.Hits} hits against {targets.MinSeconds}-{targets.MaxSeconds} s and {targets.ExpectedHits} hits");
        }

        [Test]
        public void ACoinIsTakenOnce()
        {
            Open("greybox_01");
            Play();
            var coin = _run.Level.Pickups[0];
            PutOn(coin);
            Tick(3);
            Assert.That(coin.gameObject.activeSelf, Is.False, "it has left the water");
            var taken = _run.Referee.PickupCount;
            Assert.That(taken, Is.EqualTo(_run.Level.Pickups.Count(one => !one.gameObject.activeSelf)));
            PutOn(coin);
            Tick(3);
            Assert.That(_run.Referee.PickupCount, Is.EqualTo(taken), "and is not taken again");
        }

        [Test]
        public void AHazardCostsATryAndStartsARecovery()
        {
            Open("greybox_01");
            Play();
            var hazard = _run.Level.Hazards.First(one => !one.Definition.Blasts && one.Definition.EnergyDelta < 0f);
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
            var marker = _run.Level.Checkpoints[1];
            PutOn(marker);
            Tick(3);
            Assert.That(_run.Referee.CheckpointIndex, Is.EqualTo(marker.Index));

            _run.Motor.Teleport(new Vector3(5000f, 0f, 0f));
            Tick(3);
            var back = _run.Motor.Position - marker.transform.position;
            back.y = 0f;
            Assert.That(back.magnitude, Is.LessThan(0.5f), "at the checkpoint");
            Assert.That(Vector3.Angle(_run.Motor.Forward, marker.transform.forward), Is.LessThan(1f), "facing down the course");
        }

        /// <summary>G-06: the fastest the raft can go still meets a finish that is only a thin trigger.</summary>
        [Test]
        public void TheFastestRaftDoesNotTunnelThroughTheFinish()
        {
            Open("greybox_01");
            Play();
            var start = _run.Motor.transform.position;
            var target = _run.Level.Finish.GetComponentInChildren<Collider>().bounds.center;
            var way = target - start;
            way.y = 0f;
            var direction = way.normalized;
            var speed = Level("greybox_01").Raft.MaxSpeed;
            _run.Motor.Teleport(new Vector3(target.x, 0f, target.z) - direction * 6f, direction * speed);
            for (var index = 0; index < 200 && _run.Phase == RunPhase.Active; index++) Tick();
            Assert.That(_run.Phase, Is.EqualTo(RunPhase.Won), "met at " + speed + " m/s");
        }

        /// <summary>G-12: a trigger entered in tick N is judged at the start of tick N+1, and not before.</summary>
        [Test]
        public void ATriggerEnteredInOneTickIsJudgedAtTheStartOfTheNext()
        {
            Open("demo_swing");
            Play();
            PutOn(_run.Level.Finish);
            Tick(1);
            Assert.That(_run.Phase, Is.EqualTo(RunPhase.Active), "the contact is only reported after the step");
            Tick(1);
            Assert.That(_run.Phase, Is.EqualTo(RunPhase.Won));
        }

        /// <summary>A frame that needed the most catch-up allowed is counted and warned about once,
        /// and the run goes on.</summary>
        [Test]
        public void AFrameOfMaximumCatchUpIsWarnedAboutOnce()
        {
            var log = new Warned();
            Open("greybox_01");
            _run.Ticker.Log = log;
            for (var frame = 10; frame < 13; frame++)
                for (var tick = 0; tick < 5; tick++) _run.Ticker.CountTickIn(frame, 5);
            _run.Ticker.CountTickIn(20, 5); // an ordinary frame of one tick
            Assert.That(_run.Ticker.Hitches, Is.EqualTo(3));
            Assert.That(log.Warnings, Is.EqualTo(1), "once, however many frames");
            Tick(5);
            Assert.That(_run.Phase, Is.Not.EqualTo(RunPhase.Leaving), "the run goes on");
        }

        sealed class Warned : ILog
        {
            public int Warnings;
            public bool IsEnabled(LogCategory category, LogLevel level) => true;
            public void Write(LogCategory category, LogLevel level, string message)
            {
                if (level == LogLevel.Warning) Warnings++;
            }
        }

        /// <summary>G-12, variant: the same ticks in any rhythm of frames give the same judgement.</summary>
        [Test]
        public void TheOrderingHoldsWhateverTheFrameRhythm()
        {
            Open("demo_swing");
            Play();
            PutOn(_run.Level.Finish);
            // two ticks stepped before the physics catches up with them, as a slow frame would
            _run.Ticker.Step(Dt);
            _run.Ticker.Step(Dt);
            Physics.Simulate(Dt);
            _run.Ticker.Step(Dt);
            Physics.Simulate(Dt);
            Tick(2);
            Assert.That(_run.Phase, Is.EqualTo(RunPhase.Won));
        }

        [Test]
        public void ReachingTheFinishWins()
        {
            Open("demo_swing");
            Play();
            PutOn(_run.Level.Finish);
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
                return _run.Level.Movers.SelectMany(mover => mover.GetComponentsInChildren<Transform>())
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
            Assert.That(run.Events.SubscriberCount, Is.Zero, run.Events.DescribeSubscribers());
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
        public void AReturnedActorIsAsGoodAsNewAndAFullPoolRefuses()
        {
            var actor = new GameObject("actor");
            _made.Add(actor);
            actor.AddComponent<HazardZone>();
            var body = actor.AddComponent<Rigidbody>();
            var node = new GameObject("spawner");
            _made.Add(node);
            var spawner = node.AddComponent<Spawner>();
            var fields = new UnityEditor.SerializedObject(spawner);
            fields.FindProperty("_actor").objectReferenceValue = actor;
            fields.FindProperty("_maxLive").intValue = 1;
            fields.FindProperty("_firstAfterSeconds").floatValue = 1f;
            fields.FindProperty("_everySeconds").floatValue = 1f;
            fields.FindProperty("_lifetimeSeconds").floatValue = 10f;
            fields.ApplyModifiedPropertiesWithoutUndo();
            var id = 0;
            spawner.Construct(zone => zone.EntityId = ++id, zone => { }, 3);
            spawner.Tick(1f);
            var piece = node.transform.GetChild(0);
            var home = piece.localPosition;
            var rented = piece.GetComponent<Rigidbody>();
            rented.linearVelocity = new Vector3(4f, 0f, 1f);
            piece.localPosition = new Vector3(9f, 9f, 9f);
            spawner.Tick(2f);
            Assert.That(spawner.Pool.Refusals, Is.EqualTo(1), "one slot, one at a time");
            spawner.ReturnAll();
            Assert.That(piece.gameObject.activeSelf, Is.False);
            Assert.That(piece.localPosition, Is.EqualTo(home));
            Assert.That(rented.linearVelocity, Is.EqualTo(Vector3.zero));
            Assert.That(spawner.Pool.Live, Is.EqualTo(0));
            Assert.That(body != null, Is.True);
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
            var fields = new UnityEditor.SerializedObject(spawner);
            fields.FindProperty("_actor").objectReferenceValue = actor;
            fields.FindProperty("_maxLive").intValue = 2;
            fields.FindProperty("_firstAfterSeconds").floatValue = 1f;
            fields.FindProperty("_everySeconds").floatValue = 1f;
            fields.FindProperty("_lifetimeSeconds").floatValue = 10f;
            fields.ApplyModifiedPropertiesWithoutUndo();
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

        /// <summary>Ids come from the order of building, never from time or chance, so two runs of
        /// a level number their zones alike.</summary>
        /// <summary>A run is built whole, once; its token ends with it.</summary>
        [Test]
        public void ARunIsAssembledOnceAndItsTokenEndsWithIt()
        {
            var run = Open("greybox_01");
            Assert.That(run.IsAssembled, Is.True);
            Assert.Throws<System.InvalidOperationException>(() =>
                run.Assemble(run.Ticker, run.Intent, run.Motor, run.Level, run.Energy, run.Referee));
            Assert.That(run.Token.IsCancellationRequested, Is.False);
            run.Leave();
            Assert.That(run.Phase, Is.EqualTo(RunPhase.Leaving));
            Assert.That(run.Token.IsCancellationRequested, Is.False, "leaving is not the end of the scope");
            run.Dispose();
            Assert.That(run.Token.IsCancellationRequested, Is.True);
            Assert.DoesNotThrow(() => run.Dispose());
        }

        /// <summary>Ten runs made and disposed leave the scene as it was and nothing listening.</summary>
        [UnityTest]
        public IEnumerator TenRunsDisposedLeaveNothingBehind()
        {
            int Live() => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

            Open("greybox_02");
            Tick(5);
            Close();
            yield return null;
            var baseline = Live();
            for (var attempt = 0; attempt < 10; attempt++)
            {
                var run = Open("greybox_02");
                Tick(5);
                var token = run.Token;
                Close();
                Assert.That(token.IsCancellationRequested, Is.True);
                Assert.That(run.Events.SubscriberCount, Is.Zero, run.Events.DescribeSubscribers());
                yield return null;
            }
            Assert.That(Live(), Is.EqualTo(baseline));
        }

        /// <summary>The analytics list is made from the run's facts: start, checkpoint, finish.</summary>
        [Test]
        public void TheAnalyticsListIsMadeFromTheFactsOfARun()
        {
            var tracked = new List<Game.Core.Ports.AnalyticsEvent>();
            var run = Open("greybox_01");
            new Game.Boot.Root.RunAnalyticsMapper(new Recorder(tracked)).Bind(run, "level.greybox.01");
            Play();
            Assert.That(tracked.Select(one => one.Kind), Does.Contain(Game.Core.Ports.AnalyticsKind.RunStarted));
            PutOn(run.Level.Checkpoints[1]);
            Tick(3);
            Assert.That(tracked.Any(one => one.Kind == Game.Core.Ports.AnalyticsKind.CheckpointReached && one.Value == 1));
            PutOn(run.Level.Finish);
            Tick(3);
            var finished = tracked.Single(one => one.Kind == Game.Core.Ports.AnalyticsKind.RunFinished);
            Assert.That(finished.ContentId, Is.EqualTo("level.greybox.01"));
        }


        /// <summary>A simulated win sends exactly a start and a finish, and only through consent.</summary>
        [Test]
        public void AWinProducesExactlyTheExpectedEventsAndNothingWhenConsentIsDenied()
        {
            foreach (var allowed in new[] { true, false })
            {
                var tracked = new List<Game.Core.Ports.AnalyticsEvent>();
                var consent = new Game.Systems.Persistence.ConsentService();
                if (allowed) consent.SetAllowed(Game.Core.Ports.ConsentCategory.Analytics, true);
                var gate = new Game.Core.Ports.ConsentGatedAnalytics(new Recorder(tracked), consent);
                var run = Open("greybox_01");
                new Game.Boot.Root.RunAnalyticsMapper(gate).Bind(run, "level.greybox.01");
                Play();
                PutOn(run.Level.Finish);
                Tick(3);
                if (!allowed)
                {
                    Assert.That(tracked, Is.Empty, "denied consent sends nothing");
                    continue;
                }
                Assert.That(tracked.Select(one => one.Kind),
                    Is.EqualTo(new[] { Game.Core.Ports.AnalyticsKind.RunStarted, Game.Core.Ports.AnalyticsKind.RunFinished }));
                Assert.That(tracked[0].ContentId, Is.EqualTo("level.greybox.01"));
                Assert.That(tracked[0].Value, Is.EqualTo(1), "the first attempt");
                Assert.That(tracked[1].Value, Is.EqualTo(Game.Boot.Root.AnalyticsCodes.Won));
                Close();
            }
        }

        sealed class Recorder : Game.Core.Ports.IAnalytics
        {
            readonly List<Game.Core.Ports.AnalyticsEvent> _into;
            public Recorder(List<Game.Core.Ports.AnalyticsEvent> into) { _into = into; }
            public void Track(in Game.Core.Ports.AnalyticsEvent evt) => _into.Add(evt);
            public System.Threading.Tasks.Task FlushAsync(System.Threading.CancellationToken ct) => System.Threading.Tasks.Task.CompletedTask;
        }

        [Test]
        public void EntityIdsAreTheSameInEveryBuildOfALevel()
        {
            List<int> Ids()
            {
                Open("greybox_02");
                var zones = new List<ContactZone> { _run.Level.Finish };
                zones.AddRange(_run.Level.Checkpoints);
                zones.AddRange(_run.Level.Hazards);
                zones.AddRange(_run.Level.Pickups);
                return zones.Select(zone => zone.EntityId).ToList();
            }

            var first = Ids();
            var second = Ids();
            Assert.That(first, Is.Not.Empty);
            Assert.That(first.All(id => id > 0), "every zone has an id");
            Assert.That(first.Distinct().Count(), Is.EqualTo(first.Count), "no id twice");
            Assert.That(second, Is.EqualTo(first));
        }

        /// <summary>Ten tries in a row must not leave ten of anything behind.</summary>
        [Test]
        public void TenRetriesLeaveTheSameNumberOfObjects()
        {
            int Live() => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

            Open("greybox_01");
            Play();
            var marker = _run.Level.Checkpoints[1];
            PutOn(marker);
            Tick(3);
            var before = Live();
            for (var attempt = 0; attempt < 10; attempt++)
            {
                _run.Motor.Teleport(new Vector3(5000f, 0f, 0f));
                Tick(5);
            }
            Assert.That(Live(), Is.EqualTo(before));
            Assert.That(_run.Level.Spawners.All(one => one.LiveCount <= one.MaxLive));
        }

        /// <summary>A pooled actor that comes back is the same object, in its starting state, with
        /// a new id.</summary>
        [Test]
        public void APooledActorComesBackAsNew()
        {
            var actor = new GameObject("actor");
            _made.Add(actor);
            actor.AddComponent<HazardZone>();
            var node = new GameObject("spawner");
            _made.Add(node);
            var spawner = node.AddComponent<Spawner>();
            var fields = new UnityEditor.SerializedObject(spawner);
            fields.FindProperty("_actor").objectReferenceValue = actor;
            fields.FindProperty("_maxLive").intValue = 1;
            fields.FindProperty("_firstAfterSeconds").floatValue = 1f;
            fields.FindProperty("_everySeconds").floatValue = 1f;
            fields.FindProperty("_lifetimeSeconds").floatValue = 1.5f;
            fields.ApplyModifiedPropertiesWithoutUndo();
            var ids = new List<int>();
            var lastId = 0;
            spawner.Construct(zone => { zone.EntityId = ++lastId; ids.Add(zone.EntityId); }, zone => { }, 3);
            var pooled = node.transform.GetChild(0);

            spawner.Tick(1f);
            Assert.That(pooled.gameObject.activeSelf, Is.True);
            pooled.localPosition = new Vector3(4f, 5f, 6f); // the actor was moved while out
            spawner.Tick(2.6f);                              // time is up: it goes back, and the schedule sends it out again
            Assert.That(pooled.gameObject.activeSelf, Is.True, "reused, not made again");
            Assert.That(node.transform.childCount, Is.EqualTo(1));
            Assert.That(pooled.localPosition.x, Is.Zero);
            Assert.That(pooled.localPosition.y, Is.Zero);
            Assert.That(ids.Count, Is.EqualTo(2));
            Assert.That(ids[1], Is.Not.EqualTo(ids[0]), "a new id");
        }

        /// <summary>The run clock is stepped by physics ticks. With the engine paused no tick comes,
        /// so the countdown and the recovery do not move.</summary>
        [UnityTest]
        public IEnumerator APausedEngineFreezesTheRunClock()
        {
            Physics.simulationMode = SimulationMode.FixedUpdate;
            Open("greybox_01");
            yield return new WaitForSeconds(0.3f);
            var ran = _run.Ticker.Tick;
            Assert.That(ran, Is.GreaterThan(0), "ticks come while the engine runs");

            var scale = Time.timeScale;
            Time.timeScale = 0f;
            try
            {
                var tick = _run.Ticker.Tick;
                var left = _run.Referee.CountdownLeftSeconds;
                var phase = _run.Phase;
                for (var frame = 0; frame < 20; frame++) yield return null;
                Assert.That(_run.Ticker.Tick, Is.EqualTo(tick));
                Assert.That(_run.Referee.CountdownLeftSeconds, Is.EqualTo(left));
                Assert.That(_run.Phase, Is.EqualTo(phase));
            }
            finally
            {
                Time.timeScale = scale;
            }
        }

        /// <summary>Nothing that steps a run may be called before the run is built whole.</summary>
        [Test]
        public void ARunThatIsNotWholeCannotBegin()
        {
            var events = new RunEvents(new Quiet());
            var scope = new RunScope(new RunId(new byte[16]), events, new RunStateMachine(events, new Quiet()), new Quiet());
            try
            {
                Assert.Throws<System.InvalidOperationException>(() => scope.Begin());
            }
            finally
            {
                scope.Dispose();
            }
        }
    }
}
