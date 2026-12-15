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
            var (id, name, options) = variant == "release" ? ("com.example.raft", "Raft Together", BuildOptions.None)
                : variant == "qa" ? ("com.example.raft.qa", "Raft Game QA", BuildOptions.Development)
                : variant == "dev" ? ("com.example.raft.dev", "Raft Game Dev", BuildOptions.Development)
                : throw new ArgumentException("No variant " + variant);

            var target = NamedBuildTarget.Android;
            var idBefore = PlayerSettings.GetApplicationIdentifier(target);
            var nameBefore = PlayerSettings.productName;
            var versionBefore = PlayerSettings.bundleVersion;
            var codeBefore = PlayerSettings.Android.bundleVersionCode;
            var stampBefore = File.ReadAllText(Stamp);
            var bundleBefore = EditorUserBuildSettings.buildAppBundle;
            BuildResult result;
            if (variant == "release")
            {
                // before anything is built: a vendor, a plugin or a tool that is not meant to ship
                var before = ReleaseGate.CheckProject();
                foreach (var problem in before) Debug.LogError("RELEASE GATE: " + problem);
                if (before.Count > 0) { EditorApplication.Exit(1); return; }
            }
            try
            {
                // the store takes an App Bundle; the test builds stay APKs to install by hand
                EditorUserBuildSettings.buildAppBundle = variant == "release";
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
                if (result == BuildResult.Succeeded && variant == "release")
                {
                    // the file itself, not what was meant to go into it
                    var found = ReleaseGate.Artifact(report.summary.outputPath);
                    foreach (var problem in found) Debug.LogError("RELEASE GATE: " + problem);
                    if (found.Count > 0) result = BuildResult.Failed;
                }
            }
            finally
            {
                File.WriteAllText(Stamp, stampBefore);
                EditorUserBuildSettings.buildAppBundle = bundleBefore;
                AssetDatabase.ImportAsset(Stamp);
                PlayerSettings.SetApplicationIdentifier(target, idBefore);
                PlayerSettings.productName = nameBefore;
                PlayerSettings.bundleVersion = versionBefore;
                PlayerSettings.Android.bundleVersionCode = codeBefore;
                AssetDatabase.SaveAssets();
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
