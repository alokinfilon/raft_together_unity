using System.IO;
using Game.Editor.Build;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.LevelTools
{
    /// <summary>Renders a level's picture for the level list from a fixed camera: above the start, looking
    /// down the course. Needs a graphics device, so it does not run in a headless batch.</summary>
    public static class LevelThumbnailRenderer
    {
        public const int Width = 512, Height = 288;

        [MenuItem("Raft/Levels/Render thumbnails for levels without one")]
        public static void RenderMissing()
        {
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);
            var placeholder = AssetDatabase.LoadAssetAtPath<Texture2D>(ContentPaths.Interface + "thumbnail_placeholder.png");
            foreach (var level in catalogue.Levels)
                if (level != null && (level.Thumbnail == null || level.Thumbnail == placeholder)) Render(level);
        }

        public static Texture2D Render(LevelDefinition level)
        {
            var instance = (LevelRoot)Object.Instantiate(level.Prefab);
            var cameraNode = new GameObject("ThumbnailCamera");
            var target = new RenderTexture(Width, Height, 24);
            try
            {
                var camera = cameraNode.AddComponent<Camera>();
                camera.targetTexture = target;
                camera.fieldOfView = 60f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(0.55f, 0.75f, 0.9f);
                var from = instance.StartPoint.position;
                var toward = instance.Waypoints.Count > 1 ? instance.Waypoints[Mathf.Min(2, instance.Waypoints.Count - 1)].position : from + Vector3.forward * 40f;
                cameraNode.transform.position = from + new Vector3(0f, 14f, -16f);
                cameraNode.transform.rotation = Quaternion.LookRotation(toward - cameraNode.transform.position, Vector3.up);
                camera.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                picture.Apply();
                RenderTexture.active = previous;
                var path = ContentPaths.Interface + "thumbnail_" + level.Id.Replace('.', '_') + ".png";
                File.WriteAllBytes(path, picture.EncodeToPNG());
                Object.DestroyImmediate(picture);
                AssetDatabase.ImportAsset(path);
                var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Serialized.Set(level, "_thumbnail", imported);
                EditorUtility.SetDirty(level);
                return imported;
            }
            finally
            {
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(cameraNode);
                Object.DestroyImmediate(instance.gameObject);
            }
        }
    }
}
