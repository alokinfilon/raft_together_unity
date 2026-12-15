using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Cameras
{
    /// <summary>The camera's arithmetic, kept apart from the component so it can be tested without a
    /// scene: field of view for a screen shape, follow weight, and heading from the course.</summary>
    public static class CameraFraming
    {
        /// <summary>Horizontal field of view, in degrees, for a vertical one and a screen shape.</summary>
        public static float HorizontalFov(float verticalFov, float aspect) =>
            2f * Mathf.Atan(Mathf.Tan(verticalFov * Mathf.Deg2Rad * 0.5f) * aspect) * Mathf.Rad2Deg;

        /// <summary>The vertical field of view that keeps at least <paramref name="minHorizontal"/> degrees
        /// of width: wider than the base on a narrow screen (up to a limit), never narrower than the
        /// base on a wide one.</summary>
        public static float VerticalFov(float baseVertical, float aspect, float minHorizontal, float maxVertical)
        {
            if (!(aspect > 0.01f)) return baseVertical;
            var needed = 2f * Mathf.Atan(Mathf.Tan(minHorizontal * Mathf.Deg2Rad * 0.5f) / aspect) * Mathf.Rad2Deg;
            return Mathf.Clamp(Mathf.Max(baseVertical, needed), baseVertical, Mathf.Max(baseVertical, maxVertical));
        }

        /// <summary>How far to move toward the target this frame; the same motion at any frame rate.</summary>
        public static float Weight(float tightness, float delta) => 1f - Mathf.Exp(-tightness * delta);

        /// <summary>The heading to follow: the raft's own, drawn toward the course's by a share, so a
        /// spinning raft does not spin the view.</summary>
        public static float Heading(float raftYaw, float courseYaw, float courseShare) =>
            Mathf.LerpAngle(raftYaw, courseYaw, Mathf.Clamp01(courseShare));

        /// <summary>The course direction, in degrees of yaw, at the point of the course nearest to
        /// <paramref name="at"/>; false when there are fewer than two points.</summary>
        public static bool CourseYaw(IReadOnlyList<Vector3> course, Vector3 at, out float yaw)
        {
            yaw = 0f;
            if (course == null || course.Count < 2) return false;
            var best = 0;
            var bestDistance = float.MaxValue;
            for (var index = 0; index < course.Count - 1; index++)
            {
                var distance = (course[index] - at).sqrMagnitude;
                if (distance < bestDistance) { bestDistance = distance; best = index; }
            }
            var along = course[best + 1] - course[best];
            along.y = 0f;
            if (along.sqrMagnitude < 1e-6f) return false;
            yaw = Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg;
            return true;
        }

        /// <summary>True when the target moved so far in one frame that following would sweep.</summary>
        public static bool IsTeleport(Vector3 from, Vector3 to, float snapDistance) =>
            (to - from).sqrMagnitude > snapDistance * snapDistance;

        /// <summary>0 to 1 with a soft start and end.</summary>
        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
