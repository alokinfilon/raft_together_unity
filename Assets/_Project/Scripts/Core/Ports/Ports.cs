using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Core.Common;

namespace Game.Core.Ports
{
    public enum CommitReason { RunEnd, Milestone, Suspend, Quit, Reset, Purchase, ProfileChoice, Debounce }
    public enum ProfileStatus { NotLoaded, Healthy, RecoveredFromBackup, StartedFresh, ReadOnly, Unavailable }
    public enum SaveFile { Primary, Backup }
    public enum SaveReadStatus { Ok, Missing, IoError }

    public readonly struct SaveReadResult
    {
        public readonly SaveReadStatus Status;
        public readonly byte[] Data;
        public SaveReadResult(SaveReadStatus status, byte[] data = null) { Status = status; Data = data ?? new byte[0]; }
    }

    public interface ISaveStore
    {
        void DiscardUnfinished();
        SaveReadResult Read(SaveFile file);
        bool WriteAtomic(byte[] data, Func<byte[], bool> verify);
        bool Quarantine(SaveFile file);
        bool DeleteAll();
    }

    public sealed class ProfileEnvelope
    {
        public readonly int SchemaVersion;
        public readonly Dictionary<string, object> Payload;
        public ProfileEnvelope(int schemaVersion, Dictionary<string, object> payload) { SchemaVersion = schemaVersion; Payload = payload; }
    }

    public interface IProfileSerializer
    {
        byte[] Encode(int schemaVersion, double savedAtUtc, Dictionary<string, object> payload);
        /// <summary>Null when the bytes are damaged.</summary>
        ProfileEnvelope TryDecode(byte[] bytes);
    }

    /// <summary>One preference: its name, default and allowed range.</summary>
    public sealed class SettingKey<T> where T : IComparable<T>
    {
        public readonly string Name;
        public T Minimum => _minimum;
        public T Maximum => _maximum;
        public readonly T Default;
        readonly bool _ranged;
        readonly T _minimum, _maximum;

        public SettingKey(string name, T fallback) { Name = name; Default = fallback; }

        public SettingKey(string name, T fallback, T minimum, T maximum) : this(name, fallback)
        {
            _ranged = true;
            _minimum = minimum;
            _maximum = maximum;
        }

        public bool Accepts(T value) =>
            !_ranged || (value.CompareTo(_minimum) >= 0 && value.CompareTo(_maximum) <= 0);
    }

    public static class SettingKeys
    {
        public static readonly SettingKey<bool> AudioMute = new SettingKey<bool>("settings.audio.mute", false);
        public static readonly SettingKey<bool> ControlsSwapped = new SettingKey<bool>("settings.controls.swapped", false);
        public static readonly SettingKey<double> ControlsScale = new SettingKey<double>("settings.controls.scale", 1.0, 0.75, 1.5);
        /// <summary>How far a steering input must move before it counts.</summary>
        public static readonly SettingKey<double> SteerDeadZone = new SettingKey<double>("settings.controls.dead_zone", 0.15, 0.0, 0.5);
        /// <summary>1 is linear; higher is gentler near the middle.</summary>
        public static readonly SettingKey<double> SteerCurve = new SettingKey<double>("settings.controls.curve", 1.0, 1.0, 3.0);
        /// <summary>Holds the game at 30 fps to save the battery.</summary>
        public static readonly SettingKey<bool> BatterySaver = new SettingKey<bool>("settings.display.battery_saver", false);
        /// <summary>0 chooses the quality for the phone, 1 forces Low, 2 forces Standard.</summary>
        public static readonly SettingKey<double> QualityOverride = new SettingKey<double>("settings.display.quality_override", 0.0, 0.0, 2.0);
        public static readonly SettingKey<bool> HighFps = new SettingKey<bool>("settings.display.high_fps", false);
        /// <summary>Whether three crew mates ride with the player. Off, the player rides alone.</summary>
        public static readonly SettingKey<bool> CrewOn = new SettingKey<bool>("settings.crew.on", true);
        /// <summary>A short buzz on pickups, checkpoints, hits and results.</summary>
        public static readonly SettingKey<bool> Vibration = new SettingKey<bool>("settings.vibration", true);
        /// <summary>Calmer presentation: no camera shake, thinner effects. Never changes a rule.</summary>
        public static readonly SettingKey<bool> ReduceShake = new SettingKey<bool>("settings.reduceshake", false);
        /// <summary>How strongly a steering input counts, 1 being as it is.</summary>
        public static readonly SettingKey<double> Sensitivity = new SettingKey<double>("settings.controls.sensitivity", 1.0, 0.5, 1.5);
        public static readonly SettingKey<double> MusicVolume = new SettingKey<double>("settings.audio.music", 0.8, 0.0, 1.0);
        public static readonly SettingKey<double> SfxVolume = new SettingKey<double>("settings.audio.sfx", 1.0, 0.0, 1.0);
        public static readonly SettingKey<double> UiVolume = new SettingKey<double>("settings.audio.ui", 1.0, 0.0, 1.0);
    }

