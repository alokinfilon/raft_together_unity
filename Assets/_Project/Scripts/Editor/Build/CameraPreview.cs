#if UNITY_EDITOR
using Game.Editor.Validators;
using Game.Gameplay.Level;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>Draws the camera corridor of the selected level in the scene view, so an author can
    /// see where tall decoration must not go.</summary>
    public static class CameraPreview
    {
        [DrawGizmo(GizmoType.Selected | GizmoType.NonSelected)]
        static void Draw(LevelRoot level, GizmoType type)
        {
            if (level.Waypoints == null || level.Waypoints.Count < 2) return;
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
            for (var index = 0; index < level.Waypoints.Count - 1; index++)
            {
                var a = level.Waypoints[index];
                var b = level.Waypoints[index + 1];
                if (a == null || b == null) continue;
                var side = Vector3.Cross(Vector3.up, (b.position - a.position).normalized) * CameraCorridorValidator.HalfWidth;
                Gizmos.DrawLine(a.position + side, b.position + side);
                Gizmos.DrawLine(a.position - side, b.position - side);
            }
        }
    }
}
#endif
