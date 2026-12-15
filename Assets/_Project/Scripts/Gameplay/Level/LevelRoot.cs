using System.Collections.Generic;
using Game.Gameplay.Contacts;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Level
{
    /// <summary>What a run may know about a level. Runtime code reads these lists and never
    /// searches. Only the level tools write them.</summary>
    public sealed class LevelRoot : MonoBehaviour
    {
        [SerializeField, FormerlySerializedAs("start")] Transform _start;
        [SerializeField, FormerlySerializedAs("finish")] FinishZone _finish;
        [SerializeField, FormerlySerializedAs("checkpoints")] List<CheckpointMarker> _checkpoints = new List<CheckpointMarker>();
        [SerializeField, FormerlySerializedAs("hazards")] List<HazardZone> _hazards = new List<HazardZone>();
        [SerializeField, FormerlySerializedAs("pickups")] List<PickupZone> _pickups = new List<PickupZone>();
        [SerializeField, FormerlySerializedAs("spawners")] List<Spawner> _spawners = new List<Spawner>();
        [SerializeField, FormerlySerializedAs("movers")] List<RunMover> _movers = new List<RunMover>();
        [SerializeField, FormerlySerializedAs("waypoints")] List<Transform> _waypoints = new List<Transform>();
        [SerializeField, FormerlySerializedAs("playBounds")] Bounds _playBounds = new Bounds(new Vector3(0f, 0f, 85f), new Vector3(40f, 4f, 230f));

        public Transform StartPoint => _start;
        public FinishZone Finish => _finish;
        /// <summary>In course order.</summary>
        public IReadOnlyList<CheckpointMarker> Checkpoints => _checkpoints;
        public IReadOnlyList<HazardZone> Hazards => _hazards;
        public IReadOnlyList<PickupZone> Pickups => _pickups;
        public IReadOnlyList<Spawner> Spawners => _spawners;
        public IReadOnlyList<RunMover> Movers => _movers;
        /// <summary>The middle of the course, for guidance.</summary>
        public IReadOnlyList<Transform> Waypoints => _waypoints;
        /// <summary>Outside this the raft has left the level, in the level's own coordinates.</summary>
        public Bounds PlayBounds => _playBounds;

        /// <summary>Empty when a run can use the level.</summary>
        public List<string> Problems()
        {
            var found = new List<string>();
            if (_start == null) found.Add("no start");
            if (_finish == null) found.Add("no finish");
            Holes(found, "checkpoints", _checkpoints);
            Holes(found, "hazards", _hazards);
            Holes(found, "pickups", _pickups);
            Holes(found, "spawners", _spawners);
            Holes(found, "movers", _movers);
            Holes(found, "waypoints", _waypoints);
            foreach (var hazard in _hazards)
                if (hazard != null && hazard.Definition == null) found.Add(hazard.name + " has no definition");
            foreach (var pickup in _pickups)
                if (pickup != null && pickup.Definition == null) found.Add(pickup.name + " has no definition");
            foreach (var spawner in _spawners)
                if (spawner != null && (spawner.Actor == null || spawner.MaxLive < 1
                    || spawner.EverySeconds <= 0f || spawner.LifetimeSeconds <= 0f))
                    found.Add(spawner.name + " needs a prefab, a maximum and times above zero");
            foreach (var mover in _movers)
                if (mover != null && mover.PeriodSeconds <= 0f) found.Add(mover.name + " needs a period above zero");
            return found;
        }

        static void Holes<T>(List<string> found, string name, List<T> list) where T : Object
        {
            foreach (var one in list)
            {
                if (one != null) continue;
                found.Add(name + " has a hole");
                return;
            }
        }
    }
}
