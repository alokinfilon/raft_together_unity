using UnityEngine;

namespace Game.Gameplay.Contacts
{
    /// <summary>The physics layers of the game and which of them may touch. The numbers are the
    /// ones named in the project's tag settings, which a test keeps in step.</summary>
    public static class GameLayers
    {
        public const int Default = 0;
        public const int Raft = 6, Hazard = 7, Pickup = 8, Checkpoint = 9, Finish = 10;
        public const int Count = 32;

        public static readonly string[] Names = { "Raft", "Hazard", "Pickup", "Checkpoint", "Finish" };

        /// <summary>The layer a zone lives on, by what it is.</summary>
        public static int Of(ContactZone zone)
        {
            switch (zone)
            {
                case HazardZone _: return Hazard;
                case PickupZone _: return Pickup;
                case CheckpointMarker _: return Checkpoint;
                case FinishZone _: return Finish;
                default: return Default;
            }
        }

        /// <summary>The object and everything under it.</summary>
        public static void Put(GameObject root, int layer)
        {
            root.layer = layer;
            foreach (Transform child in root.transform) Put(child.gameObject, layer);
        }

        /// <summary>Two layers may touch only if the rules below say so. Written once, at start,
        /// by the platform policy: the raft meets the level and every kind of zone; nothing else
        /// meets anything.</summary>
        public static bool MayTouch(int a, int b)
        {
            if (a > b) { var held = a; a = b; b = held; }
            if (a == Default && b == Raft) return true;
            if (a == Raft && b == Raft) return true;
            return a == Raft && (b == Hazard || b == Pickup || b == Checkpoint || b == Finish);
        }

        public static void Configure()
        {
            for (var a = 0; a < Count; a++)
                for (var b = a; b < Count; b++)
                    Physics.IgnoreLayerCollision(a, b, !MayTouch(a, b));
        }
    }
}
