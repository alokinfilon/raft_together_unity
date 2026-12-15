using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Game.Core.Ports;
using Game.Systems.Persistence;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>Reads profile.sav and profile.bak without touching them, and says whether each one
    /// would be accepted: its schema, when it was saved, its checksum, and a count of what is in it.
    /// It never writes, so looking cannot change a save.</summary>
    public static class SaveInspector
    {
        public static string Describe(string folder)
        {
            var text = new StringBuilder();
            foreach (var name in new[] { "profile.sav", "profile.bak", "profile.tmp" })
            {
                var path = Path.Combine(folder, name);
                text.Append(name).Append(": ");
                if (!File.Exists(path)) { text.AppendLine("not there"); continue; }
                text.AppendLine(Describe(File.ReadAllBytes(path)));
            }
            var quarantine = Path.Combine(folder, "quarantine");
            text.AppendLine("quarantine: " + (Directory.Exists(quarantine) ? Directory.GetFiles(quarantine).Length + " file(s)" : "none"));
            return text.ToString();
        }

        /// <summary>One file: what it is, and whether the game would take it.</summary>
        public static string Describe(byte[] bytes)
        {
            JObject outer;
            try { outer = JObject.Parse(Encoding.UTF8.GetString(bytes)); }
            catch (Exception) { return $"{bytes.Length} bytes, not readable as a save (damaged or cut short)"; }
            var version = (int?)outer["schemaVersion"];
            var saved = (string)outer["savedAtUtc"] ?? "unknown";
            var envelope = new JsonProfileSerializer().TryDecode(bytes);
            var line = new StringBuilder($"{bytes.Length} bytes, schema {(version.HasValue ? version.ToString() : "missing")}, saved {saved}, ");
            if (envelope == null) return line.Append("checksum does NOT match, or the fields are wrong: the game would not use it").ToString();
            line.Append("checksum ok");
            try
            {
                var payload = JObject.Parse((string)outer["payload"]);
                var levels = payload["levels"] as JObject;
                var done = 0;
                if (levels != null)
                    foreach (var one in levels.Properties())
                        if ((bool?)one.Value["completed"] == true) done++;
                var coins = (long?)payload["wallet"]?["coins"] ?? 0;
                var ids = (payload["appliedRunIds"] as JArray)?.Count ?? 0;
                line.Append($"; {done} of {(levels?.Count ?? 0)} recorded levels done, {coins} coins, {ids} run ids remembered");
            }
            catch (Exception) { line.Append("; the content could not be summarised"); }
            return line.ToString();
        }
    }

    public sealed class SaveInspectorWindow : EditorWindow
    {
        string _folder;
        string _report = "";
        Vector2 _scroll;

        [MenuItem("Raft/Save inspector")]
        static void Open() => GetWindow<SaveInspectorWindow>("Save inspector");

        void OnEnable() => _folder = Application.persistentDataPath;

        void OnGUI()
        {
            _folder = EditorGUILayout.TextField("Folder", _folder);
            if (GUILayout.Button("Read")) _report = SaveInspector.Describe(_folder);
            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            EditorGUILayout.TextArea(_report);
            EditorGUILayout.EndScrollView();
        }
    }
}
