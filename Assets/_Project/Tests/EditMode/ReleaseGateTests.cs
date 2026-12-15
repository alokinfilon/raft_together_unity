using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Game.Core.Ports;
using Game.Editor.Build;
using Game.Systems.Persistence;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Docs 31 to 34: what a release may and may not contain, and the save inspector.</summary>
    public sealed class ReleaseGateTests
    {
        const string Register = "| Package | Version |\n|---|---|\n| com.unity.ugui | 2.0.0 |\n| com.unity.inputsystem | 1.0 |\n";

        static string Manifest(params string[] names) =>
            "{\"dependencies\":{" + string.Join(",", names.Select(name => $"\"{name}\":\"1.0.0\"")) + "}}";

        static MemoryStream Zip(params (string name, string content)[] files)
        {
            var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                foreach (var (name, content) in files)
                    using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) writer.Write(content);
            stream.Position = 0;
            return stream;
        }

        [Test]
        public void TheProjectAsItStandsPassesTheGate() => Assert.That(ReleaseGate.CheckProject(), Is.Empty);

        [Test]
        public void ThePackageListAndTheRegisterAgree() =>
            Assert.That(ReleaseGate.Packages(Manifest("com.unity.ugui", "com.unity.inputsystem", "com.unity.modules.physics"), Register), Is.Empty);

        [TestCase("com.unity.ads")]
        [TestCase("com.unity.purchasing")]
        [TestCase("com.unity.services.analytics")]
        [TestCase("com.unity.netcode.gameobjects")]
        [TestCase("com.google.firebase.analytics")]
        public void AVendorOrNetworkPackageIsStopped(string name)
        {
            var problems = ReleaseGate.Packages(Manifest("com.unity.ugui", "com.unity.inputsystem", name), Register + $"| {name} | 1 |\n");
            Assert.That(problems.Any(one => one.Contains(name) && one.Contains("entry criteria")), string.Join("\n", problems));
        }

        [Test]
        public void ADifferenceBetweenTheListAndTheRegisterIsFoundBothWays()
        {
            var problems = ReleaseGate.Packages(Manifest("com.unity.ugui", "com.unity.other"), Register);
            Assert.That(problems.Any(one => one.Contains("com.unity.other") && one.Contains("not in docs")));
            Assert.That(problems.Any(one => one.Contains("com.unity.inputsystem") && one.Contains("not in the project")));
        }

        [Test]
        public void ACleanBuildPasses()
        {
            using (var build = Zip(("base/manifest/AndroidManifest.xml", "<manifest package=\"x\"/>"),
                ("assets/bin/Data/Managed/Metadata/global-metadata.dat", "Game.Core Game.Boot RunReferee"), ("lib/arm64-v8a/libil2cpp.so", "x")))
                Assert.That(ReleaseGate.Archive(build), Is.Empty);
        }

        [Test]
        public void ADevelopmentToolInABuildIsFound()
        {
            using (var build = Zip(("assets/bin/Data/Managed/Metadata/global-metadata.dat", "...Game.DevTools.DevPanel...")))
                Assert.That(ReleaseGate.Archive(build).Any(one => one.Contains("Game.DevTools")));
        }

        [Test]
        public void AnAdOrBillingLibraryInABuildIsFoundByNameOrByContent()
        {
            using (var named = Zip(("base/dex/classes.dex", "x"), ("base/lib/com/google/android/gms/ads/Banner.class", "x")))
                Assert.That(ReleaseGate.Archive(named), Is.Not.Empty);
            using (var inside = Zip(("base/dex/classes.dex", "Lcom/android/billingclient/api/BillingClient;")))
                Assert.That(ReleaseGate.Archive(inside).Any(one => one.Contains("billingclient")));
        }

        [TestCase("android.permission.INTERNET")]
        [TestCase("com.android.vending.BILLING")]
        [TestCase("com.google.android.gms.permission.AD_ID")]
        public void APermissionNobodyAskedForIsFoundInAnyEncoding(string permission)
        {
            using (var plain = Zip(("base/manifest/AndroidManifest.xml", $"<uses-permission name=\"{permission}\"/>")))
                Assert.That(ReleaseGate.Archive(plain).Any(one => one.Contains(permission)));
            var wide = new MemoryStream();
            using (var zip = new ZipArchive(wide, ZipArchiveMode.Create, true))
            {
                var bytes = Encoding.Unicode.GetBytes($"<uses-permission name=\"{permission}\"/>");
                using (var entry = zip.CreateEntry("AndroidManifest.xml").Open()) entry.Write(bytes, 0, bytes.Length);
            }
            wide.Position = 0;
            Assert.That(ReleaseGate.Archive(wide).Any(one => one.Contains(permission)));
        }

        [Test]
        public void ASceneThatUsesADevelopmentToolOrAnUnlistedPluginIsFound()
        {
            var assets = Path.Combine(Path.GetTempPath(), "gate-" + Guid.NewGuid().ToString("N"));
            try
            {
                var tools = Directory.CreateDirectory(Path.Combine(assets, "_Project", "Scripts", "DevTools")).FullName;
                File.WriteAllText(Path.Combine(tools, "Panel.cs.meta"), "fileFormatVersion: 2\nguid: 0123456789abcdef0123456789abcdef\n");
                Directory.CreateDirectory(Path.Combine(assets, "Scenes"));
                File.WriteAllText(Path.Combine(assets, "Scenes", "Menu.unity"), "m_Script: {fileID: 11500000, guid: 0123456789abcdef0123456789abcdef, type: 3}");
                File.WriteAllText(Path.Combine(assets, "Scenes", "Clean.prefab"), "nothing here");
                Directory.CreateDirectory(Path.Combine(assets, "Plugins", "Android"));
                File.WriteAllText(Path.Combine(assets, "Plugins", "Android", "ads.aar"), "x");
                File.WriteAllText(Path.Combine(assets, "Plugins", "Android", "AndroidManifest.xml"), "<uses-permission android:name=\"android.permission.INTERNET\"/>");
                var problems = ReleaseGate.Project(assets, new AllowList());
                Assert.That(problems.Any(one => one.Contains("Menu.unity")), string.Join("\n", problems));
                Assert.That(problems.Any(one => one.Contains("Clean.prefab")), Is.False);
                Assert.That(problems.Any(one => one.Contains("ads.aar")));
                Assert.That(problems.Any(one => one.Contains("android.permission.INTERNET")));
            }
            finally { Directory.Delete(assets, true); }
        }

        // ---- document 36: before, inside and after a build ----

        static AllowList Allowed() => new AllowList
        {
            ComponentPrefixes = new[] { "com.unity3d.player.", "androidx." }, Abis = new[] { "arm64-v8a" }, MaxDownloadMb = 1,
        };

        [Test]
        public void TheAllowListsAreTheDecidedFactsAndTheProjectKeepsThem()
        {
            var allow = AllowList.Load(System.IO.Path.GetFullPath("."));
            Assert.That(allow.Permissions, Is.Empty, "the game asks for none");
            Assert.That(allow.Abis, Is.EqualTo(new[] { "arm64-v8a" }));
            Assert.That(BuildChecks.EditorVersion(UnityEngine.Application.unityVersion, allow), Is.Empty);
            Assert.That(BuildChecks.Sdk((int)UnityEditor.PlayerSettings.Android.minSdkVersion, allow), Is.Empty);
            Assert.That(BuildChecks.Before("qa"), Is.Empty, "the checks a release build starts with pass today");
        }

        [Test]
        public void AMissingAllowListStopsEverythingInsteadOfAllowingEverything() =>
            Assert.Throws<FileNotFoundException>(() => AllowList.Load(Path.GetTempPath() + "no-such-" + Guid.NewGuid().ToString("N")));

        [Test]
        public void AWrongEditorAnAlteredDefineAndAWrongApiLevelAreFound()
        {
            var allow = new AllowList { EditorVersion = "6000.3.30f1", MinSdk = 25 };
            Assert.That(BuildChecks.EditorVersion("6000.4.0f1", allow), Is.Not.Empty);
            Assert.That(BuildChecks.Defines("A;GAME_DEV;B"), Is.Not.Empty);
            Assert.That(BuildChecks.Defines("A;B"), Is.Empty);
            Assert.That(BuildChecks.Sdk(24, allow), Is.Not.Empty);
        }

        [Test]
        public void AFileLfsDidNotFillInIsFound()
        {
            var assets = Path.Combine(Path.GetTempPath(), "lfs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(assets);
            try
            {
                File.WriteAllText(Path.Combine(assets, "pointer.png"), "version https://git-lfs.github.com/spec/v1\noid sha256:abc\nsize 12345\n");
                File.WriteAllText(Path.Combine(assets, "small.txt"), "an ordinary small file that is long enough");
                var problems = BuildChecks.LfsContent(assets);
                Assert.That(problems.Count, Is.EqualTo(1));
                Assert.That(problems[0], Does.Contain("pointer.png"));
            }
            finally { Directory.Delete(assets, true); }
        }

        [Test]
        public void ThePackageIsCheckedForSizeProcessorComponentsFlagsAndSecrets()
        {
            using (var big = Zip(("base/dex/classes.dex", "x".PadRight(2 * 1048576))))
                Assert.That(ReleaseGate.Archive(big, Allowed(), 2 * 1048576).Any(one => one.Contains("MB")));
            using (var abi = Zip(("lib/armeabi-v7a/libx.so", "x")))
                Assert.That(ReleaseGate.Archive(abi, Allowed()).Any(one => one.Contains("armeabi-v7a")));
            using (var fine = Zip(("lib/arm64-v8a/libx.so", "x")))
                Assert.That(ReleaseGate.Archive(fine, Allowed()), Is.Empty);
            using (var part = Zip(("base/manifest/AndroidManifest.xml", "com.unity3d.player.UnityPlayerActivity androidx.core.app.CoreComponentFactory")))
                Assert.That(ReleaseGate.Archive(part, Allowed()), Is.Empty);
            using (var vendor = Zip(("base/manifest/AndroidManifest.xml", "com.vendor.sdk.AutoStartProvider")))
                Assert.That(ReleaseGate.Archive(vendor, Allowed()).Any(one => one.Contains("com.vendor.sdk.AutoStartProvider")));
            using (var debuggable = Zip(("base/manifest/AndroidManifest.xml", "android:debuggable")))
            {
                Assert.That(ReleaseGate.Archive(debuggable, Allowed()).Any(one => one.Contains("debuggable")));
                debuggable.Position = 0;
                Assert.That(ReleaseGate.Archive(debuggable, Allowed(), -1, true), Is.Empty, "a qa build may carry its tools and flags");
            }
            using (var secret = Zip(("assets/config.json", "{\"path\":\"C:\\\\Users\\\\someone\\\\keys\"}")))
                Assert.That(ReleaseGate.Archive(secret, Allowed()).Any(one => one.Contains("private path")));
            using (var key = Zip(("assets/notes.txt", "-----BEGIN RSA PRIVATE KEY-----")))
                Assert.That(ReleaseGate.Archive(key, Allowed()).Any(one => one.Contains("key material")));
        }

        /// <summary>Regression for RG-001: a private path written in JSON has doubled backslashes and
        /// slipped past the pattern, which only knew single ones.</summary>
        [Test]
        public void Regression_RG001_APrivatePathInJsonIsFound()
        {
            using (var json = Zip(("assets/config.json", "{\"path\":\"C:\\\\Users\\\\someone\\\\keys\"}")))
                Assert.That(ReleaseGate.Archive(json, Allowed()).Any(one => one.Contains("private path")));
            using (var plain = Zip(("assets/notes.txt", "C:\\Users\\someone\\keys")))
                Assert.That(ReleaseGate.Archive(plain, Allowed()).Any(one => one.Contains("private path")));
        }

        [Test]
        public void ADevelopmentToolIsFineInAQaBuildAndNowhereElse()
        {
            using (var build = Zip(("assets/bin/Data/Managed/Metadata/global-metadata.dat", "Game.DevTools.DevPanel")))
            {
                Assert.That(ReleaseGate.Archive(build, Allowed()), Is.Not.Empty);
                build.Position = 0;
                Assert.That(ReleaseGate.Archive(build, Allowed(), -1, true), Is.Empty);
            }
        }

        [Test]
        public void TheArchiveKeepsEverythingOrNamesWhatIsMissing()
        {
            var root = Path.Combine(Path.GetTempPath(), "archive-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(root, "Builds"));
            Directory.CreateDirectory(Path.Combine(root, "Packages"));
            try
            {
                var artifact = Path.Combine(root, "Builds", "raft-release.aab");
                File.WriteAllText(artifact, "x");
                File.WriteAllText(Path.Combine(root, "Builds", "size-log.csv"), "x");
                File.WriteAllText(Path.Combine(root, "Packages", "packages-lock.json"), "{}");
                File.WriteAllText(Path.Combine(root, "Packages", "manifest.json"), "{}");
                var folder = BuildArchive.Collect(root, "release", 7, artifact, "", new System.Collections.Generic.List<string>(), out var missing);
                Assert.That(missing, Is.EqualTo(new[] { "the symbols" }), "a release without symbols is named");
                Assert.That(File.Exists(Path.Combine(folder, "raft-release.aab")));
                Assert.That(File.Exists(Path.Combine(folder, "inspection.txt")));
                Assert.That(folder, Does.Contain("7-release"));

                var symbols = Path.Combine(root, "Builds", "raft.symbols.zip");
                File.WriteAllText(symbols, "x");
                Assert.That(BuildArchive.FindSymbols(Path.Combine(root, "Builds"), DateTime.UtcNow.AddMinutes(-1)), Is.EqualTo(symbols));
                Assert.That(BuildArchive.FindSymbols(Path.Combine(root, "Builds"), DateTime.UtcNow.AddMinutes(5)), Is.Empty, "an old one is not this build's");
                BuildArchive.Collect(root, "release", 8, artifact, symbols, new System.Collections.Generic.List<string>(), out missing);
                Assert.That(missing, Is.Empty);
            }
            finally { Directory.Delete(root, true); }
        }

        // ---- the save inspector ----

        [Test]
        public void TheInspectorSaysWhetherASaveWouldBeTaken()
        {
            var serializer = new JsonProfileSerializer();
            var good = serializer.Encode(1, 1000, new System.Collections.Generic.Dictionary<string, object>
            {
                { "levels", new System.Collections.Generic.Dictionary<string, object> { { "a", new System.Collections.Generic.Dictionary<string, object> { { "completed", true } } } } },
                { "wallet", new System.Collections.Generic.Dictionary<string, object> { { "coins", 7L } } },
            });
            var text = SaveInspector.Describe(good);
            Assert.That(text, Does.Contain("checksum ok").And.Contain("schema 1").And.Contain("1 of 1").And.Contain("7 coins"));

            var altered = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(good).Replace("\\\"coins\\\":7", "\\\"coins\\\":9999"));
            Assert.That(SaveInspector.Describe(altered), Does.Contain("does NOT match"));
            Assert.That(SaveInspector.Describe(Encoding.UTF8.GetBytes("damaged")), Does.Contain("not readable"));
        }

        [Test]
        public void TheInspectorReadsAFolderAndWritesNothing()
        {
            var folder = Path.Combine(Path.GetTempPath(), "inspect-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllText(Path.Combine(folder, "profile.sav"), "damaged");
                var before = Directory.GetFiles(folder).Length;
                var text = SaveInspector.Describe(folder);
                Assert.That(text, Does.Contain("profile.sav").And.Contain("profile.bak: not there"));
                Assert.AreEqual(before, Directory.GetFiles(folder).Length);
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
