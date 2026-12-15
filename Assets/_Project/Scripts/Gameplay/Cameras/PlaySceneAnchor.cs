using UnityEngine;

namespace Game.Gameplay.Cameras
{
    /// <summary>The one thing the application looks for in the play scene: where the camera is and
    /// where a level goes. The scene has exactly one.</summary>
    public sealed class PlaySceneAnchor : MonoBehaviour
    {
        [SerializeField] FollowCamera _follow;
        [SerializeField] Transform _levelSlot;

        public FollowCamera Follow => _follow;
        /// <summary>Empty, at the origin; a level is made as its child.</summary>
        public Transform LevelSlot => _levelSlot;
    }
}
