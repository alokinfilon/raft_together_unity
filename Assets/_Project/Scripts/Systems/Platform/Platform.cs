using System;
using System.Collections.Generic;
using System.Diagnostics;
using Game.Core.Common;
using Game.Core.Ports;
using Debug = UnityEngine.Debug;

namespace Game.Systems.Platform
{
    public sealed class SystemClock : IClock
    {
        readonly Stopwatch _watch = Stopwatch.StartNew();
        public double UtcNow => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0;
        public double SinceStart => _watch.Elapsed.TotalSeconds;
    }

    /// <summary>Writes to the engine log and keeps the last lines in memory.</summary>
    public sealed class EngineLogSink : ILog
    {
        readonly LogLevel _minimum;
        readonly int _size;
        readonly Queue<string> _ring = new Queue<string>();
        readonly Action<LogLevel, string> _output;

        public EngineLogSink(LogLevel minimum = LogLevel.Info, int size = 200, Action<LogLevel, string> output = null)
        {
            _minimum = minimum;
            _size = Math.Max(size, 1);
            _output = output;
        }

        public bool IsEnabled(LogCategory category, LogLevel level) => level >= _minimum;

        public void Write(LogCategory category, LogLevel level, string message)
        {
            if (!IsEnabled(category, level)) return;
            var line = $"[{category}] {message}";
            if (_ring.Count == _size) _ring.Dequeue();
            _ring.Enqueue(line);
            if (_output != null) _output(level, line);
            else if (level == LogLevel.Error) Debug.LogError(line);
            else if (level == LogLevel.Warning) Debug.LogWarning(line);
            else Debug.Log(line);
        }

        /// <summary>Oldest first.</summary>
        public string[] Recent() => _ring.ToArray();
    }
}
