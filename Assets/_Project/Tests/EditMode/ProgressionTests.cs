using System;
using System.Collections.Generic;
using System.Linq;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Profile;
using Game.Core.Run;
using Game.Systems.Persistence;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Stars, coins, the shop and what they do to the saved profile.</summary>
    public sealed class ProgressionTests
    {
        readonly RecordingLog _log = new RecordingLog();
        readonly ManualClock _clock = new ManualClock();
        readonly JsonProfileSerializer _serializer = new JsonProfileSerializer();

        ProfileRepository Repository(ISaveStore store)
        {
            var repository = new ProfileRepository(store, _serializer, new ProfileMigrator(), _clock, new AppEvents(_log), _log);
            repository.Load();
            return repository;
        }

        static RunResult Won(string level, int id, int stars, int pickups = 0, double seconds = 30)
        {
            var bytes = new byte[16];
            BitConverter.GetBytes(id).CopyTo(bytes, 0);
            return new RunResult
            {
                RunId = new RunId(bytes), LevelId = level, Outcome = RunOutcome.Won,
                Seconds = seconds, Stars = stars, PickupCount = pickups,
            };
        }

        static RunResult Lost(string level, int id, int pickups = 0)
        {
            var result = Won(level, id, 0, pickups);
            result.Outcome = RunOutcome.Lost;
            return result;
        }

        // ---- stars ----

        [TestCase(RunOutcome.Lost, 0, 1.0, 0)]
        [TestCase(RunOutcome.Won, 9, 99.0, 1)]
        [TestCase(RunOutcome.Won, 5, 99.0, 2)]
        [TestCase(RunOutcome.Won, 9, 40.0, 2)]
        [TestCase(RunOutcome.Won, 5, 40.0, 3)]
        [TestCase(RunOutcome.Won, 0, 40.0, 3)]
        [TestCase(RunOutcome.Won, 5, 40.1, 2)]
        public void StarsFollowTheTargets(RunOutcome outcome, int hits, double seconds, int expected) =>
            Assert.That(StarRating.Rate(outcome, hits, seconds, new StarTargets { MaxHits = 5, ParSeconds = 40 }), Is.EqualTo(expected));

        [Test]
        public void ALevelWithoutAParTimeHasNoThirdStar() =>
            Assert.That(StarRating.Rate(RunOutcome.Won, 0, 0.1, new StarTargets { MaxHits = 5, ParSeconds = 0 }), Is.EqualTo(2));

        // ---- coins ----

        [Test]
        public void ARunPaysForPickupsAWinAndNewStarsOnly()
        {
            var first = Economy.Reward(true, 10, 3, 0);
            Assert.That(first.Coins, Is.EqualTo(10 * Economy.CoinPerPickup + Economy.WinBonus + 3 * Economy.CoinPerNewStar));
            Assert.That(first.NewStars, Is.EqualTo(3));
            var again = Economy.Reward(true, 10, 3, 3);
            Assert.That(again.NewStars, Is.EqualTo(0));
            Assert.That(again.Coins, Is.EqualTo(10 * Economy.CoinPerPickup + Economy.WinBonus));
            Assert.That(Economy.Reward(false, 4, 0, 0).Coins, Is.EqualTo(4 * Economy.CoinPerPickup), "a lost run still keeps its coins");
        }

        [Test]
        public void TheProfileKeepsTheBestStarsAndTheCoins()
        {
            var repository = Repository(new MemorySaveStore());
            repository.ApplyRunResult(Won("a", 1, 2, 6));
            Assert.That(repository.Current.FindLevel("a").Stars, Is.EqualTo(2));
            Assert.That(repository.LastReward.Coins, Is.EqualTo(6 + Economy.WinBonus + 2 * Economy.CoinPerNewStar));
            repository.ApplyRunResult(Won("a", 2, 1, 0));
            Assert.That(repository.Current.FindLevel("a").Stars, Is.EqualTo(2), "a worse run does not take a star away");
            repository.ApplyRunResult(Won("a", 3, 3, 0));
            Assert.That(repository.Current.FindLevel("a").Stars, Is.EqualTo(3));
            repository.ApplyRunResult(Won("b", 4, 1, 0));
            Assert.That(repository.Current.TotalStars, Is.EqualTo(4));
        }

        [Test]
        public void ARunIsPaidOnce()
        {
            var repository = Repository(new MemorySaveStore());
            var run = Won("a", 1, 3, 5);
            Assert.That(repository.ApplyRunResult(run), Is.True);
            var coins = repository.Current.Coins;
            Assert.That(repository.ApplyRunResult(run), Is.False);
            Assert.That(repository.Current.Coins, Is.EqualTo(coins));
        }

        [Test]
        public void CoinsAndStarsSurviveALoad()
        {
            var store = new MemorySaveStore();
            var repository = Repository(store);
            repository.ApplyRunResult(Won("a", 1, 3, 9));
            repository.Commit(CommitReason.RunEnd);
            var coins = repository.Current.Coins;
            var again = Repository(store);
            Assert.That(again.Current.Coins, Is.EqualTo(coins));
            Assert.That(again.Current.FindLevel("a").Stars, Is.EqualTo(3));
        }

        [Test]
        public void AnOldSaveWithoutAWalletStartsWithNone()
        {
            var store = new MemorySaveStore();
            var old = Repository(store);
            old.MarkMilestone("x"); // written without ever touching coins
            var repository = Repository(store);
            Assert.That(repository.Current.Coins, Is.EqualTo(0));
            Assert.That(repository.Current.TotalStars, Is.EqualTo(0));
        }

        // ---- the shop ----

        static List<ShopItem> Stock() => new List<ShopItem>
        {
            new ShopItem { Id = "tube.plain", Slot = "tube", NameKey = "n", Price = 0 },
            new ShopItem { Id = "tube.red", Slot = "tube", NameKey = "n", Price = 30 },
            new ShopItem { Id = "hat.none", Slot = "hat", NameKey = "n", Price = 0 },
            new ShopItem { Id = "hat.crown", Slot = "hat", NameKey = "n", Price = 100 },
        };

        (ShopService shop, ProfileRepository repository, MemorySaveStore store) Shop(int coins = 0)
        {
            var store = new MemorySaveStore();
            var repository = Repository(store);
            if (coins > 0) repository.ApplyRunResult(Won("a", 1, 0, coins - Economy.WinBonus));
            Assert.That(repository.Current.Coins, Is.EqualTo(coins));
            return (new ShopService(Stock(), repository, _log), repository, store);
        }

        [Test]
        public void WhatCostsNothingIsOwnedAndWornAtTheStart()
        {
            var (shop, _, _) = Shop();
            Assert.That(shop.Slots, Is.EqualTo(new[] { "tube", "hat" }));
            Assert.That(shop.Owns("tube.plain"), Is.True);
            Assert.That(shop.Owns("tube.red"), Is.False);
            Assert.That(shop.Worn("tube"), Is.EqualTo("tube.plain"));
            Assert.That(shop.Worn("hat"), Is.EqualTo("hat.none"));
        }

        [Test]
        public void BuyingTakesTheCoinsOnceAndWritesAtOnce()
        {
            var (shop, repository, store) = Shop(40);
            var writes = store.Writes;
            Assert.That(shop.Buy("tube.red"), Is.EqualTo(ShopResult.Bought));
            Assert.That(repository.Current.Coins, Is.EqualTo(10));
            Assert.That(shop.Owns("tube.red"), Is.True);
            Assert.That(store.Writes, Is.GreaterThan(writes));
            Assert.That(shop.Buy("tube.red"), Is.EqualTo(ShopResult.AlreadyOwned));
            Assert.That(repository.Current.Coins, Is.EqualTo(10), "nothing is taken twice");
        }

        [Test]
        public void TooFewCoinsBuyNothing()
        {
            var (shop, repository, _) = Shop(40);
            Assert.That(shop.Buy("hat.crown"), Is.EqualTo(ShopResult.NotEnoughCoins));
            Assert.That(repository.Current.Coins, Is.EqualTo(40));
            Assert.That(shop.Owns("hat.crown"), Is.False);
            Assert.That(shop.Buy("nothing"), Is.EqualTo(ShopResult.Unknown));
        }

        /// <summary>A choice is not worth a write of its own: it waits, and goes out with the next one or
        /// after a short quiet.</summary>
        [Test]
        public void AChoiceIsWrittenAfterTheDebounceNotAtOnce()
        {
            var (shop, repository, store) = Shop(40);
            shop.Buy("tube.red");
            var writes = store.Writes;
            shop.Equip("tube.red");
            repository.FlushDue();
            Assert.That(store.Writes, Is.EqualTo(writes), "not yet");
            _clock.Advance(ProfileRepository.DebounceSeconds - 0.5);
            repository.FlushDue();
            Assert.That(store.Writes, Is.EqualTo(writes), "still waiting");
            _clock.Advance(1);
            repository.FlushDue();
            Assert.That(store.Writes, Is.EqualTo(writes + 1), "written once the wait is over");
            repository.FlushDue();
            Assert.That(store.Writes, Is.EqualTo(writes + 1), "and not again");
        }

        [Test]
        public void AChoiceNotYetWrittenGoesOutWithTheNextCommit()
        {
            var (shop, repository, store) = Shop(40);
            shop.Buy("tube.red");
            shop.Equip("tube.red");
            var writes = store.Writes;
            Assert.That(repository.Commit(CommitReason.Suspend), Is.True);
            Assert.That(store.Writes, Is.EqualTo(writes + 1));
            _clock.Advance(10);
            repository.FlushDue();
            Assert.That(store.Writes, Is.EqualTo(writes + 1), "nothing is left waiting");
        }

        [Test]
        public void OnlyWhatIsOwnedCanBeWorn()
        {
            var (shop, repository, store) = Shop(40);
            Assert.That(shop.Equip("tube.red"), Is.EqualTo(ShopResult.NotOwned));
            shop.Buy("tube.red");
            Assert.That(shop.Equip("tube.red"), Is.EqualTo(ShopResult.Equipped));
            Assert.That(shop.Worn("tube"), Is.EqualTo("tube.red"));
            Assert.That(shop.Equip("tube.plain"), Is.EqualTo(ShopResult.Equipped));
            Assert.That(shop.Worn("tube"), Is.EqualTo("tube.plain"));
            _clock.Advance(ProfileRepository.DebounceSeconds + 0.1);
            repository.FlushDue();
            var again = new ShopService(Stock(), Repository(store), _log);
            Assert.That(again.Worn("tube"), Is.EqualTo("tube.plain"), "the choice was kept");
            Assert.That(again.Owns("tube.red"), Is.True, "and so was the purchase");
        }

        [Test]
        public void AChoiceForAnItemNoLongerSoldFallsBackToThePlainOne()
        {
            var (shop, repository, _) = Shop();
            repository.SelectCosmetic("tube", "tube.gone");
            Assert.That(shop.Worn("tube"), Is.EqualTo("tube.plain"));
        }

        [Test]
        public void APurchaseThatCouldNotBeWrittenIsKeptForTheNextWrite()
        {
            var store = new MemorySaveStore();
            var repository = Repository(store);
            repository.ApplyRunResult(Won("a", 1, 0, 50));
            repository.Commit(CommitReason.RunEnd);
            store.Unwritable = true;
            var shop = new ShopService(Stock(), repository, _log);
            Assert.That(shop.Buy("tube.red"), Is.EqualTo(ShopResult.Bought));
            Assert.That(repository.HasChanges, Is.True, "still to be written");
            store.Unwritable = false;
            Assert.That(repository.Commit(CommitReason.Quit), Is.True);
            Assert.That(Repository(store).Current.OwnsCosmetic("tube.red"), Is.True);
        }
    }
}
