using System;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Gameplay.Contacts;
using UnityEngine;

namespace Game.Boot.Root
{
    /// <summary>The only writer of the frame cap and screen sleep. The screen stays on only while
    /// a run is being played.</summary>
    public sealed class PlatformPolicy : IDisposable
    {
        const int FrameCap = 30;
        const int HighFrameCap = 60;

        readonly ISettingsStore _settings;
        readonly IPauseService _pause;
        readonly SubscriptionBag _bag = new SubscriptionBag();
        readonly int _capBefore, _syncBefore;
        bool _inRun;

        public PlatformPolicy(AppEvents events, IPauseService pause, ISettingsStore settings)
        {
            _pause = pause;
            _settings = settings;
            _capBefore = Application.targetFrameRate;
            _syncBefore = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0; // or a computer ignores the cap
            GameLayers.Configure();
            Cap();
            _bag.Add(events.AppStateChanged.Subscribe(state =>
            {
                _inRun = state == AppState.InRun;
                Sleep();
            }));
            _bag.Add(events.PauseChanged.Subscribe(_ => Sleep()));
            _bag.Add(events.SettingsChanged.Subscribe(change =>
            {
                if (change.Key == SettingKeys.HighFps.Name) Cap();
            }));
            Sleep();
        }

        public void Dispose()
        {
            _bag.Dispose();
            Application.targetFrameRate = _capBefore;
            QualitySettings.vSyncCount = _syncBefore;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }

        void Cap() => Application.targetFrameRate = _settings.Get(SettingKeys.HighFps) ? HighFrameCap : FrameCap;

        void Sleep() => Screen.sleepTimeout = _inRun && !_pause.IsPaused
            ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
    }
}
