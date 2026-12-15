using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Level
{
    /// <summary>Turns what it holds round its upright axis, once every period.</summary>
    public sealed class TurnMover : RunMover
    {
        [SerializeField, FormerlySerializedAs("reach")] float _reach = 1f;
        [SerializeField, FormerlySerializedAs("turns")] Transform _turns;

        /// <summary>Metres from the axis to the tip of what turns.</summary>
        public float Reach => _reach;
        /// <summary>What turns, when part of the hazard stays still. Everything when empty.</summary>
        public Transform Turns => _turns;

        public override void PoseAt(float runTime)
        {
            var turned = Moving;
            var angles = turned.localEulerAngles;
            var degrees = -360f * Mathf.Repeat(runTime / PeriodSeconds + Phase, 1f);
            turned.localRotation = Quaternion.Euler(angles.x, degrees, angles.z);
        }

        public override float Speed() => PeriodSeconds > 0f ? Mathf.PI * 2f * _reach / PeriodSeconds : 0f;

        public override Transform Moving => _turns != null ? _turns : transform;
    }
}
