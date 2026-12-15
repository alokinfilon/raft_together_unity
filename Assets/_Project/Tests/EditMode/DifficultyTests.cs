using System.Linq;
using System.Reflection;
using Game.Core.Run;
using Game.Editor.Build;
using Game.Gameplay.Content;
using Game.Gameplay.Contacts;
using Game.Gameplay.Level;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 25: difficulty is authored data, so the data is checked.</summary>
    public sealed class DifficultyTests
    {
        static T Make<T>(params (string Field, object Value)[] values) where T : ScriptableObject
        {
            var one = ScriptableObject.CreateInstance<T>();
            foreach (var (field, value) in values)
                typeof(T).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(one, value);
            return one;
        }

        static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        // ---- the tuning maps every field ----

        [Test]
        public void EveryTuningFieldReachesTheRules()
        {
            var tuning = Make<TuningProfile>(
                ("_countdownSeconds", 1f), ("_recoverySeconds", 2f), ("_attemptLimit", 4), ("_winBeatsFail", false),
                ("_energyMax", 90f), ("_energyStart", 80f), ("_thrustDrainPerSecond", 7f), ("_passiveRegenPerSecond", 5f),
                ("_regenDelaySeconds", 0.5f), ("_minEnergyToThrust", 6f), ("_emptyEnergyEndsRun", true));
            var rules = tuning.ToRules();
            Assert.That(rules.CountdownSeconds, Is.EqualTo(1d));
            Assert.That(rules.RecoverySeconds, Is.EqualTo(2d));
            Assert.That(rules.AttemptLimit, Is.EqualTo(4));
            Assert.That(rules.WinBeatsFail, Is.False);
            Assert.That(rules.EnergyMax, Is.EqualTo(90d));
            Assert.That(rules.EnergyStart, Is.EqualTo(80d));
            Assert.That(rules.ThrustDrainPerSecond, Is.EqualTo(7d));
            Assert.That(rules.PassiveRegenPerSecond, Is.EqualTo(5d));
            Assert.That(rules.RegenDelaySeconds, Is.EqualTo(0.5d));
            Assert.That(rules.MinEnergyToThrust, Is.EqualTo(6d));
            Assert.That(rules.EmptyEnergyEndsRun, Is.True);
            Assert.That(rules.Problems(), Is.Empty);
            Object.DestroyImmediate(tuning);
        }

        [TestCase("_thrustDrainPerSecond", -1f)]
        [TestCase("_recoverySeconds", -0.1f)]
        [TestCase("_energyStart", 101f)]
        [TestCase("_minEnergyToThrust", 101f)]
        [TestCase("_energyMax", 0f)]
        [TestCase("_attemptLimit", -1)]
        [TestCase("_passiveRegenPerSecond", float.NaN)]
        public void AnInvalidTuningValueIsRefused(string field, object value)
        {
            var tuning = Make<TuningProfile>((field, value));
            Assert.That(tuning.ToRules().Problems(), Is.Not.Empty, field);
            Object.DestroyImmediate(tuning);
        }

        [Test]
        public void AnAttemptLimitOfZeroMeansUnlimited()
        {
            var rules = new RunRules { AttemptLimit = 0 };
            Assert.That(rules.Problems().Any(one => one.Contains("AttemptLimit")), Is.False);
            Assert.That(DifficultyChecks.Attempts(rules, 0), Is.Empty, "no limit needs no checkpoint");
        }

        // ---- the targets ----

        [Test]
        public void TargetsMustBeWrittenAndAgreeWithThemselves()
        {
            Assert.That(new LevelTargets().Problems(), Is.Not.Empty, "an unwritten block fails");
            Assert.That(new LevelTargets(2, 60, 120, 4).Problems(), Is.Empty);
            Assert.That(new LevelTargets(0, 60, 120, 4).IsWritten, Is.False);
            Assert.That(new LevelTargets(6, 60, 120, 4).Problems(), Is.Not.Empty, "band out of range");
            Assert.That(new LevelTargets(2, 120, 60, 4).Problems(), Is.Not.Empty, "max below min");
            Assert.That(new LevelTargets(2, 0, 60, 4).Problems(), Is.Not.Empty, "min of zero");
            Assert.That(new LevelTargets(2, 60, 120, -1).Problems(), Is.Not.Empty, "hits not written");
        }

        [Test]
        public void AMeasuredRunHoldsOnlyInsideTheRanges()
        {
            var targets = new LevelTargets(2, 60, 120, 4);
            Assert.That(targets.Holds(90, 4), Is.True);
            Assert.That(targets.Holds(59, 0), Is.False);
            Assert.That(targets.Holds(121, 0), Is.False);
            Assert.That(targets.Holds(90, 5), Is.False);
        }

        [Test]
        public void AParTimeShorterThanTheShortestRunIsFlagged()
        {
            var level = Make<LevelDefinition>(("_targets", new LevelTargets(1, 60, 120, 3)), ("_starMaxHits", 3), ("_starParSeconds", 30f));
            Assert.That(DifficultyChecks.Targets(level), Has.Some.Contain("third-star"));
            Set(level, "_starParSeconds", 90f);
            Set(level, "_starMaxHits", 2);
            Assert.That(DifficultyChecks.Targets(level), Has.Some.Contain("second star"));
            Set(level, "_starMaxHits", 3);
            Assert.That(DifficultyChecks.Targets(level), Is.Empty);
            Object.DestroyImmediate(level);
        }

        [Test]
        public void EveryCatalogueLevelHasTargets()
        {
            var catalogue = UnityEditor.AssetDatabase.LoadAssetAtPath<GameCatalogue>("Assets/_Project/Data/Catalogue/Catalogue.asset");
            foreach (var level in catalogue.Levels)
                Assert.That(DifficultyChecks.Targets(level), Is.Empty, level.Id);
        }

        // ---- the fairness rules ----

        [Test]
        public void F4_DrainWithNoRegenerationAndNoOtherExitIsFlagged()
        {
            Assert.That(DifficultyChecks.EmptyEnergy(new RunRules { ThrustDrainPerSecond = 10, PassiveRegenPerSecond = 0 }), Is.Not.Empty);
            Assert.That(DifficultyChecks.EmptyEnergy(new RunRules { ThrustDrainPerSecond = 10, PassiveRegenPerSecond = 1 }), Is.Empty);
            Assert.That(DifficultyChecks.EmptyEnergy(new RunRules { ThrustDrainPerSecond = 10, EmptyEnergyEndsRun = true }), Is.Empty);
            Assert.That(DifficultyChecks.EmptyEnergy(new RunRules { ThrustDrainPerSecond = 0 }), Is.Empty);
        }

        [Test]
        public void F6_AFiniteAttemptLimitNeedsACheckpoint()
        {
            Assert.That(DifficultyChecks.Attempts(new RunRules { AttemptLimit = 3 }, 0), Is.Not.Empty);
            Assert.That(DifficultyChecks.Attempts(new RunRules { AttemptLimit = 3 }, 1), Is.Empty);
        }

        [Test]
        public void F3_ARespawnPointNextToAHazardIsFlagged()
        {
            var root = new GameObject("level").AddComponent<LevelRoot>();
            var start = new GameObject("start").transform;
            start.SetParent(root.transform);
            Set(root, "_start", start);
            var hazard = new GameObject("rock").AddComponent<HazardZone>();
            hazard.transform.SetParent(root.transform);
            hazard.gameObject.AddComponent<SphereCollider>().radius = 1f;
            Set(root, "_hazards", new System.Collections.Generic.List<HazardZone> { hazard });
            hazard.transform.position = new Vector3(0.5f, 0, 0);
            Physics.SyncTransforms();
            Assert.That(DifficultyChecks.Respawns(root), Has.Some.Contain("F3"));
            hazard.transform.position = new Vector3(30f, 0, 0);
            Physics.SyncTransforms();
            Assert.That(DifficultyChecks.Respawns(root), Is.Empty);
            Object.DestroyImmediate(root.gameObject);
        }
    }
}
