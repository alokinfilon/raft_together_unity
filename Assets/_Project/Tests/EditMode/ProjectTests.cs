using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Editor.Build;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Game.Tests.EditMode
{
    /// <summary>The content, the settings and the layers of the project, which must not drift.</summary>
    public sealed class ProjectTests
    {
        [Test]
        public void TheContentIsSound() => Assert.That(ContentChecks.All(), Is.Empty);

        [Test]
        public void ABrokenLevelIsNamed()
        {
            var catalogue = Resources.Load<GameCatalogue>(GameCatalogue.Path);
            var level = Object.Instantiate(Resources.Load<LevelRoot>(catalogue.levels[0].prefabPath));
            try
            {
                level.checkpoints[1].index = 7;
                level.hazards[0].transform.position = level.start.position;
                level.pickups.RemoveAt(0);
                var found = ContentChecks.Root(level, 12f, 0.02f);
                Assert.That(found, Does.Contain("checkpoint 1 is numbered 7"));
                Assert.That(found, Has.Some.Contains("covers the start"));
                Assert.That(found, Has.Some.Contains("pickups listed do not match"));
            }
            finally
            {
                Object.DestroyImmediate(level.gameObject);
            }
        }

        [Test]
        public void TheSettingsThePhoneNeedsAreKept()
        {
            Assert.That(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android),
                Is.EqualTo(ScriptingImplementation.IL2CPP));
            Assert.That(PlayerSettings.Android.targetArchitectures, Is.EqualTo(AndroidArchitecture.ARM64));
            Assert.That(PlayerSettings.GetGraphicsAPIs(BuildTarget.Android),
                Is.EqualTo(new[] { GraphicsDeviceType.OpenGLES3 }));
            Assert.That(PlayerSettings.allowedAutorotateToPortrait, Is.False);
            Assert.That(PlayerSettings.Android.forceInternetPermission, Is.False);
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(0.02f).Within(0.0001f));
            Assert.That(EditorBuildSettings.scenes[0].path, Is.EqualTo(RaftSceneSetup.PlayScene));
        }

        /// <summary>Which of the game's assemblies each may use.</summary>
        [TestCase("Core", "")]
        [TestCase("Gameplay", "Core")]
        [TestCase("Systems", "Core")]
        [TestCase("UI", "Core Gameplay Systems")]
        [TestCase("Boot", "Core Gameplay Systems UI")]
        [TestCase("Dev", "Core Gameplay Systems UI Boot")]
        public void TheLayersHold(string layer, string allowed)
        {
            var text = File.ReadAllText($"Assets/_Project/Scripts/{layer}/Game.{layer}.asmdef");
            var block = Regex.Match(text, "\"references\"\\s*:\\s*\\[([^\\]]*)\\]").Groups[1].Value;
            var used = Regex.Matches(block, "\"Game\\.([A-Za-z]+)\"").Cast<Match>().Select(m => m.Groups[1].Value);
            Assert.That(used.Except(allowed.Split(' ')), Is.Empty);
        }

        [TestCase(ScriptCompilationOptions.DevelopmentBuild, true)]
        [TestCase(ScriptCompilationOptions.None, false)]
        public void OnlyADevelopmentBuildHasTheDevTools(ScriptCompilationOptions options, bool expected)
        {
            var folder = "Temp/script-check-" + options;
            var settings = new ScriptCompilationSettings
            {
                target = BuildTarget.Android,
                group = BuildTargetGroup.Android,
                options = options,
            };
            // Unity first rebuilds its editor scripts, and now and then finds one of those files
            // still in use. Nothing is compiled then, so it is tried again; a real error stays.
            LogAssert.ignoreFailingMessages = true;
            var result = PlayerBuildInterface.CompilePlayerScripts(settings, folder);
            for (var attempt = 1; attempt < 3 && (result.assemblies == null || result.assemblies.Count == 0); attempt++)
            {
                System.Threading.Thread.Sleep(2000);
                result = PlayerBuildInterface.CompilePlayerScripts(settings, folder);
            }
            Assert.That(result.assemblies, Does.Contain("Game.Boot.dll"), "the game compiles for the phone");
            Assert.That(result.assemblies.Contains("Game.Dev.dll"), Is.EqualTo(expected));
        }
    }
}
