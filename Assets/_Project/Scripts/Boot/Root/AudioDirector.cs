using Game.Core.Ports;
using System;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Run;
using Game.Gameplay.Contacts;
using Game.Gameplay.Run;

namespace Game.Boot.Root
{
    /// <summary>Turns what happens in the app and in a run into sounds.</summary>
    public sealed class AudioDirector : IDisposable
    {
        readonly IAudioCues _audio;
        readonly IPauseService _pause;
        SubscriptionBag _bag;
        RunScope _run;
        IAudioLoop _push;

        public AudioDirector(IAudioCues audio, IPauseService pause)
        {
            _audio = audio;
            _pause = pause;
        }

        public void OnAppState(AppState state)
        {
            if (state == AppState.InRun) _audio.PlayMusic(AudioCues.RunMusic);
            else
            {
                StopPush();
                if (state == AppState.Menu) _audio.PlayMusic(AudioCues.MenuMusic);
            }
        }

        public void OnScreenShown() => _audio.PlaySfx(AudioCues.UiClick);

        public void Bind(RunScope run)
        {
            Unbind();
            _run = run;
            _bag = new SubscriptionBag();
            _bag.Add(run.Events.HazardHit.Subscribe(hit => _audio.PlaySfx(
                Cue((run.Entity(hit.EntityId) as HazardZone)?.Definition?.Cue, AudioCues.HazardBlock))));
            _bag.Add(run.Events.PickupCollected.Subscribe(info => _audio.PlaySfx(
                Cue((run.Entity(info.EntityId) as PickupZone)?.Definition?.Cue, AudioCues.PickupEnergy))));
            _bag.Add(run.Events.CheckpointReached.Subscribe(_ => _audio.PlaySfx(AudioCues.Checkpoint)));
            _bag.Add(run.Events.ActionUsed.Subscribe(_ => _audio.PlaySfx(AudioCues.Go)));
            _bag.Add(run.Events.PhaseChanged.Subscribe(OnPhase));
        }

        public void Unbind()
        {
            _bag?.Dispose();
            _bag = null;
            _run = null;
            StopPush();
        }

        /// <summary>Once a frame: the push loop follows whether the raft is being pushed.</summary>
        public void Tick()
        {
            var pushing = _run != null && !_pause.IsPaused
                && _run.Phase == RunPhase.Active && _run.Motor != null && _run.Motor.GrantedThrust;
            if (pushing)
            {
                if (_push == null || !_push.IsPlaying) _push = _audio.StartLoop(AudioCues.Thrust);
                _push.Hold();
            }
            else StopPush();
            _audio.Tick();
        }

        void StopPush()
        {
            _push?.Stop();
            _push = null;
        }

        public void Dispose() => Unbind();

        void OnPhase(PhaseChange change)
        {
            if (change.From == RunPhase.Countdown && change.To == RunPhase.Active) _audio.PlaySfx(AudioCues.Go);
            else if (change.To == RunPhase.Won) _audio.PlaySfx(AudioCues.Win);
            else if (change.To == RunPhase.Lost) _audio.PlaySfx(AudioCues.Lose);
        }

        static string Cue(string defined, string otherwise) =>
            string.IsNullOrEmpty(defined) ? otherwise : defined;
    }
}
