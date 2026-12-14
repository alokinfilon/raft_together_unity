using System.Collections.Generic;
using Game.Gameplay.Contacts;
using UnityEngine;

namespace Game.Gameplay.Level
{
    /// <summary>What a run may know about a level. Runtime code reads these lists and never
    /// searches.</summary>
    public sealed class LevelRoot : MonoBehaviour
    {
        public Transform start;
        public FinishZone finish;
        /// <summary>In course order.</summary>
        public List<CheckpointMarker> checkpoints = new List<CheckpointMarker>();
        public List<HazardZone> hazards = new List<HazardZone>();
        public List<PickupZone> pickups = new List<PickupZone>();
        public List<Spawner> spawners = new List<Spawner>();
        public List<RunMover> movers = new List<RunMover>();
        /// <summary>The middle of the course, for guidance.</summary>
        public List<Transform> waypoints = new List<Transform>();
        /// <summary>Outside this the raft has left the level, in the level's own coordinates.</summary>
        public Bounds playBounds = new Bounds(new Vector3(0f, 0f, 85f), new Vector3(40f, 4f, 230f));

        /// <summary>Empty when a run can use the level.</summary>
        public List<string> Problems()
        {
            var found = new List<string>();
            if (start == null) found.Add("no start");
            if (finish == null) found.Add("no finish");
            Holes(found, "checkpoints", checkpoints);
            Holes(found, "hazards", hazards);
            Holes(found, "pickups", pickups);
            Holes(found, "spawners", spawners);
            Holes(found, "movers", movers);
            Holes(found, "waypoints", waypoints);
            foreach (var hazard in hazards)
                if (hazard != null && hazard.definition == null) found.Add(hazard.name + " has no definition");
            foreach (var pickup in pickups)
                if (pickup != null && pickup.definition == null) found.Add(pickup.name + " has no definition");
            foreach (var spawner in spawners)
                if (spawner != null && (spawner.actor == null || spawner.maxLive < 1
                    || spawner.everySeconds <= 0f || spawner.lifetimeSeconds <= 0f))
                    found.Add(spawner.name + " needs a prefab, a maximum and times above zero");
            foreach (var mover in movers)
                if (mover != null && mover.periodSeconds <= 0f) found.Add(mover.name + " needs a period above zero");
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
