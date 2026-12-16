using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Game.Editor.Build
{
    /// <summary>The text files in Tools/allowlists: what a build may contain and the decided build
    /// facts. They are files, not code, so a change is a visible, reviewed change.</summary>
    public sealed class AllowList
    {
        public string[] Permissions = new string[0];
        public string[] ComponentPrefixes = new string[0];
        public string[] Abis = new string[0];
        public string EditorVersion = "";
        public int MinSdk;
        public double MaxDownloadMb;
        /// <summary>When the thresholds in build.txt (API levels, size, packaging) were last checked against the current requirements, and where.</summary>
        public string Verified = "", VerifiedSource = "";

        public static string Folder(string projectRoot) => Path.Combine(projectRoot, "Tools", "allowlists");

        public static AllowList Load(string projectRoot)
        {
            var folder = Folder(projectRoot);
            var facts = Lines(Path.Combine(folder, "build.txt")).Select(line => line.Split(new[] { '=' }, 2))
                .Where(pair => pair.Length == 2).ToDictionary(pair => pair[0].Trim(), pair => pair[1].Trim());
            return new AllowList
            {
                Permissions = Lines(Path.Combine(folder, "permissions.txt")).ToArray(),
                ComponentPrefixes = Lines(Path.Combine(folder, "components.txt")).ToArray(),
                Abis = Lines(Path.Combine(folder, "abis.txt")).ToArray(),
                EditorVersion = facts.TryGetValue("editor", out var editor) ? editor : "",
                MinSdk = facts.TryGetValue("minSdk", out var sdk) ? int.Parse(sdk) : 0,
                Verified = facts.TryGetValue("verified", out var verified) ? verified : "",
                VerifiedSource = facts.TryGetValue("verifiedSource", out var source) ? source : "",
                MaxDownloadMb = facts.TryGetValue("maxDownloadMb", out var size) ? double.Parse(size, System.Globalization.CultureInfo.InvariantCulture) : 0,
            };
        }

        /// <summary>A missing file is an error, not an empty list: it would let everything through.</summary>
        static IEnumerable<string> Lines(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("The allow-list is missing", path);
            return File.ReadAllLines(path).Select(line => line.Trim()).Where(line => line.Length > 0 && !line.StartsWith("#"));
        }
    }
}
