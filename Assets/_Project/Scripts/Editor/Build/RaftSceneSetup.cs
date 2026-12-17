using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using Game.Gameplay.Cameras;
using Game.Gameplay.Vehicle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Game.Editor.Build
{
    /// <summary>Builds the raft prefab and the test course from code, so both can be reviewed and
    /// made again. Running it overwrites them.</summary>
    public static class RaftSceneSetup
    {
        public const string PlayScene = "Assets/_Project/Scenes/Play.unity";
        public const string RaftPrefab = "Assets/_Project/Prefabs/Raft.prefab";
        const string Characters = "Assets/_Project/Art/Characters/";
        const string Water = "Assets/_Project/Art/Water/";
        const string Materials = "Assets/_Project/Art/Materials/";
        public const string DefinitionPath = "Assets/_Project/Data/Rafts/RaftBasic.asset";

        [MenuItem("Raft/Build raft, levels and play scene")]
        public static void Apply()
        {
            foreach (var folder in new[] { "Prefabs", "Data", "Data/Rafts", "Art/Materials", "Scenes" })
                Directory.CreateDirectory("Assets/_Project/" + folder);
            AssetDatabase.Refresh();
            Time.fixedDeltaTime = 0.02f;
            // a frame hitch is not repaid with a burst of ticks
            Time.maximumDeltaTime = 0.1f;

            if (AssetDatabase.LoadAssetAtPath<RaftDefinition>(DefinitionPath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<RaftDefinition>(), DefinitionPath);
            BuildRaft();
            var definition = AssetDatabase.LoadAssetAtPath<RaftDefinition>(DefinitionPath);
            Serialized.Set(definition, "_prefab", AssetDatabase.LoadAssetAtPath<GameObject>(RaftPrefab).GetComponent<RaftMotor>());
            EditorUtility.SetDirty(definition);
            WaterMaterial();
            AssetDatabase.SaveAssets();
            LevelImporter.Apply();
            ProgressionContent.Apply();
            BuildScenes();
        }

        /// <summary>Makes the raft again and points its definition at the new one, touching nothing else.</summary>
        [MenuItem("Raft/Rebuild raft prefab")]
        public static void RebuildRaft()
        {
            BuildRaft();
            var definition = AssetDatabase.LoadAssetAtPath<RaftDefinition>(DefinitionPath);
            Serialized.Set(definition, "_prefab", AssetDatabase.LoadAssetAtPath<GameObject>(RaftPrefab).GetComponent<RaftMotor>());
            EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();
        }

        static void BuildRaft()
        {
            var root = new GameObject("Raft");
            root.AddComponent<Rigidbody>();
            var hull = root.AddComponent<BoxCollider>();
            hull.size = new Vector3(3.5f, 0.6f, 4.6f);
            hull.center = new Vector3(0f, 0.3f, 0f);
            hull.sharedMaterial = Slippery();
            root.AddComponent<RaftMotor>();

            var visual = Child(root.transform, "Visual").AddComponent<RaftBob>();
            var tube = Child(visual.transform, "Tube").transform;
            var tubeModel = Model("raft", tube);
            tubeModel.localScale = Vector3.one * 4f;
            tubeModel.localPosition = new Vector3(0f, 0.12f, 0f);
            Serialized.Set(visual, "_tube", tube);

            // four seats: the player's, and one for each crew mate; the run shows as many as it carries
            for (var seat = 0; seat < 4; seat++)
            {
                var rider = Child(visual.transform, seat == 0 ? "Bear" : "Crew" + seat).AddComponent<RiderMotion>();
                Serialized.Set(rider, "_riderIndex", seat);
                var bear = Model("bear", rider.transform);
                bear.localScale = Vector3.one * 1.72f;
                bear.localPosition = new Vector3(0f, 0.86f, 0f);
                bear.localRotation = Quaternion.Euler(0f, 180f, 0f);
                rider.Step(10f, 0f);
            }

            PrefabUtility.SaveAsPrefabAsset(root, RaftPrefab);
            UnityEngine.Object.DestroyImmediate(root);
        }

        static Transform Model(string name, Transform parent)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Characters + name + ".obj");
            if (source == null) throw new InvalidOperationException("No model " + name);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
            model.transform.SetParent(parent, false);
            var material = Unlit(name, Color.white, AssetDatabase.LoadAssetAtPath<Texture2D>(Characters + name + ".png"));
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            return model.transform;
        }

        /// <summary>Makes the two scenes again and puts them in the build, touching nothing else.</summary>
        [MenuItem("Raft/Build scenes")]
        public static void BuildScenes()
        {
            Directory.CreateDirectory("Assets/_Project/Scenes");
            BuildBootstrapScene();
            BuildPlayScene();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ProjectSetup.BootScene, true),
                new EditorBuildSettingsScene(PlayScene, true),
            };
            AssetDatabase.SaveAssets();
        }

        /// <summary>Always loaded: the application root with everything it owns, and a camera and the
        /// audio listener for the moments no run is on.</summary>
        static void BuildBootstrapScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("MenuCamera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.11f, 0.16f);
            camera.gameObject.AddComponent<AudioListener>();

            var type = Type.GetType("Game.Boot.Root.AppRoot, Game.Boot", true);
            var data = new SerializedObject(new GameObject("App").AddComponent(type));
            data.FindProperty("_menuCamera").objectReferenceValue = camera;
            Reference(data, "_catalogue", ContentPaths.Catalogue);
            Reference(data, "_textAsset", ContentPaths.TextTable);
            Reference(data, "_inputActions", "Assets/_Project/Settings/Input/InputActions.inputactions");
            Reference(data, "_buildStamp", ContentPaths.BuildStamp);
            Reference(data, "_backdrop", ContentPaths.Interface + "backdrop.png");
            Reference(data, "_markDone", ContentPaths.Interface + "mark_done.png");
            Reference(data, "_markLocked", ContentPaths.Interface + "mark_locked.png");
            Reference(data, "_placeholderThumbnail", ContentPaths.Interface + "thumbnail_placeholder.png");
            Reference(data, "_particleMaterial", ContentPaths.Effects + "Particle.mat");
            Reference(data, "_rippleMaterial", ContentPaths.Effects + "Ripple.mat");
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ProjectSetup.BootScene);
        }

        /// <summary>Loaded for as long as a run is wanted: the camera, the light and an empty slot for
        /// the level. No services, no interface, no listener.</summary>
        static void BuildPlayScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.Skybox;
            RenderSettings.skybox = Sky();
            camera.backgroundColor = new Color(0.7f, 0.83f, 0.92f);
            camera.fieldOfView = 75f;
            camera.farClipPlane = 180f;
            var follow = camera.gameObject.AddComponent<FollowCamera>();

            var slot = new GameObject("LevelSlot").transform;
            var anchor = new GameObject("PlayAnchor").AddComponent<PlaySceneAnchor>();
            Serialized.Set(anchor, "_follow", follow);
            Serialized.Set(anchor, "_levelSlot", slot);
            EditorSceneManager.SaveScene(scene, PlayScene);
        }

        /// <summary>Everything the game reads is reached from AppRoot; a missing file stops the build.</summary>
        static void Reference(SerializedObject data, string field, string path)
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset == null) throw new InvalidOperationException("No asset at " + path);
            data.FindProperty(field).objectReferenceValue = asset;
        }

        static GameObject Child(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        public static PhysicsMaterial Slippery()
        {
            const string path = Materials + "Slippery.physicMaterial";
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (material != null) return material;
            material = new PhysicsMaterial("Slippery")
            {
                staticFriction = 0.1f,
                dynamicFriction = 0.1f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounciness = 0f,
                bounceCombine = PhysicsMaterialCombine.Minimum,
            };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Material Unlit(string name, Color colour, Texture2D texture = null)
        {
            var material = Material(name, "Universal Render Pipeline/Unlit");
            material.SetColor("_BaseColor", colour);
            if (texture != null) material.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material Sky()
        {
            const string path = "Assets/_Project/Art/Sky/valley_sky.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            var sky = Material("sky", "Raft/Sky");
            sky.SetTexture("_Picture", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            EditorUtility.SetDirty(sky);
            return sky;
        }

        static Material Material(string name, string shaderName)
        {
            var path = Materials + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("No shader " + shaderName);
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Material WaterMaterial()
        {
            var material = Material("water", "Raft/Water");
            material.SetTexture("_Noise", Noise("noise", false));
            material.SetTexture("_Ripples", Noise("ripples", true));
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Tiling noise, as grey heights or as the slopes of those heights.</summary>
        static Texture2D Noise(string name, bool slopes)
        {
            const int size = 256;
            var heights = new float[size, size];
            var dice = new Random(4);
            var strength = 0.5f;
            for (var cells = 4; cells <= 32; cells *= 2, strength *= 0.5f)
            {
                var grid = new float[cells, cells];
                for (var x = 0; x < cells; x++)
                    for (var y = 0; y < cells; y++) grid[x, y] = (float)dice.NextDouble();
                for (var x = 0; x < size; x++)
                    for (var y = 0; y < size; y++)
                    {
                        var u = (float)x * cells / size;
                        var v = (float)y * cells / size;
                        int i = (int)u, j = (int)v;
                        var s = Mathf.SmoothStep(0f, 1f, u - i);
                        var t = Mathf.SmoothStep(0f, 1f, v - j);
                        var low = Mathf.Lerp(grid[i, j], grid[(i + 1) % cells, j], s);
                        var high = Mathf.Lerp(grid[i, (j + 1) % cells], grid[(i + 1) % cells, (j + 1) % cells], s);
                        heights[x, y] += Mathf.Lerp(low, high, t) * strength;
                    }
            }
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            for (var x = 0; x < size; x++)
                for (var y = 0; y < size; y++)
                {
                    if (!slopes)
                    {
                        var h = heights[x, y] / 0.9375f;
                        texture.SetPixel(x, y, new Color(h, h, h));
                        continue;
                    }
                    var across = heights[(x + 1) % size, y] - heights[(x + size - 1) % size, y];
                    var along = heights[x, (y + 1) % size] - heights[x, (y + size - 1) % size];
                    var normal = new Vector3(-across * 25f, -along * 25f, 1f).normalized;
                    texture.SetPixel(x, y, new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f));
                }
            var path = Water + name + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = false;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Renders levels to Logs/snapshot-*.png. Run without -nographics.</summary>
        public static void Snapshot()
        {
            foreach (var (level, waypoint) in new[] { ("level_greybox_01", 0), ("level_greybox_01", 30), ("level_demo_swing", 6), ("level_greybox_03", 60) })
                Shoot(level, waypoint);
        }

        /// <summary>The first practice river and the environment level, from the same places.</summary>
        public static void SnapshotEnvironment()
        {
            foreach (var waypoint in new[] { 0, 20, 45, 70, 100 })
                foreach (var level in new[] { "level_greybox_01", "level_env_01" })
                    Shoot(level, waypoint);
        }

        /// <summary>What the scenery costs at every fifth waypoint: models drawn and their triangles, instanced draw calls, and the
        /// whole frame's triangles and batches from the editor's own counters. Full density, and half (the low tier).</summary>
        public static void MeasureEnvironment()
        {
            var text = new System.Text.StringBuilder("level | density | waypoints sampled | scenery tris avg/max | scenery draws avg/max | frame tris avg/max (editor counter) | frame batches avg/max\n");
            var field = typeof(Game.Gameplay.Level.SceneryPiece).GetField("_world", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            foreach (var file in new[] { "level_greybox_01", "level_env_01" })
                foreach (var density in new[] { 1f, 0.5f })
                {
                    EditorSceneManager.OpenScene(PlayScene);
                    var level = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<Game.Gameplay.Level.LevelRoot>(ContentPaths.LevelPrefab(file)));
                    var raft = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RaftPrefab));
                    var follow = UnityEngine.Object.FindAnyObjectByType<FollowCamera>();
                    follow.Bind(raft.transform);
                    var camera = follow.GetComponent<Camera>();
                    var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                    camera.targetTexture = target;
                    var pieces = level.GetComponentsInChildren<Game.Gameplay.Level.SceneryPiece>();
                    var tris = new List<long>(); var draws = new List<long>(); var frameTris = new List<long>(); var batches = new List<long>();
                    for (var i = 0; i < level.Waypoints.Count - 1; i += 5)
                    {
                        var at = level.Waypoints[i].position; var ahead = level.Waypoints[i + 1].position - at; ahead.y = 0f;
                        raft.transform.SetPositionAndRotation(at, ahead.sqrMagnitude > 0.01f ? Quaternion.LookRotation(ahead) : Quaternion.identity);
                        follow.Bind(raft.transform);
                        long t = 0, d = 0;
                        foreach (var piece in pieces)
                        {
                            piece.Watch(camera.transform, density);
                            var world = (Matrix4x4[])field.GetValue(piece);
                            if (piece.Mesh == null || world == null || !piece.Near(camera.transform.position)) continue;
                            t += (long)world.Length * (piece.Mesh.GetIndexCount(piece.Submesh) / 3);
                            d += (world.Length + 499) / 500;
                        }
                        foreach (var piece in pieces)
                            typeof(Game.Gameplay.Level.SceneryPiece).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(piece, null);
                        camera.Render();
                        tris.Add(t); draws.Add(d); frameTris.Add(UnityStats.triangles); batches.Add(UnityStats.batches);
                    }
                    string Pair(List<long> l) => (long)l.Average() + "/" + l.Max();
                    text.AppendLine(file + " | " + density + " | " + tris.Count + " | " + Pair(tris) + " | " + Pair(draws) + " | " + Pair(frameTris) + " | " + Pair(batches));
                    camera.targetTexture = null;
                }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/env-measure.txt", text.ToString());
        }

        static void Shoot(string file, int waypoint)
        {
            EditorSceneManager.OpenScene(PlayScene);
            var level = UnityEngine.Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<Game.Gameplay.Level.LevelRoot>(ContentPaths.LevelPrefab(file)));
            var at = waypoint == 0 ? level.StartPoint.position : level.Waypoints[waypoint].position;
            var next = level.Waypoints[Mathf.Min(waypoint + 1, level.Waypoints.Count - 1)].position;
            var raft = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(RaftPrefab));
            var ahead = next - at;
            ahead.y = 0f;
            raft.transform.SetPositionAndRotation(at, ahead.sqrMagnitude > 0.01f && waypoint > 0
                ? Quaternion.LookRotation(ahead) : Quaternion.identity);
            var follow = UnityEngine.Object.FindAnyObjectByType<FollowCamera>();
            follow.Bind(raft.transform);
            var camera = follow.GetComponent<Camera>();
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            // models drawn many times are submitted each frame; do the same by hand outside play mode
            var drawn = level.GetComponentsInChildren<Game.Gameplay.Level.SceneryPiece>();
            foreach (var piece in drawn) piece.Watch(camera.transform);
            for (var pass = 0; pass < 2; pass++)
            {
                foreach (var piece in drawn)
                    typeof(Game.Gameplay.Level.SceneryPiece).GetMethod("LateUpdate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(piece, null);
                camera.Render();
            }
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes($"Logs/snapshot-{file}-{waypoint}.png", image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
        }
    }
}
