using System;
using System.Collections.Generic;
using Game.Core.App;
using UnityEngine;

namespace Game.Systems.Audio
{
    /// <summary>Every sound of the game, worked out in code, so there are no sound files.</summary>
    public sealed class SoundBank : IDisposable
    {
        const int Rate = 22050;

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();

        public SoundBank()
        {
            Add(AudioCues.UiClick, Tones(0.045f, 0.22f, 660f));
            Add(AudioCues.UiBack, Tones(0.055f, 0.2f, 440f));
            Add(AudioCues.Countdown, Tones(0.09f, 0.25f, 523.25f));
            Add(AudioCues.Go, Tones(0.16f, 0.3f, 523.25f, 783.99f));
            Add(AudioCues.Checkpoint, Tones(0.18f, 0.28f, 587.33f, 880f));
            Add(AudioCues.Win, Tones(0.42f, 0.3f, 523.25f, 659.25f, 783.99f, 1046.5f));
            Add(AudioCues.Lose, Tones(0.42f, 0.28f, 349.23f, 293.66f, 220f));
            Add(AudioCues.HazardBlock, Thud(0.18f, 130f, 0.35f));
            Add(AudioCues.HazardSweeper, Thud(0.2f, 175f, 0.35f));
            Add(AudioCues.HazardOutOfBounds, Sweep(420f, 140f, 0.28f, 0.3f));
            Add(AudioCues.PickupEnergy, Tones(0.16f, 0.28f, 659.25f, 987.77f));
            Add(AudioCues.Thrust, Rumble(0.4f, 0.18f));
            Add(AudioCues.MenuMusic, Music(2.4f, 0.1f, 261.63f, 329.63f, 392f, 329.63f));
            Add(AudioCues.RunMusic, Music(2f, 0.11f, 293.66f, 369.99f, 440f, 587.33f));
        }

        /// <summary>Null for a cue there is no sound for.</summary>
        public AudioClip Clip(string cue) => cue != null && _clips.TryGetValue(cue, out var clip) ? clip : null;

        public void Dispose()
        {
            foreach (var clip in _clips.Values)
                if (clip != null) UnityEngine.Object.Destroy(clip);
            _clips.Clear();
        }

        void Add(string cue, float[] samples)
        {
            var clip = AudioClip.Create(cue, samples.Length, 1, Rate, false);
            clip.SetData(samples, 0);
            _clips[cue] = clip;
        }

        static float[] Samples(float seconds) => new float[Mathf.Max(1, (int)(Rate * seconds))];

        static float Wave(float hz, int index) => Mathf.Sin(2f * Mathf.PI * hz * index / Rate);

        /// <summary>Notes one after another, each fading out.</summary>
        static float[] Tones(float seconds, float volume, params float[] notes)
        {
            var data = Samples(seconds);
            var length = Mathf.Max(1, data.Length / notes.Length);
            for (var i = 0; i < data.Length; i++)
            {
                var note = notes[Mathf.Min(notes.Length - 1, i / length)];
                data[i] = Wave(note, i) * volume * (1f - (float)(i % length) / length);
            }
            return data;
        }

        static float[] Sweep(float from, float to, float seconds, float volume)
        {
            var data = Samples(seconds);
            var turn = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                var part = (float)i / data.Length;
                turn += 2f * Mathf.PI * Mathf.Lerp(from, to, part) / Rate;
                data[i] = Mathf.Sin(turn) * volume * (1f - part);
            }
            return data;
        }

        static float[] Thud(float seconds, float hz, float volume)
        {
            var data = Samples(seconds);
            var grit = new System.Random(19019);
            for (var i = 0; i < data.Length; i++)
            {
                var part = (float)i / data.Length;
                var thud = Wave(hz * (1f - 0.5f * part), i);
                var noise = (float)grit.NextDouble() * 0.8f - 0.4f;
                data[i] = (thud * 0.7f + noise * 0.3f) * volume * (1f - part);
            }
            return data;
        }

        static float[] Rumble(float seconds, float volume)
        {
            var data = Samples(seconds);
            var noise = new System.Random(4242);
            var smooth = 0f;
            for (var i = 0; i < data.Length; i++)
            {
                smooth = Mathf.Lerp(smooth, (float)noise.NextDouble() * 2f - 1f, 0.15f);
                var fade = Mathf.Min(1f, Mathf.Min(i, data.Length - 1 - i) / 64f);
                data[i] = (Wave(75f, i) * 0.55f + Wave(112.5f, i) * 0.25f + smooth * 0.35f) * volume * fade;
            }
            return data;
        }

        static float[] Music(float seconds, float volume, params float[] notes)
        {
            var data = Samples(seconds);
            var length = Mathf.Max(1, data.Length / notes.Length);
            for (var i = 0; i < data.Length; i++)
            {
                var note = notes[Mathf.Min(notes.Length - 1, i / length)];
                var swell = Mathf.Sin(Mathf.PI * (i % length) / length);
                data[i] = (Wave(note, i) * 0.7f + Wave(note * 1.5f, i) * 0.3f) * volume * swell;
            }
            return data;
        }
    }
}
