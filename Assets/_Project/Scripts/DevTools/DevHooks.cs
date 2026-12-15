using Game.Boot.Root;
using Game.Core.Ports;
using Game.Core.Profile;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.DevTools
{
    /// <summary>The one way the development tools get into the game. The game never refers to
    /// them, and a release build does not have this assembly at all. The root is handed the
    /// hooks before it composes itself, through its own instance, not through anything static.</summary>
    static class DevHooks
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= Attach;
            SceneManager.sceneLoaded += Attach;
        }

        static ISaveStore Wrap(DevAccess dev, ISaveStore real)
        {
            var fault = FaultingSaveStore.Take(dev.Folder);
            return fault.Length == 0 ? real : new FaultingSaveStore(real, fault, dev.Serializer);
        }

        // a scene's objects have woken but not started: the root composes itself in its Start
        static void Attach(Scene scene, LoadSceneMode mode)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var app = root.GetComponentInChildren<AppRoot>();
                if (app == null) continue;
                var dev = app.Dev;
                dev.Wrap<ISaveStore>(real => Wrap(dev, real));
                app.Dev.Composed = composed =>
                {
                    if (composed.GetComponent<DevPanel>() == null) composed.gameObject.AddComponent<DevPanel>();
                };
            }
        }
    }
}
