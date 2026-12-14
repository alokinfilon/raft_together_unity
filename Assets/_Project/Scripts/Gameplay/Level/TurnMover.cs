using UnityEngine;

namespace Game.Gameplay.Level
{
    /// <summary>Turns what it holds round its upright axis, once every period.</summary>
    public sealed class TurnMover : RunMover
    {
        /// <summary>Metres from the axis to the tip of what turns.</summary>
        public float reach = 1f;
        /// <summary>What turns, when part of the hazard stays still. Everything when empty.</summary>
        public Transform turns;

        public override void PoseAt(float runTime)
        {
            var turned = turns != null ? turns : transform;
            var angles = turned.localEulerAngles;
            var degrees = -360f * Mathf.Repeat(runTime / periodSeconds + phase, 1f);
            turned.localRotation = Quaternion.Euler(angles.x, degrees, angles.z);
        }

        public override float Speed() => periodSeconds > 0f ? Mathf.PI * 2f * reach / periodSeconds : 0f;
    }
}
