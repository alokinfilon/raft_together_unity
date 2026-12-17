using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Game.Editor.LevelTools
{
    /// <summary>Sets up the swimming shark (<c>Art/Characters/Shark/Shark.fbx</c>) and puts it in the water of
    /// <c>level_env_01</c> as scenery: looks only, no colliders. It swims in place, looping, on an Animator.
    /// Safe to run again; the level builder calls <see cref="Add"/> so a rebuilt level keeps its shark.</summary>
    public static class SharkPlacer
    {
        const string Folder = "Assets/_Project/Art/Characters/Shark";
        const string ModelPath = Folder + "/Shark.fbx";
        const string TexturesPath = Folder + "/Textures";
        const string MaterialPath = Folder + "/Shark.mat";
        const string ControllerPath = Folder + "/Shark.controller";
        const string PrefabPath = "Assets/_Project/Prefabs/Shark.prefab";
        const string ClipName = "Swim";

        // The river runs along +z with its middle at x = 0 and the water at y = 0; the shark is about 1 m in the file.
        static readonly Vector3 Position = new Vector3(7.5f, -0.6f, 30f);
        const float Scale = 5f;

        [MenuItem("Raft/Add shark to environment level")]
        public static void Place()
        {
            var root = PrefabUtility.LoadPrefabContents(EnvironmentLevelBuilder.To);
            try
            {
                Add(root);
                PrefabUtility.SaveAsPrefabAsset(root, EnvironmentLevelBuilder.To);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        /// <summary>For batch mode: <c>-executeMethod Game.Editor.LevelTools.SharkPlacer.PlaceBatch</c>.</summary>
        public static void PlaceBatch()
        {
            try { Place(); }
            catch (System.Exception error) { Debug.LogError(error); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }

        /// <summary>Puts the shark under the level's Scenery, replacing any earlier one.</summary>
        public static void Add(GameObject levelRoot)
        {
            var prefab = Setup();
            var scenery = levelRoot.transform.Find("Scenery");
            if (scenery == null) throw new System.InvalidOperationException("The level has no Scenery node");
            var old = scenery.Find("Shark");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var shark = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scenery);
            shark.name = "Shark";
            shark.transform.localPosition = Position;
            shark.transform.localRotation = Quaternion.identity;
            shark.transform.localScale = Vector3.one * Scale;
            var chaser = shark.GetComponent<Game.Gameplay.Level.SharkChaser>();
            if (chaser == null) chaser = shark.AddComponent<Game.Gameplay.Level.SharkChaser>();
            var data = new SerializedObject(chaser);
            data.FindProperty("_animator").objectReferenceValue = shark.GetComponent<Animator>();
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Imports the model with a looping swim clip and our own material, and makes the prefab.</summary>
        static GameObject Setup()
        {
            AssetDatabase.ImportAsset(ModelPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);

            if (!AssetDatabase.IsValidFolder(TexturesPath))
            {
                Directory.CreateDirectory(TexturesPath);
                importer.ExtractTextures(TexturesPath);
                AssetDatabase.Refresh();
                // the file comes out without a usable extension; it is a PNG
                foreach (var file in Directory.GetFiles(TexturesPath).Where(f => Path.GetExtension(f) == ".fbm").ToList())
                {
                    if (File.Exists(file + ".meta")) File.Delete(file + ".meta");
                    File.Move(file, Path.Combine(TexturesPath, "Shark_BaseColor.png"));
                }
                AssetDatabase.Refresh();
            }
            var texture = AssetDatabase.FindAssets("t:Texture2D", new[] { TexturesPath })
                .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault();

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.mainTexture = texture;
            material.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(material);

            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = true;
            var clips = importer.defaultClipAnimations;
            if (clips.Length > 0)
            {
                var clip = clips[0];
                clip.name = ClipName;
                clip.loopTime = true;
                clip.wrapMode = WrapMode.Loop;
                importer.clipAnimations = new[] { clip };
            }
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            foreach (var source in importer.GetExternalObjectMap().Where(p => p.Key.type == typeof(Material)).Select(p => p.Key).ToList())
                importer.RemoveRemap(source);
            var names = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Material>().Select(m => m.name).DefaultIfEmpty("Material_0").Distinct();
            foreach (var name in names)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
            importer.SaveAndReimport();

            var swim = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview"));
            if (swim == null) throw new System.InvalidOperationException("Shark.fbx has no animation clip");

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(ControllerPath, swim);
            else
            {
                var state = controller.layers[0].stateMachine.states.FirstOrDefault().state;
                if (state != null) state.motion = swim;
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                instance.name = "Shark";
                var animator = instance.GetComponent<Animator>();
                if (animator == null) animator = instance.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
                {
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
                }
                PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            }
            finally { Object.DestroyImmediate(instance); }
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
    }
}
