#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Boot.Root
{
    /// <summary>Pressing Play with the play scene open still gives a game: the bootstrap scene is
    /// loaded beside it, once. Any other scene, and every test, is left as it is.</summary>
    static class PlayAnyScene
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Run()
        {
            var active = SceneManager.GetActiveScene();
            if (active.name != PlaySceneRules.SceneName) return;
            if (SceneManager.GetSceneByName("Bootstrap").isLoaded) return;
            SceneManager.LoadScene("Bootstrap", LoadSceneMode.Additive);
        }
    }
}
#endif
