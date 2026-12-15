using System;
using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Run;
using Game.Gameplay.Run;

namespace Game.Boot.Root
{
    /// <summary>What each value of the typed analytics list means. Fixed per kind, and coarse on
    /// purpose: no positions, no times of day, no device.</summary>
    public static class AnalyticsCodes
    {
        public const int Won = 1, Lost = 2;
        public const int SaveFromBackup = 1, SaveStartedFresh = 2;

        public static int Outcome(RunOutcome outcome) => outcome == RunOutcome.Won ? Won : Lost;

        /// <summary>Seconds from the start of the app to the menu, in five steps.</summary>
        public static int BootBucket(double seconds) =>
            seconds < 1.0 ? 0 : seconds < 2.0 ? 1 : seconds < 4.0 ? 2 : seconds < 8.0 ? 3 : 4;

        /// <summary>A switch: 0 or 1. A slider: 0 when left at its default, 1 when moved. Never the
        /// exact value.</summary>
        public static int Setting(ISettingsStore settings, string name)
        {
            if (name == SettingKeys.AudioMute.Name) return settings.Get(SettingKeys.AudioMute) ? 1 : 0;
            if (name == SettingKeys.ControlsSwapped.Name) return settings.Get(SettingKeys.ControlsSwapped) ? 1 : 0;
            if (name == SettingKeys.BatterySaver.Name) return settings.Get(SettingKeys.BatterySaver) ? 1 : 0;
            if (name == SettingKeys.HighFps.Name) return settings.Get(SettingKeys.HighFps) ? 1 : 0;
            if (name == SettingKeys.CrewOn.Name) return settings.Get(SettingKeys.CrewOn) ? 1 : 0;
            if (name == SettingKeys.ControlsScale.Name) return Moved(settings, SettingKeys.ControlsScale);
            if (name == SettingKeys.SteerDeadZone.Name) return Moved(settings, SettingKeys.SteerDeadZone);
            if (name == SettingKeys.SteerCurve.Name) return Moved(settings, SettingKeys.SteerCurve);
            if (name == SettingKeys.QualityOverride.Name) return Moved(settings, SettingKeys.QualityOverride);
            return 0;
        }

        static int Moved(ISettingsStore settings, SettingKey<double> key) =>
            settings.Get(key) != key.Default ? 1 : 0;
    }

    /// <summary>Turns facts of the run into the short typed analytics list, and nothing else.
    /// Whether anything leaves the device is the consent gate's decision, not this class's.</summary>
    public sealed class RunAnalyticsMapper
    {
        readonly IAnalytics _analytics;
        readonly Dictionary<string, int> _attempts = new Dictionary<string, int>();

        public RunAnalyticsMapper(IAnalytics analytics) { _analytics = analytics; }

        /// <summary>Observes one run; the subscriptions end with it.</summary>
        public void Bind(RunScope run, string levelId)
        {
            run.Bag.Add(run.Events.PhaseChanged.Subscribe(change =>
            {
                if (change.From != RunPhase.Countdown || change.To != RunPhase.Active) return;
                _attempts.TryGetValue(levelId, out var before);
                _attempts[levelId] = before + 1;
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.RunStarted, levelId, before + 1));
            }));
            run.Bag.Add(run.Events.CheckpointReached.Subscribe(info =>
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.CheckpointReached, levelId, info.Index))));
            run.Bag.Add(run.Events.RunFinished.Subscribe(result =>
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.RunFinished, result.LevelId,
                    AnalyticsCodes.Outcome(result.Outcome), (int)(result.Seconds * 1000.0)))));
        }
    }

    /// <summary>The same for the application: ready, settings changed, a save that had to be
    /// recovered, a level that would not load. A new run is handed to the run mapper when one starts.</summary>
    public sealed class AppAnalyticsMapper : IDisposable
    {
        readonly IAnalytics _analytics;
        readonly RunAnalyticsMapper _runs;
        readonly Func<RunScope> _current;
        readonly Func<string> _levelId;
        readonly Func<double> _sinceStart;
        readonly SubscriptionBag _bag = new SubscriptionBag();
        bool _ready;

        public AppAnalyticsMapper(AppEvents events, IAnalytics analytics, Func<RunScope> currentRun, Func<string> levelId,
            Func<double> sinceStart = null, Func<string, int> coarseSetting = null)
        {
            _analytics = analytics;
            _runs = new RunAnalyticsMapper(analytics);
            _current = currentRun;
            _levelId = levelId;
            _sinceStart = sinceStart ?? (() => 0.0);
            _bag.Add(events.AppStateChanged.Subscribe(OnState));
            _bag.Add(events.SettingsChanged.Subscribe(change =>
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.SettingsChanged, change.Key,
                    coarseSetting != null ? coarseSetting(change.Key) : 0))));
            _bag.Add(events.LoadFailed.Subscribe(failure =>
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.LoadFailed, failure.LevelId, (int)failure.Status))));
        }

        /// <summary>After the profile was read.</summary>
        public void ProfileLoaded(ProfileStatus status)
        {
            if (status == ProfileStatus.RecoveredFromBackup)
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.SaveRecovered, "", AnalyticsCodes.SaveFromBackup));
            else if (status == ProfileStatus.StartedFresh)
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.SaveRecovered, "", AnalyticsCodes.SaveStartedFresh));
        }

        void OnState(AppState state)
        {
            if (state == AppState.Menu && !_ready)
            {
                _ready = true;
                var seconds = _sinceStart();
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.AppReady, "", AnalyticsCodes.BootBucket(seconds), (int)(seconds * 1000.0)));
            }
            if (state == AppState.InRun && _current() != null) _runs.Bind(_current(), _levelId());
        }

        public void Dispose() => _bag.Dispose();
    }
}
