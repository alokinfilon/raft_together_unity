using System.Linq;
using Game.Gameplay.Level;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>A collider that moves needs a kinematic body, or the physics engine treats it as
    /// part of the still world and rebuilds that world every time it moves. The body sits on the
    /// part a mover moves.</summary>
    public static class MoverBodies
    {
        /// <summary>True if anything was added.</summary>
        public static bool Ensure(GameObject root)
        {
            var added = false;
            foreach (var mover in root.GetComponentsInChildren<RunMover>(true))
            {
                var moving = mover.Moving;
                if (moving == null) continue;
                var body = moving.GetComponent<Rigidbody>();
                if (body == null)
                {
                    body = moving.gameObject.AddComponent<Rigidbody>();
                    added = true;
                }
                // moved by the run ticker's pose, never by forces; no pose between ticks
                body.isKinematic = true;
                body.useGravity = false;
                body.interpolation = RigidbodyInterpolation.None;
                body.collisionDetectionMode = CollisionDetectionMode.Discrete;
            }
            return added;
        }

        [MenuItem("Raft/Give moving hazards a kinematic body")]
        public static void Everywhere()
        {
            foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath))
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (Ensure(root)) PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }
    }
}
