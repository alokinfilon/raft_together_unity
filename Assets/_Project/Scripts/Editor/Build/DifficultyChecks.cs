using System.Collections.Generic;
using Game.Core.Run;
using Game.Gameplay.Content;
using Game.Gameplay.Level;
using UnityEngine;

namespace Game.Editor.Build
{
    /// <summary>The difficulty half of the level check (phase 25): targets are written and agree with
    /// each other, and the fairness rules a validator can decide. Each returns plain sentences.</summary>
    public static class DifficultyChecks
    {
        /// <summary>How far a respawn point must be from any hazard.</summary>
        public const float RespawnClearance = 1.5f;

        public static List<string> Targets(LevelDefinition level)
        {
            var found = level.Targets.Problems();
            if (!level.Targets.IsWritten) return found;
            if (level.StarParSeconds > 0f && level.StarParSeconds < level.Targets.MinSeconds)
                found.Add("the third-star time is shorter than the shortest intended run");
            if (level.StarMaxHits < level.Targets.ExpectedHits)
                found.Add("the second star asks for fewer hits than the level expects");
            return found;
        }

        /// <summary>F4: empty energy never leaves the raft stuck for good.</summary>
        public static List<string> EmptyEnergy(RunRules rules)
        {
            var found = new List<string>();
            if (rules.ThrustDrainPerSecond > 0 && !(rules.PassiveRegenPerSecond > 0) && !rules.EmptyEnergyEndsRun)
                found.Add("thrust drains energy but nothing gives it back (F4)");
            return found;
        }

        /// <summary>F6: a limit on attempts comes with checkpoints to come back to.</summary>
        public static List<string> Attempts(RunRules rules, int checkpoints)
        {
            var found = new List<string>();
            if (rules.AttemptLimit > 0 && checkpoints == 0)
                found.Add("a finite attempt limit needs at least one checkpoint (F6)");
            return found;
        }

        /// <summary>F3: neither the start nor a checkpoint sits inside or just in front of a hazard.</summary>
        public static List<string> Respawns(LevelRoot level)
        {
            var found = new List<string>();
            var points = new List<(string Name, Vector3 At)>();
            if (level.StartPoint != null) points.Add(("start", level.StartPoint.position));
            foreach (var marker in level.Checkpoints)
                if (marker != null) points.Add((marker.name, marker.transform.position));
            foreach (var hazard in level.Hazards)
            {
                if (hazard == null) continue;
                foreach (var collider in hazard.GetComponentsInChildren<Collider>())
                {
                    var box = collider.bounds;
                    box.Expand(RespawnClearance * 2f);
                    foreach (var point in points)
                        if (box.Contains(point.At))
                            found.Add($"{point.Name} is within {RespawnClearance} m of {hazard.name} (F3)");
                }
            }
            return found;
        }

        public static List<string> Level(LevelDefinition level, LevelRoot root)
        {
            var found = Targets(level);
            if (level.Tuning != null)
            {
                var rules = level.Tuning.ToRules();
                found.AddRange(EmptyEnergy(rules));
                if (root != null) found.AddRange(Attempts(rules, root.Checkpoints.Count));
            }
            if (root != null) found.AddRange(Respawns(root));
            return found;
        }
    }
}
