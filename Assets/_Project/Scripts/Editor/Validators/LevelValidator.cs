using System.Collections.Generic;
using System.Linq;
using Game.Editor.Build;
using Game.Gameplay.Contacts;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Validators
{
    public enum Severity { Warning, Error }

    public readonly struct Finding
    {
        public readonly Severity Severity;
        public readonly string Text;
        public Finding(Severity severity, string text) { Severity = severity; Text = text; }
        public override string ToString() => $"{Severity}: {Text}";
    }

    /// <summary>The checks on a level prefab beyond what <see cref="ContentChecks.Root"/> has (phase 23).
    /// Every finding names the object by its path in the prefab.</summary>
    public static class LevelValidator
    {
        /// <summary>Over these a level gets a warning. Starting values from the render budget; to be set
        /// from measurement on the reference phone.</summary>
        public const int MaxTriangles = 120000, MaxMaterials = 30, MaxRenderers = 400, MaxParticleSystems = 20;
        /// <summary>How near the first and last waypoint must be to the start and the finish.</summary>
        public const float WaypointReach = 30f;

        public static string PathOf(Component part, Transform root)
        {
            var path = part.name;
            for (var node = part.transform.parent; node != null && node != root.parent; node = node.parent) path = node.name + "/" + path;
            return path;
        }

        public static List<Finding> Check(LevelRoot level, string assetPath = "")
        {
            var found = new List<Finding>();
            void Error(string text) => found.Add(new Finding(Severity.Error, text));
            void Warn(string text) => found.Add(new Finding(Severity.Warning, text));
            var root = level.transform;

            // the course
            var bounds = level.PlayBounds;
            bounds.center += root.position;
            if (level.Waypoints.Count < 2) Error("fewer than two waypoints");
            else
            {
                foreach (var point in level.Waypoints)
                    if (point != null && !bounds.Contains(point.position)) Error($"{PathOf(point, root)}: waypoint outside the play bounds");
                if (level.StartPoint != null && Flat(level.Waypoints[0].position, level.StartPoint.position) > WaypointReach)
                    Error("the first waypoint is not near the start");
                if (level.Finish != null && Flat(level.Waypoints[level.Waypoints.Count - 1].position, level.Finish.transform.position) > WaypointReach)
                    Error("the last waypoint is not near the finish");
            }
            var seen = new HashSet<int>();
            foreach (var marker in level.Checkpoints)
                if (!seen.Add(marker.Index)) Error($"{PathOf(marker, root)}: checkpoint index {marker.Index} used twice");

            // what the zones are
            foreach (var zone in level.Hazards.Cast<ContactZone>().Concat(level.Pickups).Concat(level.Checkpoints).Append(level.Finish))
            {
                if (zone == null) continue;
                var layer = zone.gameObject.layer;
                if (layer != GameLayers.Default && layer != GameLayers.Of(zone))
                    Error($"{PathOf(zone, root)}: on layer {layer}, expected {GameLayers.Of(zone)}");
            }
            foreach (var pickup in level.Pickups)
                if (pickup.Definition != null && !(pickup.Definition.EnergyDelta > 0f))
                    Error($"{PathOf(pickup, root)}: the pickup gives nothing");

            // what does not belong
            foreach (var part in level.GetComponentsInChildren<Component>(true))
            {
                if (part == null) continue;
                var name = part.GetType().Name;
                if (name == "EventSystem" || name == "AppRoot" || name.EndsWith("Service"))
                    Error($"{PathOf(part, root)}: a {name} does not belong in a level");
                if (part is AudioSource) Error($"{PathOf(part, root)}: sound is played by the audio service, not by the level");
            }
            foreach (var transform in level.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transform.gameObject) > 0)
                    Error($"{PathOf(transform, root)}: a script is missing");
            foreach (var piece in level.GetComponentsInChildren<SceneryPiece>(true))
                foreach (var collider in piece.GetComponentsInChildren<Collider>(true))
                    Error($"{PathOf(collider, root)}: decoration with a collider");

            // where it lives
            if (assetPath.Contains("/Sandbox/") || assetPath.Contains("/Fixtures/"))
                Error("test or sandbox content is reachable from the catalogue");

            // weight
            var triangles = 0;
            var materials = new HashSet<Material>();
            var renderers = 0;
            foreach (var renderer in level.GetComponentsInChildren<Renderer>(true))
            {
                renderers++;
                foreach (var material in renderer.sharedMaterials) if (material != null) materials.Add(material);
                var filter = renderer.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null) triangles += filter.sharedMesh.triangles.Length / 3;
            }
            if (triangles > MaxTriangles) Warn($"{triangles} triangles, over {MaxTriangles}");
            if (materials.Count > MaxMaterials) Warn($"{materials.Count} materials, over {MaxMaterials}");
            if (renderers > MaxRenderers) Warn($"{renderers} renderers, over {MaxRenderers}");
            var particles = level.GetComponentsInChildren<ParticleSystem>(true).Length;
            if (particles > MaxParticleSystems) Warn($"{particles} particle systems, over {MaxParticleSystems}");
            foreach (var text in CameraCorridorValidator.Check(level)) Warn(text);
            return found;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>The errors of every catalogue level, each led by the level id; empty when all are sound.</summary>
        public static List<string> Errors(GameCatalogue catalogue)
        {
            var found = new List<string>();
            foreach (var level in catalogue.Levels)
            {
                if (level == null || level.Prefab == null) continue;
                var path = AssetDatabase.GetAssetPath(level.Prefab);
                foreach (var finding in Check(level.Prefab, path))
                    if (finding.Severity == Severity.Error) found.Add($"{level.Id}: {finding.Text}");
            }
            return found;
        }
    }
}
