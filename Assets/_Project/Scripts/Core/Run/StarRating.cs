namespace Game.Core.Run
{
    /// <summary>What a level asks for each star. Filled once by whoever builds the run.</summary>
    public sealed record StarTargets
    {
        /// <summary>The second star: finish with no more hits than this.</summary>
        public int MaxHits { get; init; } = 5;
        /// <summary>The third star: finish within this many seconds of play. 0 means there is no such star.</summary>
        public double ParSeconds { get; init; }
    }

    /// <summary>Stars for one run. Pure: the same run always earns the same stars.</summary>
    public static class StarRating
    {
        public const int Max = 3;

        public static int Rate(RunOutcome outcome, int hits, double seconds, StarTargets targets)
        {
            if (outcome != RunOutcome.Won) return 0;
            var stars = 1;
            if (hits <= targets.MaxHits) stars++;
            if (targets.ParSeconds > 0 && seconds <= targets.ParSeconds) stars++;
            return stars;
        }
    }
}
