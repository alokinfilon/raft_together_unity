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
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);
            var level = Object.Instantiate(catalogue.levels[0].prefab);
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

        /// <summary>Everything the game shows or reads is reached from references, never by name.</summary>
        [Test]
        public void NoContentIsLoadedByName()
        {
            Assert.That(Directory.GetDirectories("Assets", "Resources", SearchOption.AllDirectories), Is.Empty,
                "no Resources folder");
            var byName = new Regex(@"\bResources\s*\.\s*(Load|LoadAll|LoadAsync)\b|\bStreamingAssets\b|\bAssetBundle\b");
            var found = Directory.GetFiles("Assets/_Project/Scripts", "*.cs", SearchOption.AllDirectories)
                .Where(path => !path.Replace('\\', '/').Contains("/Editor/"))
                .Where(path => byName.IsMatch(File.ReadAllText(path)));
            Assert.That(found, Is.Empty, "runtime code loading by name");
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
        }

        /// <summary>Which of the game's assemblies each may use.</summary>
        [TestCase("Core", "")]
        [TestCase("Gameplay", "Core")]
        [TestCase("Systems", "Core")]
        [TestCase("UI", "Core Gameplay")]
        [TestCase("Boot", "Core Gameplay Systems UI")]
        [TestCase("DevTools", "Core Gameplay UI Boot")]
        public void TheLayersHold(string layer, string allowed)
        {
            var text = File.ReadAllText($"Assets/_Project/Scripts/{layer}/Game.{layer}.asmdef");
            var block = Regex.Match(text, "\"references\"\\s*:\\s*\\[([^\\]]*)\\]").Groups[1].Value;
            var used = Regex.Matches(block, "\"Game\\.([A-Za-z]+)\"").Cast<Match>().Select(m => m.Groups[1].Value);
            Assert.That(used.Except(allowed.Split(' ')), Is.Empty);
        }

        [TestCase(ScriptCompilationOptions.None, true, true)]
        [TestCase(ScriptCompilationOptions.DevelopmentBuild, true, true)]
        [TestCase(ScriptCompilationOptions.DevelopmentBuild, false, false)]
        [TestCase(ScriptCompilationOptions.None, false, false)]
        public void OnlyABuildAskedForDevToolsHasThem(ScriptCompilationOptions options, bool defined, bool expected)
        {
            var folder = $"Temp/script-check-{options}-{defined}";
            var settings = new ScriptCompilationSettings
            {
                target = BuildTarget.Android,
                group = BuildTargetGroup.Android,
                options = options,
                extraScriptingDefines = defined ? new[] { "GAME_DEV" } : new string[0],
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
            Assert.That(result.assemblies.Contains("Game.DevTools.dll"), Is.EqualTo(expected));
        }
    }
}
