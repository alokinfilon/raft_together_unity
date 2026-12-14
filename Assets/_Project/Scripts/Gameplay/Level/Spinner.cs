using UnityEngine;

namespace Game.Gameplay.Level
{
    /// <summary>Turns what it holds round and round about its upright axis. Looks only.</summary>
    public sealed class Spinner : MonoBehaviour
    {
        /// <summary>Radians a second.</summary>
        public float speed = 3f;

        void Update() => transform.Rotate(0f, -speed * Mathf.Rad2Deg * Time.deltaTime, 0f, Space.Self);
    }
}
