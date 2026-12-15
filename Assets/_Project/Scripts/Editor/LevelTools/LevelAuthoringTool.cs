using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Editor.Build;
using Game.Gameplay.Contacts;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.LevelTools
{
    /// <summary>Makes a new level from the template: a prefab, a definition with a free id, a place in the
    /// catalogue and a name in the text table, so a level needs assets only and no script change.</summary>
    public static class LevelAuthoringTool
    {
        public const string TemplatePath = "Assets/_Project/Prefabs/Levels/_Template/level_template.prefab";
        public const string IdPrefix = "level.new.";

        /// <summary>The lowest <c>level.new.NN</c> that is neither in the catalogue nor retired.</summary>
        public static string NextFreeId(GameCatalogue catalogue)
        {
            var taken = new HashSet<string>(catalogue.Levels.Where(one => one != null).Select(one => one.Id));
            foreach (var id in catalogue.RetiredIds) taken.Add(id);
            for (var number = 1; ; number++)
            {
                var id = IdPrefix + number.ToString("00");
                if (!taken.Contains(id)) return id;
            }
        }

        [MenuItem("Raft/Levels/Make the level template")]
        public static void MakeTemplate() => EnsureTemplate();

        /// <summary>The prefab every new level starts from: a straight calm course with a start, a
        /// checkpoint, a coin, a finish and waypoints, inside its play bounds. It is rebuilt only when missing.</summary>
        public static GameObject EnsureTemplate()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(TemplatePath);
            if (existing != null) return existing;
            Directory.CreateDirectory(Path.GetDirectoryName(TemplatePath));
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);
            var root = new GameObject("level_template");
            var level = root.AddComponent<LevelRoot>();
            Transform At(string name, Vector3 position)
            {
                var node = new GameObject(name).transform;
                node.SetParent(root.transform, false);
                node.position = position;
                return node;
            }
            T Zone<T>(string name, Vector3 position, Vector3 size, int index = 0) where T : ContactZone
            {
                var node = At(name, position);
                var zone = node.gameObject.AddComponent<T>();
                var box = node.gameObject.AddComponent<BoxCollider>();
                box.isTrigger = true;
                box.size = size;
                if (zone is CheckpointMarker) Serialized.Set(zone, "_index", index);
                return zone;
            }

            var start = At("Start", new Vector3(0f, 0f, 2f));
            var finish = Zone<FinishZone>("Finish", new Vector3(0f, 0f, 170f), new Vector3(20f, 4f, 8f));
            var checkpoint = Zone<CheckpointMarker>("Checkpoint0", new Vector3(0f, 0f, 90f), new Vector3(20f, 4f, 8f));
            var coin = Zone<PickupZone>("Coin0", new Vector3(0f, 0f, 40f), new Vector3(2f, 2f, 2f));
            if (catalogue != null && catalogue.Pickups.Count > 0) Serialized.Set(coin, "_definition", catalogue.Pickups[0]);
            var waypoints = new List<Transform> { At("Waypoint0", new Vector3(0f, 0f, 5f)), At("Waypoint1", new Vector3(0f, 0f, 90f)), At("Waypoint2", new Vector3(0f, 0f, 168f)) };
            Serialized.Set(level, "_start", start);
            Serialized.Set(level, "_finish", finish);
            Serialized.SetList(level, "_checkpoints", new List<CheckpointMarker> { checkpoint });
            Serialized.SetList(level, "_pickups", new List<PickupZone> { coin });
            Serialized.SetList(level, "_waypoints", waypoints);
            GameLayers.Put(finish.gameObject, GameLayers.Finish);
            GameLayers.Put(checkpoint.gameObject, GameLayers.Checkpoint);
            GameLayers.Put(coin.gameObject, GameLayers.Pickup);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, TemplatePath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        [MenuItem("Raft/Levels/New level from the template")]
        public static void CreateNext()
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);
            Create(NextFreeId(catalogue), "New level");
        }

        /// <summary>Makes the prefab and the definition, lists the level last in the catalogue, and writes
        /// its name to the text table. It passes the validator as it stands; the author then moves things.</summary>
        public static LevelDefinition Create(string id, string displayName)
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);
            if (catalogue.Levels.Any(one => one != null && one.Id == id) || catalogue.RetiredIds.Contains(id))
                throw new System.InvalidOperationException($"The id {id} is already taken or was retired");
            EnsureTemplate();
            var file = id.Replace('.', '_');
            var prefabPath = ContentPaths.LevelPrefab(file);
            if (!AssetDatabase.CopyAsset(TemplatePath, prefabPath)) throw new System.InvalidOperationException("Could not copy the template");
            var definition = ScriptableObject.CreateInstance<LevelDefinition>();
            Directory.CreateDirectory(ContentPaths.LevelDefinitions);
            AssetDatabase.CreateAsset(definition, ContentPaths.LevelDefinitions + file + ".asset");
            var key = "level." + file.Substring("level_".Length) + ".name";
            Serialized.Set(definition, "_id", id);
            Serialized.Set(definition, "_displayName", displayName);
            Serialized.Set(definition, "_nameKey", key);
            Serialized.Set(definition, "_thumbnail", AssetDatabase.LoadAssetAtPath<Texture2D>(ContentPaths.Interface + "thumbnail_placeholder.png"));
            Serialized.Set(definition, "_raft", catalogue.Rafts.Count > 0 ? catalogue.Rafts[0] : null);
            Serialized.Set(definition, "_tuning", catalogue.Tunings.Count > 0 ? catalogue.Tunings[0] : null);
            Serialized.Set(definition, "_prefab", AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath).GetComponent<LevelRoot>());
            Serialized.Set(definition, "_starMaxHits", 5);
            Serialized.Set(definition, "_starParSeconds", 120f);
            var edit = new SerializedObject(definition);
            var block = edit.FindProperty("_targets");
            block.FindPropertyRelative("_band").intValue = 1;
            block.FindPropertyRelative("_minSeconds").floatValue = 60f;
            block.FindPropertyRelative("_maxSeconds").floatValue = 180f;
            block.FindPropertyRelative("_expectedHits").intValue = 5;
            edit.ApplyModifiedPropertiesWithoutUndo();
            var levels = catalogue.Levels.ToList();
            levels.Add(definition);
            Serialized.SetList(catalogue, "_levels", levels);
            var table = File.ReadAllText(ContentPaths.TextTable);
            File.WriteAllText(ContentPaths.TextTable, (table.EndsWith("\n") ? table : table + "\n") + $"{key},{displayName}\n");
            EditorUtility.SetDirty(definition);
            EditorUtility.SetDirty(catalogue);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(ContentPaths.TextTable);
            return definition;
        }

        /// <summary>Takes a level made by <see cref="Create"/> away again. With <paramref name="reserve"/>
        /// its id goes on the retired list so it can never be given to anything else.</summary>
        public static void Remove(string id, bool reserve)
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);
            var definition = catalogue.Levels.FirstOrDefault(one => one != null && one.Id == id);
            if (definition == null) return;
            var file = id.Replace('.', '_');
            Serialized.SetList(catalogue, "_levels", catalogue.Levels.Where(one => one != definition).ToList());
            if (reserve)
            {
                var retired = catalogue.RetiredIds.ToList();
                retired.Add(id);
                Serialized.SetStrings(catalogue, "_retiredIds", retired);
            }
            var key = definition.NameKey + ",";
            AssetDatabase.DeleteAsset(AssetDatabase.GetAssetPath(definition));
            AssetDatabase.DeleteAsset(ContentPaths.LevelPrefab(file));
            var lines = File.ReadAllLines(ContentPaths.TextTable).Where(line => !line.StartsWith(key)).ToArray();
            File.WriteAllText(ContentPaths.TextTable, string.Join("\n", lines) + "\n");
            EditorUtility.SetDirty(catalogue);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(ContentPaths.TextTable);
        }
    }
}
