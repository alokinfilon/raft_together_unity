using Game.Core.Ports;
using System;
using System.Collections.Generic;
using Game.Core.Common;

namespace Game.Core.App
{
    public enum PauseReason { UserMenu, Loading, Result, AppBackground, SystemInterrupt, DevTool }

    /// <summary>One reason for the game to stand still. Disposing it gives the reason up.</summary>
    public sealed class PauseHold : IDisposable
    {
        public readonly PauseReason Reason;
        Action<PauseHold> _release;

        internal PauseHold(PauseReason reason, Action<PauseHold> release)
        {
            Reason = reason;
            _release = release;
        }

        public void Dispose()
        {
            var release = _release;
            _release = null;
            release?.Invoke(this);
        }
    }

    /// <summary>The game is paused while anyone holds a reason. The only writer of that fact.</summary>
    public sealed class PauseService : IPauseService, IDisposable
    {
        readonly Action<bool> _apply;
        readonly AppEvents _events;
        readonly ILog _log;
        readonly List<PauseHold> _holds = new List<PauseHold>();

        /// <summary>apply stops or restarts the engine's time and sound.</summary>
        public PauseService(Action<bool> apply, AppEvents events, ILog log)
        {
            _apply = apply;
            _events = events;
            _log = log;
        }

        public bool IsPaused => _holds.Count > 0;

        /// <summary>Why the game stands still, for diagnostics.</summary>
        public IEnumerable<PauseReason> Reasons
        {
            get { foreach (var hold in _holds) yield return hold.Reason; }
        }

        public PauseHold Acquire(PauseReason reason)
        {
            var hold = new PauseHold(reason, Release);
            _holds.Add(hold);
            _log.Write(LogCategory.Flow, LogLevel.Info, $"Hold {reason} taken");
            if (_holds.Count == 1) Apply(true);
            return hold;
        }

        /// <summary>Releases every hold, so quitting never leaves the game paused.</summary>
        public void Dispose()
        {
            while (_holds.Count > 0) _holds[_holds.Count - 1].Dispose();
        }

        void Release(PauseHold hold)
        {
            _holds.Remove(hold);
            _log.Write(LogCategory.Flow, LogLevel.Info, $"Hold {hold.Reason} released");
            if (_holds.Count == 0) Apply(false);
        }

        void Apply(bool paused)
        {
            _apply(paused);
            _events.PauseChanged.Publish(paused);
        }
    }
}
