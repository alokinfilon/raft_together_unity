using System;
using System.Collections.Generic;
using Game.Core.Run;

namespace Game.Core.Profile
{
    /// <summary>Ids of one-time events remembered in the profile. Saved, so never changed.</summary>
    public static class Milestones
    {
        public const string WelcomeSeen = "milestone.welcome.seen";
        public const string FtueSeen = "milestone.ftue.seen";
    }

    /// <summary>What the profile holds about one level. A copy.</summary>
    public sealed class LevelRecord
    {
        public string LevelId;
        public bool Completed;
        /// <summary>-1 until the level has been won.</summary>
        public long BestTimeMs;
        public long Attempts;
    }

    /// <summary>What screens may know about progress.</summary>
    public interface IReadOnlyProfile
    {
        /// <summary>Null when the level has never been finished, won or lost.</summary>
        LevelRecord FindLevel(string levelId);
        bool HasMilestone(string id);
        /// <summary>Empty when nothing is selected for the slot.</summary>
        string SelectedCosmetic(string slotId);
    }

    /// <summary>The progress record, kept as the tree that is saved, so fields this version does
    /// not know survive being written again. Only the repository changes it. The tree holds
    /// dictionaries, lists, strings, long, double, bool and null.</summary>
    public sealed class PlayerProfile : IReadOnlyProfile
    {
        /// <summary>How many run ids are remembered, so one result is never counted twice.</summary>
        const int AppliedKept = 32;

        readonly Dictionary<string, object> _data;

        /// <summary>Content is already at the current schema; anything missing or of the wrong
        /// type gets its default.</summary>
        public PlayerProfile(Dictionary<string, object> content = null)
        {
            _data = content == null ? new Dictionary<string, object>() : Tree.Copy(content);
            Need<Dictionary<string, object>>(_data, "levels");
            var cosmetics = Need<Dictionary<string, object>>(_data, "cosmetics");
            Need<List<object>>(cosmetics, "unlocked");
            Need<Dictionary<string, object>>(cosmetics, "selected");
            Need<List<object>>(_data, "milestones");
            Need<List<object>>(_data, "appliedRunIds");
        }

        public Dictionary<string, object> Snapshot() => Tree.Copy(_data);

        Dictionary<string, object> Levels => (Dictionary<string, object>)_data["levels"];
        Dictionary<string, object> Selected =>
            (Dictionary<string, object>)((Dictionary<string, object>)_data["cosmetics"])["selected"];
        List<object> Seen => (List<object>)_data["milestones"];

        public LevelRecord FindLevel(string levelId)
        {
            if (!(Levels.TryGetValue(levelId, out var value) && value is Dictionary<string, object> stored)) return null;
            return new LevelRecord
            {
                LevelId = levelId,
                Completed = Yes(stored, "completed"),
                BestTimeMs = Whole(stored, "bestTimeMs", -1),
                Attempts = Whole(stored, "attempts", 0),
            };
        }

        public bool HasMilestone(string id) => Seen.Contains(id);

        public string SelectedCosmetic(string slotId) =>
            Selected.TryGetValue(slotId, out var chosen) && chosen is string text ? text : "";

        /// <summary>False when this run was already counted.</summary>
        public bool ApplyRun(RunResult result)
        {
            var applied = (List<object>)_data["appliedRunIds"];
            if (applied.Contains(result.RunId.Text)) return false;
            applied.Add(result.RunId.Text);
            while (applied.Count > AppliedKept) applied.RemoveAt(0);
            var record = Need<Dictionary<string, object>>(Levels, result.LevelId);
            record["attempts"] = Whole(record, "attempts", 0) + 1;
            var won = result.Outcome == RunOutcome.Won;
            record["completed"] = Yes(record, "completed") || won;
            if (won)
            {
                var time = (long)Math.Round(result.Seconds * 1000, MidpointRounding.AwayFromZero);
                var best = Whole(record, "bestTimeMs", -1);
                record["bestTimeMs"] = best < 0 ? time : Math.Min(best, time);
            }
            MarkMilestone(Milestones.FtueSeen);
            return true;
        }

        public bool SelectCosmetic(string slotId, string cosmeticId)
        {
            if (SelectedCosmetic(slotId) == cosmeticId) return false;
            Selected[slotId] = cosmeticId;
            return true;
        }

        public bool MarkMilestone(string id)
        {
            if (HasMilestone(id)) return false;
            Seen.Add(id);
            return true;
        }

        static T Need<T>(Dictionary<string, object> into, string key) where T : class, new()
        {
            if (into.TryGetValue(key, out var value) && value is T right) return right;
            var made = new T();
            into[key] = made;
            return made;
        }

        static bool Yes(Dictionary<string, object> record, string key) =>
            record.TryGetValue(key, out var value) && value is bool yes && yes;

        static long Whole(Dictionary<string, object> record, string key, long fallback)
        {
            record.TryGetValue(key, out var value);
            if (value is long whole) return whole;
            return value is double real ? (long)real : fallback;
        }
    }

    /// <summary>Deep copies of a saved tree.</summary>
    public static class Tree
    {
        public static Dictionary<string, object> Copy(Dictionary<string, object> from)
        {
            var copy = new Dictionary<string, object>(from.Count);
            foreach (var pair in from) copy[pair.Key] = CopyValue(pair.Value);
            return copy;
        }

        static object CopyValue(object value)
        {
            if (value is Dictionary<string, object> map) return Copy(map);
            if (!(value is List<object> list)) return value;
            var copy = new List<object>(list.Count);
            foreach (var one in list) copy.Add(CopyValue(one));
            return copy;
        }
    }
}
