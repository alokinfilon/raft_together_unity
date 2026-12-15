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
            Assert.That(QualityTier.Choose(0, "", true, 2048, 8, "", null, out _).Level, Is.EqualTo(TierLevel.Low));
            Assert.That(QualityTier.Choose(0, "", true, 6000, 4, "", null, out _).Level, Is.EqualTo(TierLevel.Low));
            Assert.That(QualityTier.Choose(0, "", true, 6000, 8, "", null, out _).Level, Is.EqualTo(TierLevel.Standard));
            Assert.That(QualityTier.Choose(0, "", false, 1024, 2, "", null, out _).Level, Is.EqualTo(TierLevel.Standard), "a computer");
            Assert.That(QualityTier.Low.RenderScale, Is.LessThan(QualityTier.Standard.RenderScale));
            Assert.That(QualityTier.Low.MaxFrameRate, Is.LessThanOrEqualTo(QualityTier.Standard.MaxFrameRate));
        }

        static QualityTier Pick(int choice = 0, string model = "phone", bool mobile = true, int memory = 6000,
            int cores = 8, string gpu = "Adreno (TM) 740", DeviceException[] list = null) =>
            QualityTier.Choose(choice, model, mobile, memory, cores, gpu, list, out _);

        [Test]
        public void ThePlayersChoiceBeatsEverythingElse()
        {
            Assert.That(Pick(choice: 1).Level, Is.EqualTo(TierLevel.Low));
            Assert.That(Pick(choice: 2, memory: 1000).Level, Is.EqualTo(TierLevel.Standard));
            Assert.That(Pick(choice: 2, list: new[] { new DeviceException("phone", TierLevel.Low) }).Level, Is.EqualTo(TierLevel.Standard));
        }

        [Test]
        public void ADeviceOnTheExceptionListGetsItsTierWhateverItsNumbersSay()
        {
            var list = new[] { new DeviceException("Hot Phone", TierLevel.Low) };
            Assert.That(Pick(model: "ACME Hot Phone 5", list: list).Level, Is.EqualTo(TierLevel.Low));
            Assert.That(Pick(model: "Other", list: list).Level, Is.EqualTo(TierLevel.Standard));
        }

        [Test]
        public void APhoneThatCannotSayWhatItHasIsLowAndAWeakChipIsLow()
        {
            Assert.That(Pick(memory: 0).Level, Is.EqualTo(TierLevel.Low));
            Assert.That(Pick(memory: 3500).Level, Is.EqualTo(TierLevel.Low), "at the weak limit");
            Assert.That(Pick(memory: 3600).Level, Is.EqualTo(TierLevel.Standard));
            Assert.That(Pick(gpu: "Mali-T720").Level, Is.EqualTo(TierLevel.Low));
        }

        [Test]
        public void LowDrawsAtEightyPercentWithNoRealTimeShadows()
        {
            Assert.That(QualityTier.Low.RenderScale, Is.EqualTo(0.8f));
            Assert.That(QualityTier.Low.ShadowDistance, Is.EqualTo(0f));
            Assert.That(QualityTier.Low.ParticleScale, Is.EqualTo(0.6f));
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
