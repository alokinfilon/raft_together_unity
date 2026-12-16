using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Profile;
using Game.Gameplay.Contacts;
using Game.Gameplay.Content;
using Game.Gameplay.Vehicle;
using Game.Gameplay.Level;
using UnityEditor;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>What the levels and their definitions must be. Run from the Raft menu, and by the
    /// tests. Each rule takes what it checks, so a test can hand it something broken.</summary>
    public static class ContentChecks
    {
        /// <summary>A trigger must be this many ticks of travel deep.</summary>
        const float DepthInTicks = 2f;
        /// <summary>How far from a hazard the start must be, about half a raft.</summary>
        const float StartClearance = 2f;
        static readonly Regex Id = new Regex("^[a-z]+(\\.[a-z0-9_]+)+$");

        [MenuItem("Raft/Check content")]
        public static void Report()
        {
            var problems = All();
            foreach (var one in problems) Debug.LogError("CONTENT " + one);
            Debug.Log($"Content check: {problems.Count} problem(s)");
        }

        /// <summary>For batch mode (-executeMethod): every level and the rest of the content, each problem
        /// on a line led by the level id, the warnings after them; exits 1 when there is an error.</summary>
        public static void ValidateAllLevels()
        {
            var problems = All();
            foreach (var one in problems) Debug.LogError("CONTENT " + one);
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);
            if (catalogue != null)
                foreach (var level in catalogue.Levels)
                    if (level != null && level.Prefab != null)
                        foreach (var finding in Game.Editor.Validators.LevelValidator.Check(level.Prefab, AssetDatabase.GetAssetPath(level.Prefab)))
                            if (finding.Severity == Game.Editor.Validators.Severity.Warning)
                                Debug.LogWarning($"CONTENT {level.Id}: {finding.Text}");
            Debug.Log($"Level validation: {problems.Count} error(s)");
            EditorApplication.Exit(problems.Count == 0 ? 0 : 1);
        }

        public static List<string> All()
        {
            var found = new List<string>();
            var catalogue = AssetDatabase.LoadAssetAtPath<GameCatalogue>(ContentPaths.Catalogue);
            if (catalogue == null || catalogue.Levels.Count == 0)
            {
                found.Add("no catalogue, or no level in it");
                return found;
            }
            var table = AssetDatabase.LoadAssetAtPath<TextAsset>(ContentPaths.TextTable);
            var texts = new TextTable(table != null ? table.text : "", new Quiet());
            var ids = new HashSet<string>();
            foreach (var path in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/_Project" })
                .Select(AssetDatabase.GUIDToAssetPath))
            {
                var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                var definition = asset as ContentDefinition;
                var id = definition != null ? definition.Id : null;
                if (definition != null && !Listed(catalogue, definition)) found.Add($"{path}: {definition.Id} is not listed in the catalogue");
                if (id == null) continue;
                if (!Id.IsMatch(id)) found.Add($"{path}: '{id}' is not an id");
                if (!ids.Add(id)) found.Add($"{path}: the id {id} is used twice");
                if (catalogue.RetiredIds.Contains(id)) found.Add($"{path}: the id {id} was retired and may not be used again");
            }
            found.AddRange(Cosmetics(catalogue, texts));
            found.AddRange(Game.Editor.Validators.QualityTierValidator.Check(catalogue.Tiers));
            found.AddRange(Game.Editor.Validators.ReleasedIdValidator.CheckProject(catalogue));
            found.AddRange(Game.Editor.Validators.QualityTierValidator.Exceptions(catalogue.DeviceExceptions));
            found.AddRange(Game.Editor.Validators.LevelValidator.Errors(catalogue));
            foreach (var level in catalogue.Levels)
            {
                if (level == null)
                {
                    found.Add("the catalogue has a hole");
                    continue;
                }
                foreach (var problem in Level(level, texts)) found.Add(level.Id + ": " + problem);
            }
            return found;
        }

        /// <summary>Every authored definition is reachable from the catalogue, so a thing that was added
        /// by hand and forgotten is reported instead of silently missing from a build.</summary>
        static bool Listed(GameCatalogue catalogue, ContentDefinition one) =>
            catalogue.Levels.Contains(one as LevelDefinition) || catalogue.Cosmetics.Contains(one as CosmeticDefinition)
            || catalogue.Rafts.Contains(one as RaftDefinition) || catalogue.Hazards.Contains(one as HazardDefinition)
            || catalogue.Pickups.Contains(one as PickupDefinition) || catalogue.Tunings.Contains(one as TuningProfile) || catalogue.Tutorials.Contains(one as TutorialDefinition) || catalogue.Tiers.Contains(one as QualityTierDefinition);

        /// <summary>The things to wear: each slot has one plain free item to fall back to, and every
        /// item has a name, a real slot and a look that fits the slot.</summary>
        public static List<string> Cosmetics(GameCatalogue catalogue, TextTable texts)
        {
            var found = new List<string>();
            foreach (var slot in CosmeticSlots.All)
            {
                var free = catalogue.Cosmetics.Count(one => one != null && one.Slot == slot && one.Price == 0);
                if (free != 1) found.Add($"slot {slot} has {free} free items; it needs exactly one");
            }
            foreach (var one in catalogue.Cosmetics)
            {
                if (one == null)
                {
                    found.Add("the catalogue has a hole in its cosmetics");
                    continue;
                }
                if (Array.IndexOf(CosmeticSlots.All, one.Slot) < 0) found.Add($"{one.Id}: slot '{one.Slot}' is not a slot");
                if (one.Price < 0) found.Add($"{one.Id}: the price is negative");
                if (texts.Text(one.NameKey) == one.NameKey) found.Add($"{one.Id}: its name is not in the text table");
                if (one.Slot == CosmeticSlots.Hat && one.Price > 0 && one.Hat == HatKind.None) found.Add($"{one.Id}: a hat for sale has no shape");
                if (one.Slot != CosmeticSlots.Hat && one.Hat != HatKind.None) found.Add($"{one.Id}: only a hat has a hat shape");
            }
            return found;
        }

        public static List<string> Level(LevelDefinition level, TextTable texts)
        {
            var found = new List<string>();
            if (level.Thumbnail == null) found.Add("needs a picture for the level list");
            if (texts.Text(level.NameKey) == level.NameKey) found.Add("its name is not in the text table");
            if (level.StarMaxHits < 0) found.Add("starMaxHits is negative");
            if (!(level.StarParSeconds >= 0f)) found.Add("starParSeconds is negative or not a number");
            if (level.Tuning == null) found.Add("no tuning");
            else found.AddRange(level.Tuning.ToRules().Problems());
            var speed = 0f;
            if (level.Raft == null || level.Raft.Prefab == null) found.Add("no raft");
            else speed = level.Raft.MaxSpeed;
            var root = level.Prefab;
            if (root == null) found.Add("no level prefab");
            else found.AddRange(Root(root, speed, Time.fixedDeltaTime));
            found.AddRange(DifficultyChecks.Level(level, root));
            if (level.Tutorial != null)
                foreach (var problem in TutorialChecks.Definition(level.Tutorial, texts, root, level.Tuning != null ? level.Tuning.AttemptLimit : 0))
                    found.Add("tutorial: " + problem);
            return found;
        }

        /// <summary>A spawner that refuses a spawn is a level defect, so its room must cover its schedule
        /// unless it is declared to recycle the oldest.</summary>
        public static List<string> SpawnerRoom(Spawner spawner)
        {
            var found = new List<string>();
            if (spawner.Actor == null) found.Add(spawner.name + " has no actor");
            if (!(spawner.EverySeconds > 0f)) found.Add(spawner.name + " has no interval");
            if (found.Count > 0) return found;
            var needed = (int)Math.Ceiling(spawner.LifetimeSeconds / spawner.EverySeconds - 0.001f);
            if (spawner.Overflow != Game.Core.Run.OverflowRule.RecycleOldest && needed > spawner.MaxLive)
                found.Add($"{spawner.name} needs room for {needed} at once but has {spawner.MaxLive}");
            return found;
        }

        public static List<string> Root(LevelRoot level, float maxSpeed, float tickSeconds)
        {
            var found = level.Problems();
            if (found.Count > 0) return found;
            Listed(found, level, "finish zone", new[] { level.Finish });
            Listed(found, level, "checkpoints", level.Checkpoints);
            Listed(found, level, "hazards", level.Hazards);
            Listed(found, level, "pickups", level.Pickups);
            Listed(found, level, "spawners", level.Spawners);
            foreach (var spawner in level.Spawners) found.AddRange(SpawnerRoom(spawner));
            Listed(found, level, "movers", level.Movers);
            for (var index = 0; index < level.Checkpoints.Count; index++)
                if (level.Checkpoints[index].Index != index)
                    found.Add($"checkpoint {index} is numbered {level.Checkpoints[index].Index}");
            foreach (var zone in level.Hazards)
            {
                if (zone.Definition == null) found.Add(zone.name + " has no definition");
                else Cue(found, zone.name, zone.Definition.Cue);
            }
            foreach (var zone in level.Pickups)
            {
                if (zone.Definition == null) found.Add(zone.name + " has no definition");
                else Cue(found, zone.name, zone.Definition.Cue);
            }

            var bounds = level.PlayBounds;
            bounds.center += level.transform.position;
            if (!bounds.Contains(level.StartPoint.position)) found.Add("the start is outside the play bounds");
            if (!bounds.Contains(level.Finish.transform.position)) found.Add("the finish is outside the play bounds");
            // a respawn outside the bounds would be sent back again every tick
            foreach (var marker in level.Checkpoints)
                if (!bounds.Contains(marker.transform.position)) found.Add(marker.name + " is outside the play bounds");
            foreach (var hazard in level.Hazards)
                foreach (var collider in hazard.GetComponentsInChildren<Collider>(true))
                    if (Flat(collider, level.StartPoint.position) < StartClearance)
                        found.Add(hazard.name + " covers the start");

            var depth = DepthInTicks * maxSpeed * tickSeconds;
            var zones = new List<ContactZone> { level.Finish };
            zones.AddRange(level.Checkpoints);
            zones.AddRange(level.Hazards);
            foreach (var zone in zones.Concat(level.Pickups))
            {
                var shapes = zone.GetComponentsInChildren<Collider>(true);
                if (shapes.Length == 0) found.Add(zone.name + " has no shape");
                foreach (var shape in shapes)
                {
                    if (!shape.isTrigger) found.Add($"{zone.name}/{shape.name} is not a trigger");
                    // a raft at full speed must not step over it; a coin may be missed
                    if (!(zone is PickupZone) && Thickness(shape) + 0.0001f < depth)
                        found.Add($"{zone.name}/{shape.name} is {Thickness(shape):0.00} m thick, needs {depth:0.00}");
                }
            }
            foreach (var part in level.GetComponentsInChildren<Component>(true))
                if (part is Camera || part is Canvas || part is AudioListener)
                    found.Add(part.name + " does not belong in a level");
            return found;
        }

        static void Listed<T>(List<string> found, LevelRoot level, string name, IReadOnlyCollection<T> listed)
            where T : Component
        {
            var there = level.GetComponentsInChildren<T>(true);
            if (there.Length != listed.Count || there.Any(one => !listed.Contains(one)))
                found.Add($"the {name} listed do not match the level's objects");
        }

        static void Cue(List<string> found, string name, string cue)
        {
            if (!string.IsNullOrEmpty(cue) && Array.IndexOf(AudioCues.All, cue) < 0)
                found.Add($"{name}: there is no sound {cue}");
        }

        /// <summary>Metres over the water from a point to the box around a collider.</summary>
        static float Flat(Collider collider, Vector3 from)
        {
            var (centre, size) = Local(collider);
            var at = collider.transform;
            var half = 0.5f * size;
            var box = new Bounds(at.TransformPoint(centre), Vector3.zero);
            for (var corner = 0; corner < 8; corner++)
                box.Encapsulate(at.TransformPoint(centre + Vector3.Scale(half, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f))));
            from.y = box.center.y;
            return Vector3.Distance(from, box.ClosestPoint(from));
        }

        /// <summary>The thinnest way across the shape, measured on its own level axes. A prefab
        /// that is not in a scene has no physics bounds, so the shape is measured itself.</summary>
        static float Thickness(Collider collider)
        {
            var size = Local(collider).Size;
            var scale = collider.transform.lossyScale;
            var thinnest = float.PositiveInfinity;
            for (var axis = 0; axis < 3; axis++)
            {
                var way = Vector3.zero;
                way[axis] = 1f;
                if (Mathf.Abs((collider.transform.rotation * way).y) < 0.7f)
                    thinnest = Mathf.Min(thinnest, size[axis] * Mathf.Abs(scale[axis]));
            }
            return thinnest;
        }

        static (Vector3 Centre, Vector3 Size) Local(Collider collider)
        {
            switch (collider)
            {
                case BoxCollider box: return (box.center, box.size);
                case SphereCollider ball: return (ball.center, Vector3.one * (ball.radius * 2f));
                case CapsuleCollider capsule:
                    var size = Vector3.one * (capsule.radius * 2f);
                    size[capsule.direction] = Mathf.Max(capsule.height, capsule.radius * 2f);
                    return (capsule.center, size);
                case MeshCollider mesh: return (mesh.sharedMesh.bounds.center, mesh.sharedMesh.bounds.size);
                default: return (Vector3.zero, Vector3.zero);
            }
        }

        sealed class Quiet : ILog
        {
            public bool IsEnabled(LogCategory category, LogLevel level) => false;
            public void Write(LogCategory category, LogLevel level, string message) { }
        }
    }
}
