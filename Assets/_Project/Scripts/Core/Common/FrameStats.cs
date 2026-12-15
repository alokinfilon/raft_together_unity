using System;

namespace Game.Core.Common
{
    /// <summary>Frame times over a stretch of play, for percentiles and hitches. Adding allocates
    /// nothing; the answers are worked out on demand.</summary>
    public sealed class FrameStats
    {
        public const double HitchMilliseconds = 50.0;

        readonly float[] _ring;
        int _next;

        public FrameStats(int capacity = 8192) { _ring = new float[capacity]; }

        /// <summary>Frames added, which may be more than are kept.</summary>
        public long Count { get; private set; }
        public int Hitches { get; private set; }
        public float MaxMilliseconds { get; private set; }

        public void Add(float milliseconds)
        {
            _ring[_next] = milliseconds;
            _next = (_next + 1) % _ring.Length;
            Count++;
            if (milliseconds > HitchMilliseconds) Hitches++;
            if (milliseconds > MaxMilliseconds) MaxMilliseconds = milliseconds;
        }

        /// <summary>The time under which that share of the kept frames fell, 0 to 1.</summary>
        public float Percentile(double share)
        {
            var kept = (int)Math.Min(Count, _ring.Length);
            if (kept == 0) return 0f;
            var sorted = new float[kept];
            Array.Copy(_ring, sorted, kept);
            Array.Sort(sorted);
            var index = (int)Math.Ceiling(Math.Min(1.0, Math.Max(0.0, share)) * kept) - 1;
            return sorted[Math.Max(0, index)];
        }

        public void Reset()
        {
            Count = 0;
            Hitches = 0;
            MaxMilliseconds = 0f;
            _next = 0;
        }
    }
}
