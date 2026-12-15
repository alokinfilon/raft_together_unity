using System;
using System.Collections.Generic;

namespace Game.Core.App
{
    public enum AudioBus { Sfx, Ui, Music }

    /// <summary>How a cue is played: on which bus, how much it matters when voices run out, and how
    /// soon it may repeat.</summary>
    public readonly struct CueSpec
    {
        public readonly AudioBus Bus;
        /// <summary>Higher wins when every voice is busy.</summary>
        public readonly int Priority;
        public readonly double MinGapSeconds;
        public readonly double Seconds;

        public CueSpec(AudioBus bus, int priority, double minGapSeconds, double seconds)
        {
            Bus = bus;
            Priority = priority;
            MinGapSeconds = minGapSeconds;
            Seconds = seconds;
        }
    }

    /// <summary>The play rules of every cue, in one place.</summary>
    public static class CueSpecs
    {
        public static bool Has(string cue) => cue != null && Array.IndexOf(AudioCues.All, cue) >= 0;

        public static CueSpec Of(string cue)
        {
            switch (cue)
            {
                case AudioCues.UiClick:
                case AudioCues.UiBack: return new CueSpec(AudioBus.Ui, 1, 0.05, 0.15);
                case AudioCues.Countdown: return new CueSpec(AudioBus.Sfx, 3, 0.2, 0.4);
                case AudioCues.Go: return new CueSpec(AudioBus.Sfx, 3, 0.2, 0.5);
                case AudioCues.Checkpoint: return new CueSpec(AudioBus.Sfx, 2, 0.2, 0.6);
                case AudioCues.Win:
                case AudioCues.Lose: return new CueSpec(AudioBus.Sfx, 4, 0.5, 1.5);
                case AudioCues.HazardBlock:
                case AudioCues.HazardSweeper: return new CueSpec(AudioBus.Sfx, 2, 0.1, 0.4);
                case AudioCues.HazardOutOfBounds: return new CueSpec(AudioBus.Sfx, 2, 0.2, 0.6);
                case AudioCues.PickupEnergy: return new CueSpec(AudioBus.Sfx, 1, 0.05, 0.3);
                case AudioCues.Thrust: return new CueSpec(AudioBus.Sfx, 0, 0.0, 0.0);
                case AudioCues.MenuMusic:
                case AudioCues.RunMusic: return new CueSpec(AudioBus.Music, 1, 0.0, 0.0);
                default: return new CueSpec(AudioBus.Sfx, 1, 0.05, 0.5);
            }
        }
    }

    /// <summary>A fixed set of voices. A new sound takes a free voice; with none free it takes the
    /// quietest-priority one that has been playing longest, if the new sound matters at least as much.</summary>
    public sealed class VoicePool
    {
        readonly double[] _busyUntil;
        readonly double[] _startedAt;
        readonly int[] _priority;

        public VoicePool(int capacity)
        {
            Capacity = capacity;
            _busyUntil = new double[capacity];
            _startedAt = new double[capacity];
            _priority = new int[capacity];
        }

        public int Capacity { get; }

        /// <summary>How many voices are sounding now.</summary>
        public int Busy(double now)
        {
            var count = 0;
            for (var i = 0; i < Capacity; i++) if (_busyUntil[i] > now) count++;
            return count;
        }

        /// <summary>The voice to use, or -1 when every voice holds something that matters more.</summary>
        public int Take(int priority, double now, double seconds)
        {
            var chosen = -1;
            for (var i = 0; i < Capacity; i++)
                if (_busyUntil[i] <= now) { chosen = i; break; }
            if (chosen < 0)
            {
                // the weakest, and of those the oldest
                for (var i = 0; i < Capacity; i++)
                {
                    if (chosen < 0 || _priority[i] < _priority[chosen]
                        || (_priority[i] == _priority[chosen] && _startedAt[i] < _startedAt[chosen])) chosen = i;
                }
                if (_priority[chosen] > priority) return -1;
            }
            _busyUntil[chosen] = now + seconds;
            _startedAt[chosen] = now;
            _priority[chosen] = priority;
            return chosen;
        }

        /// <summary>For a sound with no set length, such as music: the voice is held until freed.</summary>
        public void Hold(int voice, double now)
        {
            _busyUntil[voice] = double.MaxValue;
            _startedAt[voice] = now;
        }

        public void Free(int voice) => _busyUntil[voice] = 0;
    }

    /// <summary>One cue may not repeat faster than its gap, so a hundred hits a second are not a hundred sounds.</summary>
    public sealed class CueLimiter
    {
        readonly Dictionary<string, double> _last = new Dictionary<string, double>();

        public bool Allow(string cue, double now, double minGapSeconds)
        {
            if (_last.TryGetValue(cue, out var last) && now - last < minGapSeconds) return false;
            _last[cue] = now;
            return true;
        }
    }

    public interface IAudioLoop
    {
        bool IsPlaying { get; }
        /// <summary>Says the sound is still wanted. A loop not held for a moment ends by itself, so a
        /// forgotten stop cannot leave it sounding.</summary>
        void Hold();
        void Stop();
    }

    /// <summary>The bookkeeping of a loop that ends by itself when it is not held.</summary>
    public sealed class SustainClock
    {
        readonly double _graceSeconds;
        double _until;

        public SustainClock(double graceSeconds) { _graceSeconds = graceSeconds; }

        public void Hold(double now) => _until = now + _graceSeconds;
        public void Stop() => _until = 0;
        public bool IsActive(double now) => now < _until;
    }
}
