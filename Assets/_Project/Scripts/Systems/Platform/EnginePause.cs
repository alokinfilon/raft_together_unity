using UnityEngine;

namespace Game.Systems.Platform
{
    /// <summary>The one place the engine is told to stand still: game time and the sound it makes.
    /// The pause service decides when; this only carries it out.</summary>
    public static class EnginePause
    {
        public static void Apply(bool paused)
        {
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = paused;
        }
    }
}
