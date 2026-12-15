using System.Threading.Tasks;
using Game.Core.Common;
using Game.Gameplay.Cameras;

namespace Game.Boot.Root
{
    /// <summary>The play scene, as seen by whoever builds a run in it. One request at a time: while
    /// one is under way another is answered <see cref="OpStatus.Unavailable"/>.</summary>
    public interface ISceneFlow
    {
        bool Busy { get; }
        /// <summary>Where the camera and the level go; null while the play scene is not loaded.</summary>
        PlaySceneAnchor Anchor { get; }
        /// <summary>Loads the play scene on top of the bootstrap scene and makes it the active one.
        /// Already loaded, it succeeds at once.</summary>
        Task<OpStatus> LoadRunAsync();
        /// <summary>A new run in the scene that is already loaded; a scene that is not loaded fails.</summary>
        Task<OpStatus> ReloadRunAsync();
        /// <summary>Takes the play scene away. Not loaded, it succeeds at once.</summary>
        Task<OpStatus> UnloadRunAsync();
    }
}
