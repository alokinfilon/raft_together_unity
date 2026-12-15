using System;
using System.Threading;
using System.Threading.Tasks;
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

    /// <summary>A short buzz. <see cref="NullHaptics"/> stands in where the device cannot buzz; the
    /// phone adapter is in Systems.</summary>
    public interface IHaptics
    {
        void Pulse(HapticKind kind);
    }

    public sealed class NullHaptics : IHaptics
    {
        public void Pulse(HapticKind kind) { }
    }

    /// <summary>Lets a pulse through only while vibration is on, and never more often than one in
    /// a hundred milliseconds, so a burst of events cannot become a continuous buzz.</summary>
    public sealed class GatedHaptics : IHaptics
    {
        public const double MinGapSeconds = 0.1;

        readonly IHaptics _inner;
        readonly Func<bool> _enabled;
        readonly Func<double> _now;
        double _last = double.NegativeInfinity;

        public GatedHaptics(IHaptics inner, Func<bool> enabled, Func<double> now)
        {
            _inner = inner;
            _enabled = enabled;
            _now = now;
        }

        public void Pulse(HapticKind kind)
        {
            if (!_enabled()) return;
            var now = _now();
            if (now - _last < MinGapSeconds) return;
            _last = now;
            try { _inner.Pulse(kind); }
            catch (Exception) { /* a device that cannot buzz never harms a run */ }
        }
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

    /// <summary>The only keys a crash report may carry: nothing that names a person or a device.</summary>
    public static class CrashKeys
    {
        public const string Build = "build", Level = "level", AppState = "app_state", Tier = "tier";
        public static bool IsApproved(string key) =>
            key == Build || key == Level || key == AppState || key == Tier;
    }

    /// <summary>Where the game reports a failure it could not handle. What is sent, and whether
    /// anything is sent, is for the adapter and the player's consent to decide.</summary>
    public interface ICrashReporter
    {
        Task<OpStatus> StartAsync(CancellationToken ct);
        void SetEnabled(bool enabled);
        void RecordException(Exception exception, string context);
        void Breadcrumb(string message);
        /// <summary>Only the keys of <see cref="CrashKeys"/>; anything else is refused.</summary>
        void SetKey(string key, string value);
    }

    /// <summary>Forwards only while crash reporting is its own granted category (not analytics),
    /// and only the approved keys. Never throws into the game.</summary>
    public sealed class ConsentGatedCrashReporter : ICrashReporter
    {
        readonly ICrashReporter _inner;
        readonly IConsentService _consent;
        readonly ILog _log;
        bool _enabled = true;

        public ConsentGatedCrashReporter(ICrashReporter inner, IConsentService consent, ILog log = null)
        {
            _inner = inner;
            _consent = consent;
            _log = log;
        }

        bool Open => _enabled && _consent.IsAllowed(ConsentCategory.CrashReporting);

        public async Task<OpStatus> StartAsync(CancellationToken ct)
        {
            if (!Open) return OpStatus.Unavailable;
            try { return await _inner.StartAsync(ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { return OpStatus.Cancelled; }
            catch (Exception error)
            {
                _log?.Write(LogCategory.Consent, LogLevel.Warning, "crash reporter did not start: " + error.GetType().Name);
                return OpStatus.Failed;
            }
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            Guard(() => _inner.SetEnabled(enabled));
        }

        public void RecordException(Exception exception, string context)
        {
            if (Open) Guard(() => _inner.RecordException(exception, context));
        }

        public void Breadcrumb(string message)
        {
            if (Open) Guard(() => _inner.Breadcrumb(message));
        }

        public void SetKey(string key, string value)
        {
            if (!CrashKeys.IsApproved(key))
            {
                _log?.Write(LogCategory.Consent, LogLevel.Warning, "crash key refused: " + key);
                return;
            }
            if (Open) Guard(() => _inner.SetKey(key, value));
        }

        /// <summary>The warning about a fault is itself a log line, and the log feeds this reporter:
        /// a call made while one is being handled is dropped, so a failing reporter cannot loop.</summary>
        bool _handling;

        void Guard(Action action)
        {
            if (_handling) return;
            _handling = true;
            try { action(); }
            catch (Exception error)
            {
                _log?.Write(LogCategory.Consent, LogLevel.Warning, "crash reporter failed: " + error.GetType().Name);
            }
            finally { _handling = false; }
        }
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

    /// <summary>The names, shipped answers and allowed ranges of the values that may change after
    /// release. An answer outside its range is replaced by the shipped one, so a bad value from
    /// outside can never break a run.</summary>
    public static class RemoteKeys
    {
        public const string LoadDeadline = "run.load_deadline_seconds";
        public const int LoadDeadlineDefault = 10, LoadDeadlineMin = 3, LoadDeadlineMax = 30;

        public static int LoadDeadlineSeconds(IRemoteConfig config)
        {
            var value = config == null ? LoadDeadlineDefault : config.GetInt(LoadDeadline, LoadDeadlineDefault);
            return value < LoadDeadlineMin || value > LoadDeadlineMax ? LoadDeadlineDefault : value;
        }
    }
}
