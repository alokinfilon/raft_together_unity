using System;

namespace Game.Core.Common
{
    /// <summary>A limit on how long something may take, counted from the time it is told about.
    /// It has no clock of its own: whoever waits advances it, so it runs the same in a test and
    /// while the game's own time is stopped.</summary>
    public sealed class Deadline
    {
        public double LimitSeconds { get; }
        public double ElapsedSeconds { get; private set; }

        public Deadline(double limitSeconds)
        {
            if (limitSeconds <= 0 || double.IsNaN(limitSeconds)) throw new ArgumentOutOfRangeException(nameof(limitSeconds));
            LimitSeconds = limitSeconds;
        }

        public bool Passed => ElapsedSeconds >= LimitSeconds;
        public double RemainingSeconds => Math.Max(0, LimitSeconds - ElapsedSeconds);

        /// <summary>Counts time that went by; time going backwards is ignored. True once passed.</summary>
        public bool Advance(double seconds)
        {
            if (seconds > 0) ElapsedSeconds += seconds;
            return Passed;
        }
    }
}
