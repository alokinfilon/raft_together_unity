using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>Command line builds. See Tools/build.ps1. None may be published yet: all are signed
    /// with the debug key.</summary>
    public static class BuildScript
    {
        const string Stamp = ContentPaths.BuildStamp;

        public static void Android()
        {
            var variant = Argument("-raftVariant", "dev");
            var (id, name, options) = BuildIdentity.Of(variant);
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-raftUpload") >= 0)
            {
                var blocked = BuildIdentity.UploadProblems(variant, Environment.GetEnvironmentVariable("RAFT_KEYSTORE"));
                foreach (var problem in blocked) Debug.LogError("UPLOAD BLOCKED: " + problem);
                if (blocked.Count > 0) { EditorApplication.Exit(1); return; }
            }

            var target = NamedBuildTarget.Android;
            var idBefore = PlayerSettings.GetApplicationIdentifier(target);
            var nameBefore = PlayerSettings.productName;
            var versionBefore = PlayerSettings.bundleVersion;
            var codeBefore = PlayerSettings.Android.bundleVersionCode;
            var stampBefore = File.ReadAllText(Stamp);
            var bundleBefore = EditorUserBuildSettings.buildAppBundle;
            BuildResult result;
            // before anything is built: the pinned editor, saved defines, API level, and for qa and
            // release the vendor, plugin and tool checks and the LFS content
            var before = BuildChecks.Before(variant, int.Parse(Argument("-raftBuildNumber", "0")));
            foreach (var problem in before) Debug.LogError("BUILD CHECK: " + problem);
            if (before.Count > 0) { EditorApplication.Exit(1); return; }
            var started = DateTime.UtcNow;
            var symbolsBefore = EditorUserBuildSettings.androidCreateSymbols;
            var inspection = new System.Collections.Generic.List<string>();
            var output = "";
            try
            {
                // the store takes an App Bundle; the test builds stay APKs to install by hand
                EditorUserBuildSettings.buildAppBundle = variant == "release";
                // every build that leaves this machine can be read after a crash
                EditorUserBuildSettings.androidCreateSymbols = variant == "dev" ? AndroidCreateSymbols.Disabled : AndroidCreateSymbols.Public;
                PlayerSettings.SetApplicationIdentifier(target, id);
                PlayerSettings.productName = name;
                PlayerSettings.bundleVersion = Argument("-raftVersion", versionBefore);
                PlayerSettings.Android.bundleVersionCode = int.Parse(Argument("-raftBuildNumber", codeBefore.ToString()));
                File.WriteAllText(Stamp, Argument("-raftCommit", "none"));
                AssetDatabase.ImportAsset(Stamp);
                AssetDatabase.SaveAssets();
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ProjectSetup.BootScene, RaftSceneSetup.PlayScene },
                    locationPathName = $"Builds/raft-{variant}." + (variant == "release" ? "aab" : "apk"),
                    target = BuildTarget.Android,
                    options = options,
                    // the development tools exist only in a build that asks for them
                    extraScriptingDefines = variant == "release" ? new string[0] : new[] { "GAME_DEV" },
                });
                result = report.summary.result;
                if (result == BuildResult.Succeeded) BuildSizes.Append(variant, PlayerSettings.bundleVersion, report.summary.totalSize);
                output = report.summary.outputPath;
                if (result == BuildResult.Succeeded && variant != "dev")
                {
                    // the file itself, not what was meant to go into it; qa carries the tools on purpose
                    inspection.AddRange(ReleaseGate.Artifact(output, null, variant == "qa"));
                    foreach (var problem in inspection) Debug.LogError("RELEASE GATE: " + problem);
                    if (inspection.Count > 0) result = BuildResult.Failed;
                }
            }
            finally
            {
                File.WriteAllText(Stamp, stampBefore);
                EditorUserBuildSettings.buildAppBundle = bundleBefore;
                EditorUserBuildSettings.androidCreateSymbols = symbolsBefore;
                AssetDatabase.ImportAsset(Stamp);
                PlayerSettings.SetApplicationIdentifier(target, idBefore);
                PlayerSettings.productName = nameBefore;
                PlayerSettings.bundleVersion = versionBefore;
                PlayerSettings.Android.bundleVersionCode = codeBefore;
                AssetDatabase.SaveAssets();
            }
            if (result == BuildResult.Succeeded)
            {
                var root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                var symbols = BuildArchive.FindSymbols(Path.GetDirectoryName(Path.GetFullPath(output)), started);
                var folder = BuildArchive.Collect(root, variant, int.Parse(Argument("-raftBuildNumber", "0")), output, symbols, inspection, out var missing);
                foreach (var one in missing) Debug.LogError("BUILD ARCHIVE: missing " + one);
                if (missing.Count > 0) result = BuildResult.Failed;
                else
                {
                    Debug.Log("Archived in " + folder);
                    var number = int.Parse(Argument("-raftBuildNumber", "0"));
                    if (variant != "dev" && number > 0) File.AppendAllText(Path.Combine(root, "Builds", "archive", "index.txt"), number + "\n");
                }
            }
            Debug.Log("BUILD " + result);
            if (result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }

        static string Argument(string name, string otherwise)
        {
            var all = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(all, name);
            return at >= 0 && at + 1 < all.Length ? all[at + 1] : otherwise;
        }
    }
}
