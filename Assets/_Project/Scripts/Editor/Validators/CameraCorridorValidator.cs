using System.Collections.Generic;
using Game.Gameplay.Level;
using UnityEngine;

namespace Game.Editor.Validators
{
    /// <summary>Authoring rule from phase 21: nothing tall stands inside the corridor the camera looks
    /// along, which is the course between the waypoints and a little to each side. Tall things there
    /// hide the raft or the hazards ahead. A finding is a warning, not a build failure.</summary>
    public static class CameraCorridorValidator
    {
        public const float HalfWidth = 6f;
        public const float MaxHeight = 2.5f;

        public static List<string> Check(LevelRoot level, float halfWidth = HalfWidth, float maxHeight = MaxHeight)
        {
            var found = new List<string>();
            var course = new List<Vector3>();
            foreach (var point in level.Waypoints)
                if (point != null) course.Add(point.position);
            if (course.Count < 2) return found;
            foreach (var renderer in level.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer) continue;
                var box = renderer.bounds;
                if (box.max.y - Mathf.Min(0f, box.min.y) <= maxHeight && box.max.y <= maxHeight) continue;
                if (Distance(course, box.center) < halfWidth + Mathf.Max(box.extents.x, box.extents.z))
                    found.Add($"{renderer.name} is {box.max.y:0.0} m tall inside the camera corridor");
            }
            return found;
        }

        /// <summary>Flat distance from a point to the nearest part of the course.</summary>
        public static float Distance(IReadOnlyList<Vector3> course, Vector3 at)
        {
            var best = float.MaxValue;
            at.y = 0f;
            for (var index = 0; index < course.Count - 1; index++)
            {
                var a = course[index]; a.y = 0f;
                var b = course[index + 1]; b.y = 0f;
                var along = b - a;
                var t = along.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector3.Dot(at - a, along) / along.sqrMagnitude);
                best = Mathf.Min(best, Vector3.Distance(at, a + along * t));
            }
            return best;
        }
    }
}
