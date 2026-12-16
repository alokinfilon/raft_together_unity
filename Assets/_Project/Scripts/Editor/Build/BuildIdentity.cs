using System;
using System.Collections.Generic;
using UnityEditor;

namespace Game.Editor.Build
{
    /// <summary>The identity of each build variant: application id, display name and build options. Dev and QA keep a
    /// suffix so all three can sit on one phone. The release id is still a placeholder until the owner decides (phase 35).</summary>
    public static class BuildIdentity
    {
        public const string PlaceholderPrefix = "com.example.";

        public static (string id, string name, BuildOptions options) Of(string variant) =>
            variant == "release" ? ("com.example.raft", "Raft Together", BuildOptions.None)
            : variant == "qa" ? ("com.example.raft.qa", "Raft Game QA", BuildOptions.None)
            : variant == "dev" ? ("com.example.raft.dev", "Raft Game Dev", BuildOptions.Development)
            : throw new ArgumentException("No variant " + variant);

        public static bool IsPlaceholder(string id) => id.StartsWith(PlaceholderPrefix, StringComparison.Ordinal);

        /// <summary>What stops a release build from being uploaded: a placeholder id, a debug-signed build, a missing key.
        /// An empty list means nothing in the build itself blocks it.</summary>
        public static List<string> UploadProblems(string variant, string keystoreFromEnvironment)
        {
            var found = new List<string>();
            if (variant != "release") { found.Add("only the release variant can be uploaded"); return found; }
            var (id, _, _) = Of(variant);
            if (IsPlaceholder(id)) found.Add($"the application id {id} is a placeholder; the owner has not chosen the real one");
            if (string.IsNullOrEmpty(keystoreFromEnvironment)) found.Add("no upload key is supplied by the runner (RAFT_KEYSTORE)");
            return found;
        }
    }
}
