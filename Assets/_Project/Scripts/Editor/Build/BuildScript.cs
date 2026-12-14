using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>Command line builds. See Tools/build.ps1.</summary>
    public static class BuildScript
    {
        public static void AndroidDev()
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.BootScene },
                locationPathName = "Builds/raft-dev.apk",
                target = BuildTarget.Android,
                options = BuildOptions.Development,
            });
            Debug.Log("BUILD " + report.summary.result);
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
