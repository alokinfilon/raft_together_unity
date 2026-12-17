using System;
using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Cameras;
using Game.Gameplay.Contacts;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using Game.Gameplay.Vehicle;
using Game.Gameplay.Vfx;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Gameplay.Run
{
    public sealed class RunRequest
    {
        public LevelDefinition Level;
        /// <summary>The materials of the effects of a run; empty in a test.</summary>
        public Material ParticleMaterial, RippleMaterial;
        public IIntentSource Intent;
        /// <summary>Share of each effect burst made; a weak phone asks for less.</summary>
        public float ParticleScale = 1f;
        /// <summary>Share of the instanced scenery models drawn (the quality tier); solid pieces are not thinned.</summary>
        public float DecorationDensity = 1f;
        /// <summary>Calmer presentation: no camera shake and thinner effects. Rules never read it.</summary>
        public bool ReduceMotion;
        /// <summary>How long the finishing shot may last; the result screen opens after this.</summary>
        public float FinishShotSeconds = 1.2f;
#if UNITY_EDITOR || GAME_DEV
        /// <summary>Development only: changes the rules of this run for trial tuning; never set in release.</summary>
        public Func<RunRules, RunRules> RulesAdjust;
#endif
        /// <summary>Crew mates riding with the player, 0 to 3.</summary>
        public int CrewSize;
        /// <summary>How the raft is dressed.</summary>
        public RaftLook Look = RaftLook.Plain;
        public FollowCamera Camera;
        /// <summary>Where the level is made, as a child; empty puts it in the active scene.</summary>
        public Transform LevelSlot;
        public ILog Log;
        /// <summary>Development builds: told of every publication of the run's events.</summary>
        public IEventObserver Observer;
        /// <summary>Told the result before anyone else.</summary>
        public Action<RunResult> OnFinished;
    }

    /// <summary>Builds one run. A failed compose leaves nothing behind.</summary>
    public static class RunComposer
    {
        /// <summary>How long a blown-up raft stays where it was: 0.8 s of ticks.</summary>
        public const int BlastHoldTicks = 40;

        /// <summary>Null, with the reason logged, when the run cannot be built.</summary>
        public static RunScope Compose(RunRequest request)
        {
            var log = request.Log;
            var definition = request.Level;
            var prefab = definition != null ? definition.Prefab : null;
            var missing = definition == null ? "no level definition"
                : request.Intent == null ? "no intent source"
                : definition.Tuning == null || definition.Raft == null || definition.Raft.Prefab == null ? "no tuning or raft"
                : null;
            if (missing == null)
            {
                var problems = prefab == null ? new List<string> { "no level prefab" } : prefab.Problems();
                problems.AddRange(definition.Tuning.ToRules().Problems());
                if (problems.Count > 0) missing = string.Join(", ", problems);
            }
            if (missing != null)
            {
                log.Failure(LogCategory.Run, "compose " + (definition != null ? definition.Id : "?"), missing);
                return null;
            }

            var events = new RunEvents(log);
            var machine = new RunStateMachine(events, log);
            if (request.Observer != null) events.Observe(request.Observer);
            var runId = new RunId(Guid.NewGuid().ToByteArray());
            var scope = new RunScope(runId, events, machine, log);
            try
            {
                return Build(request, scope, definition, prefab, events, machine, log);
            }
            catch
            {
                scope.Dispose(); // a failed compose leaves nothing behind
                throw;
            }
        }

        static RunScope Build(RunRequest request, RunScope scope, LevelDefinition definition, LevelRoot prefab,
            RunEvents events, RunStateMachine machine, ILog log)
        {
            // first, so that no one else reacts to a result before it is applied
            if (request.OnFinished != null) scope.Bag.Add(events.RunFinished.Subscribe(request.OnFinished));
            var rules = definition.Tuning.ToRules(definition.StarTargets());
#if UNITY_EDITOR || GAME_DEV
            if (request.RulesAdjust != null) rules = request.RulesAdjust(rules);
#endif
            var energy = new EnergyModel(rules);
            var referee = new RunReferee(rules, energy, machine, events, scope.RunId, definition.Id, log);

            // a new attempt starts with nothing held; so does the start of play
            var source = request.Intent;
            source.Reset();
            scope.Bag.Add(events.PhaseChanged.Subscribe(change =>
            {
                if (change.From == RunPhase.Countdown && change.To == RunPhase.Active) source.Reset();
            }));

            var level = request.LevelSlot != null ? Object.Instantiate(prefab, request.LevelSlot) : Object.Instantiate(prefab);
            scope.Own(() => Remove(level.gameObject));
            if (request.Camera != null)
                foreach (var piece in level.GetComponentsInChildren<SceneryPiece>(true)) piece.Watch(request.Camera.transform, request.DecorationDensity);
            scope.Register(level.Finish);
            foreach (var zone in level.Checkpoints) scope.Register(zone);
            foreach (var zone in level.Hazards) scope.Register(zone);
            foreach (var zone in level.Pickups) scope.Register(zone);
            // a pickup leaves only once the referee has granted it
            scope.Bag.Add(events.PickupCollected.Subscribe(info =>
            {
                if (scope.Entity(info.EntityId) is PickupZone pickup) pickup.Consume();
            }));

            var motor = Object.Instantiate(definition.Raft.Prefab);
            scope.Own(() => Remove(motor.gameObject));
            GameLayers.Put(motor.gameObject, GameLayers.Raft);
            var bounds = level.PlayBounds;
            bounds.center += level.transform.position;
            // the player in the first seat, each crew mate in one beside
            var crew = Mathf.Clamp(request.CrewSize, 0, 3);
            var seats = new float[1 + crew];
            for (var mate = 1; mate <= crew; mate++) seats[mate] = CrewIntentSource.SeatOf(mate);
            motor.Construct(definition.Raft, level.StartPoint.position, log, scope.Contacts, bounds, seats,
                level.StartPoint.eulerAngles.y);
            motor.CrewShare = definition.Raft.CrewShare;
            RaftDresser.Apply(motor, request.Look);
            // looks only: anything in the level that swims after the raft is told which raft it is
            foreach (var chaser in level.GetComponentsInChildren<SharkChaser>(true)) chaser.Bind(motor.transform);
            if (request.Camera != null)
            {
                var course = new List<Vector3>();
                foreach (var point in level.Waypoints) course.Add(point.position);
                request.Camera.Bind(motor.transform, course);
                scope.Own(request.Camera.Unbind);
            }

            var checkpoints = new List<Pose>();
            foreach (var marker in level.Checkpoints)
                checkpoints.Add(new Pose(marker.transform.position, marker.transform.rotation));
            foreach (var mover in level.Movers) mover.Construct();
            for (var index = 0; index < level.Spawners.Count; index++)
            {
                var spawner = level.Spawners[index];
                // the same choices on every attempt at a level
                spawner.Construct(scope.Register, scope.Release, Seed(definition.Id + "/" + index), log);
                scope.Own(spawner.ReturnAll);
            }
            if (source is BotIntentSource bot)
            {
                var path = new List<Vector3>();
                foreach (var point in level.Waypoints) path.Add(point.position);
                bot.Bind(path, motor);
                scope.Own(bot.Unbind);
            }

            var runRoot = new GameObject("RunRoot");
            scope.Own(() => Remove(runRoot));
            var ticker = runRoot.AddComponent<RunTicker>();
            var leader = new LeaderTap(source);
            var sources = new List<IIntentSource> { leader };
            for (var mate = 1; mate <= crew; mate++)
                sources.Add(new CrewIntentSource(leader, motor, mate, Seed(definition.Id + "/crew/" + mate)));
            ticker.Log = log;
            ticker.Construct(machine, referee, motor, scope.Contacts, sources, checkpoints,
                level.Movers, level.Spawners);
            ticker.Respawned = () =>
            {
                foreach (var spawner in level.Spawners)
                    if (spawner.ResetOnRespawn) spawner.ReturnAll();
            };
            scope.Assemble(ticker, source, motor, level, energy, referee);
            var vfx = runRoot.AddComponent<VfxDirector>();
            vfx.Construct(scope, request.Camera, request.ParticleMaterial, request.RippleMaterial);
            vfx.ParticleScale = request.ReduceMotion ? Mathf.Min(request.ParticleScale, 0.5f) : request.ParticleScale;
            if (request.Camera != null) request.Camera.ShakeAllowed = !request.ReduceMotion;
            if (request.Camera != null)
            {
                var follow = request.Camera;
                var opening = rules.CountdownSeconds;
                var finish = request.FinishShotSeconds;
                scope.Bag.Add(events.PhaseChanged.Subscribe(change =>
                {
                    if (change.To == RunPhase.Countdown) follow.Play(ShotKind.Opening, (float)opening);
                    else if (change.To == RunPhase.Won) follow.Play(ShotKind.Won, finish);
                    else if (change.To == RunPhase.Lost) follow.Play(ShotKind.Lost, finish);
                    else if (change.To == RunPhase.Active && follow.Shot == ShotKind.Opening) follow.Play(ShotKind.None, 0f);
                }));
            }
            scope.Effects = vfx;
            scope.View = request.Camera;
            return scope;
        }

        static int Seed(string text)
        {
            unchecked
            {
                var hash = (int)2166136261;
                foreach (var letter in text) hash = (hash ^ letter) * 16777619;
                return hash;
            }
        }

        /// <summary>Gone from the world at once, destroyed at the end of the frame.</summary>
        static void Remove(GameObject node)
        {
            if (node == null) return;
            node.SetActive(false);
            if (Application.isPlaying) Object.Destroy(node);
            else Object.DestroyImmediate(node);
        }
    }
}
