using System;
using System.Collections.Generic;
using Game.Core.App;
using Game.Core.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Systems.Audio
{
    /// <summary>Plays every sound of the game. Short sounds share fixed pools of voices by bus, each
    /// cue has a priority and a gap it may not repeat inside, music has two voices, and loops end by
    /// themselves when not held. Sounds on the menu and short effects carry on while the game is
    /// paused. This is the only place that makes or plays an AudioSource.</summary>
    public sealed class AudioService : IAudioCues, IDisposable
    {
        public const int SfxVoices = 16;
        public const int UiVoices = 3;
        public const int MusicVoices = 2;
        public const int LoopVoices = 2;
        /// <summary>A loop not held for this long ends.</summary>
        public const double LoopGraceSeconds = 0.25;

        /// <summary>Told each short sound as it starts.</summary>
        public Action<string> Sounded;
        /// <summary>Empty while no music plays.</summary>
        public string Music { get; private set; } = "";
        /// <summary>Whether the push loop is sounding.</summary>
        public bool Thrusting => _loops.Exists(loop => loop.Cue == AudioCues.Thrust && loop.IsPlaying);

        readonly ILog _log;
        readonly SoundBank _bank = new SoundBank();
        readonly GameObject _host;
        readonly AudioSource[] _sfx = new AudioSource[SfxVoices];
        readonly AudioSource[] _ui = new AudioSource[UiVoices];
        readonly AudioSource[] _music = new AudioSource[MusicVoices];
        readonly VoicePool _sfxPool = new VoicePool(SfxVoices);
        readonly VoicePool _uiPool = new VoicePool(UiVoices);
        readonly CueLimiter _limiter = new CueLimiter();
        readonly HashSet<string> _missing = new HashSet<string>();
        readonly List<Loop> _loops = new List<Loop>();
        readonly List<AudioSource>[] _byBus = { new List<AudioSource>(), new List<AudioSource>(), new List<AudioSource>() };
        readonly BusVolumes _volumes = new BusVolumes();
        readonly Stack<AudioSource> _loopSources = new Stack<AudioSource>();
        int _musicVoice = -1;

        public AudioService(Transform parent, ILog log)
        {
            _log = log;
            _volumes.Changed = ApplyVolumes;
            _host = new GameObject("Audio");
            _host.transform.SetParent(parent, false);
            for (var i = 0; i < SfxVoices; i++) _sfx[i] = Player(true, false, AudioBus.Sfx);
            for (var i = 0; i < UiVoices; i++) _ui[i] = Player(true, false, AudioBus.Ui);
            for (var i = 0; i < MusicVoices; i++) _music[i] = Player(true, true, AudioBus.Music);
            for (var i = 0; i < LoopVoices; i++) _loopSources.Push(Player(false, true, AudioBus.Sfx));
        }

        /// <summary>The player's volume for a bus, 0 to 1.</summary>
        public void SetVolume(AudioBus bus, float value) => _volumes.Set(bus, value);

        /// <summary>Takes this share off the music until the handle is disposed (a sting plays over it).</summary>
        public IDisposable Duck(float depth) => _volumes.Duck(depth);

        public float Volume(AudioBus bus) => _volumes.Effective(bus);

        void ApplyVolumes()
        {
            for (var bus = 0; bus < _byBus.Length; bus++)
            {
                var gain = _volumes.Effective((AudioBus)bus);
                foreach (var player in _byBus[bus])
                    if (player != null) player.volume = gain;
            }
        }

        /// <summary>Ducks that end by themselves: when they end (unscaled time) and the handle to let go.</summary>
        readonly List<(double End, IDisposable Handle)> _timedDucks = new List<(double, IDisposable)>();

        void DuckFor(float depth, double seconds) => _timedDucks.Add((Now + seconds, _volumes.Duck(depth)));

        static double Now => Time.unscaledTimeAsDouble;

        /// <summary>Voices sounding now on a bus, for tests and diagnostics.</summary>
        public int Busy(AudioBus bus) => bus == AudioBus.Ui ? _uiPool.Busy(Now) : bus == AudioBus.Sfx ? _sfxPool.Busy(Now) : (Music.Length > 0 ? 1 : 0);

        public void PlaySfx(string cue)
        {
            if (string.IsNullOrEmpty(cue)) return;
            var clip = Find(cue);
            if (clip == null) return;
            var spec = CueSpecs.Of(cue);
            var now = Now;
            if (!_limiter.Allow(cue, now, spec.MinGapSeconds)) return;
            var ui = spec.Bus == AudioBus.Ui;
            var voice = (ui ? _uiPool : _sfxPool).Take(spec.Priority, now, spec.Seconds > 0 ? spec.Seconds : clip.length);
            if (voice < 0) return;
            var player = (ui ? _ui : _sfx)[voice];
            player.Stop();
            player.clip = clip;
            player.Play();
            if (cue == AudioCues.Win || cue == AudioCues.Lose) DuckFor(0.5f, clip.length);
            Sounded?.Invoke(cue);
        }

        public void PlayMusic(string cue)
        {
            if (string.IsNullOrEmpty(cue) || cue == Music) return;
            var clip = Find(cue);
            if (clip == null) return;
            if (_musicVoice >= 0) _music[_musicVoice].Stop();
            _musicVoice = (_musicVoice + 1) % MusicVoices;
            Music = cue;
            _music[_musicVoice].clip = clip;
            _music[_musicVoice].Play();
        }

        public void StopMusic()
        {
            Music = "";
            if (_musicVoice >= 0) _music[_musicVoice].Stop();
        }

        public IAudioLoop StartLoop(string cue)
        {
            foreach (var one in _loops)
                if (one.Cue == cue && one.IsPlaying) { one.Hold(); return one; }
            var clip = Find(cue);
            if (clip == null || _loopSources.Count == 0) return NoLoop.Silent;
            var loop = new Loop(this, cue, _loopSources.Pop(), clip);
            _loops.Add(loop);
            return loop;
        }

        /// <summary>Once a frame: loops that are no longer held end.</summary>
        public void Tick()
        {
            for (var i = _loops.Count - 1; i >= 0; i--)
                if (!_loops[i].IsPlaying) _loops[i].End();
            for (var i = _timedDucks.Count - 1; i >= 0; i--)
                if (Now >= _timedDucks[i].End)
                {
                    _timedDucks[i].Handle.Dispose();
                    _timedDucks.RemoveAt(i);
                }
        }

        public void Dispose()
        {
            if (_host != null) Object.Destroy(_host);
            _bank.Dispose();
        }

        void Release(Loop loop)
        {
            _loops.Remove(loop);
            _loopSources.Push(loop.Source);
        }

        AudioSource Player(bool throughPause, bool loop, AudioBus bus)
        {
            var player = _host.AddComponent<AudioSource>();
            player.playOnAwake = false;
            player.ignoreListenerPause = throughPause;
            player.loop = loop;
            player.volume = _volumes.Effective(bus);
            _byBus[(int)bus].Add(player);
            return player;
        }

        AudioClip Find(string cue)
        {
            var clip = _bank.Clip(cue);
            if (clip == null && _missing.Add(cue))
                _log.Write(LogCategory.Audio, LogLevel.Warning, "Missing audio cue: " + cue);
            return clip;
        }

        sealed class NoLoop : IAudioLoop
        {
            public static readonly NoLoop Silent = new NoLoop();
            public bool IsPlaying => false;
            public void Hold() { }
            public void Stop() { }
        }

        sealed class Loop : IAudioLoop
        {
            readonly AudioService _owner;
            readonly SustainClock _clock = new SustainClock(LoopGraceSeconds);
            bool _ended;
            public readonly string Cue;
            public readonly AudioSource Source;

            public Loop(AudioService owner, string cue, AudioSource source, AudioClip clip)
            {
                _owner = owner;
                Cue = cue;
                Source = source;
                source.clip = clip;
                source.Play();
                Hold();
            }

            public bool IsPlaying => !_ended && _clock.IsActive(Now);
            public void Hold() { if (!_ended) _clock.Hold(Now); }

            public void Stop()
            {
                _clock.Stop();
                End();
            }

            public void End()
            {
                if (_ended) return;
                _ended = true;
                Source.Stop();
                _owner.Release(this);
            }
        }
    }
}
