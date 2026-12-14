using UnityEngine;

namespace Game.Gameplay.Level
{
    /// <summary>Swings what hangs from a pivot to and fro.</summary>
    public sealed class SwingMover : RunMover
    {
        /// <summary>What hangs: its origin is the pivot.</summary>
        public Transform swings;
        /// <summary>Degrees to each side of straight down.</summary>
        public float amplitude = 60f;
        /// <summary>Metres from the pivot to the far end.</summary>
        public float reach = 1f;

        /// <summary>The angle now, in degrees.</summary>
        public float AngleAt(float runTime) => amplitude * Mathf.Sin(Mathf.PI * 2f * (runTime / periodSeconds + phase));

        public override void PoseAt(float runTime)
        {
            // the other way round from Godot, whose forward is -Z
            swings.localRotation = Quaternion.Euler(-AngleAt(runTime), 0f, 0f);
        }

        public override float Speed() =>
            periodSeconds > 0f ? amplitude * Mathf.Deg2Rad * Mathf.PI * 2f * reach / periodSeconds : 0f;
    }
}
