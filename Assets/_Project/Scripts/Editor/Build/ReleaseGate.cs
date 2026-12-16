using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>What must be true of a release before anyone is asked to trust it (docs 31 to 34):
    /// no advertising, billing, analytics, networking or crash vendor that nobody approved, no
    /// permission nobody asked for, and nothing of the development tools. Each check returns the
    /// problems it found, so a test can drive it with made-up input and a build can stop on it.</summary>
    public static class ReleaseGate
    {
        /// <summary>Package names that mean a vendor or a network layer. Adding one needs the entry
        /// criteria of docs 30 to 33 recorded first, and this list changed with them.</summary>
        static readonly string[] BannedPackages =
        {
            "com.unity.ads", "com.unity.purchasing", "com.unity.analytics", "com.unity.services", "com.unity.mediation",
            "com.unity.netcode", "com.unity.transport", "com.unity.multiplayer", "com.google.", "com.applovin",
            "com.ironsource", "io.sentry", "com.firebase", "com.photon", "com.mirror",
        };

        /// <summary>Text that would appear inside a build that carries such a vendor.</summary>
        static readonly string[] BannedMarkers =
        {
            "com/google/android/gms/ads", "com.google.android.gms.ads", "com/android/billingclient", "com.android.billingclient",
            "com/unity3d/ads", "com.unity3d.ads", "com/google/firebase", "com.google.firebase", "com.applovin", "com.ironsource",
            "UnityEngine.Purchasing", "Unity.Netcode", "Unity.Networking.Transport", "io.sentry",
        };

        /// <summary>Text that would appear inside a build that carries the development tools.</summary>
        static readonly string[] DevMarkers = { "Game.DevTools", "DevPanel", "FaultingSaveStore", "FaultingRunHost" };

        static readonly string[] BannedPermissions =
        {
            "com.android.vending.BILLING", "com.google.android.gms.permission.AD_ID", "android.permission.ACCESS_FINE_LOCATION",
            "android.permission.ACCESS_COARSE_LOCATION", "android.permission.READ_CONTACTS", "android.permission.RECORD_AUDIO",
            "android.permission.CAMERA", "android.permission.READ_PHONE_STATE",
        };

        static readonly Regex PermissionName = new Regex(@"(?:android\.permission|com\.android\.vending|com\.google\.android\.gms\.permission)\.[A-Z_]+", RegexOptions.Compiled);

        // ---- packages ----

        /// <summary>The package list against the register: nothing banned, nothing unlisted, nothing listed that is gone.</summary>
        public static List<string> Packages(string manifestJson, string registerText)
        {
            var problems = new List<string>();
            var names = ((JObject)JObject.Parse(manifestJson)["dependencies"]).Properties().Select(one => one.Name).ToList();
            foreach (var name in names)
            {
                var banned = BannedPackages.FirstOrDefault(one => name.StartsWith(one, StringComparison.OrdinalIgnoreCase));
                if (banned != null) problems.Add($"package {name} is a vendor or network layer ({banned}); the entry criteria are not met");
                if (!name.StartsWith("com.unity.modules.") && !registerText.Contains(name))
                    problems.Add($"package {name} is not in docs/third-party-register.md");
            }
            foreach (Match match in Regex.Matches(registerText, @"^\|\s*(com\.[\w.\-]+)\s*\|", RegexOptions.Multiline))
                if (!names.Contains(match.Groups[1].Value))
                    problems.Add($"{match.Groups[1].Value} is in the register but not in the project");
            return problems;
        }

        // ---- the project ----

        /// <summary>Scenes and prefabs that refer to a development tool, plugins nobody listed, and a
        /// custom manifest that asks for something.</summary>
        public static List<string> Project(string assetsFolder, AllowList allow = null)
        {
            allow = allow ?? AllowList.Load(ProjectRoot(assetsFolder));
            var problems = new List<string>();
            var devScripts = Directory.GetFiles(Path.Combine(assetsFolder, "_Project", "Scripts", "DevTools"), "*.cs.meta");
            var guids = devScripts.Select(path => Regex.Match(File.ReadAllText(path), @"guid:\s*([0-9a-f]{32})").Groups[1].Value)
                .Where(one => one.Length == 32).ToList();
            foreach (var path in Directory.EnumerateFiles(assetsFolder, "*.*", SearchOption.AllDirectories)
                .Where(one => one.EndsWith(".unity") || one.EndsWith(".prefab") || one.EndsWith(".asset")))
            {
                var text = File.ReadAllText(path);
                var hit = guids.FirstOrDefault(guid => text.Contains(guid));
                if (hit != null) problems.Add($"{Relative(assetsFolder, path)} refers to a development tool");
            }

            var plugins = Path.Combine(assetsFolder, "Plugins");
            if (Directory.Exists(plugins))
            {
                foreach (var path in Directory.EnumerateFiles(plugins, "*.*", SearchOption.AllDirectories))
                {
                    var name = Path.GetFileName(path);
                    if (name.EndsWith(".meta")) continue;
                    var extension = Path.GetExtension(path);
                    var allowed = path.Replace('\\', '/').Contains("/RaftBackup.androidlib/");
                    if (!allowed && (extension == ".aar" || extension == ".jar" || extension == ".so" || extension == ".dll"))
                        problems.Add($"{Relative(assetsFolder, path)} is a plugin that is not in the register");
                    if (name == "AndroidManifest.xml" && Regex.IsMatch(File.ReadAllText(path), "usesCleartextTraffic\\s*=\\s*\"true\""))
                        problems.Add($"{Relative(assetsFolder, path)} allows clear-text traffic");
                    if (name == "AndroidManifest.xml")
                        foreach (var permission in PermissionsIn(File.ReadAllText(path)))
                            if (!allow.Permissions.Contains(permission)) problems.Add($"{Relative(assetsFolder, path)} asks for {permission}");
                }
            }
            return problems;
        }

        /// <summary>The player settings that would add a permission by themselves.</summary>
        public static List<string> Settings()
        {
            var problems = new List<string>();
            if (PlayerSettings.Android.forceInternetPermission) problems.Add("Internet access is forced on; the game needs none");
            return problems;
        }

        // ---- the built file ----

        /// <summary>The inspection of a finished .aab or .apk, and its report as text.</summary>
        public static List<string> Artifact(string path, AllowList allow = null, bool devTools = false)
        {
            allow = allow ?? AllowList.Load(ProjectRoot(Application.dataPath));
            using (var stream = File.OpenRead(path)) return Archive(stream, allow, new FileInfo(path).Length, devTools);
        }

        static readonly Regex ClassName = new Regex(@"\b(?:[a-z][a-z0-9_]*\.)+[A-Z][A-Za-z0-9_$]*", RegexOptions.Compiled);
        static readonly string[] NotComponents = { "android.permission.", "android.intent.", "android.hardware.", "android.software.", "com.android.vending." };
        static readonly Regex[] Secrets =
        {
            new Regex(@"-----BEGIN [A-Z ]*PRIVATE KEY-----", RegexOptions.Compiled),
            new Regex(@"AKIA[0-9A-Z]{16}", RegexOptions.Compiled),
            new Regex(@"[A-Za-z]:\\{1,2}Users\\{1,2}[A-Za-z0-9_.-]+", RegexOptions.Compiled),
            new Regex(@"(?i)(storepass|keypass|keystorePass|api[_-]?key|secret)\s*[=:]\s*\S{6,}", RegexOptions.Compiled),
        };

        /// <summary>An .aab or .apk is a zip. Names are checked, and the parts that name things
        /// (the manifest, the type metadata, the managed code) are searched for what must not be
        /// there: vendors, development tools, permissions, components nobody listed, a debuggable
        /// flag, a library for another processor, key material and private paths. Size is checked
        /// when it is known.</summary>
        public static List<string> Archive(Stream stream, AllowList allow = null, long sizeBytes = -1, bool devTools = false)
        {
            allow = allow ?? AllowList.Load(ProjectRoot(Application.dataPath));
            var problems = new List<string>();
            if (sizeBytes >= 0 && allow.MaxDownloadMb > 0 && sizeBytes > allow.MaxDownloadMb * 1024 * 1024)
                problems.Add($"the package is {sizeBytes / 1048576.0:0.0} MB, over the {allow.MaxDownloadMb} MB limit");
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, true))
            {
                foreach (var entry in zip.Entries)
                {
                    var name = entry.FullName;
                    var banned = BannedMarkers.FirstOrDefault(one => name.IndexOf(one, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (banned != null) problems.Add($"{name} belongs to {banned}");
                    var lower = name.ToLowerInvariant();
                    var folder = Regex.Match(lower, @"(?:^|/)lib/([^/]+)/");
                    if (folder.Success && !allow.Abis.Contains(folder.Groups[1].Value, StringComparer.OrdinalIgnoreCase))
                        problems.Add($"{name} is for {folder.Groups[1].Value}, which is not an allowed processor");
                    var isManifest = lower.EndsWith("androidmanifest.xml");
                    var named = lower.EndsWith("global-metadata.dat") || isManifest || lower.EndsWith(".dll") || lower.EndsWith(".dex");
                    var texty = lower.EndsWith(".xml") || lower.EndsWith(".json") || lower.EndsWith(".txt") || lower.EndsWith(".properties");
                    if (!named && !texty) continue;
                    if (entry.Length > 64L * 1024 * 1024) continue;
                    byte[] bytes;
                    using (var read = entry.Open())
                    using (var copy = new MemoryStream())
                    {
                        read.CopyTo(copy);
                        bytes = copy.ToArray();
                    }
                    var latin = Encoding.GetEncoding(28591).GetString(bytes);
                    foreach (var secret in Secrets)
                        if (secret.IsMatch(latin)) problems.Add($"{name} looks like it holds key material or a private path ({secret.Match(latin).Value.Substring(0, Math.Min(12, secret.Match(latin).Length))}…)");
                    if (!named) continue;
                    foreach (var marker in (devTools ? new string[0] : DevMarkers).Concat(BannedMarkers))
                        if (Contains(bytes, Encoding.UTF8.GetBytes(marker)) || Contains(bytes, Encoding.Unicode.GetBytes(marker)))
                            problems.Add($"{name} contains {marker}");
                    if (!isManifest) continue;
                    var texts = new[] { Encoding.UTF8.GetString(bytes), Encoding.Unicode.GetString(bytes) };
                    foreach (var permission in texts.SelectMany(PermissionsIn).Distinct())
                        if (!allow.Permissions.Contains(permission) || BannedPermissions.Contains(permission))
                            problems.Add($"{name} asks for {permission}");
                    foreach (var component in texts.SelectMany(text => ClassName.Matches(text).Cast<Match>()).Select(one => one.Value).Distinct())
                        if (!NotComponents.Any(component.StartsWith) && !allow.ComponentPrefixes.Any(component.StartsWith))
                            problems.Add($"{name} names {component}, which is not on the component list");
                    if (!devTools && texts.Any(text => text.Contains("debuggable"))) problems.Add($"{name} carries a debuggable flag");
                }
            }
            return problems;
        }

        static string ProjectRoot(string assetsFolder) => Path.GetFullPath(Path.Combine(assetsFolder, ".."));

        static IEnumerable<string> PermissionsIn(string text) =>
            PermissionName.Matches(text).Cast<Match>().Select(one => one.Value).Distinct();

        static bool Contains(byte[] haystack, byte[] needle)
        {
            if (needle.Length == 0 || haystack.Length < needle.Length) return false;
            var last = haystack.Length - needle.Length;
            for (var start = 0; start <= last; start++)
            {
                if (haystack[start] != needle[0]) continue;
                var at = 1;
                while (at < needle.Length && haystack[start + at] == needle[at]) at++;
                if (at == needle.Length) return true;
            }
            return false;
        }

        static string Relative(string root, string path) => path.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');

        // ---- running it ----

        public static List<string> CheckProject()
        {
            var root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var problems = Packages(File.ReadAllText(Path.Combine(root, "Packages", "manifest.json")),
                File.ReadAllText(Path.Combine(root, "docs", "third-party-register.md")));
            problems.AddRange(Project(Application.dataPath));
            problems.AddRange(Settings());
            problems.AddRange(Game.Editor.Validators.ReleaseSceneScan.CheckProject());
            return problems;
        }

        /// <summary>Batch entry: <c>-executeMethod Game.Editor.Build.ReleaseGate.InspectBatch -raftArtifact file [-raftDevTools]</c>.
        /// Prints one INSPECT line per finding and exits 1 when there is any.</summary>
        public static void InspectBatch()
        {
            var args = Environment.GetCommandLineArgs();
            var at = Array.IndexOf(args, "-raftArtifact");
            if (at < 0 || at + 1 >= args.Length) { Debug.LogError("INSPECT no -raftArtifact given"); EditorApplication.Exit(2); return; }
            var problems = Artifact(args[at + 1], null, Array.IndexOf(args, "-raftDevTools") >= 0);
            problems.AddRange(BuildChecks.StaleThresholds(AllowList.Load(ProjectRoot(Application.dataPath)), DateTime.Today).Select(one => "WARNING " + one));
            foreach (var one in problems) Debug.Log("INSPECT " + one);
            Debug.Log("INSPECT " + (problems.Count(one => !one.StartsWith("WARNING")) == 0 ? "PASS" : "FAIL"));
            EditorApplication.Exit(problems.Any(one => !one.StartsWith("WARNING")) ? 1 : 0);
        }

        [MenuItem("Raft/Check release gate")]
        static void Menu()
        {
            var problems = CheckProject();
            Debug.Log(problems.Count == 0 ? "Release gate: nothing found" : "Release gate:\n" + string.Join("\n", problems));
        }
    }
}
