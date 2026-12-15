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

    /// <summary>Writes to the engine log and keeps the last lines in memory, for the development
    /// console, the report and the crash reporter's breadcrumbs. The only place that calls the
    /// engine's logging.</summary>
    public sealed class UnityLogSink : ILog
    {
        readonly LogLevel _minimum;
        readonly int _size;
        readonly string[] _ring;
        int _next, _count;
        readonly Action<LogLevel, string> _output;

        /// <summary>Set by the root once a reporter exists. It decides what to do with the lines.</summary>
        public ICrashReporter Reporter { get; set; }

        public UnityLogSink(LogLevel minimum = LogLevel.Info, int size = 200, Action<LogLevel, string> output = null)
        {
            _minimum = minimum;
            _size = Math.Max(size, 1);
            _ring = new string[_size];
            _output = output;
        }

        public bool IsEnabled(LogCategory category, LogLevel level) => level >= _minimum;

        public void Write(LogCategory category, LogLevel level, string message)
        {
            if (!IsEnabled(category, level)) return;
            var line = $"[{category}] {message}";
            _ring[_next] = line;
            _next = (_next + 1) % _size;
            if (_count < _size) _count++;
            if (_output != null) _output(level, line);
            else if (level == LogLevel.Error) Debug.LogError(line);
            else if (level == LogLevel.Warning) Debug.LogWarning(line);
            else Debug.Log(line);
            Reporter?.Breadcrumb(line);
        }

        public void Exception(LogCategory category, Exception exception, string context)
        {
            Write(category, LogLevel.Error, context + ": " + exception);
            Reporter?.RecordException(exception, context);
        }

        /// <summary>Oldest first.</summary>
        public string[] Recent()
        {
            var lines = new string[_count];
            var first = _count < _size ? 0 : _next;
            for (var i = 0; i < _count; i++) lines[i] = _ring[(first + i) % _size];
            return lines;
        }
    }
}
