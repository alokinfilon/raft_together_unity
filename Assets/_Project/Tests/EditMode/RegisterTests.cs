using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Editor.Build;
using Game.Gameplay.Content;
using Game.Gameplay.Vehicle;
using NUnit.Framework;
using UnityEditor;

namespace Game.Tests.EditMode
{
    /// <summary>The id register page and the catalogue say the same thing, and every id is well formed.</summary>
    public sealed class RegisterTests
    {
        const string Page = "docs/asset-id-register.md";
        static readonly Regex WellFormed = new Regex(@"^[a-z][a-z0-9]*(\.[a-z0-9]+)+$");

        static GameCatalogue Catalogue() => AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);

        static string[] CatalogueIds()
        {
            var c = Catalogue();
            return c.Levels.Cast<ContentDefinition>().Concat(c.Cosmetics).Concat(c.Rafts).Concat(c.Hazards)
                .Concat(c.Pickups).Concat(c.Tunings).Concat(c.Tutorials).Concat(c.Tiers).Select(one => one.Id).ToArray();
        }

        static string[] RegisteredIds() =>
            File.ReadAllLines(Page).Select(line => Regex.Match(line, @"^\| ([a-z0-9.]+) \| \w+ \| (live|reserved)"))
                .Where(match => match.Success).Select(match => match.Groups[1].Value).ToArray();

        [Test]
        public void EveryIdIsWellFormedAndUsedOnce()
        {
            var ids = CatalogueIds();
            Assert.That(ids.Where(id => !WellFormed.IsMatch(id ?? "")), Is.Empty, "malformed");
            Assert.That(ids.GroupBy(id => id).Where(group => group.Count() > 1).Select(group => group.Key), Is.Empty, "duplicate");
        }

        [Test]
        public void TheRegisterPageHoldsTheCatalogueAndNothingElse()
        {
            var registered = RegisteredIds();
            Assert.That(registered.Except(CatalogueIds()).Except(Catalogue().RetiredIds), Is.Empty, "in the register, not in the catalogue");
            Assert.That(CatalogueIds().Except(registered), Is.Empty, "in the catalogue, not in the register");
        }

        [Test]
        public void ARetiredIdIsNeverInUse() =>
            Assert.That(CatalogueIds().Intersect(Catalogue().RetiredIds), Is.Empty);
    }
}
