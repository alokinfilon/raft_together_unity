using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Level
{
    /// <summary>Swings what hangs from a pivot to and fro.</summary>
    public sealed class SwingMover : RunMover
    {
        [SerializeField, FormerlySerializedAs("swings")] Transform _swings;
        [SerializeField, FormerlySerializedAs("amplitude")] float _amplitude = 60f;
        [SerializeField, FormerlySerializedAs("reach")] float _reach = 1f;

        /// <summary>What hangs: its origin is the pivot.</summary>
        public Transform Swings => _swings;
        /// <summary>Degrees to each side of straight down.</summary>
        public float Amplitude => _amplitude;
        /// <summary>Metres from the pivot to the far end.</summary>
        public float Reach => _reach;

        /// <summary>The angle now, in degrees.</summary>
        public float AngleAt(float runTime) => _amplitude * Mathf.Sin(Mathf.PI * 2f * (runTime / PeriodSeconds + Phase));

        public override void PoseAt(float runTime)
        {
            // the other way round from Godot, whose forward is -Z
            _swings.localRotation = Quaternion.Euler(-AngleAt(runTime), 0f, 0f);
        }

        public override float Speed() =>
            PeriodSeconds > 0f ? _amplitude * Mathf.Deg2Rad * Mathf.PI * 2f * _reach / PeriodSeconds : 0f;

        public override Transform Moving => _swings;
    }
}
