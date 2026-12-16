using System;
using System.Collections.Generic;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Gameplay.Contacts;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Boot.Root
{
    /// <summary>The only writer of the frame cap, screen sleep and quality tier. The screen stays on only
    /// while a run is being played. The tier sets the render scale and shadow distance of the pipeline
    /// asset and caps the frame rate; both are put back when the policy ends. Battery saver, from the
    /// player or the phone, holds the game at 30 fps. Everything is set again when the app comes back.</summary>
    public sealed class PlatformPolicy : IDisposable
    {
        const int FrameCap = 30;
        const int HighFrameCap = 60;

        readonly ISettingsStore _settings;
        readonly IPauseService _pause;
        readonly IPowerProbe _power;
        readonly ILog _log;
        readonly SubscriptionBag _bag = new SubscriptionBag();
        readonly int _capBefore, _syncBefore;
        readonly UniversalRenderPipelineAsset _pipeline;
        readonly float _scaleBefore, _shadowBefore;
        readonly QualityTier _fixedTier;
        readonly Func<TierLevel, QualityTier> _tiers;
        readonly Func<IReadOnlyList<DeviceException>> _exceptions;
        bool _inRun;

        public QualityTier Tier { get; private set; }
        /// <summary>Why the tier is what it is.</summary>
        public string TierReason { get; private set; } = "";
        public bool BatterySaving { get; private set; }

        public PlatformPolicy(AppEvents events, IPauseService pause, ISettingsStore settings,
            QualityTier tier = null, IPowerProbe power = null, ILog log = null, Func<TierLevel, QualityTier> tiers = null,
            Func<IReadOnlyList<DeviceException>> exceptions = null)
        {
            _pause = pause;
            _settings = settings;
            _power = power ?? new NullPowerProbe();
            _log = log;
            _fixedTier = tier;
            _tiers = tiers;
            _exceptions = exceptions;
            _capBefore = Application.targetFrameRate;
            _syncBefore = QualitySettings.vSyncCount;
            _pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_pipeline != null)
            {
                _scaleBefore = _pipeline.renderScale;
                _shadowBefore = _pipeline.shadowDistance;
            }
            QualitySettings.vSyncCount = 0; // or a computer ignores the cap
            GameLayers.Configure();
            Apply();
            _bag.Add(events.AppStateChanged.Subscribe(state =>
            {
                _inRun = state == AppState.InRun;
                Sleep();
            }));
            _bag.Add(events.PauseChanged.Subscribe(_ => Sleep()));
            _bag.Add(events.LifecycleChanged.Subscribe(state =>
            {
                // the phone may have changed while away: its power mode, the screen, the sleep setting
                if (state == LifecycleState.Foreground) Apply();
            }));
            _bag.Add(events.SettingsChanged.Subscribe(change =>
            {
                if (change.Key == SettingKeys.HighFps.Name || change.Key == SettingKeys.BatterySaver.Name
                    || change.Key == SettingKeys.QualityOverride.Name) Apply();
            }));
        }

        public void Dispose()
        {
            _bag.Dispose();
            Application.targetFrameRate = _capBefore;
            QualitySettings.vSyncCount = _syncBefore;
            if (_pipeline != null)
            {
                _pipeline.renderScale = _scaleBefore;
                _pipeline.shadowDistance = _shadowBefore;
            }
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
        }

        /// <summary>Chooses the tier and sets everything this policy owns.</summary>
        public void Apply()
        {
            var before = Tier;
            if (_fixedTier != null)
            {
                Tier = _fixedTier;
                TierReason = "given";
            }
            else
            {
                Tier = QualityTier.Choose((int)Math.Round(_settings.Get(SettingKeys.QualityOverride)),
                    SystemInfo.deviceModel, Application.isMobilePlatform, SystemInfo.systemMemorySize,
                    SystemInfo.processorCount, SystemInfo.graphicsDeviceName, _exceptions != null ? _exceptions() : null, out var reason, _tiers);
                TierReason = reason;
            }
            if (before != Tier)
                _log?.Write(LogCategory.Perf, LogLevel.Info, "quality tier " + Tier.Level + ": " + TierReason);
            if (_pipeline != null)
            {
                _pipeline.renderScale = Tier.RenderScale;
                _pipeline.shadowDistance = Tier.ShadowDistance;
            }
            BatterySaving = _settings.Get(SettingKeys.BatterySaver) || _power.IsPowerSave;
            Application.targetFrameRate = Math.Min(Tier.MaxFrameRate,
                BatterySaving ? FrameCap : _settings.Get(SettingKeys.HighFps) ? HighFrameCap : FrameCap);
            Sleep();
        }

        void Sleep() => Screen.sleepTimeout = _inRun && !_pause.IsPaused
            ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
    }
}
