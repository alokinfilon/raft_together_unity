using System;
using System.Collections.Generic;
using Game.Core.Common;

namespace Game.Core.Run
{
    /// <summary>The only writer of the run phase. Anything not in the table is refused and
    /// logged. Leaving is final. A new attempt gets a new machine.</summary>
    public sealed class RunStateMachine
    {
        static readonly Dictionary<RunPhase, RunPhase[]> Table = new Dictionary<RunPhase, RunPhase[]>
        {
            { RunPhase.Preparing, new[] { RunPhase.Countdown, RunPhase.Leaving } },
            { RunPhase.Countdown, new[] { RunPhase.Active, RunPhase.Leaving } },
            { RunPhase.Active, new[] { RunPhase.Recovering, RunPhase.Won, RunPhase.Lost, RunPhase.Leaving } },
            { RunPhase.Recovering, new[] { RunPhase.Active, RunPhase.Leaving } },
            { RunPhase.Won, new[] { RunPhase.Leaving } },
            { RunPhase.Lost, new[] { RunPhase.Leaving } },
            { RunPhase.Leaving, Array.Empty<RunPhase>() },
        };

        public RunPhase Phase { get; private set; }
        /// <summary>Set by whoever composes the run.</summary>
        public readonly Dictionary<RunPhase, Action> EntryActions = new Dictionary<RunPhase, Action>();
        public readonly Dictionary<RunPhase, Action> ExitActions = new Dictionary<RunPhase, Action>();

        readonly RunEvents _events;
        readonly ILog _log;
        bool _moving;

        /// <summary>Tests may start in any phase; a run starts in Preparing.</summary>
        public RunStateMachine(RunEvents events, ILog log, RunPhase start = RunPhase.Preparing)
        {
            _events = events;
            _log = log;
            Phase = start;
        }

        public bool TryMove(RunPhase next)
        {
            // a handler asking for the next phase must wait for a later tick
            if (_moving) return Refuse(next, "requested from inside a phase change");
            if (Array.IndexOf(Table[Phase], next) < 0) return Refuse(next, "not in the table");
            _moving = true;
            var previous = Phase;
            try
            {
                if (ExitActions.TryGetValue(previous, out var leave)) leave();
                Phase = next;
                if (EntryActions.TryGetValue(next, out var enter)) enter();
                _events.PhaseChanged.Publish(new PhaseChange(previous, next));
            }
            finally { _moving = false; }
            return true;
        }

        bool Refuse(RunPhase next, string why)
        {
            _log.Write(LogCategory.Run, LogLevel.Warning, $"Refused {Phase} to {next}: {why}");
            return false;
        }
    }
}
