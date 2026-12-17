using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.LevelTools
{
    /// <summary>Makes <c>level_env_01</c>: the course of the first practice river, dressed with the
    /// models bought for the new surroundings. The old level is only read, never changed. Every
    /// model is drawn the way the old scenery is (one mesh, one material, many places), so the
    /// scenery stays looks only, with no colliders and no particles.</summary>
    public static class EnvironmentLevelBuilder
    {
        const string From = "Assets/_Project/Prefabs/Levels/level_greybox_01.prefab";
        public const string To = "Assets/_Project/Prefabs/Levels/level_env_01.prefab";
        const string Models = "Assets/_Project/Art/Environment";
        const string Made = "Assets/_Project/Art/Environment/Materials";
        const float Chunk = 150f;        // metres of river in one piece
        const float Range = 170f;        // metres from the camera
        const float StepLength = 30f;
        const float TrisPerStep = 4000f; // about 13,000 per 100 m of river
        const float RiverHalf = 11f;

        enum Kind { Tree, Bush, Rock, Flower, Cliff, Prop }

        sealed class Model
        {
            public string Name;
            public Kind Kind;
            public List<Part> Parts = new List<Part>();
            public int Triangles;
        }

        struct Part
        {
            public Mesh Mesh;
            public int Submesh;
            public Material Material;
            public Matrix4x4 Local;
        }

        /// <summary>Which model goes where, by the name of its prefab. Anything not named is left out.</summary>
        static Kind? Classify(string name)
        {
            var n = name.ToLowerInvariant();
            if (n.Contains("bridge") || n.Contains("raft_") || n.Contains("crab") || n.Contains("fish")
                || n.Contains("seaweed") || n.Contains("climbing") || n.Contains("planter") || n.Contains("dock")
                || n.Contains("planks") || n.Contains("hull") || n.Contains("sail") || n.Contains("v1")
                || n.StartsWith("tree_04")) return null; // its pale peach leaves read as white under the flat light and haze
            if (n.Contains("cliff") || n.Contains("mountain")) return Kind.Cliff;
            if (n.Contains("rock")) return Kind.Rock;
            if (n.Contains("tree") || n.Contains("spruce")) return Kind.Tree;
            if (n.Contains("bush")) return Kind.Bush;
            if (n.Contains("flower") || n.Contains("grass") || n.Contains("poppy") || n.Contains("dandelion")) return Kind.Flower;
            if (n.Contains("lamp") || n.Contains("boat")) return Kind.Prop;
            return null;
        }

        static readonly HashSet<string> Skipped = new HashSet<string>();

        [MenuItem("Raft/Build environment level")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            if (!AssetDatabase.IsValidFolder(Made)) AssetDatabase.CreateFolder(Models, "Materials");
            var models = LoadModels();
            if (models.Count == 0) throw new InvalidOperationException("No environment models found under " + Models);
            

            var root = PrefabUtility.LoadPrefabContents(From);
            try
            {
                root.name = "level_env_01";
                var scenery = root.transform.Find("Scenery");
                if (scenery == null) throw new InvalidOperationException("The old level has no Scenery node");
                // the ground and the water's edge are the banks themselves; everything standing on them is replaced
                for (var i = scenery.childCount - 1; i >= 0; i--)
                {
                    var old = scenery.GetChild(i).gameObject;
                    if (old.name.StartsWith("Land") || old.name.StartsWith("Shore")) continue;
                    UnityEngine.Object.DestroyImmediate(old);
                }

                var level = root.GetComponent<LevelRoot>();
                var line = level.Waypoints.Select(w => w.position).OrderBy(p => p.z).ToList();
                var report = Dress(scenery, models, line);
                SharkPlacer.Add(root); // the swimming shark is scenery too, so a rebuilt level keeps it
                PrefabUtility.SaveAsPrefabAsset(root, To);
                File.WriteAllText("Logs/environment-level.txt", report);
                Debug.Log(report);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Tidy();
            Register();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public const string Id = "level.env.01";
        const string DefinitionPath = "Assets/_Project/Data/Levels/level_env_01.asset";

        /// <summary>Lists the level as the sixth in the catalogue. It is the first practice river's course, so it takes that
        /// level's tuning, raft, tutorial-free targets and stars; only the name, picture and scenery differ. It is open from the
        /// start, like the demos, so it can be played beside the others. Safe to run again.</summary>
        static void Register()
        {
            var original = AssetDatabase.LoadAssetAtPath<LevelDefinition>("Assets/_Project/Data/Levels/level_greybox_01.asset");
            var definition = AssetDatabase.LoadAssetAtPath<LevelDefinition>(DefinitionPath);
            if (definition == null)
            {
                definition = UnityEngine.Object.Instantiate(original);
                AssetDatabase.CreateAsset(definition, DefinitionPath);
            }
            Game.Editor.Build.Serialized.Set(definition, "_id", Id);
            Game.Editor.Build.Serialized.Set(definition, "_displayName", "Meadow River");
            Game.Editor.Build.Serialized.Set(definition, "_nameKey", "level.env_01.name");
            Game.Editor.Build.Serialized.Set(definition, "_alwaysOpen", true);
            Game.Editor.Build.Serialized.Set(definition, "_tutorial", (UnityEngine.Object)null); // the first river carries the tutorial
            Game.Editor.Build.Serialized.Set(definition, "_prefab", AssetDatabase.LoadAssetAtPath<GameObject>(To).GetComponent<LevelRoot>());
            EditorUtility.SetDirty(definition);

            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(Game.Editor.Build.ContentPaths.Catalogue);
            var data = new SerializedObject(catalogue);
            var list = data.FindProperty("_levels");
            var listed = false;
            for (var i = 0; i < list.arraySize; i++) listed |= list.GetArrayElementAtIndex(i).objectReferenceValue == definition;
            if (!listed)
            {
                list.InsertArrayElementAtIndex(list.arraySize);
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = definition;
                data.ApplyModifiedProperties();
            }
            EditorUtility.SetDirty(catalogue);
            AssetDatabase.SaveAssets();
            LevelThumbnailRenderer.Render(definition);
        }

        /// <summary>The rules for the project cover every bought file, used or not: small pictures that are not
        /// kept readable, and no shader but ours or the render pipeline's.</summary>
        static void Tidy()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Models }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) continue;
                if (importer.maxTextureSize <= 1024 && !importer.isReadable) continue;
                importer.maxTextureSize = Mathf.Min(importer.maxTextureSize, 1024);
                importer.isReadable = false;
                importer.SaveAndReimport();
            }
            var plain = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { Models }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                var name = material.shader != null ? material.shader.name : "";
                if (name.StartsWith("Raft/") || name.StartsWith("Universal Render Pipeline/")) continue;
                material.shader = plain;
                EditorUtility.SetDirty(material);
            }
        }

        /// <summary>For batch mode: <c>-executeMethod Game.Editor.LevelTools.EnvironmentLevelBuilder.BuildBatch</c>.</summary>
        public static void BuildBatch()
        {
            try { Build(); }
            catch (Exception error) { Debug.LogError(error); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }

        static List<Model> LoadModels()
        {
            var found = new List<Model>();
            Skipped.Clear();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Models }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var name = Path.GetFileNameWithoutExtension(path);
                var kind = Classify(name);
                if (kind == null) { Skipped.Add(name); continue; }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var model = Read(prefab, kind.Value);
                // a model with no mesh is a helper, one that is huge cannot be drawn many times on a phone
                if (model.Parts.Count == 0 || model.Triangles > 8000) { Skipped.Add(name + " (" + model.Triangles + " triangles)"); continue; }
                found.Add(model);
            }
            // every model and part drawn in a stretch of river is a draw call of its own, so each kind keeps a few, spread over the list
            var few = new Dictionary<Kind, int> { [Kind.Tree] = 6, [Kind.Bush] = 4, [Kind.Rock] = 6, [Kind.Flower] = 6, [Kind.Prop] = 2, [Kind.Cliff] = 2 };
            var kept = new List<Model>();
            foreach (var group in found.GroupBy(m => m.Kind))
            {
                var all = group.OrderBy(m => m.Name, StringComparer.Ordinal).ToList();
                var count = Mathf.Min(few[group.Key], all.Count);
                for (var i = 0; i < count; i++) kept.Add(all[i * all.Count / count]);
                foreach (var left in all.Except(kept)) Skipped.Add(left.Name + " (fewer kinds, fewer draw calls)");
            }
            return kept.OrderBy(m => m.Name, StringComparer.Ordinal).ToList();
        }

        static Model Read(GameObject prefab, Kind kind)
        {
            var model = new Model { Name = prefab.name, Kind = kind };
            var renderers = prefab.GetComponentsInChildren<MeshRenderer>(true).ToList();
            // only the nearest level of detail is drawn
            var group = prefab.GetComponentInChildren<LODGroup>(true);
            if (group != null)
            {
                var lods = group.GetLODs();
                if (lods.Length > 0) renderers = lods[0].renderers.OfType<MeshRenderer>().ToList();
            }
            foreach (var renderer in renderers)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null) continue;
                var mesh = filter.sharedMesh;
                var local = prefab.transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                var materials = renderer.sharedMaterials;
                for (var sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
                {
                    if (materials[sub] == null) continue;
                    model.Parts.Add(new Part { Mesh = mesh, Submesh = sub, Material = Ours(materials[sub]), Local = local });
                    model.Triangles += (int)(mesh.GetIndexCount(sub) / 3);
                }
            }
            return model;
        }

        /// <summary>The game's own cheap material for a bought one: its picture and colour, our shader.</summary>
        static Material Ours(Material source)
        {
            var cut = source.HasProperty("_AlphaClip") && source.GetFloat("_AlphaClip") > 0.5f
                      || source.IsKeywordEnabled("_ALPHATEST_ON");
            var path = Made + "/" + Safe(source.name) + (cut ? "_cut" : "") + ".mat";
            var made = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (made != null) return made;
            made = new Material(Shader.Find(cut ? "Raft/Foliage" : "Raft/Flat"));
            var texture = First(source, "_BaseMap", "_MainTex", "_BaseColorMap", "_Albedo");
            made.SetTexture("_BaseMap", texture);
            var colour = Color.white;
            if (source.HasProperty("_BaseColor")) colour = source.GetColor("_BaseColor");
            else if (source.HasProperty("_Color")) colour = source.GetColor("_Color");
            var linear = colour.linear;
            made.SetVector("_Tint", new Vector4(linear.r, linear.g, linear.b, 1f));
            made.SetFloat("_Vertex", 0f);
            made.SetFloat("_Lit", 1f);
            var twoSided = cut || (source.HasProperty("_Cull") && source.GetFloat("_Cull") < 0.5f)
                           || (source.HasProperty("_CullMode") && source.GetFloat("_CullMode") < 0.5f);
            made.SetFloat("_Cull", twoSided ? 0f : 2f);
            if (cut) made.SetFloat("_Cutoff", source.HasProperty("_Cutoff") ? Mathf.Max(0.2f, source.GetFloat("_Cutoff")) : 0.5f);
            made.enableInstancing = true;
            AssetDatabase.CreateAsset(made, path);
            if (texture != null) Cap(AssetDatabase.GetAssetPath(texture));
            return made;
        }

        static Texture First(Material source, params string[] names)
        {
            foreach (var name in names)
                if (source.HasProperty(name) && source.GetTexture(name) != null) return source.GetTexture(name);
            return null;
        }

        /// <summary>The shipped picture is small: at most 1024 on a side, packed for phones.</summary>
        static void Cap(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return;
            importer.maxTextureSize = Mathf.Min(importer.maxTextureSize, 1024);
            importer.textureCompression = TextureImporterCompression.Compressed;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = Mathf.Min(android.maxTextureSize, 1024);
            android.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
        }

        static string Safe(string name) => new string(name.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray());

        /// <summary>Scatters the models along both banks, nearest the water first. The same seed gives the same level.</summary>
        static string Dress(Transform scenery, List<Model> models, List<Vector3> line)
        {
            var random = new System.Random(20261216);
            var byKind = models.GroupBy(m => m.Kind).ToDictionary(g => g.Key, g => g.ToList());
            // what to put in a step of river, and how far from the water's middle
            var plan = new (Kind Kind, float Weight, float Near, float Far, float Scale)[]
            {
                (Kind.Rock, 3f, RiverHalf, RiverHalf + 4f, 1f),
                (Kind.Flower, 6f, RiverHalf + 0.5f, RiverHalf + 9f, 1f),
                (Kind.Bush, 4f, RiverHalf + 2f, RiverHalf + 14f, 1f),
                (Kind.Tree, 4f, RiverHalf + 6f, RiverHalf + 30f, 1f),
                (Kind.Prop, 0.4f, RiverHalf + 1f, RiverHalf + 5f, 1f),
                (Kind.Cliff, 0.3f, RiverHalf + 95f, RiverHalf + 125f, 3f),
            };
            var places = new Dictionary<(int Chunk, Mesh Mesh, int Sub, Material Material), List<Matrix4x4>>();
            var total = plan.Sum(p => p.Weight);
            var triangles = 0L;
            var count = 0;
            var length = line.Last().z;
            for (var z = 0f; z < length; z += StepLength)
            {
                var budget = TrisPerStep;
                for (var attempt = 0; attempt < 140 && budget > 0f; attempt++)
                {
                    var pick = (float)random.NextDouble() * total;
                    var row = plan[0];
                    foreach (var p in plan) { if (pick < p.Weight) { row = p; break; } pick -= p.Weight; }
                    if (!byKind.TryGetValue(row.Kind, out var options)) continue;
                    var model = options[random.Next(options.Count)];
                    var scale = row.Scale * (0.8f + 0.5f * (float)random.NextDouble());
                    var cost = (float)model.Triangles;
                    if (cost > budget) continue;
                    var at = z + (float)random.NextDouble() * StepLength;
                    var side = random.Next(2) == 0 ? -1f : 1f;
                    var away = row.Near + (float)random.NextDouble() * (row.Far - row.Near);
                    var centre = Centre(line, at);
                    var position = new Vector3(centre.x + side * away, 0f, at);
                    var yaw = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f);
                    var world = Matrix4x4.TRS(position, yaw, Vector3.one * scale);
                    var chunk = Mathf.FloorToInt(at / Chunk);
                    foreach (var part in model.Parts)
                    {
                        var key = (chunk, part.Mesh, part.Submesh, part.Material);
                        if (!places.TryGetValue(key, out var list)) places[key] = list = new List<Matrix4x4>();
                        list.Add(world * part.Local);
                    }
                    budget -= cost;
                    triangles += model.Triangles;
                    count++;
                }
            }

            var names = new Dictionary<string, int>();
            foreach (var group in places.GroupBy(p => p.Key.Chunk).OrderBy(g => g.Key))
            {
                var centreZ = (group.Key + 0.5f) * Chunk;
                foreach (var entry in group.OrderBy(e => e.Key.Mesh.name, StringComparer.Ordinal).ThenBy(e => e.Key.Sub))
                {
                    var made = new GameObject(Safe(entry.Key.Mesh.name) + "_" + entry.Key.Sub + "_" + group.Key);
                    made.transform.SetParent(scenery, false);
                    made.transform.localPosition = new Vector3(0f, 0f, centreZ);
                    var back = Matrix4x4.Translate(new Vector3(0f, 0f, -centreZ));
                    made.AddComponent<SceneryPiece>().Define(Range, entry.Key.Mesh, entry.Key.Sub, entry.Key.Material,
                        entry.Value.Select(m => back * m).ToArray(), (float)random.NextDouble());
                }
            }
            var pieces = scenery.childCount;
            return "level_env_01: " + count + " models placed, " + triangles + " triangles in all, "
                   + pieces + " pieces, " + models.Count + " models used, " + places.Keys.Select(k => k.Material).Distinct().Count()
                   + " materials.\nUsed: " + string.Join(", ", models.Select(m => m.Name))
                   + "\nLeft out: " + string.Join(", ", Skipped.OrderBy(s => s));
        }

        /// <summary>The middle of the water at a distance down the river.</summary>
        static Vector3 Centre(List<Vector3> line, float z)
        {
            for (var i = 1; i < line.Count; i++)
            {
                if (line[i].z < z) continue;
                var span = Mathf.Max(0.001f, line[i].z - line[i - 1].z);
                return Vector3.Lerp(line[i - 1], line[i], Mathf.Clamp01((z - line[i - 1].z) / span));
            }
            return line.Last();
        }
    }
}
