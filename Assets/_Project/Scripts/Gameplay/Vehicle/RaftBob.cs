using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Vehicle
{
    /// <summary>Floats the raft's looks: it rides the swell, lifts its front when it gets going,
    /// rocks when it is shoved or stopped and dips under the rider. It moves no collider, so no
    /// rule or physics result can depend on it.</summary>
    public sealed class RaftBob : MonoBehaviour
    {
        /// <summary>Metres up and down on still water.</summary>
        [SerializeField, FormerlySerializedAs("height")] float _height = 0.09f;
        /// <summary>Degrees the swell tips it, each way.</summary>
        [SerializeField, FormerlySerializedAs("swellDegrees")] float _swellDegrees = 3f;
        /// <summary>Degrees it swings round and back as it drifts.</summary>
        [SerializeField, FormerlySerializedAs("driftDegrees")] float _driftDegrees = 4f;
        [SerializeField, FormerlySerializedAs("squash")] float _squash = 0.015f;
        [SerializeField, FormerlySerializedAs("speed")] float _speed = 1f;
        /// <summary>The speed at which the front is lifted all the way and the water is roughest.</summary>
        [SerializeField, FormerlySerializedAs("fullSpeed")] float _fullSpeed = 9f;
        [SerializeField, FormerlySerializedAs("speedDegrees")] float _speedDegrees = 4f;
        /// <summary>Degrees for each metre a second gained or lost in a second.</summary>
        [SerializeField, FormerlySerializedAs("shoveDegrees")] float _shoveDegrees = 0.45f;
        /// <summary>Degrees the rider's weight pulls their side down.</summary>
        [SerializeField, FormerlySerializedAs("riderDegrees")] float _riderDegrees = 2.5f;
        /// <summary>How quickly a tilt is taken up, and how soon the rocking dies away.</summary>
        [SerializeField, FormerlySerializedAs("stiffness")] float _stiffness = 28f;
        [SerializeField, FormerlySerializedAs("damping")] float _damping = 3.5f;
        /// <summary>Set by the raft builder; read by the raft's look.</summary>
        [SerializeField, FormerlySerializedAs("tube")] Transform _tube;

        const float MaxLeanDegrees = 8f;

        /// <summary>The tube, turned when a hit sets the raft spinning.</summary>
        public Transform Tube => _tube;

        /// <summary>Which way is raised and by how much, in radians: x to the right, y to the back.</summary>
        public Vector2 Lean { get; private set; }

        RaftMotor _motor;
        float _time;
        float _tubeAngle;
        Vector2 _leanSpeed;
        Vector2 _wasMoving;

        void Awake() => _motor = GetComponentInParent<RaftMotor>();

        void Update()
        {
            if (_motor == null || !_motor.IsConstructed)
            {
                Step(Time.deltaTime, Vector2.zero, 0f);
                return;
            }
            var local = _motor.transform.InverseTransformDirection(_motor.Velocity);
            Step(Time.deltaTime, new Vector2(local.x, -local.z), _motor.RiderAngle);
            // the _tube alone: riders are already carried round by the motor's rider angles
            if (_tube == null) return;
            _tubeAngle = Mathf.LerpAngle(_tubeAngle, -_motor.SpinAngle * Mathf.Rad2Deg, 1f - Mathf.Exp(-20f * Time.deltaTime));
            _tube.localRotation = Quaternion.Euler(0f, _tubeAngle, 0f);
        }

        /// <summary>One frame. moving is the raft's velocity across the water (x right, y back).</summary>
        public void Step(float delta, Vector2 moving, float riderAngle)
        {
            if (delta <= 0f) return;
            // a broken velocity must not stay in the spring for good
            if (!(float.IsFinite(moving.x) && float.IsFinite(moving.y))) moving = Vector2.zero;
            var rough = Mathf.Clamp01(moving.magnitude / _fullSpeed);
            // the water comes quicker under a moving raft
            _time += delta * _speed * (1f + rough);

            // the front rises with _speed and with a push, and the rider's side sits lower
            var gained = (moving - _wasMoving) / delta;
            _wasMoving = moving;
            var wanted = Vector2.ClampMagnitude(moving, _fullSpeed) / _fullSpeed * (_speedDegrees * Mathf.Deg2Rad);
            wanted += gained * (_shoveDegrees * Mathf.Deg2Rad);
            wanted -= new Vector2(Mathf.Sin(riderAngle), Mathf.Cos(riderAngle)) * (_riderDegrees * Mathf.Deg2Rad);
            wanted = Vector2.ClampMagnitude(wanted, MaxLeanDegrees * Mathf.Deg2Rad);
            // a spring, so it overshoots and settles; small steps keep it steady
            var lean = Lean;
            var left = Mathf.Min(delta, 0.1f);
            while (left > 0f)
            {
                var part = Mathf.Min(left, 1f / 120f);
                _leanSpeed += ((wanted - lean) * _stiffness - _leanSpeed * _damping) * part;
                lean += _leanSpeed * part;
                left -= part;
            }
            Lean = lean;

            // waves of unrelated lengths, so the rocking does not visibly repeat
            var heave = Mathf.Sin(_time * 2.1f) * 0.65f + Mathf.Sin(_time * 3.4f + 1.3f) * 0.35f;
            var swell = _swellDegrees * Mathf.Deg2Rad * (1f + rough * 0.6f);
            var pitch = (Mathf.Sin(_time * 1.7f + 0.7f) * 0.7f + Mathf.Sin(_time * 3.1f) * 0.3f) * swell;
            var roll = (Mathf.Sin(_time * 1.3f) * 0.7f + Mathf.Sin(_time * 2.6f + 2f) * 0.3f) * swell;
            transform.localPosition = new Vector3(0f, heave * _height * (1f + rough * 0.5f), 0f);
            var drift = Mathf.Sin(_time * 0.45f) * _driftDegrees;
            // Unity pitches and yaws the other way round from the axes the lean is measured on
            transform.localRotation = Quaternion.Euler(-(pitch - lean.y) * Mathf.Rad2Deg, -drift,
                (roll + lean.x) * Mathf.Rad2Deg);
            transform.localScale = new Vector3(1f + heave * _squash * 0.5f, 1f - heave * _squash, 1f + heave * _squash * 0.5f);
        }
    }
}
