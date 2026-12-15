using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Gameplay.Contacts;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using Game.Gameplay.Vehicle;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor.Build
{
    /// <summary>Builds the level prefabs and definitions from what Tools/export_levels.gd wrote.
    /// Godot's forward is -Z and Unity's is +Z, so everything is mirrored in Z.</summary>
    public static class LevelImporter
    {
        const string Source = "Tools/godot-export/";
        const string Root = "Assets/_Project/";
        const string Meshes = Root + "Art/Levels/Meshes/";
        const string Materials = Root + "Art/Levels/Materials/";
        const string Textures = Root + "Art/Levels/Textures/";

        static readonly (string File, string Name, bool AlwaysOpen)[] Order =
        {
            ("level_greybox_01", "Practice River", false),
            ("level_greybox_02", "Practice River 2", false),
            ("level_greybox_03", "Practice River 3", false),
            ("level_demo_wheel", "Wheel Demo", true),
            ("level_demo_swing", "Swing Demo", true),
        };

        static readonly Dictionary<string, Mesh> MeshById = new Dictionary<string, Mesh>();
        // what this import made, listed in the catalogue at the end
        static readonly List<HazardDefinition> _hazards = new List<HazardDefinition>();
        static readonly List<PickupDefinition> _pickups = new List<PickupDefinition>();
        static readonly List<TuningProfile> _tunings = new List<TuningProfile>();
        static readonly Dictionary<string, Material[]> MaterialsByMesh = new Dictionary<string, Material[]>();

        [MenuItem("Raft/Import levels from the Godot export")]
        public static void Apply()
        {
            foreach (var folder in new[] { Meshes, Materials, Textures, ContentPaths.LevelPrefabs, ContentPaths.LevelDefinitions,
                ContentPaths.HazardDefinitions, ContentPaths.PickupDefinitions, ContentPaths.TuningProfiles, ContentPaths.Effects, ContentPaths.Cosmetics })
                Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            MeshById.Clear();
            MaterialsByMesh.Clear();
            ImportArt();
            foreach (var picture in new[] { "backdrop", "mark_done", "mark_locked", "thumbnail_placeholder" })
                Picture(picture);
            VfxMaterials();

            var catalogue = Asset<GameCatalogue>(ContentPaths.Catalogue);
            var levels = new List<LevelDefinition>();
            _hazards.Clear();
            _pickups.Clear();
            _tunings.Clear();
            var raft = AssetDatabase.LoadAssetAtPath<RaftDefinition>(RaftSceneSetup.DefinitionPath);
            foreach (var (file, name, open) in Order)
            {
                var data = Read(file);
                BuildLevel(file, data);
                var definition = Asset<LevelDefinition>(ContentPaths.LevelDefinitions + file + ".asset");
                Serialized.Set(definition, "_id", (string)data["id"]);
                Serialized.Set(definition, "_displayName", name);
                var key = file.Substring("level_".Length);
                Serialized.Set(definition, "_nameKey", "level." + key + ".name");
                // the two demos share the picture of the river they were cut from
                Serialized.Set(definition, "_thumbnail", Picture("thumbnail_" + (key.StartsWith("demo") ? "greybox_03" : key)));
                Serialized.Set(definition, "_alwaysOpen", open);
                ProgressionContent.ApplyStars(definition, file);
                Serialized.Set(definition, "_raft", raft);
                Serialized.Set(definition, "_tuning", Tuning((JObject)data["tuning"]));
                Serialized.Set(definition, "_prefab", AssetDatabase.LoadAssetAtPath<GameObject>(ContentPaths.LevelPrefab(file))
                    .GetComponent<LevelRoot>());
                EditorUtility.SetDirty(definition);
                levels.Add(definition);
            }
            Serialized.SetList(catalogue, "_levels", levels);
            Serialized.SetList(catalogue, "_rafts", new List<RaftDefinition> { raft });
            Serialized.SetList(catalogue, "_hazards", _hazards);
            Serialized.SetList(catalogue, "_pickups", _pickups);
            Serialized.SetList(catalogue, "_tunings", _tunings);
            EditorUtility.SetDirty(catalogue);
            AssetDatabase.SaveAssets();
        }

        /// <summary>A picture of the interface, kept at its own size.</summary>
        static Texture2D Picture(string name)
        {
            var path = ContentPaths.Interface + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) return null;
            if (importer.npotScale != TextureImporterNPOTScale.None || importer.mipmapEnabled)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static JObject Read(string name) => JObject.Parse(File.ReadAllText(Source + name + ".json"));

        static T Asset<T>(string path) where T : ScriptableObject
        {
            var found = AssetDatabase.LoadAssetAtPath<T>(path);
            if (found != null) return found;
            found = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(found, path);
            return found;
        }

        static TuningProfile Tuning(JObject data)
        {
            var tuning = Asset<TuningProfile>(ContentPaths.TuningProfiles + ((string)data["id"]).Replace('.', '_') + ".asset");
            Serialized.Set(tuning, "_id", (string)data["id"]);
            Serialized.Set(tuning, "_countdownSeconds", (float)data["countdown_seconds"]);
            Serialized.Set(tuning, "_recoverySeconds", (float)data["recovery_seconds"]);
            Serialized.Set(tuning, "_attemptLimit", (int)data["attempt_limit"]);
            Serialized.Set(tuning, "_winBeatsFail", (bool)data["win_beats_fail"]);
            Serialized.Set(tuning, "_energyMax", (float)data["energy_max"]);
            Serialized.Set(tuning, "_energyStart", (float)data["energy_start"]);
            Serialized.Set(tuning, "_thrustDrainPerSecond", (float)data["thrust_drain_per_second"]);
            Serialized.Set(tuning, "_passiveRegenPerSecond", (float)data["passive_regen_per_second"]);
            Serialized.Set(tuning, "_regenDelaySeconds", (float)data["regen_delay_seconds"]);
            Serialized.Set(tuning, "_minEnergyToThrust", (float)data["min_energy_to_thrust"]);
            Serialized.Set(tuning, "_emptyEnergyEndsRun", (bool)data["empty_energy_ends_run"]);
            EditorUtility.SetDirty(tuning);
            if (!_tunings.Contains(tuning)) _tunings.Add(tuning);
            return tuning;
        }

        // ---- art ------------------------------------------------------------------------------

        static void ImportArt()
        {
            foreach (var file in Directory.GetFiles(Source, "*.png"))
            {
                var to = Textures + Path.GetFileName(file);
                File.Copy(file, to, true);
                AssetDatabase.ImportAsset(to);
                var importer = (TextureImporter)AssetImporter.GetAtPath(to);
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            var described = Read("materials")["materials"].ToDictionary(m => (string)m["id"]);
            var made = described.ToDictionary(pair => pair.Key, pair => MakeMaterial((JObject)pair.Value));

            foreach (var entry in Read("meshes")["meshes"])
            {
                var id = (string)entry["id"];
                var surfaces = (JArray)entry["surfaces"];
                var looks = entry["materials"].Select(m => (JObject)described[(string)m]).ToList();
                MeshById[id] = MakeMesh(id, surfaces, looks);
                MaterialsByMesh[id] = entry["materials"].Select(m => made[(string)m]).ToArray();
            }
        }

        static Material NewMaterial(string path, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("No shader " + shaderName);
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material MakeMaterial(JObject data)
        {
            var path = Materials + (string)data["id"] + ".mat";
            if ((string)data["shader"] == "water")
            {
                var water = NewMaterial(path, "Raft/Water");
                var plain = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/water.mat");
                water.SetTexture("_Noise", plain.GetTexture("_Noise"));
                water.SetTexture("_Ripples", plain.GetTexture("_Ripples"));
                water.SetFloat("_AlongUv", (bool)data["alongUv"] ? 1f : 0f);
                return water;
            }
            if ((string)data["shader"] == "scenery")
            {
                var scenery = NewMaterial(path, "Raft/Scenery");
                var of = data["colour"];
                var paint = new Color((float)of[0], (float)of[1], (float)of[2]).linear;
                scenery.SetVector("_Tint", new Vector4(paint.r, paint.g, paint.b, 1f));
                scenery.enableInstancing = true;
                return scenery;
            }
            var material = NewMaterial(path, "Raft/Flat");
            var c = data["colour"];
            var tint = new Color((float)c[0], (float)c[1], (float)c[2], (float)c[3]).linear;
            material.SetVector("_Tint", new Vector4(tint.r, tint.g, tint.b, 1f));
            material.SetFloat("_Vertex", (bool)data["vertex"] ? 1f : 0f);
            material.SetFloat("_Lit", (bool)data["lit"] ? 1f : 0f);
            material.SetFloat("_Cull", (float)((bool)data["both"] ? CullMode.Off : CullMode.Back));
            var texture = (string)data["texture"];
            material.SetTexture("_BaseMap",
                string.IsNullOrEmpty(texture) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + texture));
            material.enableInstancing = true;
            return material;
        }

        static Mesh MakeMesh(string id, JArray surfaces, List<JObject> looks)
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var colours = new List<Color>();
            var parts = new List<int[]>();
            for (var part = 0; part < surfaces.Count; part++)
            {
                var surface = surfaces[part];
                var first = points.Count;
                var v = surface["v"].Select(t => (float)t).ToArray();
                for (var i = 0; i < v.Length; i += 3) points.Add(new Vector3(v[i], v[i + 1], -v[i + 2]));
                var count = points.Count - first;
                var n = surface["n"]?.Select(t => (float)t).ToArray();
                for (var i = 0; i < count; i++)
                    normals.Add(n != null ? new Vector3(n[i * 3], n[i * 3 + 1], -n[i * 3 + 2]) : Vector3.up);
                var uv = surface["uv"]?.Select(t => (float)t).ToArray();
                var metres = (bool)looks[part]["alongUv"]; // water UVs are distances, not a picture
                for (var i = 0; i < count; i++)
                    uvs.Add(uv == null ? Vector2.zero : new Vector2(uv[i * 2], metres ? uv[i * 2 + 1] : 1f - uv[i * 2 + 1]));
                var c = surface["c"]?.Select(t => (float)t).ToArray();
                var srgb = (bool)looks[part]["vertexSrgb"];
                for (var i = 0; i < count; i++)
                {
                    var colour = c == null ? Color.white : new Color(c[i * 4], c[i * 4 + 1], c[i * 4 + 2], c[i * 4 + 3]);
                    colours.Add(srgb ? colour.linear : colour);
                }
                // mirroring the coordinates and the handedness together leaves the winding as it was
                parts.Add(surface["i"].Select(t => first + (int)t).ToArray());
            }
            var path = Meshes + id + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = id;
            mesh.indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            // the scenery is most of the triangles: no UVs, and a byte for each part of a colour,
            // left as seen on screen for its shader to bring to light
            if (looks.All(look => (string)look["shader"] == "scenery"))
                mesh.SetColors(colours.Select(one => (Color32)one.gamma).ToList());
            else
            {
                mesh.SetUVs(0, uvs);
                mesh.SetColors(colours);
            }
            mesh.subMeshCount = parts.Count;
            for (var part = 0; part < parts.Count; part++) mesh.SetTriangles(parts[part], part);
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static void VfxMaterials()
        {
            const string disc = ContentPaths.Effects + "disc.png";
            var picture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (var y = 0; y < 64; y++)
                for (var x = 0; x < 64; x++)
                {
                    var from = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f));
                    picture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((31f - from) / 3f)));
                }
            File.WriteAllBytes(disc, picture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(disc);
            NewMaterial(ContentPaths.Effects + "Particle.mat", "Raft/Soft")
                .SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(disc));
            NewMaterial(ContentPaths.Effects + "Ripple.mat", "Raft/Soft");
        }

        // ---- levels ---------------------------------------------------------------------------

        static void BuildLevel(string file, JObject data)
        {
            var nodes = new Dictionary<JObject, GameObject>();
            var root = Build(data, null, false, nodes);
            foreach (var pair in nodes) Wire(pair.Key, pair.Value);
            MoverBodies.Ensure(root);
            PrefabUtility.SaveAsPrefabAsset(root, ContentPaths.LevelPrefab(file));
            UnityEngine.Object.DestroyImmediate(root);
        }

        /// <summary>First pass: the objects, their places, colliders, meshes and components.</summary>
        static GameObject Build(JObject data, Transform parent, bool inArea, Dictionary<JObject, GameObject> nodes)
        {
            var made = new GameObject((string)data["name"]);
            nodes[data] = made;
            if (parent != null) made.transform.SetParent(parent, false);
            if (data["t"] is JArray t) Place(made.transform, t.Select(x => (float)x).ToArray());
            var type = (string)data["type"];
            if (type == "Area3D") inArea = true;
            else if (type == "StaticBody3D") inArea = false;

            switch ((string)data["script"])
            {
                case "level_root": made.AddComponent<LevelRoot>(); break;
                case "hazard_component": made.AddComponent<HazardZone>(); break;
                case "pickup_component": made.AddComponent<PickupZone>(); break;
                case "checkpoint_marker": made.AddComponent<CheckpointMarker>(); break;
                case "finish_zone": made.AddComponent<FinishZone>(); break;
                case "linear_mover_component": made.AddComponent<LinearMover>(); break;
                case "swing_mover_component": made.AddComponent<SwingMover>(); break;
                case "turn_mover_component": made.AddComponent<TurnMover>(); break;
                case "spinner": made.AddComponent<Spinner>(); break;
                case "": case "roller_row": break;
                default: throw new InvalidOperationException("Unknown script " + data["script"]);
            }
            if (data["shape"] is JObject shape) Collide(made, shape, inArea);
            if (data["mesh"] != null)
            {
                var id = (string)data["mesh"];
                made.AddComponent<MeshFilter>().sharedMesh = MeshById[id];
                var renderer = made.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = MaterialsByMesh[id];
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            Scenery(made, data);
            foreach (JObject child in (JArray)data["children"]) Build(child, made.transform, inArea, nodes);
            if (data["visible"] != null && !(bool)data["visible"]) made.SetActive(false);
            return made;
        }

        static void Scenery(GameObject on, JObject data)
        {
            var many = data["multi"] as JObject;
            if (many == null && data["range"] == null) return;
            var piece = on.AddComponent<SceneryPiece>();
            var range = data["range"] != null ? (float)data["range"] : 0f;
            if (many == null)
            {
                piece.Define(range, on.GetComponent<Renderer>(), null, null, null);
                return;
            }
            var id = (string)many["mesh"];
            var places = new Matrix4x4[0];
            var t = many["t"].Select(x => (float)x).ToArray();
            places = new Matrix4x4[t.Length / 12];
            for (var i = 0; i < places.Length; i++)
            {
                var k = i * 12;
                // mirrored in Z on both sides, as Place does
                places[i] = new Matrix4x4(
                    new Vector4(t[k], t[k + 1], -t[k + 2], 0f),
                    new Vector4(t[k + 3], t[k + 4], -t[k + 5], 0f),
                    new Vector4(-t[k + 6], -t[k + 7], t[k + 8], 0f),
                    new Vector4(t[k + 9], t[k + 10], -t[k + 11], 1f));
            }
            piece.Define(range, null, MeshById[id], MaterialsByMesh[id][0], places);
        }

        static void Place(Transform to, float[] t)
        {
            // columns of the basis, mirrored on both sides
            var x = new Vector3(t[0], t[1], -t[2]);
            var y = new Vector3(t[3], t[4], -t[5]);
            var z = new Vector3(-t[6], -t[7], t[8]);
            to.localPosition = new Vector3(t[9], t[10], -t[11]);
            to.localRotation = Quaternion.LookRotation(z.normalized, y.normalized);
            var flipped = Vector3.Dot(Vector3.Cross(x, y), z) < 0f ? -1f : 1f;
            to.localScale = new Vector3(x.magnitude * flipped, y.magnitude, z.magnitude);
        }

        static void Collide(GameObject on, JObject shape, bool trigger)
        {
            Collider collider;
            switch ((string)shape["kind"])
            {
                case "box":
                    var box = on.AddComponent<BoxCollider>();
                    var size = shape["size"];
                    box.size = new Vector3((float)size[0], (float)size[1], (float)size[2]);
                    collider = box;
                    break;
                case "sphere":
                    var sphere = on.AddComponent<SphereCollider>();
                    sphere.radius = (float)shape["radius"];
                    collider = sphere;
                    break;
                case "capsule":
                    var capsule = on.AddComponent<CapsuleCollider>();
                    capsule.radius = (float)shape["radius"];
                    capsule.height = (float)shape["height"];
                    collider = capsule;
                    break;
                case "cylinder":
                    var cylinder = on.AddComponent<MeshCollider>();
                    cylinder.sharedMesh = Cylinder((float)shape["radius"], (float)shape["height"]);
                    cylinder.convex = true;
                    collider = cylinder;
                    break;
                default: throw new InvalidOperationException("Unknown shape " + shape["kind"]);
            }
            collider.isTrigger = trigger;
            if (!trigger) collider.sharedMaterial = RaftSceneSetup.Slippery();
        }

        static Mesh Cylinder(float radius, float height)
        {
            var path = Meshes + FormattableString.Invariant($"cylinder_{radius:0.###}_{height:0.###}.asset");
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            const int sides = 20;
            var points = new Vector3[sides * 2];
            var indices = new List<int>();
            for (var i = 0; i < sides; i++)
            {
                var turn = Mathf.PI * 2f * i / sides;
                var at = new Vector3(Mathf.Cos(turn) * radius, height / 2f, Mathf.Sin(turn) * radius);
                points[i] = at;
                points[i + sides] = at - Vector3.up * height;
                var next = (i + 1) % sides;
                indices.AddRange(new[] { i, next, i + sides, next, next + sides, i + sides });
                if (i > 0 && i < sides - 1) indices.AddRange(new[] { 0, next, i, sides, sides + i, sides + next });
            }
            mesh = new Mesh { vertices = points, triangles = indices.ToArray() };
            mesh.RecalculateNormals();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>Second pass: values and references, once every object exists.</summary>
        static void Wire(JObject data, GameObject on)
        {
            var props = data["props"] as JObject;
            if (props == null) return;

            T At<T>(Transform from, JToken path) where T : Component
            {
                if (path == null || path.Type == JTokenType.Null || (string)path == "") return null;
                var found = (string)path == "." ? from : from.Find((string)path);
                if (found == null) throw new InvalidOperationException($"{on.name}: nothing at {path}");
                return typeof(T) == typeof(Transform) ? (T)(Component)found
                    : found.GetComponent<T>() ?? throw new InvalidOperationException($"{on.name}: {path} is no {typeof(T).Name}");
            }
            List<T> All<T>(string name) where T : Component =>
                props[name].Select(path => At<T>(on.transform, path)).ToList();

            switch ((string)data["script"])
            {
                case "level_root":
                    var level = on.GetComponent<LevelRoot>();
                    Serialized.Set(level, "_start", At<Transform>(on.transform, props["start"]));
                    Serialized.Set(level, "_finish", At<FinishZone>(on.transform, props["finish"]));
                    Serialized.SetList(level, "_checkpoints", All<CheckpointMarker>("checkpoints"));
                    Serialized.SetList(level, "_hazards", All<HazardZone>("hazards"));
                    Serialized.SetList(level, "_pickups", All<PickupZone>("pickups"));
                    Serialized.SetList(level, "_spawners", All<Spawner>("spawners"));
                    Serialized.SetList(level, "_movers", All<RunMover>("movers"));
                    Serialized.SetList(level, "_waypoints", All<Transform>("waypoints"));
                    var b = props["play_bounds"].Select(x => (float)x).ToArray();
                    var size = new Vector3(b[3], b[4], b[5]);
                    Serialized.Set(level, "_playBounds", new Bounds(new Vector3(b[0] + b[3] / 2f, b[1] + b[4] / 2f, -(b[2] + b[5] / 2f)), size));
                    break;
                case "hazard_component":
                    Serialized.Set(on.GetComponent<HazardZone>(), "_definition", Hazard((JObject)props["definition"]));
                    break;
                case "pickup_component":
                    Serialized.Set(on.GetComponent<PickupZone>(), "_definition", Pickup((JObject)props["definition"]));
                    break;
                case "checkpoint_marker":
                    Serialized.Set(on.GetComponent<CheckpointMarker>(), "_index", (int)props["index"]);
                    break;
                case "swing_mover_component":
                    var swing = on.GetComponent<SwingMover>();
                    Period(swing, props);
                    Serialized.Set(swing, "_swings", At<Transform>(on.transform, props["swings"]));
                    Serialized.Set(swing, "_amplitude", (float)props["amplitude"]);
                    Serialized.Set(swing, "_reach", (float)props["reach"]);
                    break;
                case "turn_mover_component":
                    var turn = on.GetComponent<TurnMover>();
                    Period(turn, props);
                    Serialized.Set(turn, "_turns", At<Transform>(on.transform, props["turns"]));
                    Serialized.Set(turn, "_reach", (float)props["reach"]);
                    break;
                case "linear_mover_component":
                    var line = on.GetComponent<LinearMover>();
                    Period(line, props);
                    var travel = props["travel"];
                    Serialized.Set(line, "_travel", new Vector3((float)travel[0], (float)travel[1], -(float)travel[2]));
                    break;
                case "spinner":
                    Serialized.Set(on.GetComponent<Spinner>(), "_speed", (float)props["speed"]);
                    break;
            }
        }

        static void Period(RunMover mover, JObject props)
        {
            Serialized.Set(mover, "_periodSeconds", (float)props["period_seconds"]);
            Serialized.Set(mover, "_phase", (float)props["phase"]);
        }

        static HazardDefinition Hazard(JObject data)
        {
            var id = (string)data["id"];
            var path = ContentPaths.HazardDefinitions + id.Replace('.', '_') + ".asset";
            var hazard = Asset<HazardDefinition>(path);
            Serialized.Set(hazard, "_id", id);
            Serialized.Set(hazard, "_outOfBounds", (bool)data["out_of_bounds"]);
            Serialized.Set(hazard, "_blasts", (bool)data["blasts"]);
            Serialized.Set(hazard, "_energyDelta", (float)data["energy_delta"]);
            Serialized.Set(hazard, "_cue", (string)data["cue"]);
            EditorUtility.SetDirty(hazard);
            if (!_hazards.Contains(hazard)) _hazards.Add(hazard);
            return hazard;
        }

        static PickupDefinition Pickup(JObject data)
        {
            var id = (string)data["id"];
            var pickup = Asset<PickupDefinition>(ContentPaths.PickupDefinitions + id.Replace('.', '_') + ".asset");
            Serialized.Set(pickup, "_id", id);
            Serialized.Set(pickup, "_energyDelta", (float)data["energy_delta"]);
            Serialized.Set(pickup, "_cue", (string)data["cue"]);
            EditorUtility.SetDirty(pickup);
            if (!_pickups.Contains(pickup)) _pickups.Add(pickup);
            return pickup;
        }
    }
}
