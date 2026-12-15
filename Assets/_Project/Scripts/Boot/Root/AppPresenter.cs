using System;
using System.Collections;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Profile;
using Game.Core.Run;
using Game.Core.Ports;
using Game.UI;
using UnityEngine;

namespace Game.Boot.Root
{
    /// <summary>What the screens, the HUD, the cover and the sound do in answer to the app changing:
    /// state, pause, lifecycle, saves, results. The composition root builds the pieces and hands
    /// them over once (<see cref="Attach"/>); this decides nothing about the app itself, it only
    /// shows what the flows decided.</summary>
    public sealed class AppPresenter
    {
        readonly AppFlow _flow;
        readonly PauseService _pause;
        readonly RunHost _host;
        readonly ProfileRepository _profile;
        readonly ISettingsStore _settings;
        readonly LevelOrder _order;
        readonly float _resultDelaySeconds;
        readonly Action<IEnumerator> _start;

        ScreenRouter _router;
        ScreenPrompts _prompts;
        Hud _hud;
        LoadingCover _cover;
        PauseScreen _pauseScreen;
        ResultScreen _resultScreen;
        ProfileNotices _notices;
        AudioDirector _sounds;
        bool _attached, _returnToLevels, _leftWhileLoading;

        public AppPresenter(AppFlow flow, PauseService pause, RunHost host, ProfileRepository profile,
            ISettingsStore settings, LevelOrder order, AppEvents events, float resultDelaySeconds,
            Action<IEnumerator> startCoroutine)
        {
            _flow = flow;
            _pause = pause;
            _host = host;
            _profile = profile;
            _settings = settings;
            _order = order;
            _resultDelaySeconds = resultDelaySeconds;
            _start = startCoroutine;
            events.AppStateChanged.Subscribe(OnAppState);
            events.PauseChanged.Subscribe(_ => PresentHud());
            events.LifecycleChanged.Subscribe(OnLifecycle);
            events.ProfileSaved.Subscribe(OnProfileSaved);
        }

        /// <summary>The pieces the shell made. Until this is called every reaction does nothing.</summary>
        public void Attach(ScreenRouter router, ScreenPrompts prompts, Hud hud, LoadingCover cover,
            PauseScreen pauseScreen, ResultScreen resultScreen, ProfileNotices notices, AudioDirector sounds)
        {
            _router = router;
            _prompts = prompts;
            _hud = hud;
            _cover = cover;
            _pauseScreen = pauseScreen;
            _resultScreen = resultScreen;
            _notices = notices;
            _sounds = sounds;
            _attached = true;
        }

        /// <summary>For looking at a level without the readouts and buttons over it.</summary>
        public void ToggleHud()
        {
            var canvas = _hud.GetComponentInParent<Canvas>(true);
            canvas.enabled = !canvas.enabled;
        }

        /// <summary>Only a run still being played can be paused; a finished one has its own screen.
        /// Opening it twice does nothing.</summary>
        public void OpenPause()
        {
            if (!_attached || _flow.State != AppState.InRun || _host.Current == null) return;
            var phase = _host.Current.Phase;
            if (phase == RunPhase.Countdown || phase == RunPhase.Active || phase == RunPhase.Recovering)
                _router.PushUnder(ScreenId.Pause);
        }

        public void PresentHud()
        {
            if (_hud != null) _hud.Present(_flow.State == AppState.InRun, _pause.IsPaused || _prompts.IsAsking);
        }

        void OnAppState(AppState state)
        {
            if (!_attached) return;
            _sounds.OnAppState(state);
            PresentHud();
            if (state == AppState.InRun) ShowHud();
            else
            {
                _router.Remove(ScreenId.Pause);
                _router.Remove(ScreenId.Result);
            }
            switch (state)
            {
                case AppState.Menu:
                    _leftWhileLoading = false;
                    _cover.Show(false);
                    ShowMenu();
                    break;
                case AppState.LoadingLevel:
                case AppState.Unloading:
                    if (!_cover.IsShown) _cover.Show(true);
                    LeaveMenu();
                    break;
                case AppState.InRun:
                    _cover.Show(false);
                    // a run must not go on behind a popup, or start for a player who looked away
                    if (_prompts.IsAsking || _leftWhileLoading)
                    {
                        _leftWhileLoading = false;
                        OpenPause();
                    }
                    break;
            }
        }

        /// <summary>Under any popup already up. A run started from the level list returns to it.</summary>
        void ShowMenu()
        {
            if (_returnToLevels) _router.PushUnder(ScreenId.LevelSelect);
            _router.PushUnder(ScreenId.Home);
            if (_flow.MenuMessageKey.Length > 0) _prompts.Notice(_flow.MenuMessageKey);
            _notices.ShowDue();
        }

        void LeaveMenu()
        {
            if (_router.Holds(ScreenId.Home)) _returnToLevels = _router.Holds(ScreenId.LevelSelect);
            _router.Remove(ScreenId.Privacy);
            _router.Remove(ScreenId.Settings);
            _router.Remove(ScreenId.LevelSelect);
            _router.Remove(ScreenId.Home);
        }

        void ShowHud()
        {
            var run = _host.Current;
            _hud.ApplyLayout(_settings.Get(SettingKeys.ControlsSwapped), (float)_settings.Get(SettingKeys.ControlsScale));
            _hud.Bind(run, _profile.Current);
            run.Own(_hud.Unbind);
            _sounds.Bind(run);
            run.Own(_sounds.Unbind);
            PresentHud();
        }

        /// <summary>The result is already applied and written; the screen follows a moment later.</summary>
        public void PresentResult(RunResult result)
        {
            var following = _order.Following(result.LevelId);
            var record = _profile.Current.FindLevel(result.LevelId);
            var kept = _profile.Status != ProfileStatus.ReadOnly;
            var shown = new ShownResult
            {
                Result = result,
                OfferNext = result.Outcome == RunOutcome.Won && following.Length > 0 && _order.IsOpen(following),
                BestTimeMs = record != null ? record.BestTimeMs : -1,
                Kept = kept,
                Stars = result.Stars,
                NewStars = kept ? _profile.LastReward.NewStars : 0,
                Coins = kept ? _profile.LastReward.Coins : 0,
                TotalCoins = _profile.Current.Coins,
            };
            _start(ShowResult(shown));
        }

        IEnumerator ShowResult(ShownResult shown)
        {
            yield return new WaitForSecondsRealtime(_resultDelaySeconds);
            // not if that run is gone by now
            var run = _host.Current;
            if (_flow.State != AppState.InRun || run == null || run.Referee.Result == null
                || !run.Referee.Result.RunId.Equals(shown.Result.RunId)) yield break;
            _resultScreen.Shown = shown;
            _router.Remove(ScreenId.Pause);
            _router.PushUnder(ScreenId.Result);
        }

        /// <summary>A player who left during a load may come back before it ends: the run waits.</summary>
        void OnLifecycle(LifecycleState state)
        {
            if (!_attached || state == LifecycleState.Foreground) return;
            if (_flow.State == AppState.LoadingLevel || _flow.State == AppState.Unloading) _leftWhileLoading = true;
            // a count in progress does not carry on for someone who looked away
            if (_router.Holds(ScreenId.Pause)) _pauseScreen.ShowButtons();
        }

        void OnProfileSaved(ProfileSavedInfo info)
        {
            if (_attached && !info.Success && _profile.FailedInARow == ProfileRepository.TellAfter)
                _prompts.Notice("save.failed");
        }
    }
}
