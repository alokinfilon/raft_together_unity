using System;
using UnityEngine;

namespace Game.Gameplay.Cameras
{
    /// <summary>The camera values that were not on the component before phase 21. All of them are
    /// starting guesses until played on a phone.</summary>
    [Serializable]
    public sealed class CameraRigSettings
    {
        [Tooltip("Least width the view keeps, in degrees; a narrow screen widens the height to keep it.")]
        public float MinHorizontalFov = 95f;
        [Tooltip("Widest the vertical field of view may grow.")]
        public float MaxVerticalFov = 100f;
        [Tooltip("A target that moves farther than this in one frame is snapped to, not followed.")]
        public float TeleportSnap = 15f;
        [Tooltip("How much of the course direction is mixed into the heading, 0 to 1.")]
        [Range(0f, 1f)] public float CourseShare = 0.4f;
        [Header("Shots")]
        public float IntroBack = 5f;
        public float IntroUp = 3f;
        public float FinishPullBack = 4f;
        public float FinishOrbitDegrees = 50f;
        public float LostRise = 2f;
        [Header("Shake")]
        [Tooltip("What is left of shake when the player asked for a calmer screen. 0 is none.")]
        [Range(0f, 1f)] public float ReducedShakeFactor = 0f;
        [Header("Occlusion")]
        [Tooltip("Layers that may stand between the raft and the camera. Empty turns the safety net off.")]
        public LayerMask Occluders;
        public float OcclusionRadius = 0.4f;
        public float OcclusionRelease = 4f;
    }
}
