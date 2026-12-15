using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Level
{
    /// <summary>Turns what it holds round and round about its upright axis. Looks only.</summary>
    public sealed class Spinner : MonoBehaviour
    {
        [SerializeField, FormerlySerializedAs("speed")] float _speed = 3f;

        /// <summary>Radians a second.</summary>
        public float Speed => _speed;

        void Update() => transform.Rotate(0f, -_speed * Mathf.Rad2Deg * Time.deltaTime, 0f, Space.Self);
    }
}
