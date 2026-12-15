using System.Collections.Generic;
using System.Linq;
using Game.Gameplay.Content;
using Game.Gameplay.Vehicle;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>Lists in the catalogue every definition found under Data, in file order, so that
    /// nothing authored is outside the catalogue. The importers do the same for what they make;
    /// this is for content added by hand, and the content check fails when a definition is missing.</summary>
    public static class CatalogueLists
    {
        [MenuItem("Raft/List every definition in the catalogue")]
        public static void Apply()
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);
            Serialized.SetList(catalogue, "_rafts", Found<RaftDefinition>());
            Serialized.SetList(catalogue, "_hazards", Found<HazardDefinition>());
            Serialized.SetList(catalogue, "_pickups", Found<PickupDefinition>());
            Serialized.SetList(catalogue, "_tunings", Found<TuningProfile>());
            EditorUtility.SetDirty(catalogue);
            AssetDatabase.SaveAssets();
            // writes every definition under the new field names, so the old names can be dropped later
            AssetDatabase.ForceReserializeAssets(
                AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/_Project/Data" }).Select(AssetDatabase.GUIDToAssetPath));
        }

        /// <summary>Every asset of the type under Data, by path.</summary>
        public static List<T> Found<T>() where T : Object =>
            AssetDatabase.FindAssets("t:" + typeof(T).Name, new[] { "Assets/_Project/Data" })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, System.StringComparer.Ordinal)
                .Select(AssetDatabase.LoadAssetAtPath<T>).Where(one => one != null).ToList();
    }
}
