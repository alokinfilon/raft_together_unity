using System.Collections.Generic;
using System.IO;
using Game.Core.Profile;
using Game.Gameplay.Content;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>What the player earns and spends: the stars each level asks for, and the things
    /// to wear. Written here once, so the assets can always be made again from this file.</summary>
    public static class ProgressionContent
    {
        /// <summary>Hits allowed for the second star, and the seconds for the third. The seconds are
        /// about four tenths over what the test bot needs on a clean line.</summary>
        static readonly Dictionary<string, (int Hits, float Par)> Stars = new Dictionary<string, (int, float)>
        {
            ["level_greybox_01"] = (6, 175f),
            ["level_greybox_02"] = (5, 180f),
            ["level_greybox_03"] = (4, 190f),
            ["level_demo_wheel"] = (3, 45f),
            ["level_demo_swing"] = (3, 45f),
        };

        struct Piece
        {
            public string Id, Slot;
            public int Price;
            public Color Tint;
            public HatKind Hat;
        }

        static Piece Tube(string id, int price, Color tint) => new Piece { Id = "tube." + id, Slot = CosmeticSlots.Tube, Price = price, Tint = tint };
        static Piece Fur(string id, int price, Color tint) => new Piece { Id = "fur." + id, Slot = CosmeticSlots.Fur, Price = price, Tint = tint };
        static Piece Hat(string id, int price, HatKind kind, Color colour) =>
            new Piece { Id = "hat." + id, Slot = CosmeticSlots.Hat, Price = price, Tint = colour, Hat = kind };

        static readonly Piece[] Stock =
        {
            Tube("plain", 0, Color.white),
            Tube("sunset", 40, new Color(1f, 0.62f, 0.45f)),
            Tube("lagoon", 40, new Color(0.45f, 0.85f, 1f)),
            Tube("berry", 60, new Color(0.9f, 0.45f, 0.85f)),
            Tube("mint", 60, new Color(0.55f, 1f, 0.7f)),
            Tube("night", 90, new Color(0.45f, 0.5f, 0.85f)),
            Fur("brown", 0, Color.white),
            Fur("snow", 50, new Color(2.6f, 2.6f, 2.8f)),
            Fur("honey", 50, new Color(1.5f, 1.25f, 0.7f)),
            Fur("slate", 80, new Color(0.7f, 0.78f, 0.95f)),
            Fur("rose", 80, new Color(1.5f, 0.85f, 1f)),
            Hat("none", 0, HatKind.None, Color.white),
            Hat("cap", 80, HatKind.Cap, new Color(0.2f, 0.45f, 0.9f)),
            Hat("cone", 120, HatKind.Cone, new Color(0.95f, 0.35f, 0.6f)),
            Hat("top", 160, HatKind.TopHat, new Color(0.12f, 0.12f, 0.16f)),
            Hat("crown", 300, HatKind.Crown, new Color(1f, 0.82f, 0.15f)),
        };

        /// <summary>Sets what a level asks for its stars. Used by the importer too.</summary>
        public static void ApplyStars(LevelDefinition definition, string file)
        {
            if (!Stars.TryGetValue(file, out var target)) return;
            Serialized.Set(definition, "_starMaxHits", target.Hits);
            Serialized.Set(definition, "_starParSeconds", target.Par);
            EditorUtility.SetDirty(definition);
        }

        [MenuItem("Raft/Build stars and shop content")]
        public static void Apply()
        {
            Directory.CreateDirectory(ContentPaths.Cosmetics);
            AssetDatabase.Refresh();
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);
            foreach (var file in Stars.Keys)
            {
                var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(ContentPaths.LevelDefinitions + file + ".asset");
                if (level != null) ApplyStars(level, file);
            }

            var cosmetics = new List<CosmeticDefinition>();
            foreach (var piece in Stock)
            {
                var path = ContentPaths.Cosmetics + piece.Id.Replace('.', '_') + ".asset";
                var asset = AssetDatabase.LoadAssetAtPath<CosmeticDefinition>(path);
                if (asset == null)
                {
                    asset = ScriptableObject.CreateInstance<CosmeticDefinition>();
                    AssetDatabase.CreateAsset(asset, path);
                }
                Serialized.Set(asset, "_id", piece.Id);
                Serialized.Set(asset, "_slot", piece.Slot);
                Serialized.Set(asset, "_nameKey", "cosmetic." + piece.Id);
                Serialized.Set(asset, "_price", piece.Price);
                Serialized.Set(asset, "_hat", piece.Hat);
                if (piece.Slot == CosmeticSlots.Hat)
                {
                    Serialized.Set(asset, "_tint", Color.white);
                    Serialized.Set(asset, "_hatColour", piece.Tint);
                }
                else Serialized.Set(asset, "_tint", piece.Tint);
                EditorUtility.SetDirty(asset);
                cosmetics.Add(asset);
            }
            Serialized.SetList(catalogue, "_cosmetics", cosmetics);
            EditorUtility.SetDirty(catalogue);
            AssetDatabase.SaveAssets();
        }
    }
}
