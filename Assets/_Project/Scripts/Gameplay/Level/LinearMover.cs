using UnityEngine;

namespace Game.Gameplay.Level
{
    /// <summary>Carries its children to and fro between where it is placed and that place plus
    /// travel.</summary>
    public sealed class LinearMover : RunMover
    {
        public Vector3 travel = new Vector3(8f, 0f, 0f);
        Vector3 _origin;

        public override void Construct()
        {
            _origin = transform.localPosition;
            PoseAt(0f);
        }

        public override void PoseAt(float runTime)
        {
            var turn = Mathf.Repeat(runTime / periodSeconds + phase, 1f);
            transform.localPosition = _origin + travel * (1f - Mathf.Abs(2f * turn - 1f));
        }

        public override float Speed() => periodSeconds > 0f ? 2f * travel.magnitude / periodSeconds : 0f;
    }
}
