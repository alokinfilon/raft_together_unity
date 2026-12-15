using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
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

        public static string Text(List<Row> rows)
        {
            var text = new StringBuilder("Kept loaded by the boot scene (bytes on disk, before import compression):\n");
            foreach (var row in rows) text.AppendLine($"  {row.Folder}: {row.Files} files, {row.Bytes / 1024} KB");
            text.AppendLine($"  total: {rows.Sum(row => row.Files)} files, {rows.Sum(row => row.Bytes) / 1024} KB");
            return text.ToString();
        }
    }
}
