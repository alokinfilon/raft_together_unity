using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Boot.Root
{
    /// <summary>The only thing in the first scene: it hands over to the next scene in the build,
    /// where the game is composed. It sets nothing of the platform; the platform policy owns that.</summary>
    public sealed class BootLoader : MonoBehaviour
    {
        void Start() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex + 1);
    }
}
