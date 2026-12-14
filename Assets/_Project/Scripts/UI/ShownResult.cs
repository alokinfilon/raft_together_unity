using Game.Core.Run;

namespace Game.UI
{
    /// <summary>What the result screen is told about a finished run.</summary>
    public sealed class ShownResult
    {
        public RunResult Result;
        public bool OfferNext;
        /// <summary>-1 when the level has never been won.</summary>
        public long BestTimeMs = -1;
        /// <summary>False for a profile this version may not write.</summary>
        public bool Kept = true;
    }
}
