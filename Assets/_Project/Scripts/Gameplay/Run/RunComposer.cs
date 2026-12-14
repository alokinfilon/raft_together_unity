using System;
using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Cameras;
using Game.Gameplay.Contacts;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using Game.Gameplay.Vfx;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Gameplay.Run
{
    public sealed class RunRequest
    {
        public LevelDefinition Level;
        /// <summary>Left empty, the level named by the definition is loaded.</summary>
        public LevelRoot Prefab;
        public IIntentSource Intent;
        public FollowCamera Camera;
        public ILog Log;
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
            var prefab = request.Prefab;
            var missing = definition == null ? "no level definition"
                : request.Intent == null ? "no intent source"
                : definition.tuning == null || definition.raft == null || definition.raft.prefab == null ? "no tuning or raft"
                : null;
            if (missing == null)
            {
                if (prefab == null) prefab = Resources.Load<LevelRoot>(definition.prefabPath);
                var problems = prefab == null ? new List<string> { "no level prefab" } : prefab.Problems();
                problems.AddRange(definition.tuning.ToRules().Problems());
                if (problems.Count > 0) missing = string.Join(", ", problems);
            }
            if (missing != null)
            {
                log.Failure(LogCategory.Run, "compose " + (definition != null ? definition.id : "?"), missing);
                return null;
            }

            var events = new RunEvents(log);
            var machine = new RunStateMachine(events, log);
            var scope = new RunScope(events, machine, log);
            // first, so that no one else reacts to a result before it is applied
            if (request.OnFinished != null) scope.Bag.Add(events.RunFinished.Subscribe(request.OnFinished));
            var rules = definition.tuning.ToRules();
            scope.Energy = new EnergyModel(rules);
            scope.Referee = new RunReferee(rules, scope.Energy, machine, events,
                new RunId(Guid.NewGuid().ToByteArray()), definition.id, log);

            // a new attempt starts with nothing held; so does the start of play
            var source = request.Intent;
            source.Reset();
            scope.Intent = source;
            scope.Bag.Add(events.PhaseChanged.Subscribe(change =>
            {
                if (change.From == RunPhase.Countdown && change.To == RunPhase.Active) source.Reset();
            }));

            var level = Object.Instantiate(prefab);
            scope.Own(() => Remove(level.gameObject));
            scope.Level = level;
            scope.Register(level.finish);
            foreach (var zone in level.checkpoints) scope.Register(zone);
            foreach (var zone in level.hazards) scope.Register(zone);
            foreach (var zone in level.pickups) scope.Register(zone);
            // a pickup leaves only once the referee has granted it
            scope.Bag.Add(events.PickupCollected.Subscribe(info =>
            {
                if (scope.Entity(info.EntityId) is PickupZone pickup) pickup.Consume();
            }));

            var motor = Object.Instantiate(definition.raft.prefab);
            scope.Own(() => Remove(motor.gameObject));
            var bounds = level.playBounds;
            bounds.center += level.transform.position;
            motor.Construct(definition.raft, level.start.position, log, scope.Contacts, bounds, null,
                level.start.eulerAngles.y);
            scope.Motor = motor;
            if (request.Camera != null)
            {
                request.Camera.Bind(motor.transform);
                scope.Own(request.Camera.Unbind);
            }

            var checkpoints = new List<Pose>();
            foreach (var marker in level.checkpoints)
                checkpoints.Add(new Pose(marker.transform.position, marker.transform.rotation));
            foreach (var mover in level.movers) mover.Construct();
            for (var index = 0; index < level.spawners.Count; index++)
            {
                var spawner = level.spawners[index];
                // the same choices on every attempt at a level
                spawner.Construct(scope.Register, scope.Release, Seed(definition.id + "/" + index));
                scope.Own(spawner.ReturnAll);
            }
            if (source is BotIntentSource bot)
            {
                var path = new List<Vector3>();
                foreach (var point in level.waypoints) path.Add(point.position);
                bot.Bind(path, motor);
                scope.Own(bot.Unbind);
            }

            var runRoot = new GameObject("RunRoot");
            scope.Own(() => Remove(runRoot));
            var ticker = runRoot.AddComponent<RunTicker>();
            ticker.Construct(machine, scope.Referee, motor, scope.Contacts, new[] { source }, checkpoints,
                level.movers, level.spawners);
            ticker.Respawned = () =>
            {
                foreach (var spawner in level.spawners)
                    if (spawner.resetOnRespawn) spawner.ReturnAll();
            };
            scope.Ticker = ticker;
            var vfx = runRoot.AddComponent<VfxDirector>();
            vfx.Construct(scope, request.Camera);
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
