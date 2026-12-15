using System;
using System.IO;

namespace Game.Editor.Build
{
    /// <summary>One line per build, so growth shows over time. The build job keeps the file.</summary>
    public static class BuildSizes
    {
        public const string Path = "Builds/size-log.csv";

        public static void Append(string variant, string version, ulong bytes)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            if (!File.Exists(Path)) File.WriteAllText(Path, "utc,variant,version,bytes\n");
            File.AppendAllText(Path, $"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ},{variant},{version},{bytes}\n");
        }
    }
}
