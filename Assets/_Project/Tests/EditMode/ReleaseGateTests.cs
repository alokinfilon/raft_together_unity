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
                var problems = ReleaseGate.Project(assets);
                Assert.That(problems.Any(one => one.Contains("Menu.unity")), string.Join("\n", problems));
                Assert.That(problems.Any(one => one.Contains("Clean.prefab")), Is.False);
                Assert.That(problems.Any(one => one.Contains("ads.aar")));
                Assert.That(problems.Any(one => one.Contains("android.permission.INTERNET")));
            }
            finally { Directory.Delete(assets, true); }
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
