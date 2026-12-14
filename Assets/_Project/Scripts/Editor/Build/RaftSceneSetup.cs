using System;
using System.IO;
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
        const string DefinitionPath = "Assets/_Project/Data/RaftBasic.asset";

        [MenuItem("Raft/Build raft and test course")]
        public static void Apply()
        {
            foreach (var folder in new[] { "Prefabs", "Data", "Art/Materials", "Scenes" })
                Directory.CreateDirectory("Assets/_Project/" + folder);
            AssetDatabase.Refresh();
            Time.fixedDeltaTime = 0.02f;
            // a frame hitch is not repaid with a burst of ticks
            Time.maximumDeltaTime = 0.1f;

            if (AssetDatabase.LoadAssetAtPath<RaftDefinition>(DefinitionPath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<RaftDefinition>(), DefinitionPath);
            BuildRaft();
            BuildCourse();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(PlayScene, true),
                new EditorBuildSettingsScene(ProjectSetup.BootScene, true),
            };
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
            visual.tube = tube;

            var rider = Child(visual.transform, "Bear").AddComponent<RiderMotion>();
            var bear = Model("bear", rider.transform);
            bear.localScale = Vector3.one * 1.72f;
            bear.localPosition = new Vector3(0f, 0.86f, 0f);
            bear.localRotation = Quaternion.Euler(0f, 180f, 0f);
            rider.Step(10f, 0f);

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

        static void BuildCourse()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var haze = new Color(0.7f, 0.83f, 0.92f);

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = haze;
            camera.fieldOfView = 75f;
            camera.farClipPlane = 250f;
            camera.gameObject.AddComponent<AudioListener>();
            var follow = camera.gameObject.AddComponent<FollowCamera>();

            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.name = "Water";
            UnityEngine.Object.DestroyImmediate(water.GetComponent<Collider>());
            water.transform.position = new Vector3(0f, 0f, 90f);
            water.transform.localScale = new Vector3(6.8f, 1f, 26f);
            water.GetComponent<Renderer>().sharedMaterial = WaterMaterial();

            var sand = Unlit("sand", new Color(0.86f, 0.74f, 0.47f));
            var rock = Unlit("rock", new Color(0.5f, 0.52f, 0.56f));
            var rockTop = Unlit("rock_top", new Color(0.66f, 0.68f, 0.72f));
            Box("Bank left", new Vector3(-11f, 0.3f, 90f), new Vector3(2f, 1.6f, 200f), sand);
            Box("Bank right", new Vector3(11f, 0.3f, 90f), new Vector3(2f, 1.6f, 200f), sand);
            Box("Bank back", new Vector3(0f, 0.3f, -10f), new Vector3(24f, 1.6f, 2f), sand);
            Box("Bank far", new Vector3(0f, 0.3f, 190f), new Vector3(24f, 1.6f, 2f), sand);

            // rocks to bump into, so bouncing and spinning can be felt
            var places = new[]
            {
                new Vector2(3.5f, 18f), new Vector2(-4f, 32f), new Vector2(0f, 48f), new Vector2(6f, 62f),
                new Vector2(-6f, 76f), new Vector2(-1.5f, 95f), new Vector2(4f, 112f), new Vector2(-3f, 135f),
            };
            foreach (var at in places) Rock(new Vector3(at.x, 0f, at.y), rock, rockTop);

            // loaded after the new scene: opening it unloads assets nothing refers to yet
            var raft = AssetDatabase.LoadAssetAtPath<GameObject>(RaftPrefab).GetComponent<RaftMotor>();
            var definition = AssetDatabase.LoadAssetAtPath<RaftDefinition>(DefinitionPath);
            var run = new GameObject("Run");
            var type = Type.GetType("Game.Boot.Root.RaftTestRun, Game.Boot", true);
            var data = new SerializedObject(run.AddComponent(type));
            data.FindProperty("raftPrefab").objectReferenceValue = raft;
            data.FindProperty("definition").objectReferenceValue = definition;
            data.FindProperty("followCamera").objectReferenceValue = follow;
            data.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, PlayScene);
        }

        static void Box(string name, Vector3 at, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.position = at;
            box.transform.localScale = size;
            box.GetComponent<Renderer>().sharedMaterial = material;
            box.GetComponent<Collider>().sharedMaterial = Slippery();
            box.isStatic = true;
        }

        static void Rock(Vector3 at, Material side, Material top)
        {
            var root = new GameObject("Rock");
            root.transform.position = at;
            var collider = root.AddComponent<CapsuleCollider>();
            collider.radius = 1.1f;
            collider.height = 5f;
            collider.sharedMaterial = Slippery();
            foreach (var (size, height, material) in new[] { (2.2f, 0.4f, side), (1.5f, 0.75f, top) })
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
                part.transform.SetParent(root.transform, false);
                part.transform.localScale = new Vector3(size, height, size);
                part.GetComponent<Renderer>().sharedMaterial = material;
            }
        }

        static GameObject Child(Transform parent, string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        static PhysicsMaterial Slippery()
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

        /// <summary>Renders the test course to Logs/snapshot.png. Run without -nographics.</summary>
        public static void Snapshot()
        {
            EditorSceneManager.OpenScene(PlayScene);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RaftPrefab);
            var raft = UnityEngine.Object.Instantiate(prefab);
            var follow = UnityEngine.Object.FindAnyObjectByType<FollowCamera>();
            follow.Bind(raft.transform);
            var camera = follow.GetComponent<Camera>();
            var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/snapshot.png", image.EncodeToPNG());
            RenderTexture.active = null;
            camera.targetTexture = null;
        }
    }
}
