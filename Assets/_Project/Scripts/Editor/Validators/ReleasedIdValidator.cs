using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Gameplay.Content;
using Game.Gameplay.Vehicle;

namespace Game.Editor.Validators
{
    /// <summary>Phase 38: an id that shipped is never reused, repurposed or silently dropped. The snapshot file
    /// holds one line for each id of each release: <c>version | id | type</c>. A released id must still be in the
    /// catalogue with the same type, or be on the retired list (saves may still name it).</summary>
    public static class ReleasedIdValidator
    {
        public const string SnapshotPath = "docs/operations/released-ids.txt";

        public static string TypeOf(ContentDefinition one) =>
            one is LevelDefinition ? "level" : one is CosmeticDefinition ? "cosmetic" : one is RaftDefinition ? "raft"
            : one is HazardDefinition ? "hazard" : one is PickupDefinition ? "pickup" : one is TuningProfile ? "tuning"
            : one is TutorialDefinition ? "tutorial" : one is QualityTierDefinition ? "tier" : "other";

        public static List<(string id, string type)> Current(GameCatalogue catalogue) =>
            catalogue.Levels.Cast<ContentDefinition>().Concat(catalogue.Cosmetics).Concat(catalogue.Rafts).Concat(catalogue.Hazards)
                .Concat(catalogue.Pickups).Concat(catalogue.Tunings).Concat(catalogue.Tutorials).Concat(catalogue.Tiers)
                .Select(one => (one.Id, TypeOf(one))).ToList();

        public static List<string> Check(string snapshotText, IReadOnlyCollection<(string id, string type)> current, IReadOnlyCollection<string> retired)
        {
            var found = new List<string>();
            foreach (var line in (snapshotText ?? "").Split('\n').Select(one => one.Trim()).Where(one => one.Length > 0 && !one.StartsWith("#")))
            {
                var part = line.Split('|').Select(one => one.Trim()).ToArray();
                if (part.Length < 3) { found.Add("a snapshot line is not 'version | id | type': " + line); continue; }
                var now = current.Where(one => one.id == part[1]).ToList();
                if (now.Count == 0)
                {
                    if (!retired.Contains(part[1])) found.Add($"{part[1]} (released in {part[0]}) is gone and is not on the retired list");
                }
                else if (now[0].type != part[2])
                    found.Add($"{part[1]} was a {part[2]} in {part[0]} and is now a {now[0].type}");
            }
            return found;
        }

        public static List<string> CheckProject(GameCatalogue catalogue) =>
            Check(File.Exists(SnapshotPath) ? File.ReadAllText(SnapshotPath) : "", Current(catalogue), catalogue.RetiredIds.ToList());
    }
}
