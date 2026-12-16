using System;
using System.Collections.Generic;
using Game.Core.App;
using Game.Core.Common;
using Game.Gameplay.Content;

namespace Game.Boot.Root
{
    /// <summary>Reads the quality tier definitions of the catalogue. A missing or out-of-range one is
    /// logged once and the built-in numbers are used instead, so a bad asset never blocks the start.</summary>
    public static class TierSource
    {
        /// <summary>The list for the tier choice; an entry that is not complete is left out.</summary>
        public static IReadOnlyList<DeviceException> Exceptions(IReadOnlyList<DeviceTierException> entries)
        {
            var found = new List<DeviceException>();
            if (entries != null)
                foreach (var one in entries)
                    if (one != null && one.IsComplete()) found.Add(one.ToException());
            return found;
        }

        public static Func<TierLevel, QualityTier> From(IReadOnlyList<QualityTierDefinition> definitions, ILog log)
        {
            var warned = new HashSet<TierLevel>();
            return level =>
            {
                QualityTierDefinition found = null;
                if (definitions != null)
                    foreach (var one in definitions)
                        if (one != null && one.Level == level) { found = one; break; }
                if (found != null && found.InRange()) return found.ToTier();
                if (warned.Add(level))
                    log?.Write(LogCategory.Perf, LogLevel.Warning,
                        "quality tier " + level + (found == null ? " has no definition" : " is out of range")
                        + "; the built-in numbers are used");
                return null; // the caller falls back to the built-in tier
            };
        }
    }
}
