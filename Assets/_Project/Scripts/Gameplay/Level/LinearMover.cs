using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Level
{
    /// <summary>Carries its children to and fro between where it is placed and that place plus
    /// travel.</summary>
    public sealed class LinearMover : RunMover
    {
        [SerializeField, FormerlySerializedAs("travel")] Vector3 _travel = new Vector3(8f, 0f, 0f);
        Vector3 _origin;

        public Vector3 Travel => _travel;

        public override void Construct()
        {
            _origin = transform.localPosition;
            PoseAt(0f);
        }

        public override void PoseAt(float runTime)
        {
            var turn = Mathf.Repeat(runTime / PeriodSeconds + Phase, 1f);
            transform.localPosition = _origin + _travel * (1f - Mathf.Abs(2f * turn - 1f));
        }

        public override float Speed() => PeriodSeconds > 0f ? 2f * _travel.magnitude / PeriodSeconds : 0f;

        public override Transform Moving => transform;
    }
}
