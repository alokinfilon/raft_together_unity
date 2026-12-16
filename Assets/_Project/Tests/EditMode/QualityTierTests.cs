using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Boot.Root;
using Game.Core.App;
using Game.Core.Common;
using Game.Editor.Validators;
using Game.Gameplay.Content;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 30: the quality tiers are authored data, checked, and never block the start.</summary>
    public sealed class QualityTierTests
    {
        sealed class Sink : ILog
        {
            public readonly List<string> Warnings = new List<string>();
            public bool IsEnabled(LogCategory category, LogLevel level) => true;
            public void Write(LogCategory category, LogLevel level, string message)
            {
                if (level >= LogLevel.Warning) Warnings.Add(message);
            }
        }

        static GameCatalogue Catalogue() =>
            AssetDatabase.LoadAssetAtPath<GameCatalogue>("Assets/_Project/Data/Catalogue/Catalogue.asset");

        static QualityTierDefinition Make(TierLevel level, float scale = 1f, float density = 1f)
        {
            var one = ScriptableObject.CreateInstance<QualityTierDefinition>();
            var type = typeof(QualityTierDefinition);
            void Set(string name, object value) =>
                type.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(one, value);
            Set("_level", level); Set("_renderScale", scale); Set("_decorationDensity", density);
            return one;
        }

        [Test]
        public void TheShippedTiersPassTheValidatorAndMatchTheBuiltInNumbers()
        {
            var tiers = Catalogue().Tiers;
            Assert.That(QualityTierValidator.Check(tiers), Is.Empty);
            foreach (var definition in tiers)
            {
                var built = QualityTier.Of(definition.Level);
                var read = definition.ToTier();
                Assert.That(read.RenderScale, Is.EqualTo(built.RenderScale));
                Assert.That(read.ShadowDistance, Is.EqualTo(built.ShadowDistance));
                Assert.That(read.MaxFrameRate, Is.EqualTo(built.MaxFrameRate));
                Assert.That(read.ParticleScale, Is.EqualTo(built.ParticleScale));
                Assert.That(read.DecorationDensity, Is.EqualTo(built.DecorationDensity));
            }
        }

        [Test]
        public void TheValidatorFindsAMissingADoubledAndAnOutOfRangeTier()
        {
            Assert.That(QualityTierValidator.Check(new[] { Make(TierLevel.Standard) }).Any(text => text.Contains("Low has no")));
            Assert.That(QualityTierValidator.Check(new[] { Make(TierLevel.Low), Make(TierLevel.Standard), Make(TierLevel.Standard) })
                .Any(text => text.Contains("twice") || text.Contains("2 times")));
            Assert.That(QualityTierValidator.Check(new[] { Make(TierLevel.Low), Make(TierLevel.Standard, 3f) })
                .Any(text => text.Contains("out of range")));
            Assert.That(QualityTierValidator.Check(new[] { Make(TierLevel.Low, 1f), Make(TierLevel.Standard, 0.9f) })
                .Any(text => text.Contains("Low costs more")));
        }

        [Test]
        public void AnEmptyListFallsBackToTheBuiltInTierWithOneWarning()
        {
            var log = new Sink();
            var source = TierSource.From(new List<QualityTierDefinition>(), log);
            var tier = QualityTier.Choose(2, "", true, 6000, 8, "", null, out _, source);
            Assert.That(tier, Is.SameAs(QualityTier.Standard));
            QualityTier.Choose(2, "", true, 6000, 8, "", null, out _, source);
            Assert.That(log.Warnings.Count, Is.EqualTo(1), "one warning per level, not one per call");
        }

        [Test]
        public void AnOutOfRangeDefinitionIsNotUsed()
        {
            var log = new Sink();
            var source = TierSource.From(new[] { Make(TierLevel.Standard, 3f) }, log);
            Assert.That(QualityTier.Choose(2, "", true, 6000, 8, "", null, out _, source), Is.SameAs(QualityTier.Standard));
            Assert.That(log.Warnings.Single(), Does.Contain("out of range"));
        }

        [Test]
        public void ADefinitionOverridesTheBuiltInNumbers()
        {
            var source = TierSource.From(new[] { Make(TierLevel.Low, 0.7f, 0.4f) }, new Sink());
            var tier = QualityTier.Choose(1, "", true, 6000, 8, "", null, out _, source);
            Assert.That(tier.RenderScale, Is.EqualTo(0.7f));
            Assert.That(tier.DecorationDensity, Is.EqualTo(0.4f));
        }

        [Test]
        public void ATierCarriesNoGameplayField()
        {
            var fields = typeof(QualityTierDefinition)
                .GetFields(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.FlattenHierarchy)
                .Where(one => one.IsPublic || one.GetCustomAttribute<SerializeField>() != null)
                .Select(one => one.Name);
            Assert.That(fields, Is.EquivalentTo(QualityTierValidator.AllowedFields));
        }
    }
}
