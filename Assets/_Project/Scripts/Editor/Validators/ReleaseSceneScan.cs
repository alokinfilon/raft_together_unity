using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;

namespace Game.Editor.Validators
{
    /// <summary>Phase 32: no scene in the build and no prefab outside the tests refers to a script of the
    /// development tools or of the tests. A missing script in a release build is as bad as a leaked tool.</summary>
    public static class ReleaseSceneScan
    {
        static readonly string[] ForbiddenFolders = { "Assets/_Project/Scripts/DevTools", "Assets/_Project/Tests" };

        /// <summary>The ids of the scripts that must not be referred to.</summary>
        public static HashSet<string> ForbiddenGuids(string root = ".")
        {
            var guids = new HashSet<string>();
            foreach (var folder in ForbiddenFolders)
            {
                var path = Path.Combine(root, folder);
                if (!Directory.Exists(path)) continue;
                foreach (var meta in Directory.GetFiles(path, "*.cs.meta", SearchOption.AllDirectories))
                {
                    var match = Regex.Match(File.ReadAllText(meta), @"^guid: ([0-9a-f]{32})", RegexOptions.Multiline);
                    if (match.Success) guids.Add(match.Groups[1].Value);
                }
            }
            return guids;
        }

        /// <summary>One line for each file that names a forbidden script.</summary>
        public static List<string> Scan(IEnumerable<string> files, ISet<string> forbidden)
        {
            var found = new List<string>();
            foreach (var file in files)
            {
                if (!File.Exists(file)) continue;
                foreach (Match match in Regex.Matches(File.ReadAllText(file), @"guid: ([0-9a-f]{32})"))
                    if (forbidden.Contains(match.Groups[1].Value)) { found.Add(file.Replace('\\', '/') + " refers to a development or test script"); break; }
            }
            return found;
        }

        public static List<string> CheckProject()
        {
            var files = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToList();
            files.AddRange(Directory.GetFiles("Assets/_Project", "*.prefab", SearchOption.AllDirectories)
                .Where(path => !path.Replace('\\', '/').StartsWith("Assets/_Project/Tests")
                            && !path.Replace('\\', '/').StartsWith("Assets/_Project/Scripts/DevTools")));
            return Scan(files, ForbiddenGuids());
        }
    }
}
