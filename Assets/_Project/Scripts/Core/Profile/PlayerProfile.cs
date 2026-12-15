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
        public const string TutorialBasics = "milestone.tutorial.basics";
    }

    /// <summary>What the profile holds about one level. A copy, and a value: it cannot be changed.</summary>
    public sealed record LevelRecord
    {
        public string LevelId { get; init; }
        public bool Completed { get; init; }
        /// <summary>-1 until the level has been won.</summary>
        public long BestTimeMs { get; init; }
        public long Attempts { get; init; }
        /// <summary>The most stars any run of this level has earned, 0 to 3.</summary>
        public int Stars { get; init; }
    }

    /// <summary>What screens may know about progress.</summary>
    public interface IReadOnlyProfile
    {
        /// <summary>Null when the level has never been finished, won or lost.</summary>
        LevelRecord FindLevel(string levelId);
        bool HasMilestone(string id);
        /// <summary>Empty when nothing is selected for the slot.</summary>
        string SelectedCosmetic(string slotId);
        /// <summary>The coins that can be spent.</summary>
        long Coins { get; }
        /// <summary>The best stars of every level added up.</summary>
        int TotalStars { get; }
        /// <summary>Bought, or given. Things that cost nothing are owned without being listed here.</summary>
        bool OwnsCosmetic(string cosmeticId);
    }

    /// <summary>The progress record, kept as the tree that is saved, so fields this version does
    /// not know survive being written again. Only the repository changes it. The tree holds
    /// dictionaries, lists, strings, long, double, bool and null.</summary>
    public sealed class PlayerProfile : IReadOnlyProfile
    {
        /// <summary>How many run ids are remembered, so one result is never counted twice.</summary>
        const int AppliedKept = 32;
        const int StarMax = 3;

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
            Need<Dictionary<string, object>>(_data, "wallet");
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
                Stars = (int)Math.Max(0, Math.Min(StarMax, Whole(stored, "stars", 0))),
            };
        }

        public bool HasMilestone(string id) => Seen.Contains(id);

        Dictionary<string, object> Wallet => (Dictionary<string, object>)_data["wallet"];
        List<object> Unlocked =>
            (List<object>)((Dictionary<string, object>)_data["cosmetics"])["unlocked"];

        public long Coins => Math.Max(0, Whole(Wallet, "coins", 0));

        public int TotalStars
        {
            get
            {
                var total = 0;
                foreach (var level in Levels.Values)
                    if (level is Dictionary<string, object> stored)
                        total += (int)Math.Max(0, Math.Min(StarMax, Whole(stored, "stars", 0)));
                return total;
            }
        }

        public bool OwnsCosmetic(string cosmeticId) => Unlocked.Contains(cosmeticId);

        /// <summary>Takes the price and adds the item, together or not at all. False when it is
        /// already owned or the coins are not there.</summary>
        public bool Purchase(string cosmeticId, long price)
        {
            if (price < 0 || OwnsCosmetic(cosmeticId) || Coins < price) return false;
            Wallet["coins"] = Coins - price;
            Unlocked.Add(cosmeticId);
            return true;
        }

        /// <summary>Added without paying: for what is given.</summary>
        public bool Grant(string cosmeticId)
        {
            if (OwnsCosmetic(cosmeticId)) return false;
            Unlocked.Add(cosmeticId);
            return true;
        }

        public string SelectedCosmetic(string slotId) =>
            Selected.TryGetValue(slotId, out var chosen) && chosen is string text ? text : "";

        /// <summary>False when this run was already counted.</summary>
        public bool ApplyRun(RunResult result, out RunReward reward)
        {
            var applied = (List<object>)_data["appliedRunIds"];
            reward = default;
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
            var bestStars = (int)Math.Max(0, Math.Min(StarMax, Whole(record, "stars", 0)));
            var stars = Math.Max(0, Math.Min(StarMax, result.Stars));
            reward = Economy.Reward(won, result.PickupCount, stars, bestStars);
            record["stars"] = (long)Math.Max(bestStars, stars);
            Wallet["coins"] = Coins + reward.Coins;
            Wallet["earned"] = Math.Max(0, Whole(Wallet, "earned", 0)) + reward.Coins;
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
