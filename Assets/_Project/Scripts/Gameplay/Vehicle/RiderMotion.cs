using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Vehicle
{
    /// <summary>Draws a rider in the water round the outside of the swim tube, facing it, where the
    /// motor says it is. Looks only: no collider, nothing written to the raft. A rider the raft
    /// does not carry this run is not drawn.</summary>
    public sealed class RiderMotion : MonoBehaviour
    {
        /// <summary>Against the tube, hands resting on it. The water surface is height 0, so a
        /// negative height puts the lower half of the rider under it.</summary>
        [SerializeField, FormerlySerializedAs("ringRadius")] float _ringRadius = 2.05f;
        [SerializeField, FormerlySerializedAs("ringHeight")] float _ringHeight = -0.5f;
        [SerializeField, FormerlySerializedAs("followSpeed")] float _followSpeed = 20f;
        [SerializeField, FormerlySerializedAs("riderIndex")] int _riderIndex;

        /// <summary>Which seat: 0 is the player.</summary>
        public int RiderIndex => _riderIndex;
        public float RingRadius => _ringRadius;
        public float RingHeight => _ringHeight;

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
            var carried = _motor != null && _riderIndex < _motor.RiderCount;
            Show(carried || _motor == null);
            var wanted = carried ? _motor.AngleOf(_riderIndex) : 0f;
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
            var next = Mathf.LerpAngle(Angle * Mathf.Rad2Deg, wanted * Mathf.Rad2Deg, 1f - Mathf.Exp(-_followSpeed * delta));
            Angle = next * Mathf.Deg2Rad;
            transform.localPosition = new Vector3(_ringRadius * Mathf.Sin(Angle), _ringHeight, -_ringRadius * Mathf.Cos(Angle));
            transform.localRotation = Quaternion.Euler(0f, -next, 0f);
        }
    }
}
