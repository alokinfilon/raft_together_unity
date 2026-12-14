using UnityEngine;

namespace Game.Gameplay.Vehicle
{
    /// <summary>What a hit does: it comes back off what it struck, and a hard one along it turns
    /// the raft. Pure, so it is tested without a physics world.</summary>
    public static class RaftBounce
    {
        /// <summary>The share of the speed into a wall or a solid obstacle that comes back out.</summary>
        public const float Bounce = 0.6f;
        /// <summary>Slower hits than this, in metres a second, are only touches.</summary>
        public const float BounceSpeed = 1.5f;
        /// <summary>Hits at least this hard set the raft turning.</summary>
        public const float SpinSpeed = 3f;
        /// <summary>Radians a second of turn for each metre a second carried along what was hit.</summary>
        public const float SpinPerSpeed = 0.45f;
        public const float MinSpin = 1.2f;
        public const float MaxSpin = 3.5f;

        /// <summary>out faces from what was hit towards the raft. before is the velocity going into
        /// the physics step, velocity the one after it. Returns the velocity to leave with.
        /// Positive spin turns the back of the raft towards its right.</summary>
        public static Vector3 Resolve(Vector3 outward, Vector3 velocity, ref Vector3 before, ref float spin)
        {
            var into = -Vector3.Dot(before, outward);
            if (into < BounceSpeed) return velocity;
            if (into >= SpinSpeed)
            {
                // the side that touches is dragged back, which turns the raft
                var turn = -Vector3.Cross(outward, before + outward * into).y * SpinPerSpeed;
                var way = turn < 0f ? -1f : 1f;
                spin = way * Mathf.Clamp(Mathf.Abs(turn), MinSpin, MaxSpin);
            }
            before = velocity + outward * (into * Bounce - Vector3.Dot(velocity, outward)); // counted once
            return before;
        }
    }
}
