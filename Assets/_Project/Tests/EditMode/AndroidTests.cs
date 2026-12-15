using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>What the phone build is allowed to ask of the phone, read from the project and its manifests.</summary>
    public sealed class AndroidTests
    {
        static string[] Manifests() => Directory.GetFiles("Assets", "AndroidManifest.xml", SearchOption.AllDirectories);

        [Test]
        public void NoManifestAsksForAPermission()
        {
            foreach (var path in Manifests())
                Assert.That(File.ReadAllText(path), Does.Not.Contain("uses-permission"), path);
            Assert.That(PlayerSettings.Android.forceInternetPermission, Is.False);
        }

        [Test]
        public void NoPlainTextTrafficIsAllowed()
        {
            var text = string.Join("\n", Manifests().Select(File.ReadAllText));
            Assert.That(text, Does.Contain("usesCleartextTraffic=\"false\""));
            Assert.That(text, Does.Not.Contain("usesCleartextTraffic=\"true\""));
        }

        [Test]
        public void TheGameIsLandscapeOnBothSidesAndTakesTallScreens()
        {
            Assert.That(PlayerSettings.allowedAutorotateToLandscapeLeft && PlayerSettings.allowedAutorotateToLandscapeRight, Is.True);
            Assert.That(PlayerSettings.allowedAutorotateToPortrait || PlayerSettings.allowedAutorotateToPortraitUpsideDown, Is.False);
            Assert.That(PlayerSettings.Android.maxAspectRatio, Is.GreaterThanOrEqualTo(2.33f), "21:9");
            Assert.That(PlayerSettings.Android.minAspectRatio, Is.LessThanOrEqualTo(1.34f), "4:3");
        }

        [Test]
        public void TheBuildTargetsOnePhoneArchitectureAndAnAndroidFloor()
        {
            Assert.That(PlayerSettings.Android.targetArchitectures, Is.EqualTo(AndroidArchitecture.ARM64));
            Assert.That((int)PlayerSettings.Android.minSdkVersion, Is.GreaterThanOrEqualTo(24));
            Assert.That(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android), Is.EqualTo(ScriptingImplementation.IL2CPP));
        }

        [Test]
        public void TheReleaseBuildIsAnAppBundle() =>
            Assert.That(File.ReadAllText("Assets/_Project/Scripts/Editor/Build/BuildScript.cs"),
                Does.Contain("buildAppBundle = variant == \"release\""));

        [Test]
        public void TheStepNeverLargerThanAHitchAllowsNoSpiral() =>
            Assert.That(Time.maximumDeltaTime, Is.EqualTo(0.1f).Within(0.0001f));
    }
}