    public interface ISettingsStore
    {
        /// <summary>False when what is stored cannot be read; defaults are then used.</summary>
        bool Open();
        T Get<T>(SettingKey<T> key) where T : IComparable<T>;
        void Set<T>(SettingKey<T> key, T value) where T : IComparable<T>;
        bool Flush();
    }

    /// <summary>Wall time, for stamps and deadlines. Rules count ticks instead.</summary>
    public interface IClock
    {
        /// <summary>Seconds since 1970, UTC.</summary>
        double UtcNow { get; }
        /// <summary>Seconds since the application started.</summary>
        double SinceStart { get; }
    }

    public enum ConsentCategory { Analytics, CrashReporting }

    public interface IConsentService
    {
        EventSignal<ConsentCategory> Changed { get; }
        bool IsAllowed(ConsentCategory category);
        void SetAllowed(ConsentCategory category, bool allowed);
    }

    public enum AnalyticsKind { AppReady, RunStarted, RunFinished, CheckpointReached, LoadFailed, SaveRecovered, SettingsChanged }

    public readonly struct AnalyticsEvent
    {
        public readonly AnalyticsKind Kind;
        public readonly string ContentId;
        public readonly int Value, DurationMs;

        public AnalyticsEvent(AnalyticsKind kind, string contentId = "", int value = 0, int durationMs = 0)
        {
            Kind = kind;
            ContentId = contentId;
            Value = value;
            DurationMs = durationMs;
        }
    }

    /// <summary>The one door through which a measurement could leave the device. Neither call
    /// may throw or block; a vendor adapter queues and returns.</summary>
    public interface IAnalytics
    {
        void Track(in AnalyticsEvent evt);
        Task FlushAsync(CancellationToken ct);
    }

    /// <summary>Forwards only while consent is granted. Denied events are dropped, never queued.
    /// A vendor that throws, or a flush that never ends, changes nothing for the game.</summary>
    public sealed class ConsentGatedAnalytics : IAnalytics
    {
        public const int FlushDeadlineMs = 2000;

        readonly IAnalytics _inner;
        readonly IConsentService _consent;
        readonly ILog _log;
        readonly int _deadlineMs;

        public ConsentGatedAnalytics(IAnalytics inner, IConsentService consent, ILog log = null, int flushDeadlineMs = FlushDeadlineMs)
        {
            _inner = inner;
            _consent = consent;
            _log = log;
            _deadlineMs = flushDeadlineMs;
        }

        public void Track(in AnalyticsEvent evt)
        {
            if (!_consent.IsAllowed(ConsentCategory.Analytics)) return;
            try { _inner.Track(evt); }
            catch (Exception error) { _log?.Write(LogCategory.Consent, LogLevel.Warning, "analytics track failed: " + error.GetType().Name + ": " + error.Message); }
        }

        public async Task FlushAsync(CancellationToken ct)
        {
            if (!_consent.IsAllowed(ConsentCategory.Analytics)) return;
            using (var stop = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                try
                {
                    var work = _inner.FlushAsync(stop.Token);
                    var done = await Task.WhenAny(work, Task.Delay(_deadlineMs, stop.Token)).ConfigureAwait(false);
                    stop.Cancel();
                    if (done == work) await work.ConfigureAwait(false);
                    else if (!ct.IsCancellationRequested)
                        _log?.Write(LogCategory.Consent, LogLevel.Warning, "analytics flush passed its deadline");
                }
                catch (OperationCanceledException) { }
                catch (Exception error) { _log?.Write(LogCategory.Consent, LogLevel.Warning, "analytics flush failed: " + error.GetType().Name + ": " + error.Message); }
            }
        }
    }
}
