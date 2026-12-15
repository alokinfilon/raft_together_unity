using System;
using System.Collections.Generic;
using Game.Core.App;
using Game.Core.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Systems.Audio
{
    /// <summary>A few players for short sounds, one for the music and one for the push loop. The
    /// music and short sounds carry on while the game is paused.</summary>
    public sealed class AudioService : IAudioCues, IDisposable
    {
        const int Players = 6;

        /// <summary>Told each short sound as it starts.</summary>
        public Action<string> Sounded;
        /// <summary>Empty while no music plays.</summary>
        public string Music { get; private set; } = "";
        public bool Thrusting { get; private set; }

        readonly ILog _log;
        readonly SoundBank _bank = new SoundBank();
        readonly GameObject _host;
        readonly AudioSource[] _sfx = new AudioSource[Players];
        readonly AudioSource _music, _thrust;
        readonly HashSet<string> _missing = new HashSet<string>();
        int _next;

        public AudioService(Transform parent, ILog log)
        {
            _log = log;
            _host = new GameObject("Audio");
            _host.transform.SetParent(parent, false);
            for (var i = 0; i < Players; i++) _sfx[i] = Player(true);
            _music = Player(true);
            _music.loop = true;
            _thrust = Player(false);
            _thrust.loop = true;
            _thrust.clip = _bank.Clip(AudioCues.Thrust);
        }

        public void PlaySfx(string cue)
        {
            if (string.IsNullOrEmpty(cue)) return;
            var clip = Find(cue);
            if (clip == null) return;
            var player = _sfx[_next];
            _next = (_next + 1) % Players;
            player.clip = clip;
            player.Play();
            Sounded?.Invoke(cue);
        }

        public void PlayMusic(string cue)
        {
            if (string.IsNullOrEmpty(cue) || cue == Music) return;
            var clip = Find(cue);
            if (clip == null) return;
            Music = cue;
            _music.clip = clip;
            _music.Play();
        }

        public void StopMusic()
        {
            Music = "";
            if (_music != null) _music.Stop();
        }

        public void SetThrusting(bool active)
        {
            if (Thrusting == active) return;
            Thrusting = active;
            if (_thrust == null) return;
            if (active) _thrust.Play();
            else _thrust.Stop();
        }

        public void Dispose()
        {
            if (_host != null) Object.Destroy(_host);
            _bank.Dispose();
        }

        AudioSource Player(bool throughPause)
        {
            var player = _host.AddComponent<AudioSource>();
            player.playOnAwake = false;
            player.ignoreListenerPause = throughPause;
            return player;
        }

        AudioClip Find(string cue)
        {
            var clip = _bank.Clip(cue);
            if (clip == null && _missing.Add(cue))
                _log.Write(LogCategory.Audio, LogLevel.Warning, "Missing audio cue: " + cue);
            return clip;
        }
    }
}
