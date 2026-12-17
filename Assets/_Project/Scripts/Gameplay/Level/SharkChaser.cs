using UnityEngine;

namespace Game.Gameplay.Level
{
    /// <summary>Makes the level's shark swim after the raft, always a little behind it, weaving from side to side.
    /// Looks only: it has no collider, moves no body and nothing in the rules reads it, so it cannot change a run.
    /// Where it wants to be depends on the raft's place alone, so a retry or a respawn puts it right again;
    /// the smoothing is only to keep its movement from looking jerky.</summary>
    public sealed class SharkChaser : MonoBehaviour
    {
        /// <summary>Metres behind the raft's middle when it is closest and when it has dropped back the most.</summary>
        [SerializeField] float _nearGap = 7f;
        [SerializeField] float _farGap = 12f;
        /// <summary>Metres it weaves to each side of the raft's line.</summary>
        [SerializeField] float _sway = 3.5f;
        /// <summary>How quickly it closes on where it wants to be, and how quickly it turns, a second.</summary>
        [SerializeField] float _follow = 2.5f;
        [SerializeField] float _turn = 4f;
        /// <summary>Metres it rises and falls on the swell.</summary>
        [SerializeField] float _bob = 0.06f;
        /// <summary>The raft's speed, in metres a second, at which it swims its fastest.</summary>
        [SerializeField] float _fullSpeed = 9f;
        [SerializeField] Animator _animator;

        /// <summary>A jump of the raft in one frame, in metres, that is a respawn and not a ride.</summary>
        const float RespawnJump = 8f;

        Transform _raft;
        Vector3 _wasRaft;
        float _waterY;
        float _speed;
        bool _placed;

        void Awake() => _waterY = transform.position.y;

        /// <summary>Starts it chasing; called when the raft is made.</summary>
        public void Bind(Transform raft)
        {
            _raft = raft;
            _placed = false;
        }

        /// <summary>Where the shark wants its middle to be for a raft at <paramref name="raft"/>, on the water's plane.</summary>
        public static Vector3 TargetFor(Vector3 raft, float nearGap, float farGap, float sway)
        {
            var gap = Mathf.Lerp(nearGap, farGap, 0.5f + 0.5f * Mathf.Sin(raft.z * 0.045f));
            var x = raft.x + sway * Mathf.Sin(raft.z * 0.11f + 1.3f);
            return new Vector3(x, 0f, raft.z - gap);
        }

        void Update()
        {
            var dt = Time.deltaTime;
            if (_raft == null || dt <= 0f) return;
            var raft = _raft.position;
            var target = TargetFor(raft, _nearGap, _farGap, _sway);
            if (_placed && (raft - _wasRaft).magnitude > RespawnJump) _placed = false;
            var lift = _bob * Mathf.Sin(Time.time * 1.2f);

            if (!_placed)
            {
                transform.position = new Vector3(target.x, _waterY + lift, target.z);
                transform.rotation = Quaternion.LookRotation(Vector3.forward);
                _speed = 0f;
                _placed = true;
            }
            else
            {
                _speed = Mathf.Lerp(_speed, (raft - _wasRaft).magnitude / dt, 1f - Mathf.Exp(-4f * dt));
                var before = transform.position;
                var next = Vector3.Lerp(before, target, 1f - Mathf.Exp(-_follow * dt));
                next.y = _waterY + lift;
                var heading = next - before;
                heading.y = 0f;
                transform.position = next;
                if (heading.sqrMagnitude > 1e-6f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(heading),
                        1f - Mathf.Exp(-_turn * dt));
            }
            _wasRaft = raft;
            if (_animator != null) _animator.speed = Mathf.Lerp(0.8f, 1.7f, Mathf.Clamp01(_speed / _fullSpeed));
        }
    }
}
