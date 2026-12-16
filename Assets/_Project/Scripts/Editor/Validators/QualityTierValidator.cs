using System.Collections.Generic;
using System.Linq;
using Game.Core.App;
using Game.Gameplay.Content;

namespace Game.Editor.Validators
{
    /// <summary>Phase 30 rule: each quality level is defined exactly once, its numbers are in range, the
    /// lower level never costs more than the higher one, and a tier holds no gameplay value.</summary>
    public static class QualityTierValidator
    {
        public static List<string> Check(IReadOnlyList<QualityTierDefinition> tiers)
        {
            var found = new List<string>();
            foreach (TierLevel level in System.Enum.GetValues(typeof(TierLevel)))
            {
                var count = tiers.Count(one => one != null && one.Level == level);
                if (count == 0) found.Add("quality tier " + level + " has no definition");
                else if (count > 1) found.Add("quality tier " + level + " is defined " + count + " times");
            }
            foreach (var one in tiers)
                if (one != null && !one.InRange()) found.Add(one.Id + ": a number is out of range");
            var low = tiers.FirstOrDefault(one => one != null && one.Level == TierLevel.Low);
            var standard = tiers.FirstOrDefault(one => one != null && one.Level == TierLevel.Standard);
            if (low != null && standard != null
                && (low.RenderScale > standard.RenderScale || low.ShadowDistance > standard.ShadowDistance
                    || low.MaxFrameRate > standard.MaxFrameRate || low.ParticleScale > standard.ParticleScale
                    || low.DecorationDensity > standard.DecorationDensity))
                found.Add("Low costs more than Standard in some number");
            return found;
        }

        /// <summary>Each device exception needs a model, a reason, a record that shows it and a date.</summary>
        public static List<string> Exceptions(IReadOnlyList<DeviceTierException> entries)
        {
            var found = new List<string>();
            for (var index = 0; index < entries.Count; index++)
                if (entries[index] == null || !entries[index].IsComplete())
                    found.Add("device exception " + index + " lacks a model, a reason, a record or a date");
                else if (!System.IO.File.Exists("docs/performance-records/" + entries[index].Record))
                    found.Add("device exception " + entries[index].ModelContains + " cites a record that does not exist");
            return found;
        }

        /// <summary>The fields a tier may carry on top of the id every definition has. A new field has to be added here on purpose, so a
        /// gameplay number cannot slip into a quality tier unnoticed.</summary>
        public static readonly string[] AllowedFields =
        {
            "_level", "_renderScale", "_shadowDistance", "_maxFrameRate", "_particleScale", "_decorationDensity",
        };
    }
}
