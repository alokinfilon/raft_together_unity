using System;
using Game.Core.Common;
using UnityEngine;

namespace Game.DevTools
{
    /// <summary>How steadily frames come: the average rate and the slowest frame over the last full second,
    /// the slowest since the run began, and since the run began the 95th percentile, the hitches (over 50 ms)
    /// and the bytes allocated a frame.</summary>
    public sealed class FrameMeter
    {
        public float Fps { get; private set; }
        public float WorstMs { get; private set; }
        public float WorstOfRunMs { get; private set; }
        /// <summary>Since the run began.</summary>
        public float P95Ms => _run.Percentile(0.95);
        public int Hitches => _run.Hitches;
        /// <summary>Managed bytes allocated per frame over the last full second.</summary>
        public double BytesPerFrame { get; private set; }

        float _seconds, _worst;
        int _frames;
        long _bytesBefore = -1;
        FrameStats _run = new FrameStats(4096);

        public void Add(float seconds)
        {
            _seconds += seconds;
            _frames++;
            _run.Add(seconds * 1000f);
            _worst = Mathf.Max(_worst, seconds * 1000f);
            if (_seconds < 1f) return;
            Fps = _frames / _seconds;
            WorstMs = _worst;
            WorstOfRunMs = Mathf.Max(WorstOfRunMs, _worst);
            var now = GC.GetAllocatedBytesForCurrentThread();
            BytesPerFrame = _bytesBefore < 0 ? 0 : (now - _bytesBefore) / (double)_frames;
            _bytesBefore = now;
            _seconds = _worst = 0f;
            _frames = 0;
        }

        public void NewRun()
        {
            WorstOfRunMs = 0f;
            _run = new FrameStats(4096);
        }
    }
}
