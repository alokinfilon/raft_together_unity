using System.Collections.Generic;
using Game.Gameplay.Vehicle;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Cameras
{
    /// <summary>What the camera is doing besides following.</summary>
    public enum ShotKind { None, Opening, Won, Lost }

    /// <summary>Sits behind the raft and follows it smoothly, with speed framing, a field of view that
    /// keeps its width on any screen shape, short opening and finishing shots, and impact shake.
    /// It reads the raft and never writes to it; the maths is in <see cref="CameraFraming"/>.</summary>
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
        [SerializeField] CameraRigSettings _rig = new CameraRigSettings();

        public bool IsBound => _target != null;
        public CameraRigSettings Rig => _rig ?? (_rig = new CameraRigSettings());
        /// <summary>The shot being played, if any.</summary>
        public ShotKind Shot => _shotLength > 0f ? _shot : ShotKind.None;
        /// <summary>The field of view the screen shape asks for, before the speed boost.</summary>
        public float FramedFov { get; private set; }
        /// <summary>True once any occluder has pulled the camera in this run.</summary>
        public bool WasPulledIn { get; private set; }

        Camera _camera;
        Transform _target;
        RaftMotor _motor;
        IReadOnlyList<Vector3> _course;
        float _yaw, _speedRatio, _lastAspect, _pull;
        Vector3 _focus, _lastTarget;
        readonly CameraShake _shake = new CameraShake();
        ShotKind _shot;
        float _shotTime, _shotLength;
        bool _calm;
        readonly RaycastHit[] _hit = new RaycastHit[1];

        Camera Lens => _camera != null ? _camera : _camera = GetComponent<Camera>();

        public void Bind(Transform target, IReadOnlyList<Vector3> course = null)
        {
            _target = target;
            _motor = target.GetComponent<RaftMotor>();
            _course = course;
            _yaw = target.eulerAngles.y;
            _focus = _lastTarget = target.position;
            _speedRatio = _pull = 0f;
            _shake.Clear();
            _shotLength = _shotTime = 0f;
            _shot = ShotKind.None;
            WasPulledIn = false;
            _lastAspect = 0f;
            Reframe();
            Lens.fieldOfView = FramedFov;
            Place();
        }

        public void Unbind()
        {
            _target = null;
            _motor = null;
            _course = null;
            _speedRatio = _pull = 0f;
            _shake.Clear();
            _shotLength = _shotTime = 0f;
            _shot = ShotKind.None;
            // when the whole scene closes, the camera can go before the run is disposed
            if (this != null) Lens.fieldOfView = _baseFov;
        }

        /// <summary>False under reduced motion: a hit then moves nothing on screen and the shots are
        /// plain blends without orbiting.</summary>
        public bool ShakeAllowed
        {
            get => _calm == false;
            set
            {
                _calm = !value;
                _shake.Factor = value ? 1f : Rig.ReducedShakeFactor;
            }
        }

        public void AddShake(float strength = 0.45f, float duration = 0.35f) => _shake.Add(strength, duration);

        /// <summary>Starts a shot that lasts <paramref name="seconds"/> of game time. A length of zero
        /// or less snaps: nothing is played. The shot never changes the run, only the view.</summary>
        public void Play(ShotKind kind, float seconds)
        {
            if (kind == ShotKind.None || !(seconds > 0.05f)) { _shotLength = _shotTime = 0f; _shot = ShotKind.None; return; }
            _shot = kind;
            _shotLength = _shotTime = seconds;
        }

        void LateUpdate() => Step(Time.deltaTime);

        public void Step(float delta)
        {
            if (_target == null) return;
            if (!Mathf.Approximately(Lens.aspect, _lastAspect)) Reframe();
            if (CameraFraming.IsTeleport(_lastTarget, _target.position, Rig.TeleportSnap))
            {
                _focus = _target.position;
                _yaw = _target.eulerAngles.y;
                _pull = 0f;
            }
            _lastTarget = _target.position;

            var weight = CameraFraming.Weight(_tightness, delta);
            var heading = _target.eulerAngles.y;
            if (CameraFraming.CourseYaw(_course, _target.position, out var courseYaw))
                heading = CameraFraming.Heading(heading, courseYaw, Rig.CourseShare);
            _yaw = Mathf.LerpAngle(_yaw, heading, weight);
            _focus = Vector3.Lerp(_focus, _target.position, weight);
            var wanted = _motor != null && _maxSpeedHint > 0f
                ? Mathf.Clamp01(_motor.Velocity.magnitude / _maxSpeedHint) : 0f;
            _speedRatio = Mathf.Lerp(_speedRatio, wanted, weight);
            Lens.fieldOfView = FramedFov + _fovBoost * _speedRatio;
            _shake.Step(delta);
            if (_shotLength > 0f)
            {
                _shotTime = Mathf.Max(0f, _shotTime - delta);
                if (_shotTime <= 0f && _shot != ShotKind.Won && _shot != ShotKind.Lost) _shotLength = 0f;
            }
            Place(delta);
        }

        void Reframe()
        {
            _lastAspect = Lens.aspect;
            FramedFov = CameraFraming.VerticalFov(_baseFov, _lastAspect, Rig.MinHorizontalFov, Rig.MaxVerticalFov);
        }

        void Place(float delta = 0f)
        {
            var progress = _shotLength > 0f ? 1f - _shotTime / _shotLength : 0f;
            var yaw = _yaw;
            var extraBack = 0f;
            var extraUp = 0f;
            switch (Shot)
            {
                case ShotKind.Opening:
                    var left = CameraFraming.Ease(1f - progress);
                    extraBack = Rig.IntroBack * left;
                    extraUp = Rig.IntroUp * left;
                    break;
                case ShotKind.Won:
                    var won = CameraFraming.Ease(progress);
                    extraBack = Rig.FinishPullBack * won;
                    if (!_calm) yaw += Rig.FinishOrbitDegrees * won;
                    break;
                case ShotKind.Lost:
                    extraUp = Rig.LostRise * CameraFraming.Ease(progress);
                    break;
            }
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var ahead = turn * Vector3.forward;
            var eye = _focus - ahead * (_distance + _speedPullback * _speedRatio + extraBack)
                + Vector3.up * (_height + extraUp);
            var aim = _focus + ahead * (_lookAhead + _lookAheadBoost * _speedRatio);
            var shake = _shake.Offset();
            if (shake != Vector2.zero)
            {
                var offset = turn * Vector3.right * shake.x + Vector3.up * shake.y;
                eye += offset;
                aim += offset * 0.5f;
            }
            eye = KeepRaftVisible(eye, delta);
            transform.SetPositionAndRotation(eye, Quaternion.LookRotation(aim - eye, Vector3.up));
        }

        /// <summary>The safety net: if something on an occluder layer is between the raft and the camera,
        /// the camera moves in toward the raft and up, then eases back. Nothing is faded.</summary>
        Vector3 KeepRaftVisible(Vector3 eye, float delta)
        {
            var mask = Rig.Occluders.value;
            if (mask == 0) return eye;
            var from = _focus + Vector3.up * 1f;
            var line = eye - from;
            var length = line.magnitude;
            var wanted = 0f;
            if (length > 0.01f && Physics.SphereCastNonAlloc(from, Rig.OcclusionRadius, line / length, _hit, length, mask,
                    QueryTriggerInteraction.Ignore) > 0)
            {
                wanted = Mathf.Max(0f, length - _hit[0].distance);
                WasPulledIn = true;
            }
            _pull = wanted > _pull ? wanted : Mathf.MoveTowards(_pull, wanted, Rig.OcclusionRelease * delta);
            if (_pull <= 0f) return eye;
            return eye - line / length * _pull + Vector3.up * (_pull * 0.3f);
        }
    }
}
