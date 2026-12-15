using System;

namespace Game.Core.Profile
{
    /// <summary>What a run pays. Written down here so the screens, the profile and the tests agree.</summary>
    public static class Economy
    {
        public const int CoinPerPickup = 1;
        public const int WinBonus = 5;
        public const int CoinPerNewStar = 10;

        /// <summary>The coins a run earns: every pickup counts, won or lost; a win adds a bonus; and
        /// each star better than the best so far adds more, once.</summary>
        public static RunReward Reward(bool won, int pickups, int stars, int bestStars)
        {
            var newStars = Math.Max(0, stars - bestStars);
            var pickupCoins = Math.Max(0, pickups) * CoinPerPickup;
            var win = won ? WinBonus : 0;
            var starCoins = newStars * CoinPerNewStar;
            return new RunReward(true, stars, newStars, pickupCoins + win + starCoins);
        }
    }

    /// <summary>What applying one run to the profile gave.</summary>
    public readonly struct RunReward
    {
        /// <summary>False when the run had already been counted, or none has been yet.</summary>
        public readonly bool Counted;
        public readonly int Stars, NewStars;
        public readonly long Coins;

        public RunReward(bool counted, int stars, int newStars, long coins)
        {
            Counted = counted;
            Stars = stars;
            NewStars = newStars;
            Coins = coins;
        }
    }
}
