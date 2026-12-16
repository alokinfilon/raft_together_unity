using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Game.Boot.Root;
using Game.Core.Ports;
using Game.Core.Profile;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Core.App;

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
            dev.PseudoText = File.Exists(Path.Combine(dev.Folder, DevPreferences.PseudoFile));
            var fault = FaultingSaveStore.Take(dev.Folder);
            if (fault == FaultingSaveStore.Truncated)
            {
                // a write that was cut short leaves half a file beside the real one; the real store must clear it
                File.WriteAllBytes(Path.Combine(dev.Folder, "profile.tmp"), new byte[] { 0x7b, 0x22, 0x76 });
                return real;
            }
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
                var faults = new DevFaults();
                dev.Wrap<ISaveStore>(real => Wrap(dev, real));
                dev.Wrap<IRunHost>(real => new FaultingRunHost(real, faults));
                dev.Wrap<IAnalytics>(real => new FaultingAnalytics(real, faults));
                dev.Wrap<ICrashReporter>(real => new FaultingCrashReporter(real, faults));
                string hang = null; // read once, when the first stage asks: the folder is settled by then
                dev.BeforeStage = (name, token) =>
                {
                    if (hang == null) hang = StageHang.Take(dev.Folder);
                    return name == hang ? Task.Delay(Timeout.Infinite, token) : Task.CompletedTask;
                };
                app.Dev.Composed = composed =>
                {
                    var panel = composed.GetComponent<DevPanel>();
                    if (panel == null) panel = composed.gameObject.AddComponent<DevPanel>();
                    panel.Faults = faults;
                    composed.Dev.PlayAnyLevel = true; // the dev panel may start any level
                    if (composed.GetComponent<PerfSupport>() == null) composed.gameObject.AddComponent<PerfSupport>().Begin(composed);
                };
            }
        }
    }
}
