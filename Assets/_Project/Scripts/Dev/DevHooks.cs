using Game.Boot.Root;
using Game.Core.Ports;
using Game.Systems.Persistence;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Dev
{
    /// <summary>The one way the development tools get into the game. The game never refers to
    /// them, and a release build does not have this assembly at all.</summary>
    static class DevHooks
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            AppRoot.WrapStore = Wrap;
            SceneManager.sceneLoaded -= Attach;
            SceneManager.sceneLoaded += Attach;
        }

        static ISaveStore Wrap(ISaveStore real, string folder)
        {
            var fault = FaultingSaveStore.Take(folder);
            return fault.Length == 0 ? real : new FaultingSaveStore(real, fault, new JsonProfileSerializer());
        }

        static void Attach(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var app = root.GetComponentInChildren<AppRoot>();
                if (app != null && app.GetComponent<DevTools>() == null) app.gameObject.AddComponent<DevTools>();
            }
        }
    }
}
