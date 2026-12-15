using UnityEngine;

namespace Game.DevTools
{
    /// <summary>How steadily frames come: the average rate and the slowest frame, over the last
    /// full second, and the slowest since the run began.</summary>
    public sealed class FrameMeter
    {
        public float Fps { get; private set; }
        public float WorstMs { get; private set; }
        public float WorstOfRunMs { get; private set; }

        float _seconds, _worst;
        int _frames;

        public void Add(float seconds)
        {
            _seconds += seconds;
            _frames++;
            _worst = Mathf.Max(_worst, seconds * 1000f);
            if (_seconds < 1f) return;
            Fps = _frames / _seconds;
            WorstMs = _worst;
            WorstOfRunMs = Mathf.Max(WorstOfRunMs, _worst);
            _seconds = _worst = 0f;
            _frames = 0;
        }

        public void NewRun() => WorstOfRunMs = 0f;
    }
}
