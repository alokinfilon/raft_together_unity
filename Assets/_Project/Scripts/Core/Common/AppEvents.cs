using System;
using Game.Core.Ports;

namespace Game.Core.Common
{
    public enum AppState { Booting, Menu, LoadingLevel, InRun, Unloading }
    public enum LifecycleState { Foreground, Interrupted, Background }
    public enum MemoryPressure { Low }

    /// <summary>The one result of an operation that can fail or take time.</summary>
    public enum OpStatus { Failed, Succeeded, TimedOut, Cancelled, Unavailable }

    /// <summary>Payload after every write attempt of the profile.</summary>
    public readonly struct ProfileSavedInfo
    {
        public readonly bool Success;
        public readonly CommitReason Reason;
        public ProfileSavedInfo(bool success, CommitReason reason) { Success = success; Reason = reason; }
    }

    /// <summary>A level that could not be made ready, and how.</summary>
    public readonly struct LoadFailure
    {
        public readonly string LevelId;
        public readonly OpStatus Status;
        public LoadFailure(string levelId, OpStatus status) { LevelId = levelId; Status = status; }
    }

    /// <summary>Which setting changed, never its value.</summary>
    public readonly struct SettingChange
    {
        public readonly string Key;
        public SettingChange(string key) { Key = key; }
    }

    /// <summary>Application-wide facts. Each has one publisher.</summary>
    public sealed class AppEvents : IDisposable
    {
        public readonly EventSignal<AppState> AppStateChanged;
        public readonly EventSignal<LifecycleState> LifecycleChanged;
        public readonly EventSignal<bool> PauseChanged;
        public readonly EventSignal<MemoryPressure> LowMemory;
        public readonly EventSignal<ProfileSavedInfo> ProfileSaved;
        public readonly EventSignal<SettingChange> SettingsChanged;
        public readonly EventSignal<LoadFailure> LoadFailed;

        public AppEvents(ILog log)
        {
            AppStateChanged = new EventSignal<AppState>("app_state_changed", log);
            LifecycleChanged = new EventSignal<LifecycleState>("lifecycle_changed", log);
            PauseChanged = new EventSignal<bool>("pause_changed", log);
            LowMemory = new EventSignal<MemoryPressure>("low_memory", log);
            ProfileSaved = new EventSignal<ProfileSavedInfo>("profile_saved", log);
            SettingsChanged = new EventSignal<SettingChange>("settings_changed", log);
            LoadFailed = new EventSignal<LoadFailure>("load_failed", log);
        }

        public int SubscriberCount => AppStateChanged.SubscriberCount + LifecycleChanged.SubscriberCount
            + PauseChanged.SubscriberCount + LowMemory.SubscriberCount + ProfileSaved.SubscriberCount
            + SettingsChanged.SubscriberCount + LoadFailed.SubscriberCount;

        /// <summary>One line for each signal: its name and how many handlers it has.</summary>
        public string DescribeSubscribers() =>
            $"app_state {AppStateChanged.SubscriberCount}, lifecycle {LifecycleChanged.SubscriberCount}, "
            + $"pause {PauseChanged.SubscriberCount}, low_memory {LowMemory.SubscriberCount}, "
            + $"profile_saved {ProfileSaved.SubscriberCount}, settings {SettingsChanged.SubscriberCount}, load_failed {LoadFailed.SubscriberCount}";

        /// <summary>Development builds: tells the observer of every publication.</summary>
        public void Observe(IEventObserver observer)
        {
            AppStateChanged.Observer = observer;
            LifecycleChanged.Observer = observer;
            PauseChanged.Observer = observer;
            LowMemory.Observer = observer;
            ProfileSaved.Observer = observer;
            SettingsChanged.Observer = observer;
            LoadFailed.Observer = observer;
        }

        public void Dispose()
        {
            AppStateChanged.Dispose();
            LifecycleChanged.Dispose();
            PauseChanged.Dispose();
            LowMemory.Dispose();
            ProfileSaved.Dispose();
            SettingsChanged.Dispose();
            LoadFailed.Dispose();
        }
    }
}
