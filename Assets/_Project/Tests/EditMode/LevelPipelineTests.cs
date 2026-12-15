using System.Collections.Generic;
using System.Linq;
using Game.Editor.Build;
using Game.Editor.LevelTools;
using Game.Editor.Validators;
using Game.Gameplay.Contacts;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 23: a level is made from the template with assets only, and each broken fixture
    /// fails with a message that names the object.</summary>
    public sealed class LevelPipelineTests
    {
        readonly List<Object> _made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var one in _made) if (one != null) Object.DestroyImmediate(one);
            _made.Clear();
        }

        static GameCatalogue Catalogue() => AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);

        /// <summary>The template, instantiated, so each test breaks one thing in it.</summary>
        LevelRoot Fresh()
        {
            var level = (LevelRoot)Object.Instantiate(LevelAuthoringTool.EnsureTemplate().GetComponent<LevelRoot>());
            _made.Add(level.gameObject);
            return level;
        }

        static List<string> Errors(LevelRoot level, string path = "") =>
            LevelValidator.Check(level, path).Where(one => one.Severity == Severity.Error).Select(one => one.Text).ToList();

        // ---- the shipped levels ----

        [Test]
        public void EveryCatalogueLevelPassesTheErrorChecks() =>
            Assert.That(LevelValidator.Errors(Catalogue()), Is.Empty);

        [Test]
        public void TheTemplateIsAValidLevelAsItStands()
        {
            Assert.That(Errors(Fresh()), Is.Empty);
            Assert.That(ContentChecks.Root(Fresh(), 12f, 0.02f), Is.Empty);
        }

        // ---- one broken fixture per error row ----

        [Test]
        public void ABrokenFixtureFailsEachErrorRowAndNamesTheObject()
        {
            var level = Fresh();
            var waypoints = level.Waypoints;

            waypoints[1].position = new Vector3(500f, 0f, 90f);
            Assert.That(Errors(level), Has.Some.Contain("Waypoint1").And.Contain("outside"));
            waypoints[1].position = new Vector3(0f, 0f, 90f);

            waypoints[0].position = new Vector3(0f, 0f, 150f);
            Assert.That(Errors(level), Has.Some.Contain("first waypoint"));
            waypoints[0].position = new Vector3(0f, 0f, 5f);

            var audio = level.StartPoint.gameObject.AddComponent<AudioSource>();
            Assert.That(Errors(level), Has.Some.Contain("Start").And.Contain("audio service"));
            Object.DestroyImmediate(audio);

            var coin = level.Pickups[0];
            coin.gameObject.layer = GameLayers.Hazard;
            Assert.That(Errors(level), Has.Some.Contain("Coin0").And.Contain("layer"));
            coin.gameObject.layer = GameLayers.Pickup;

            Assert.That(Errors(level, "Assets/_Project/Prefabs/Levels/Sandbox/x.prefab"), Has.Some.Contain("sandbox"));

            var piece = new GameObject("Trees").AddComponent<SceneryPiece>();
            piece.transform.SetParent(level.transform, false);
            piece.gameObject.AddComponent<BoxCollider>();
            Assert.That(Errors(level), Has.Some.Contain("Trees").And.Contain("decoration with a collider"));
        }

        [Test]
        public void ACoinThatGivesNothingIsAnError()
        {
            var level = Fresh();
            var empty = ScriptableObject.CreateInstance<PickupDefinition>();
            _made.Add(empty);
            typeof(PickupDefinition).GetField("_energyDelta", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(empty, 0f);
            Serialized.Set(level.Pickups[0], "_definition", empty);
            Assert.That(Errors(level), Has.Some.Contain("gives nothing"));
        }

        [Test]
        public void TwoCheckpointsWithTheSameIndexAreAnError()
        {
            var level = Fresh();
            var second = Object.Instantiate(level.Checkpoints[0].gameObject, level.transform).GetComponent<CheckpointMarker>();
            second.name = "Checkpoint1";
            Serialized.SetList(level, "_checkpoints", new List<CheckpointMarker> { level.Checkpoints[0], second });
            Assert.That(Errors(level), Has.Some.Contain("used twice").Or.Contain("numbered"));
        }

        [Test]
        public void TooMuchIsAWarningNotAnError()
        {
            var level = Fresh();
            for (var index = 0; index < LevelValidator.MaxMaterials + 2; index++)
            {
                var node = GameObject.CreatePrimitive(PrimitiveType.Cube);
                node.transform.SetParent(level.transform, false);
                node.transform.position = new Vector3(100f, 0, 0);
                Object.DestroyImmediate(node.GetComponent<Collider>());
                node.GetComponent<MeshRenderer>().sharedMaterial = new Material(Shader.Find("Hidden/InternalErrorShader"));
            }
            var findings = LevelValidator.Check(level);
            Assert.That(findings.Any(one => one.Severity == Severity.Warning && one.Text.Contains("materials")), Is.True);
            Assert.That(findings.Any(one => one.Severity == Severity.Error), Is.False);
        }

        // ---- the tool ----

        [Test]
        public void ANewLevelIsMadeFromAssetsAlonePassesTheChecksAndGoesAgain()
        {
            var id = "level.testmade.01";
            var tablePath = ContentPaths.TextTable;
            var before = System.IO.File.ReadAllText(tablePath);
            try
            {
                var made = LevelAuthoringTool.Create(id, "Test made");
                Assert.That(Catalogue().Levels.Contains(made), Is.True, "listed in the catalogue");
                Assert.That(made.Prefab, Is.Not.Null);
                Assert.That(made.Targets.IsWritten, Is.True);
                var texts = new Game.Core.App.TextTable(System.IO.File.ReadAllText(tablePath), new Quiet());
                Assert.That(ContentChecks.Level(made, texts), Is.Empty, "it passes as it stands");
                Assert.That(Errors(made.Prefab), Is.Empty);
                Assert.Throws<System.InvalidOperationException>(() => LevelAuthoringTool.Create(id, "Again"), "an id is never given twice");
                Assert.That(LevelAuthoringTool.NextFreeId(Catalogue()), Does.StartWith(LevelAuthoringTool.IdPrefix));
            }
            finally
            {
                LevelAuthoringTool.Remove(id, false);
            }
            Assert.That(Catalogue().Levels.Any(one => one != null && one.Id == id), Is.False);
            Assert.That(System.IO.File.ReadAllText(tablePath), Is.EqualTo(before), "the text table is as it was");
            Assert.That(AssetDatabase.LoadAssetAtPath<Object>(ContentPaths.LevelPrefab("level_testmade_01")), Is.Null);
        }

        [Test]
        public void AReservedIdCannotBeGivenAgain()
        {
            var id = "level.testreserved.01";
            var retired = Catalogue().RetiredIds.ToList();
            try
            {
                LevelAuthoringTool.Create(id, "Reserved");
                LevelAuthoringTool.Remove(id, true);
                Assert.That(Catalogue().RetiredIds, Does.Contain(id));
                Assert.Throws<System.InvalidOperationException>(() => LevelAuthoringTool.Create(id, "Again"));
                Assert.That(LevelAuthoringTool.NextFreeId(Catalogue()), Is.Not.EqualTo(id));
            }
            finally
            {
                Serialized.SetStrings(Catalogue(), "_retiredIds", retired);
                AssetDatabase.SaveAssets();
            }
        }

        sealed class Quiet : Game.Core.Common.ILog
        {
            public bool IsEnabled(Game.Core.Common.LogCategory category, Game.Core.Common.LogLevel level) => false;
            public void Write(Game.Core.Common.LogCategory category, Game.Core.Common.LogLevel level, string message) { }
        }
    }
}
