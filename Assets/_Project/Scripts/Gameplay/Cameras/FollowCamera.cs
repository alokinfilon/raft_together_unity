using Game.Gameplay.Vehicle;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Cameras
{
    /// <summary>Sits behind the raft and follows it smoothly, with speed framing and impact shake.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class FollowCamera : MonoBehaviour
    {
        [SerializeField, FormerlySerializedAs("distance")] float _distance = 9f;
        [SerializeField, FormerlySerializedAs("height")] float _height = 6.1f;
        /// <summary>How far ahead of the raft it looks, so the way forward is visible.</summary>
        [SerializeField, FormerlySerializedAs("lookAhead")] float _lookAhead = 4f;
        /// <summary>Higher follows more tightly.</summary>
        [SerializeField, FormerlySerializedAs("tightness")] float _tightness = 5f;
        [SerializeField, FormerlySerializedAs("speedPullback")] float _speedPullback = 1.5f;
        [SerializeField, FormerlySerializedAs("lookAheadBoost")] float _lookAheadBoost = 1.5f;
        [SerializeField, FormerlySerializedAs("fovBoost")] float _fovBoost = 7f;
        [SerializeField, FormerlySerializedAs("maxSpeedHint")] float _maxSpeedHint = 12f;
        [SerializeField, FormerlySerializedAs("baseFov")] float _baseFov = 75f;

        public bool IsBound => _target != null;

        Camera _camera;
        Transform _target;
        RaftMotor _motor;
        float _yaw, _speedRatio;
        Vector3 _focus;
        float _shakeTime, _shakeDuration, _shakeStrength, _shakePhase;

        Camera Lens => _camera != null ? _camera : _camera = GetComponent<Camera>();

        public void Bind(Transform target)
        {
            _target = target;
            _motor = target.GetComponent<RaftMotor>();
            _yaw = target.eulerAngles.y;
            _focus = target.position;
            _speedRatio = _shakeTime = _shakeStrength = 0f;
            Lens.fieldOfView = _baseFov;
            Place();
        }

        public void Unbind()
        {
            _target = null;
            _motor = null;
            _speedRatio = _shakeTime = _shakeStrength = 0f;
            // when the whole scene closes, the camera can go before the run is disposed
            if (this != null) Lens.fieldOfView = _baseFov;
        }

        public void AddShake(float strength = 0.45f, float duration = 0.35f)
        {
            if (strength <= 0f || duration <= 0f) return;
            _shakeStrength = Mathf.Min(1f, Mathf.Max(_shakeStrength, strength));
            _shakeDuration = Mathf.Max(_shakeDuration, duration);
            _shakeTime = _shakeDuration;
        }

        void LateUpdate() => Step(Time.deltaTime);

        public void Step(float delta)
        {
            if (_target == null) return;
            var weight = 1f - Mathf.Exp(-_tightness * delta);
            _yaw = Mathf.LerpAngle(_yaw, _target.eulerAngles.y, weight);
            _focus = Vector3.Lerp(_focus, _target.position, weight);
            var wanted = _motor != null && _maxSpeedHint > 0f
                ? Mathf.Clamp01(_motor.Velocity.magnitude / _maxSpeedHint) : 0f;
            _speedRatio = Mathf.Lerp(_speedRatio, wanted, weight);
            Lens.fieldOfView = _baseFov + _fovBoost * _speedRatio;
            if (_shakeTime > 0f)
            {
                _shakeTime = Mathf.Max(0f, _shakeTime - delta);
                _shakePhase += delta * 42f;
                if (_shakeTime <= 0f) _shakeStrength = _shakeDuration = 0f;
            }
            Place();
        }

        void Place()
        {
            var turn = Quaternion.Euler(0f, _yaw, 0f);
            var ahead = turn * Vector3.forward;
            var eye = _focus - ahead * (_distance + _speedPullback * _speedRatio) + Vector3.up * _height;
            var aim = _focus + ahead * (_lookAhead + _lookAheadBoost * _speedRatio);
            if (_shakeTime > 0f && _shakeDuration > 0f)
            {
                var decay = _shakeTime / _shakeDuration;
                var amount = _shakeStrength * decay * decay;
                var offset = turn * Vector3.right * (Mathf.Sin(_shakePhase) * amount)
                    + Vector3.up * (Mathf.Cos(_shakePhase * 1.37f) * amount * 0.6f);
                eye += offset;
                aim += offset * 0.5f;
            }
            transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye, Vector3.up));
        }
    }
}
