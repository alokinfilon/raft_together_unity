using Game.Gameplay.Cameras;
using UnityEngine;

namespace Game.DevTools
{
    /// <summary>Inspection camera for development builds: turns the follow camera off and moves the same
    /// camera in steps from buttons on the development panel. It reads no device, nothing from the run
    /// and changes nothing in it. Turning it off puts the follow camera back.</summary>
    public sealed class FreeCamera : MonoBehaviour
    {
        public const float Step = 5f;
        FollowCamera _follow;

        public static void Toggle(FollowCamera follow)
        {
            if (follow == null) return;
            var existing = follow.GetComponent<FreeCamera>();
            if (existing != null) { Destroy(existing); return; }
            follow.gameObject.AddComponent<FreeCamera>()._follow = follow;
        }

        /// <summary>One step of the camera in its own directions, if it is free; false otherwise.</summary>
        public static bool Nudge(FollowCamera follow, Vector3 local)
        {
            if (follow == null || follow.GetComponent<FreeCamera>() == null) return false;
            follow.transform.position += follow.transform.rotation * local * Step;
            return true;
        }

        void OnEnable()
        {
            if (_follow == null) _follow = GetComponent<FollowCamera>();
            if (_follow != null) _follow.enabled = false;
        }

        void OnDisable()
        {
            if (_follow != null) _follow.enabled = true;
        }
    }
}
