using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>What is checked before a build starts (document 36, steps 1 and 2 and the settings
    /// the script is the only writer of). Each check returns its problems.</summary>
    public static class BuildChecks
    {
        public static List<string> EditorVersion(string actual, AllowList allow) =>
            actual == allow.EditorVersion ? new List<string>()
                : new List<string> { $"the editor is {actual}, the pinned version is {allow.EditorVersion} (Tools/allowlists/build.txt)" };

        /// <summary>The development define is added by the script for one build and never kept in the settings.</summary>
        public static List<string> Defines(string symbols) =>
            (symbols ?? "").Split(';').Contains("GAME_DEV")
                ? new List<string> { "GAME_DEV is saved in the player settings; the build script adds it for the builds that want it" }
                : new List<string>();

        public static List<string> Sdk(int minSdk, AllowList allow) =>
            minSdk == allow.MinSdk ? new List<string>()
                : new List<string> { $"the minimum Android API is {minSdk}, the decided one is {allow.MinSdk}" };

        /// <summary>A distributed build's number must be higher than every number used before (the store refuses a repeat).
        /// The index is one number per line in Builds/archive/index.txt.</summary>
        public static List<string> BuildNumber(int number, string indexText)
        {
            var used = (indexText ?? "").Split('\n').Select(line => line.Trim())
                .Where(line => int.TryParse(line, out _)).Select(int.Parse).ToList();
            var highest = used.Count > 0 ? used.Max() : 0;
            return number > highest ? new List<string>()
                : new List<string> { $"build number {number} is not higher than the last used one ({highest})" };
        }

        /// <summary>Thresholds checked more than <paramref name="maxAgeDays"/> days ago, or never, are a warning that phase 35 must clear.</summary>
        public static List<string> StaleThresholds(AllowList allow, DateTime today, int maxAgeDays = 90)
        {
            if (!DateTime.TryParse(allow.Verified, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var when))
                return new List<string> { "the build thresholds have no verified date" };
            return (today - when).TotalDays > maxAgeDays
                ? new List<string> { $"the build thresholds were last verified on {allow.Verified} ({allow.VerifiedSource})" }
                : new List<string>();
        }

        /// <summary>Lines of "rule | reason | owner | signed by | expires". Unsigned or expired ones fail.</summary>
        public static List<string> Exceptions(string text, DateTime today)
        {
            var found = new List<string>();
            foreach (var line in (text ?? "").Split('\n').Select(one => one.Trim()).Where(one => one.Length > 0 && !one.StartsWith("#")))
            {
                var part = line.Split('|').Select(one => one.Trim()).ToArray();
                if (part.Length < 5 || part.Take(5).Any(one => one.Length == 0)) { found.Add("an exception lacks a rule, reason, owner, signature or expiry: " + line); continue; }
                if (!DateTime.TryParse(part[4], System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var expires) || expires < today.Date)
                    found.Add($"the exception for {part[0]} expired on {part[4]}");
            }
            return found;
        }

        /// <summary>A file Git LFS has not filled in is a few lines of text where a picture should be.</summary>
        public static List<string> LfsContent(string assetsFolder)
        {
            var problems = new List<string>();
            var marker = Encoding.ASCII.GetBytes("version https://git-lfs");
            foreach (var path in Directory.EnumerateFiles(assetsFolder, "*.*", SearchOption.AllDirectories)
                .Where(one => !one.EndsWith(".meta")))
            {
                var info = new FileInfo(path);
                if (info.Length > 1024 || info.Length < marker.Length) continue;
                var head = File.ReadAllBytes(path);
                if (head.Take(marker.Length).SequenceEqual(marker))
                    problems.Add($"{path.Substring(assetsFolder.Length).TrimStart('\\', '/')} is an LFS pointer: the content was not fetched");
            }
            return problems;
        }

        /// <summary>The checks that depend on the real editor and settings.</summary>
        public static List<string> Before(string variant, int buildNumber = 0)
        {
            var root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var allow = AllowList.Load(root);
            var problems = EditorVersion(Application.unityVersion, allow);
            problems.AddRange(Defines(PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android)));
            problems.AddRange(Sdk((int)PlayerSettings.Android.minSdkVersion, allow));
            problems.AddRange(Exceptions(File.ReadAllText(Path.Combine(AllowList.Folder(root), "exceptions.txt")), DateTime.Today));
            if (variant != "dev")
            {
                var index = Path.Combine(root, "Builds", "archive", "index.txt");
                if (buildNumber > 0) problems.AddRange(BuildNumber(buildNumber, File.Exists(index) ? File.ReadAllText(index) : ""));
            }
            if (variant != "dev")
            {
                problems.AddRange(LfsContent(Application.dataPath));
                problems.AddRange(ReleaseGate.CheckProject());
            }
            return problems;
        }
    }

    /// <summary>Keeps what a distributed build needs to be understood later: the file, its symbols,
    /// the size log, the test results, the inspection report and the exact package versions.</summary>
    public static class BuildArchive
    {
        /// <summary>Copies into <c>Builds/archive/&lt;buildNumber&gt;-&lt;variant&gt;</c>. A missing piece is named in the result, not skipped quietly.</summary>
        public static string Collect(string root, string variant, int buildNumber, string artifact, string symbols, IList<string> inspection, out List<string> missing)
        {
            var lost = new List<string>();
            missing = lost;
            var folder = Path.Combine(root, "Builds", "archive", $"{buildNumber}-{variant}");
            Directory.CreateDirectory(folder);
            void Copy(string from, string label)
            {
                if (string.IsNullOrEmpty(from) || !File.Exists(from)) { lost.Add(label); return; }
                File.Copy(from, Path.Combine(folder, Path.GetFileName(from)), true);
            }
            Copy(artifact, "the build");
            if (variant != "dev") Copy(symbols, "the symbols");
            Copy(Path.Combine(root, BuildSizes.Path), "the size log");
            Copy(Path.Combine(root, "Packages", "packages-lock.json"), "the package lock");
            Copy(Path.Combine(root, "Packages", "manifest.json"), "the package list");
            foreach (var results in new[] { "test-EditMode.xml", "test-PlayMode.xml" })
                if (File.Exists(Path.Combine(root, "Logs", results))) Copy(Path.Combine(root, "Logs", results), results);
            File.WriteAllText(Path.Combine(folder, "inspection.txt"),
                inspection.Count == 0 ? "Nothing found.\n" : string.Join("\n", inspection) + "\n");
            return folder;
        }

        /// <summary>Unity writes the symbols beside the build: the newest .symbols.zip in its folder.</summary>
        public static string FindSymbols(string buildFolder, DateTime since) =>
            !Directory.Exists(buildFolder) ? ""
                : Directory.GetFiles(buildFolder, "*.symbols.zip").Where(one => File.GetLastWriteTimeUtc(one) >= since)
                    .OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault() ?? "";
    }
}
