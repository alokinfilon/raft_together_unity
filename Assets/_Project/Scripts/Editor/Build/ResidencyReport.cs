using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Game.Gameplay.Content;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>What the always-loaded scene pulls into memory, by folder. Everything the boot scene
    /// refers to, directly or through the catalogue, is resident for the whole session.</summary>
    public static class ResidencyReport
    {
        public sealed class Row
        {
            public string Folder;
            public int Files;
            public long Bytes;
        }

        [MenuItem("Raft/Report what the boot scene keeps loaded")]
        public static void Show() => Debug.Log(Text(Of(ProjectSetup.BootScene)));

        public static List<Row> Of(string scene)
        {
            var rows = new Dictionary<string, Row>();
            foreach (var path in AssetDatabase.GetDependencies(scene, true))
            {
                if (path.EndsWith(".cs") || path.StartsWith("Packages/")) continue;
                var parts = path.Split('/');
                // the top two folders under Assets/_Project, or the first folder otherwise
                var key = parts.Length > 3 && parts[1] == "_Project" ? parts[2] + "/" + parts[3] : parts[0];
                if (!rows.TryGetValue(key, out var row)) rows[key] = row = new Row { Folder = key };
                row.Files++;
                if (File.Exists(path)) row.Bytes += new FileInfo(path).Length;
            }
            return rows.Values.OrderByDescending(row => row.Bytes).ToList();
        }

        /// <summary>Texture memory the whole catalogue may hold at once, in megabytes. A starting value,
        /// to be set from measurement on the reference phone.</summary>
        public const long TextureBudgetMegabytes = 100;

        public sealed class LevelRow
        {
            public string LevelId;
            public long UniqueBytes, SharedBytes;
            public int UniqueAssets, SharedAssets;
        }

        /// <summary>Each level's assets, split into those only it uses (unique) and those another level or the
        /// boot scene also uses (shared). Sizes are the runtime estimate of the loaded asset.</summary>
        public static List<LevelRow> PerLevel(GameCatalogue catalogue, string scene, out long textureBytes)
        {
            var users = new Dictionary<string, int>();
            var byLevel = new Dictionary<string, HashSet<string>>();
            foreach (var level in catalogue.Levels)
            {
                if (level == null) continue;
                var set = new HashSet<string>();
                foreach (var path in AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(level), true))
                    if (!path.EndsWith(".cs") && !path.StartsWith("Packages/")) set.Add(path);
                byLevel[level.Id] = set;
                foreach (var path in set) users[path] = users.TryGetValue(path, out var count) ? count + 1 : 1;
            }
            var boot = new HashSet<string>(AssetDatabase.GetDependencies(scene, true));
            var rows = new List<LevelRow>();
            var counted = new HashSet<string>();
            textureBytes = 0;
            foreach (var pair in byLevel)
            {
                var row = new LevelRow { LevelId = pair.Key };
                foreach (var path in pair.Value)
                {
                    var size = SizeOf(path);
                    if (users[path] > 1 || boot.Contains(path)) { row.SharedAssets++; row.SharedBytes += size; }
                    else { row.UniqueAssets++; row.UniqueBytes += size; }
                    if (counted.Add(path) && AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(Texture2D)) textureBytes += size;
                }
                rows.Add(row);
            }
            return rows;
        }

        static long SizeOf(string path)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null) return 0;
            return asset is GameObject || asset is ScriptableObject ? 0 : UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(asset);
        }

        /// <summary>For batch mode: writes the per-level list to Logs/residency.txt and exits 1 when the
        /// texture total is over its budget.</summary>
        public static void WriteArtifact()
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);
            var rows = PerLevel(catalogue, ProjectSetup.BootScene, out var textures);
            var text = new StringBuilder(Text(Of(ProjectSetup.BootScene)));
            text.AppendLine("Per level (estimated runtime memory):");
            foreach (var row in rows)
                text.AppendLine($"  {row.LevelId}: unique {row.UniqueAssets} assets {row.UniqueBytes / 1024} KB, shared {row.SharedAssets} assets {row.SharedBytes / 1024} KB");
            text.AppendLine($"Textures of the catalogue: {textures / 1048576.0:0.0} MB of {TextureBudgetMegabytes} MB");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/residency.txt", text.ToString());
            Debug.Log(text.ToString());
            EditorApplication.Exit(textures > TextureBudgetMegabytes * 1048576L ? 1 : 0);
        }

        public static string Text(List<Row> rows)
        {
            var text = new StringBuilder("Kept loaded by the boot scene (bytes on disk, before import compression):\n");
            foreach (var row in rows) text.AppendLine($"  {row.Folder}: {row.Files} files, {row.Bytes / 1024} KB");
            text.AppendLine($"  total: {rows.Sum(row => row.Files)} files, {rows.Sum(row => row.Bytes) / 1024} KB");
            return text.ToString();
        }
    }
}
