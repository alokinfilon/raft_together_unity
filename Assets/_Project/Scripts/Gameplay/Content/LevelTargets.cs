using System;
using UnityEngine;

namespace Game.Gameplay.Content
{
    /// <summary>What a level is meant to feel like, written down so it can be measured: the band in the
    /// curve (1 easiest to 5), how long a clean run should take, and how many hits to expect.
    /// Authored data; nothing adapts to the player.</summary>
    [Serializable]
    public sealed class LevelTargets
    {
        public const int LowestBand = 1, HighestBand = 5;

        [SerializeField] int _band;
        [SerializeField] float _minSeconds;
        [SerializeField] float _maxSeconds;
        [SerializeField] int _expectedHits = -1;

        public int Band => _band;
        public float MinSeconds => _minSeconds;
        public float MaxSeconds => _maxSeconds;
        /// <summary>What a default bot is expected to take; -1 means nobody wrote one.</summary>
        public int ExpectedHits => _expectedHits;
        public bool IsWritten => _band != 0;

        public LevelTargets() { }

        public LevelTargets(int band, float minSeconds, float maxSeconds, int expectedHits)
        {
            _band = band;
            _minSeconds = minSeconds;
            _maxSeconds = maxSeconds;
            _expectedHits = expectedHits;
        }

        /// <summary>What is wrong with the targets themselves; the par time and hit stars are checked
        /// against them by the level check.</summary>
        public System.Collections.Generic.List<string> Problems()
        {
            var found = new System.Collections.Generic.List<string>();
            if (!IsWritten) { found.Add("no difficulty targets"); return found; }
            if (_band < LowestBand || _band > HighestBand) found.Add($"band {_band} is outside {LowestBand} to {HighestBand}");
            if (!(_minSeconds > 0f) || float.IsInfinity(_minSeconds)) found.Add("minSeconds is not above zero");
            if (!(_maxSeconds >= _minSeconds) || float.IsInfinity(_maxSeconds)) found.Add("maxSeconds is below minSeconds");
            if (_expectedHits < 0) found.Add("expectedHits is not written");
            return found;
        }

        /// <summary>Whether a measured run lands inside the written ranges.</summary>
        public bool Holds(float seconds, int hits) =>
            seconds >= _minSeconds && seconds <= _maxSeconds && hits <= _expectedHits;
    }
}
