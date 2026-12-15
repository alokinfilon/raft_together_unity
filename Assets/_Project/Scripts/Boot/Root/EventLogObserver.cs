using System.Collections.Generic;
using Game.Core.Common;

namespace Game.Boot.Root
{
    /// <summary>Development builds: writes every publication of a signal to the log, with its payload
    /// and how many handlers it reached. Signals that fire all the time are muted.</summary>
    public sealed class EventLogObserver : IEventObserver
    {
        readonly HashSet<string> _muted = new HashSet<string> { "energy_changed" };

        readonly ILog _log;

        public EventLogObserver(ILog log) { _log = log; }

        public void Published(string signal, string payload, int subscribers)
        {
            if (_muted.Contains(signal) || !_log.IsEnabled(LogCategory.Events, LogLevel.Verbose)) return;
            _log.Write(LogCategory.Events, LogLevel.Verbose, $"{signal} {payload} -> {subscribers}");
        }
    }
}
