using Game.Core.Common;
using Game.Core.Profile;
using Game.Core.Run;

namespace Game.Core.Ports
{
    /// <summary>The words of the game, by key. Missing keys come back as the key itself.</summary>
    public interface ITextSource
    {
        string Text(string key);
        /// <summary>The text with {0}, {1} filled in. A text that does not fit its arguments comes back unfilled.</summary>
        string Text(string key, params object[] args);
    }

    /// <summary>Whether the phone itself is in its power-saving mode.</summary>
    public interface IPowerProbe
    {
        bool IsPowerSave { get; }
    }

    public sealed class NullPowerProbe : IPowerProbe
    {
        public bool IsPowerSave => false;
    }

    public enum HapticKind { Light, Medium, Heavy }

    /// <summary>A short buzz. Nothing buzzes yet; <see cref="NullHaptics"/> stands in until a device
    /// adapter exists.</summary>
    public interface IHaptics
    {
        void Pulse(HapticKind kind);
    }

    public sealed class NullHaptics : IHaptics
    {
        public void Pulse(HapticKind kind) { }
    }

    /// <summary>Holds that stop the game from running: the pause menu, a load, the result, the
    /// app in the background. Paused while any hold is held.</summary>
    public interface IPauseService
    {
        bool IsPaused { get; }
        System.Collections.Generic.IEnumerable<Game.Core.App.PauseReason> Reasons { get; }
        Game.Core.App.PauseHold Acquire(Game.Core.App.PauseReason reason);
    }

    /// <summary>The only way progress is read and changed. Writing is synchronous: a suspend must not
    /// lose what it asked to keep, and a save is small. Only the repository writes the files.</summary>
    public interface IProfileRepository
    {
        ProfileStatus Status { get; }
        IReadOnlyProfile Current { get; }
        int FailedInARow { get; }
        bool HasChanges { get; }
        /// <summary>Progress can be written, so coins can be spent and choices kept.</summary>
        bool CanWrite { get; }
        /// <summary>What the run most recently counted paid.</summary>
        RunReward LastReward { get; }
        /// <summary>True when writes have failed often enough that the player should be told.</summary>
        bool NeedsToTellPlayer { get; }
        ProfileStatus Load();
        /// <summary>False when this run was already counted.</summary>
        bool ApplyRunResult(RunResult result);
        bool Purchase(string cosmeticId, long price);
        void SelectCosmetic(string slotId, string cosmeticId);
        void MarkMilestone(string id);
        bool Commit(CommitReason reason);
        /// <summary>Called every frame: writes a choice that has waited long enough.</summary>
        void FlushDue();
        bool Reset();
    }


    /// <summary>Where the game reports a failure it could not handle. What is sent, and whether
    /// anything is sent, is for the adapter and the player's consent to decide.</summary>
    public interface ICrashReporter
    {
        void Record(string where, string detail);
    }

    /// <summary>What stands in until a real reporter is added, and when consent is denied.</summary>
    public sealed class NullCrashReporter : ICrashReporter
    {
        public void Record(string where, string detail) { }
    }

    /// <summary>Values that may be changed after release without a new build. Every question
    /// carries its answer for when nothing has been set.</summary>
    public interface IRemoteConfig
    {
        int GetInt(string key, int fallback);
        bool GetBool(string key, bool fallback);
    }

    /// <summary>Always the fallback: the game plays the same with no network.</summary>
    public sealed class DefaultRemoteConfig : IRemoteConfig
    {
        public int GetInt(string key, int fallback) => fallback;
        public bool GetBool(string key, bool fallback) => fallback;
    }

    /// <summary>Takes events and keeps none.</summary>
    public sealed class NullAnalytics : IAnalytics
    {
        public void Track(AnalyticsEvent analyticsEvent) { }
    }
}
