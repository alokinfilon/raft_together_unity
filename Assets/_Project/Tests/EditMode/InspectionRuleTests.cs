using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Game.Editor.Build;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 34: the gate's rules each fail on a seeded violation (the self-test of the build pipeline).</summary>
    public sealed class InspectionRuleTests
    {
        static AllowList Allow() => new AllowList
        {
            Permissions = new string[0], ComponentPrefixes = new[] { "com.unity3d.player.", "android." }, Abis = new[] { "arm64-v8a" },
            EditorVersion = "6000.3.30f1", MinSdk = 25, MaxDownloadMb = 150, Verified = "2026-12-16", VerifiedSource = "test",
        };

        static MemoryStream Package(params (string name, string text)[] entries)
        {
            var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                foreach (var (name, text) in entries)
                    using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) writer.Write(text);
            stream.Position = 0;
            return stream;
        }

        [Test]
        public void ACleanPackagePasses()
        {
            using (var stream = Package(("AndroidManifest.xml", "<manifest><application android:name=\"com.unity3d.player.UnityPlayerGameActivity\"/></manifest>"),
                ("lib/arm64-v8a/libmain.so", "x")))
                Assert.That(ReleaseGate.Archive(stream, Allow(), 1000), Is.Empty);
        }

        [Test]
        public void AForbiddenPermissionFails()
        {
            using (var stream = Package(("AndroidManifest.xml", "<uses-permission android:name=\"android.permission.ACCESS_FINE_LOCATION\"/>")))
                Assert.That(ReleaseGate.Archive(stream, Allow()).Any(text => text.Contains("ACCESS_FINE_LOCATION")));
        }

        [Test]
        public void ADebuggableFlagFailsInAReleaseButNotInADevelopmentBuild()
        {
            var manifest = ("AndroidManifest.xml", "<application android:debuggable=\"true\"/>");
            using (var stream = Package(manifest)) Assert.That(ReleaseGate.Archive(stream, Allow()).Any(text => text.Contains("debuggable")));
            using (var stream = Package(manifest)) Assert.That(ReleaseGate.Archive(stream, Allow(), -1, true).Any(text => text.Contains("debuggable")), Is.False);
        }

        [Test]
        public void ADevelopmentAssemblyAndAnUnlistedComponentAndAnAdLibraryFail()
        {
            using (var stream = Package(("assets/bin/Data/Managed/Game.DevTools.dll", "Game.DevTools DevAccess")))
                Assert.That(ReleaseGate.Archive(stream, Allow()), Is.Not.Empty);
            using (var stream = Package(("AndroidManifest.xml", "<receiver android:name=\"com.vendor.sdk.AutoStart\"/>")))
                Assert.That(ReleaseGate.Archive(stream, Allow()).Any(text => text.Contains("com.vendor.sdk.AutoStart")));
            using (var stream = Package(("classes.dex", "com.google.android.gms.ads.AdView")))
                Assert.That(ReleaseGate.Archive(stream, Allow()), Is.Not.Empty);
        }

        [Test]
        public void AnotherProcessorTheSizeAndAKeyAreFound()
        {
            using (var stream = Package(("lib/armeabi-v7a/libmain.so", "x")))
                Assert.That(ReleaseGate.Archive(stream, Allow()).Any(text => text.Contains("not an allowed processor")));
            using (var stream = Package(("a.txt", "x")))
                Assert.That(ReleaseGate.Archive(stream, Allow(), 200L * 1024 * 1024).Any(text => text.Contains("over the")));
            using (var stream = Package(("config.json", "-----BEGIN RSA PRIVATE KEY-----")))
                Assert.That(ReleaseGate.Archive(stream, Allow()).Any(text => text.Contains("key material")));
        }

        [Test]
        public void ACommittedDevelopmentDefineFails() =>
            Assert.That(BuildChecks.Defines("FOO;GAME_DEV"), Has.Count.EqualTo(1));

        [Test]
        public void AWrongMinimumApiAndAWrongEditorFail()
        {
            Assert.That(BuildChecks.Sdk(23, Allow()), Has.Count.EqualTo(1));
            Assert.That(BuildChecks.Sdk(25, Allow()), Is.Empty);
            Assert.That(BuildChecks.EditorVersion("6000.0.1f1", Allow()), Has.Count.EqualTo(1));
        }

        [Test]
        public void ADuplicateOrLowerBuildNumberIsRefused()
        {
            Assert.That(BuildChecks.BuildNumber(3, "1\n2\n3\n"), Has.Count.EqualTo(1));
            Assert.That(BuildChecks.BuildNumber(2, "1\n2\n3\n"), Has.Count.EqualTo(1));
            Assert.That(BuildChecks.BuildNumber(4, "1\n2\n3\n"), Is.Empty);
            Assert.That(BuildChecks.BuildNumber(1, ""), Is.Empty);
        }

        [Test]
        public void AnExpiredOrUnsignedExceptionFails()
        {
            var today = new DateTime(2026, 12, 16);
            Assert.That(BuildChecks.Exceptions("# none\n", today), Is.Empty);
            Assert.That(BuildChecks.Exceptions("size | needs room | Owner | Owner | 2027-06-01", today), Is.Empty);
            Assert.That(BuildChecks.Exceptions("size | needs room | Owner | Owner | 2026-01-01", today), Has.Count.EqualTo(1));
            Assert.That(BuildChecks.Exceptions("size | needs room | Owner | | 2027-06-01", today), Has.Count.EqualTo(1));
        }

        [Test]
        public void OldThresholdsAreAWarning()
        {
            Assert.That(BuildChecks.StaleThresholds(Allow(), new DateTime(2026, 12, 20)), Is.Empty);
            Assert.That(BuildChecks.StaleThresholds(Allow(), new DateTime(2027, 6, 1)), Has.Count.EqualTo(1));
            Assert.That(BuildChecks.StaleThresholds(new AllowList(), DateTime.Today), Has.Count.EqualTo(1), "never verified");
        }

        [Test]
        public void TheShippedAllowListsAndExceptionsPass()
        {
            var root = Path.GetFullPath(".");
            var allow = AllowList.Load(root);
            Assert.That(allow.Verified, Is.Not.Empty);
            Assert.That(BuildChecks.Exceptions(File.ReadAllText(Path.Combine(AllowList.Folder(root), "exceptions.txt")), DateTime.Today), Is.Empty);
        }
    }
}
