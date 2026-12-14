using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Editor.Build
{
    /// <summary>The project settings as code, so they can be reviewed and applied again.</summary>
    public static class ProjectSetup
    {
        public const string BootScene = "Assets/_Project/Scenes/Bootstrap.unity";

        public static void Apply()
        {
            Move("Assets/Settings", "Assets/_Project/Settings/Render");
            Move("Assets/InputSystem_Actions.inputactions",
                "Assets/_Project/Settings/Input/InputActions.inputactions");
            AssetDatabase.DeleteAsset("Assets/Scenes/SampleScene.unity");
            AssetDatabase.DeleteAsset("Assets/Scenes");

            PlayerSettings.productName = "Raft Game Dev";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.example.raft.dev");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // the test phone's PowerVR chip on Android 9 is safer on OpenGL ES than on Vulkan
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            SetPhoneRendering("Assets/_Project/Settings/Render/Mobile_RPAsset.asset");
            CreateBootScene();
            AssetDatabase.SaveAssets();
        }

        static void Move(string from, string to)
        {
            if (!AssetDatabase.IsValidFolder(from) && AssetDatabase.LoadMainAssetAtPath(from) == null) return;
            var parent = System.IO.Path.GetDirectoryName(to).Replace('\\', '/');
            System.IO.Directory.CreateDirectory(parent);
            AssetDatabase.Refresh();
            var error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error)) throw new InvalidOperationException(error);
        }

        static void SetPhoneRendering(string path)
        {
            var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (asset == null) throw new InvalidOperationException("No render asset at " + path);
            var data = new SerializedObject(asset);
            data.FindProperty("m_MSAA").intValue = 1;
            data.FindProperty("m_RenderScale").floatValue = 0.8f;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CreateBootScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.1f, 0.5f, 0.9f);
            var label = Type.GetType("Game.Boot.Root.VersionLabel, Game.Boot", true);
            new GameObject("App").AddComponent(label);
            System.IO.Directory.CreateDirectory("Assets/_Project/Scenes");
            EditorSceneManager.SaveScene(scene, BootScene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(BootScene, true) };
        }
    }
}
