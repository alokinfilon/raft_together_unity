using System;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Run;
using Game.Gameplay.Run;

namespace Game.Boot.Root
{
    /// <summary>Turns facts of the run into the short typed analytics list, and nothing else: no
    /// positions, no times of day, no device. Whether anything leaves the device is the consent
    /// gate's decision, not this class's.</summary>
    public sealed class RunAnalyticsMapper
    {
        readonly IAnalytics _analytics;

        public RunAnalyticsMapper(IAnalytics analytics) { _analytics = analytics; }

        /// <summary>Observes one run; the subscriptions end with it.</summary>
        public void Bind(RunScope run, string levelId)
        {
            run.Bag.Add(run.Events.PhaseChanged.Subscribe(change =>
            {
                if (change.From == RunPhase.Countdown && change.To == RunPhase.Active)
                    _analytics.Track(new AnalyticsEvent(AnalyticsKind.RunStarted, levelId));
            }));
            run.Bag.Add(run.Events.CheckpointReached.Subscribe(info =>
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.CheckpointReached, levelId, info.Index))));
            run.Bag.Add(run.Events.RunFinished.Subscribe(result =>
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.RunFinished, result.LevelId,
                    result.Outcome == RunOutcome.Won ? result.Stars : 0, (int)(result.Seconds * 1000.0)))));
        }
    }

    /// <summary>The same for the application: ready, settings changed, a save that had to be recovered.
    /// A new run is handed to the run mapper when one starts.</summary>
    public sealed class AppAnalyticsMapper : IDisposable
    {
        readonly IAnalytics _analytics;
        readonly RunAnalyticsMapper _runs;
        readonly Func<RunScope> _current;
        readonly Func<string> _levelId;
        readonly SubscriptionBag _bag = new SubscriptionBag();
        bool _ready;

        public AppAnalyticsMapper(AppEvents events, IAnalytics analytics, Func<RunScope> currentRun, Func<string> levelId)
        {
            _analytics = analytics;
            _runs = new RunAnalyticsMapper(analytics);
            _current = currentRun;
            _levelId = levelId;
            _bag.Add(events.AppStateChanged.Subscribe(OnState));
            _bag.Add(events.SettingsChanged.Subscribe(change =>
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.SettingsChanged, change.Key))));
        }

        /// <summary>After the profile was read.</summary>
        public void ProfileLoaded(ProfileStatus status)
        {
            if (status == ProfileStatus.RecoveredFromBackup || status == ProfileStatus.StartedFresh)
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.SaveRecovered, status.ToString()));
        }

        void OnState(AppState state)
        {
            if (state == AppState.Menu && !_ready)
            {
                _ready = true;
                _analytics.Track(new AnalyticsEvent(AnalyticsKind.AppReady));
            }
            if (state == AppState.InRun && _current() != null) _runs.Bind(_current(), _levelId());
        }

        public void Dispose() => _bag.Dispose();
    }
}
