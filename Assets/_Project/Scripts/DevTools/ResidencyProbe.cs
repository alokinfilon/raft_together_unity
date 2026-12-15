using System.Text;
using UnityEngine;

namespace Game.DevTools
{
    /// <summary>Lists what is loaded right now: how many textures, meshes and clips, and their estimated
    /// memory. Taken at the cold menu on a development build, it is compared with the editor's residency
    /// report; the differences are explained in docs/content/residency-notes.md.</summary>
    public static class ResidencyProbe
    {
        public static string Describe()
        {
            var text = new StringBuilder("Loaded now:\n");
            Add<Texture>(text, "textures");
            Add<Mesh>(text, "meshes");
            Add<AudioClip>(text, "audio clips");
            return text.ToString();
        }

        static void Add<T>(StringBuilder text, string name) where T : Object
        {
            var all = Resources.FindObjectsOfTypeAll<T>();
            long bytes = 0;
            foreach (var one in all) bytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(one);
            text.AppendLine($"  {name}: {all.Length}, {bytes / 1048576.0:0.0} MB");
        }
    }
}
