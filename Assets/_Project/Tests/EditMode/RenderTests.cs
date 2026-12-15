using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Core.App;
using Game.Gameplay.Vfx;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>The cost of drawing, kept inside what a weak phone can do.</summary>
    public sealed class RenderTests
    {
        const string Root = "Assets/_Project";
        const int MaxTriangles = 30000;
        const int MaxTextureSize = 2048;

        static string Blocks(string scene, string typeId) =>
            string.Join("\n", Regex.Split(File.ReadAllText(scene), @"(?=^--- !u!)", RegexOptions.Multiline)
                .Where(block => block.StartsWith("--- !u!" + typeId + " ")));

        [Test]
        public void APhoneWithLittleMemoryOrFewCoresDrawsLessAndACapsLower()
        {
            Assert.That(QualityTier.For(true, 2048, 8).Level, Is.EqualTo(TierLevel.Low));
            Assert.That(QualityTier.For(true, 6000, 4).Level, Is.EqualTo(TierLevel.Low));
            Assert.That(QualityTier.For(true, 6000, 8).Level, Is.EqualTo(TierLevel.Standard));
            Assert.That(QualityTier.For(false, 1024, 2).Level, Is.EqualTo(TierLevel.Standard), "a computer");
            Assert.That(QualityTier.Low.RenderScale, Is.LessThan(QualityTier.Standard.RenderScale));
            Assert.That(QualityTier.Low.MaxFrameRate, Is.LessThanOrEqualTo(QualityTier.Standard.MaxFrameRate));
        }

        [Test]
        public void TheEffectsStayInsideTheParticleBudget()
        {
            Assert.That(VfxDirector.Caps.Sum(), Is.LessThanOrEqualTo(VfxDirector.ParticleBudget));
            Assert.That(VfxDirector.Caps.Length, Is.LessThanOrEqualTo(VfxDirector.SystemBudget));
        }

        [Test]
        public void ThePlaySceneHasOneCameraAndAtMostOneDirectionalLight()
        {
            var scene = Root + "/Scenes/Play.unity";
            Assert.That(Regex.Matches(Blocks(scene, "20"), @"^--- !u!20 ", RegexOptions.Multiline).Count, Is.EqualTo(1), "cameras");
            var lights = Blocks(scene, "108");
            Assert.That(Regex.Matches(lights, @"^--- !u!108 ", RegexOptions.Multiline).Count, Is.LessThanOrEqualTo(1), "lights");
            Assert.That(lights, Does.Not.Contain("m_Type: 0").And.Not.Contain("m_Type: 2"), "only a directional light");
        }

        [Test]
        public void TheBootSceneHasTheMenuCameraAndNoLight()
        {
            var scene = Root + "/Scenes/Bootstrap.unity";
            Assert.That(Regex.Matches(Blocks(scene, "20"), @"^--- !u!20 ", RegexOptions.Multiline).Count, Is.EqualTo(1));
            Assert.That(Blocks(scene, "108"), Is.Empty);
        }

        [Test]
        public void NoLevelBringsItsOwnCameraOrLight()
        {
            foreach (var path in Directory.GetFiles(Root + "/Data/Levels", "*.prefab", SearchOption.AllDirectories))
            {
                var text = File.ReadAllText(path);
                Assert.That(text, Does.Not.Contain("--- !u!20 "), path + " has a camera");
                Assert.That(text, Does.Not.Contain("--- !u!108 "), path + " has a light");
            }
        }

        [Test]
        public void EveryMeshStaysInsideTheTriangleBudget()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { Root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>())
                {
                    long triangles = 0;
                    for (var part = 0; part < mesh.subMeshCount; part++) triangles += mesh.GetIndexCount(part) / 3;
                    Assert.That(triangles, Is.LessThanOrEqualTo(MaxTriangles), path + " " + mesh.name);
                }
            }
        }

        [Test]
        public void EveryTextureIsSmallAndNotReadableOnTheCpu()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                Assert.That(importer.maxTextureSize, Is.LessThanOrEqualTo(MaxTextureSize), path);
                Assert.That(importer.isReadable, Is.False, path + " keeps a copy in memory");
            }
        }

        [Test]
        public void EveryMaterialUsesAShaderOfTheProject()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { Root }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                Assert.That(material.shader, Is.Not.Null, path);
                var name = material.shader.name;
                Assert.That(name.StartsWith("Raft/") || name.StartsWith("Universal Render Pipeline/"), Is.True,
                    path + " uses " + name);
            }
        }
    }
}
