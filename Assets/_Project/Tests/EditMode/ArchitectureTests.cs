using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Gameplay.Contacts;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Rules of the architecture that code review would otherwise have to remember: who may
    /// write what, what the code may never call, and how the assemblies are cut.</summary>
    public sealed class ArchitectureTests
    {
        const string Scripts = "Assets/_Project/Scripts";

        static string Slashed(string path) => path.Replace('\\', '/');

        /// <summary>Every script that ships: all but the editor tools.</summary>
        static IEnumerable<string> Runtime() => Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories)
            .Select(Slashed).Where(path => !path.Contains("/Editor/"));

        /// <summary>The script without its line comments, so a word in a comment is not a call.</summary>
        static string Code(string path) =>
            Regex.Replace(File.ReadAllText(path), @"//[^\r\n]*", "");

        static IEnumerable<string> Offenders(string pattern, params string[] allowedIn) =>
            Runtime().Where(path => !allowedIn.Any(path.EndsWith))
                .Where(path => Regex.IsMatch(Code(path), pattern, RegexOptions.Multiline));

        // ---- who writes what ----

        /// <summary>Doc 34: logging goes through the port; only the sink writes to the engine log.</summary>
        [Test]
        public void OnlyTheLogSinkCallsTheEnginesLogging() =>
            Assert.That(Offenders(@"\bDebug\s*\.\s*(Log|LogWarning|LogError|LogException|LogFormat|LogAssertion)\s*\(|\bprint\s*\(",
                "Systems/Platform/Platform.cs"), Is.Empty);

        [Test]
        public void OnlyTheEnginePauseStopsTheEngine() =>
            Assert.That(Offenders(@"\b(Time\s*\.\s*timeScale|AudioListener\s*\.\s*pause)\s*=[^=]",
                "Systems/Platform/EnginePause.cs"), Is.Empty);

        [Test]
        public void OnlyThePlatformPolicyWritesTheFrameRateAndSleep() =>
            Assert.That(Offenders(@"\b(targetFrameRate|vSyncCount|sleepTimeout|renderScale|shadowDistance)\s*=[^=]",
                "Boot/Root/PlatformPolicy.cs"), Is.Empty);

        [Test]
        public void OnlyTheAudioServicePlaysSound() =>
            Assert.That(Offenders(@"\bAudioSource\b|\bAudioSource\s*\.\s*PlayClipAtPoint|AudioListener\s*\.\s*volume\s*=[^=]",
                "Systems/Audio/AudioService.cs", "Boot/Root/AppRoot.cs"), Is.Empty);

        [Test]
        public void NothingReachesForAddressablesBeforeADecisionRecordAllowsIt()
        {
            Assert.That(Offenders(@"\bAddressables\b|UnityEngine\.AddressableAssets|AssetReference"), Is.Empty);
            Assert.That(File.ReadAllText("Packages/manifest.json"), Does.Not.Contain("com.unity.addressables"));
        }

        [Test]
        public void NothingMakesAMaterialCopyAtRunTime() =>
            Assert.That(Offenders(@"\.\s*material\b(?!s)"), Is.Empty, "use the shared material or a property block");

        // ---- what the code may not call ----

        [Test]
        public void NoCodeReadsTheOldInputClass() =>
            Assert.That(Offenders(@"\bInput\s*\.\s*(Get\w*|touches|touchCount|mousePosition|anyKey\w*|acceleration)\b"), Is.Empty);

        [Test]
        public void OnlyTheInputLayerReadsDevices() =>
            Assert.That(Offenders(@"UnityEngine\s*\.\s*InputSystem|\b(Keyboard|Gamepad|Touchscreen|Pointer)\s*\.\s*current\b",
                "Systems/Input/DeviceControls.cs", "Boot/Root/AppRoot.cs", "DevTools/DevPanel.cs"), Is.Empty);

        [Test]
        public void NothingIsFoundByNameOrCalledBlind() =>
            Assert.That(Offenders(
                @"\b(FindObjectOfType|FindObjectsOfType|FindAnyObjectByType|FindFirstObjectByType|FindObjectsByType)\b"
                + @"|GameObject\s*\.\s*Find\s*\(|\b(SendMessage|BroadcastMessage)\s*\(|\basync\s+void\b"), Is.Empty);

        [Test]
        public void OnlyTheSceneFlowCallsTheSceneManager() =>
            Assert.That(Offenders(@"SceneManager\s*\.\s*(Load|Unload)Scene",
                "Boot/Root/SceneFlow.cs", "Boot/Root/PlayAnyScene.cs"), Is.Empty);

        [Test]
        public void NoSceneIsReachedByItsPlaceInTheBuild() =>
            Assert.That(Offenders(@"\bbuildIndex\b|LoadScene(Async)?\s*\(\s*\d"), Is.Empty);

        [Test]
        public void TheRulesCannotReadTheEngineOrItsTime()
        {
            var core = Runtime().Where(path => path.Contains("/Scripts/Core/")).ToList();
            Assert.That(core, Is.Not.Empty);
            foreach (var path in core)
                Assert.That(Regex.IsMatch(Code(path), @"\bUnityEngine\b|\bTime\s*\.\s*(deltaTime|unscaledDeltaTime|fixedDeltaTime|time|realtimeSinceStartup|timeScale)\b"),
                    Is.False, path + " reaches for the engine");
            var asmdef = JObject.Parse(File.ReadAllText(Scripts + "/Core/Game.Core.asmdef"));
            Assert.That((bool)asmdef["noEngineReferences"], Is.True);
        }

        // ---- no state outside an owner ----

        /// <summary>These hold a table that is filled once and never changed afterwards.</summary>
        static readonly string[] KeptTables = { "UI/Art.cs", "Core/Run/RunStateMachine.cs" };

        /// <summary>The single permitted static (doc 34): it only logs, and the root assigns its sink.</summary>
        const string DiagnosticsEntry = "Core/Common/Diagnostics.cs";

        [Test]
        public void NoStateIsKeptInStatics()
        {
            const string kind = @"[\w<>\[\],.?]+(?:\s*<[^>]*>)?";
            var mutable = new Regex(@"^\s*(?:(?:public|internal|private|protected)\s+)?static\s+(?!readonly\b)(?!class\b)(?!extern\b)"
                + kind + @"\s+\w+\s*(?:=[^>=][^;]*)?;", RegexOptions.Multiline);
            var autoProperty = new Regex(@"^\s*(?:(?:public|internal|private|protected)\s+)?static\s+" + kind
                + @"\s+\w+\s*\{\s*get;\s*(?:private\s+|internal\s+)?set;", RegexOptions.Multiline);
            var collection = new Regex(@"static\s+readonly\s+(?:Dictionary|List|HashSet|Queue|Stack)\s*<", RegexOptions.Multiline);

            var found = new List<string>();
            foreach (var path in Runtime())
            {
                var code = Code(path);
                if (!path.EndsWith(DiagnosticsEntry) && (mutable.IsMatch(code) || autoProperty.IsMatch(code))) found.Add(path + " has a static field");
                if (collection.IsMatch(code) && !KeptTables.Any(path.EndsWith)) found.Add(path + " has a static collection");
            }
            Assert.That(found, Is.Empty);
        }

        // ---- names follow folders ----

        [Test]
        public void EveryNamespaceIsItsFolder()
        {
            var wrong = new List<string>();
            foreach (var path in Runtime().Where(one => !one.EndsWith("Core/IsExternalInit.cs")))
            {
                var match = Regex.Match(Code(path), @"^\s*namespace\s+([\w.]+)", RegexOptions.Multiline);
                var folder = Slashed(Path.GetDirectoryName(path)).Substring(Scripts.Length).Trim('/');
                var expected = ("Game." + folder).Replace('/', '.');
                if (!match.Success) wrong.Add(path + " has no namespace");
                else if (match.Groups[1].Value != expected) wrong.Add($"{path}: {match.Groups[1].Value}, folder says {expected}");
            }
            Assert.That(wrong, Is.Empty);
        }

        /// <summary>A scene component keeps its fields private; what others may read is a property.
        /// Callbacks (delegates) are wiring, not serialized data.</summary>
        [Test]
        public void GameplayComponentsKeepTheirFieldsPrivate()
        {
            var wrong = typeof(Game.Gameplay.Run.RunTicker).Assembly.GetTypes()
                .Where(type => typeof(MonoBehaviour).IsAssignableFrom(type) || typeof(ScriptableObject).IsAssignableFrom(type))
                .SelectMany(type => type.GetFields(System.Reflection.BindingFlags.Public
                        | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)
                    .Where(field => !typeof(System.Delegate).IsAssignableFrom(field.FieldType))
                    .Select(field => type.Name + "." + field.Name))
                .ToList();
            Assert.That(wrong, Is.Empty);
        }

        /// <summary>Doc 17: events are plain typed signals. No UnityEvent anywhere, and a plain C# `event`
        /// only in the input layer, which owns the device callbacks.</summary>
        [Test]
        public void NoUnityEventAndPlainEventsOnlyWhereDevicesAreRead()
        {
            Assert.That(Offenders(@"\bUnityEvent\b"), Is.Empty, "UnityEvent");
            Assert.That(Offenders(@"^\s*(public|internal|private|protected)?\s*(static\s+)?event\s+", "Systems/Input/DeviceControls.cs"),
                Is.Empty, "plain event");
        }

        /// <summary>Every subscription is kept by something that releases it. A bare `x.Subscribe(...);`
        /// throws the handle away and can never be undone.</summary>
        [Test]
        public void EverySubscriptionHasAnOwner() =>
            Assert.That(Offenders(@"^\s*[\w.]+\.Subscribe\("), Is.Empty);

        /// <summary>Each signal has one publisher; anyone else publishing it is a rule broken. A signal not
        /// in the table fails too, so a new one has to be given an owner.</summary>
        [Test]
        public void OnlyTheNamedPublisherPublishes()
        {
            var owners = new Dictionary<string, string[]>
            {
                { "PhaseChanged", new[] { "RunStateMachine.cs" } },
                { "EnergyChanged", new[] { "RunReferee.cs" } },
                { "HazardHit", new[] { "RunReferee.cs" } },
                { "CheckpointReached", new[] { "RunReferee.cs" } },
                { "PickupCollected", new[] { "RunReferee.cs" } },
                { "RunFinished", new[] { "RunReferee.cs" } },
                { "ActionUsed", new[] { "RunReferee.cs" } },
                { "AppStateChanged", new[] { "AppFlow.cs" } },
                { "LoadFailed", new[] { "AppFlow.cs" } },
                { "LifecycleChanged", new[] { "LifecycleRelay.cs" } },
                { "LowMemory", new[] { "LifecycleRelay.cs" } },
                { "PauseChanged", new[] { "PauseService.cs" } },
                { "ProfileSaved", new[] { "ProfileRepository.cs" } },
                { "SettingsChanged", new[] { "Stores.cs" } },
                { "Changed", new[] { "Stores.cs" } },
            };
            var wrong = new List<string>();
            foreach (var path in Runtime())
                foreach (Match call in Regex.Matches(Code(path), @"\.(\w+)\.Publish\("))
                {
                    var signal = call.Groups[1].Value;
                    if (!owners.TryGetValue(signal, out var allowed)) wrong.Add(path + ": " + signal + " has no owner in the table");
                    else if (!allowed.Any(path.EndsWith)) wrong.Add(path + " publishes " + signal);
                }
            Assert.That(wrong, Is.Empty);
        }

        /// <summary>Nothing is found by searching the scene or by tag, and nothing is reached through a
        /// singleton; what code needs it is handed.</summary>
        [Test]
        public void NothingIsFoundByLookingForItOrReachedThroughASingleton() =>
            Assert.That(Offenders(@"\b(FindObjectOfType|FindObjectsOfType|FindFirstObjectByType|FindAnyObjectByType|FindObjectsByType|FindWithTag|FindGameObjectWithTag)\b|\bGameObject\s*\.\s*Find\b|\bCamera\s*\.\s*main\b|\.Instance\b"), Is.Empty);

        /// <summary>A class that needs more than seven things handed to it does too much, or has hidden a
        /// bundle behind a name. The check is on the public constructors of the runtime assemblies.</summary>
        [Test]
        public void NoConstructorTakesMoreThanSevenArguments()
        {
            var assemblies = new[]
            {
                typeof(Game.Gameplay.Run.RunTicker).Assembly, typeof(Game.Core.Common.AppEvents).Assembly,
                typeof(Game.Systems.Persistence.FileSaveStore).Assembly,
            };
            var wrong = assemblies.SelectMany(assembly => assembly.GetTypes())
                .SelectMany(type => type.GetConstructors().Select(constructor => (type, constructor)))
                .Where(pair => pair.constructor.GetParameters().Length > 7)
                .Select(pair => pair.type.Name);
            Assert.That(wrong, Is.Empty);
        }

        // ---- the assemblies ----

        /// <summary>Name, what it may reference, whether it is free of the engine, and its constraints.</summary>
        [TestCase("Core", "", true, "")]
        [TestCase("Gameplay", "Game.Core", false, "")]
        [TestCase("Systems", "Game.Core Unity.InputSystem", false, "")]
        [TestCase("UI", "Game.Core Game.Gameplay UnityEngine.UI", false, "")]
        [TestCase("Boot", "Game.Core Game.Gameplay Game.Systems Game.UI Unity.InputSystem Unity.RenderPipelines.Universal.Runtime UnityEngine.UI", false, "")]
        [TestCase("DevTools", "Game.Core Game.Gameplay Game.Boot Game.UI UnityEngine.UI Unity.InputSystem", false,
            "UNITY_EDITOR || GAME_DEV")]
        public void EveryAssemblyIsCutAsDeclared(string name, string references, bool noEngine, string constraint)
        {
            var asmdef = JObject.Parse(File.ReadAllText($"{Scripts}/{name}/Game.{name}.asmdef"));
            string[] List(string key) => asmdef[key] == null ? new string[0] : asmdef[key].Select(item => (string)item).ToArray();

            Assert.That((string)asmdef["name"], Is.EqualTo("Game." + name));
            Assert.That((string)asmdef["rootNamespace"], Is.EqualTo("Game." + name));
            Assert.That(List("references"), Is.EquivalentTo(references.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries)));
            Assert.That((bool?)asmdef["noEngineReferences"] ?? false, Is.EqualTo(noEngine));
            Assert.That((bool?)asmdef["autoReferenced"] ?? true, Is.False, "nothing refers to it by accident");
            Assert.That((bool?)asmdef["overrideReferences"] ?? false, Is.True);
            Assert.That(string.Join(" ", List("defineConstraints")), Is.EqualTo(constraint));
            Assert.That(List("includePlatforms"), Is.Empty, "it is built for every platform");
        }

        // ---- the project's settings ----

        [Test]
        public void TheTimeStepIsCappedSoABadFrameCannotJumpTheRaft() =>
            Assert.That(Time.maximumDeltaTime, Is.EqualTo(0.1f).Within(0.0001f));

        [Test]
        public void TheLayersAreNamed()
        {
            Assert.That(GameLayers.Names.Length, Is.EqualTo(5));
            var layers = new[] { GameLayers.Raft, GameLayers.Hazard, GameLayers.Pickup, GameLayers.Checkpoint, GameLayers.Finish };
            for (var i = 0; i < layers.Length; i++)
                Assert.That(LayerMask.LayerToName(layers[i]), Is.EqualTo(GameLayers.Names[i]));
        }

        [Test]
        public void OnlyTheRaftMeetsAnything()
        {
            var layers = new[] { GameLayers.Raft, GameLayers.Hazard, GameLayers.Pickup, GameLayers.Checkpoint, GameLayers.Finish };
            foreach (var zone in layers.Where(one => one != GameLayers.Raft))
            {
                Assert.That(GameLayers.MayTouch(GameLayers.Raft, zone), Is.True, "the raft meets every kind of zone");
                Assert.That(GameLayers.MayTouch(zone, GameLayers.Raft), Is.True, "in either order");
                foreach (var other in layers.Where(one => one != GameLayers.Raft))
                    Assert.That(GameLayers.MayTouch(zone, other), Is.False, "zones never meet each other");
                Assert.That(GameLayers.MayTouch(zone, GameLayers.Default), Is.False);
            }
            Assert.That(GameLayers.MayTouch(GameLayers.Raft, GameLayers.Default), Is.True, "the raft meets the level");
            Assert.That(GameLayers.MayTouch(GameLayers.Default, GameLayers.Default), Is.False);
        }

        [Test]
        public void TheDevelopmentToolsAreNotSwitchedOnForEveryBuild()
        {
            foreach (var target in new[] { NamedBuildTarget.Android, NamedBuildTarget.Standalone })
            {
                PlayerSettings.GetScriptingDefineSymbols(target, out var defines);
                Assert.That(defines, Does.Not.Contain("GAME_DEV"), target + " asks for the tools");
            }
        }

        [Test]
        public void TheBuildStartsAtTheBootSceneAndThenTheGame()
        {
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            Assert.That(scenes, Is.EqualTo(new[] { "Assets/_Project/Scenes/Bootstrap.unity", "Assets/_Project/Scenes/Play.unity" }));
        }

        // ---- what is shipped is what is listed ----

        [Test]
        public void EveryPackageIsInTheThirdPartyRegister()
        {
            var manifest = JObject.Parse(File.ReadAllText("Packages/manifest.json"));
            var used = ((JObject)manifest["dependencies"]).Properties()
                .Select(property => property.Name).Where(name => !name.StartsWith("com.unity.modules.")).ToList();
            var register = File.ReadAllText("docs/third-party-register.md");
            var listed = Regex.Matches(register, @"^\|\s*(com\.[\w.\-]+)\s*\|", RegexOptions.Multiline)
                .Cast<Match>().Select(match => match.Groups[1].Value).ToList();
            Assert.That(used.Except(listed), Is.Empty, "in the manifest, not in the register");
            Assert.That(listed.Except(used), Is.Empty, "in the register, not in the manifest");
            foreach (var name in used)
                Assert.That(register, Does.Contain(((string)manifest["dependencies"][name])), name + " version");
        }
    }
}
