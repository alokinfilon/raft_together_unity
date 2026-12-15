using UnityEngine;

namespace Game.Gameplay.Vehicle
{
    /// <summary>Draws a rider in the water round the outside of the swim tube, facing it, where the
    /// motor says it is. Looks only: no collider, nothing written to the raft. A rider the raft
    /// does not carry this run is not drawn.</summary>
    public sealed class RiderMotion : MonoBehaviour
    {
        /// <summary>Against the tube, hands resting on it. The water surface is height 0, so a
        /// negative height puts the lower half of the rider under it.</summary>
        public float ringRadius = 2.05f;
        public float ringHeight = -0.5f;
        public float followSpeed = 20f;
        public int riderIndex;

        /// <summary>The angle drawn, in radians: it trails the motor's a little, to smooth the ticks.</summary>
        public float Angle { get; private set; }

        RaftMotor _motor;
        bool _shown = true;

        void Awake()
        {
            _motor = GetComponentInParent<RaftMotor>();
        }

        void Update()
        {
            var carried = _motor != null && riderIndex < _motor.RiderCount;
            Show(carried || _motor == null);
            var wanted = carried ? _motor.AngleOf(riderIndex) : 0f;
            if (carried && !_seated)
            {
                // a rider joining the run starts at its seat, not sliding to it
                _seated = true;
                Step(10f, wanted);
                return;
            }
            Step(Time.deltaTime, wanted);
        }

        bool _seated;

        void Show(bool shown)
        {
            if (shown == _shown) return;
            _shown = shown;
            if (!shown) _seated = false;
            // the hat is made after Awake, so the list is read again
            foreach (var renderer in GetComponentsInChildren<Renderer>(true)) renderer.enabled = shown;
        }

        /// <summary>One frame: move towards where the rider is.</summary>
        public void Step(float delta, float wanted)
        {
            var next = Mathf.LerpAngle(Angle * Mathf.Rad2Deg, wanted * Mathf.Rad2Deg, 1f - Mathf.Exp(-followSpeed * delta));
            Angle = next * Mathf.Deg2Rad;
            transform.localPosition = new Vector3(ringRadius * Mathf.Sin(Angle), ringHeight, -ringRadius * Mathf.Cos(Angle));
            transform.localRotation = Quaternion.Euler(0f, -next, 0f);
        }
    }
}
