using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>What the asset folders must be: nothing loaded by name, no broken scripts, nothing
    /// shipped that is for development, nothing without a source and licence. Each rule takes what it
    /// checks, so a test can hand it something broken.</summary>
    public static class AssetChecks
    {
        public const string Root = "Assets/_Project";
        public const string DevOnly = Root + "/DevOnly";
        public const string LicenceRegister = "docs/asset-licence-register.md";
        public const string ThirdPartyRegister = "docs/third-party-register.md";
        static readonly string[] Extensions = { ".prefab", ".unity", ".asset", ".mat" };
        static readonly string[] Media = { ".png", ".jpg", ".jpeg", ".tga", ".psd", ".exr", ".obj", ".fbx", ".glb", ".wav", ".ogg", ".mp3" };

        [MenuItem("Raft/Check assets")]
        public static void Report()
        {
            var problems = All();
            foreach (var one in problems) Debug.LogError("ASSET " + one);
            Debug.Log($"Asset check: {problems.Count} problem(s)");
        }

        public static List<string> All()
        {
            var found = new List<string>();
            found.AddRange(MissingScripts(Root));
            found.AddRange(ResourcesFolders("Assets"));
            found.AddRange(UnregisteredFolders("Assets", File.ReadAllText(ThirdPartyRegister)));
            found.AddRange(DevOnlyReferences(Root));
            found.AddRange(ShellReferences(ProjectSetup.BootScene, new[] { Root + "/Art/Levels", Root + "/Data/Levels" }));
            found.AddRange(Unlicensed(Root + "/Art", File.ReadAllText(LicenceRegister)));
            return found;
        }

        static IEnumerable<string> Files(string folder, params string[] extensions) =>
            Directory.Exists(folder)
                ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
                    .Select(path => path.Replace('\\', '/'))
                    .Where(path => extensions.Any(path.EndsWith))
                : Enumerable.Empty<string>();

        /// <summary>A component whose script is gone is saved with an empty script reference. Hidden
        /// parts of an engine asset (hide flags 3, such as the test components inside a volume profile
        /// template) are not ours and are skipped.</summary>
        public static List<string> MissingScripts(string folder) =>
            Files(folder, Extensions)
                .Where(path => Regex.Split(File.ReadAllText(path), @"(?=^--- !u!)", RegexOptions.Multiline)
                    .Any(block => block.Contains("m_Script: {fileID: 0}") && !block.Contains("m_ObjectHideFlags: 3")))
                .Select(path => path + " has a component whose script is missing").ToList();

        /// <summary>Anything in a Resources folder is shipped and found by name, so none may exist.</summary>
        public static List<string> ResourcesFolders(string folder) =>
            Directory.Exists(folder)
                ? Directory.GetDirectories(folder, "Resources", SearchOption.AllDirectories)
                    .Select(path => path.Replace('\\', '/') + " is a Resources folder").ToList()
                : new List<string>();

        /// <summary>Every top-level folder of Assets is ours, or named in the third-party register.</summary>
        public static List<string> UnregisteredFolders(string assets, string register)
        {
            var own = new[] { "_Project", "Plugins" };
            return Directory.GetDirectories(assets)
                .Select(path => Path.GetFileName(path))
                .Where(name => !own.Contains(name) && !register.Contains(name))
                .Select(name => $"{assets}/{name} is not ours and not in the third-party register").ToList();
        }

        static IEnumerable<string> GuidsIn(string folder) =>
            Files(folder, Media.Concat(new[] { ".prefab", ".asset", ".mat", ".unity", ".shader" }).ToArray())
                .Select(path => path + ".meta").Where(File.Exists)
                .Select(meta => Regex.Match(File.ReadAllText(meta), @"^guid: (\w+)", RegexOptions.Multiline))
                .Where(match => match.Success).Select(match => match.Groups[1].Value);

        /// <summary>No shipped file points at something that exists only for development.</summary>
        public static List<string> DevOnlyReferences(string root)
        {
            var dev = new HashSet<string>(GuidsIn(DevOnly));
            if (dev.Count == 0) return new List<string>();
            return Files(root, Extensions)
                .Where(path => !path.StartsWith(DevOnly))
                .Where(path => dev.Any(File.ReadAllText(path).Contains))
                .Select(path => path + " refers to something in DevOnly").ToList();
        }

        /// <summary>The always-loaded scene names no level content directly: levels come by the catalogue.</summary>
        public static List<string> ShellReferences(string shellScene, string[] levelFolders)
        {
            var text = File.ReadAllText(shellScene);
            return levelFolders.SelectMany(GuidsIn).Distinct().Where(text.Contains)
                .Select(guid => shellScene + " refers to level content " + AssetDatabase.GUIDToAssetPath(guid)).ToList();
        }

        /// <summary>Every picture, model and sound is under a folder the licence register accounts for.</summary>
        public static List<string> Unlicensed(string artFolder, string register)
        {
            var listed = Regex.Matches(register, @"^\|\s*`([^`]+)`\s*\|", RegexOptions.Multiline)
                .Cast<Match>().Select(match => match.Groups[1].Value).ToList();
            return Files(artFolder, Media)
                .Where(path => !listed.Any(prefix => path.StartsWith(prefix)))
                .Select(path => path + " has no source and licence in " + LicenceRegister).ToList();
        }
    }
}
