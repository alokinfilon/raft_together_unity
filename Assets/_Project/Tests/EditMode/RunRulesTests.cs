using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Intent;
using Game.Core.Run;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>U-04 to U-09: the rules of a run, with no scene.</summary>
    public sealed class RunRefereeTests
    {
        const double Dt = 1.0 / 60.0;

        /// <summary>A referee with everything it needs, and a record of what it announced.</summary>
        sealed class Play
        {
            public readonly EnergyModel Energy;
            public readonly RunStateMachine Machine;
            public readonly RunReferee Referee;
            public readonly List<RunResult> Results = new List<RunResult>();
            public readonly List<double> EnergyEvents = new List<double>();
            public readonly List<int> Hits = new List<int>();
            public readonly List<int> Checkpoints = new List<int>();
            public readonly List<int> Pickups = new List<int>();
            public readonly RecordingLog Log = new RecordingLog();
            public RaftIntent Applied;
            int _tick;

            public Play(RunRules rules, bool observed = true)
            {
                var log = Log;
                Energy = new EnergyModel(rules);
                var events = new RunEvents(log);
                Machine = new RunStateMachine(events, log);
                Referee = new RunReferee(rules, Energy, Machine, events, new RunId(new byte[] { 7 }), "level.test", log);
                if (observed)
                {
                    events.RunFinished.Subscribe(result => Results.Add(result));
                    events.EnergyChanged.Subscribe(change => EnergyEvents.Add(change.Value));
                    events.HazardHit.Subscribe(info => Hits.Add(info.HitCount));
                    events.CheckpointReached.Subscribe(info => Checkpoints.Add(info.Index));
                    events.PickupCollected.Subscribe(info => Pickups.Add(info.EntityId));
                }
                Machine.TryMove(RunPhase.Countdown);
            }

            public RunPhase Phase => Machine.Phase;

            public void Step(int count = 1, RaftIntent wanted = default)
            {
                for (var index = 0; index < count; index++)
                {
                    _tick++;
                    Applied = Referee.Gate(wanted);
                    Referee.Step(_tick, Dt, Applied);
                }
            }

            public Play Start()
            {
                while (Machine.Phase == RunPhase.Countdown) Step();
                return this;
            }

            public void Send(ContactKind kind, int entity = 1, double amount = 0, int checkpoint = -1) =>
                Referee.Report(new ContactReport(kind, entity, amount, checkpoint));
        }

        static RunRules Rules() => new RunRules { CountdownSeconds = 0.1, RecoverySeconds = 0.1 };

        static Play Started(RunRules rules = null) => new Play(rules ?? Rules()).Start();

        /// <summary>Duplicate contacts on the finish cannot end a run twice.</summary>
        [Test]
        public void RunFinishedIsPublishedOnceUnderDuplicateContacts()
        {
            var play = Started();
            play.Send(ContactKind.Finish);
            play.Send(ContactKind.Finish);
            play.Step(3);
            play.Send(ContactKind.Finish);
            play.Send(ContactKind.Hazard);
            play.Step(5);
            Assert.That(play.Results, Has.Count.EqualTo(1));
        }

        /// <summary>What is shown and heard is a view of the run: with no one listening the same
        /// reports give the same result.</summary>
        [Test]
        public void ARunWithNoListenersJudgesTheSame()
        {
            RunResult Judged(bool observed)
            {
                var play = new Play(Rules(), observed).Start();
                play.Send(ContactKind.Pickup, 2);
                play.Step(3);
                play.Send(ContactKind.Checkpoint, 5, 0, 1);
                play.Step(3);
                play.Send(ContactKind.Hazard, 3);
                play.Step(20);
                play.Send(ContactKind.Finish);
                play.Step(3);
                return play.Referee.Result;
            }

            var heard = Judged(true);
            var silent = Judged(false);
            Assert.That(heard, Is.Not.Null);
            Assert.That(silent.Outcome, Is.EqualTo(heard.Outcome));
            Assert.That(silent.Ticks, Is.EqualTo(heard.Ticks));
            Assert.That(silent.HitCount, Is.EqualTo(heard.HitCount));
            Assert.That(silent.PickupCount, Is.EqualTo(heard.PickupCount));
            Assert.That(silent.CheckpointIndex, Is.EqualTo(heard.CheckpointIndex));
            Assert.That(silent.Stars, Is.EqualTo(heard.Stars));
        }

        [Test]
        public void TheCountdownLastsItsTicksAndIgnoresReports()
        {
            var play = new Play(Rules());
            play.Send(ContactKind.Finish);
            play.Step(5, new RaftIntent(1, true, 4));
            Assert.AreEqual(RunPhase.Countdown, play.Phase, "still counting after 5");
            Assert.IsFalse(play.Applied.Thrust);
            Assert.AreEqual(0, play.Applied.Steer);
            Assert.AreEqual(4, play.Applied.ActionSerial);
            play.Step();
            Assert.AreEqual(RunPhase.Active, play.Phase, "active on the 6th");
            play.Step();
            Assert.AreEqual(RunPhase.Active, play.Phase, "the finish from the countdown was dropped");
        }

        [Test]
        public void GateAllowsWhatThePhaseAllows()
        {
            var play = new Play(Rules());
            var raw = new RaftIntent(-0.5f, true, 9);
            var counting = play.Referee.Gate(raw);
            Assert.IsTrue(counting.Steer == 0 && !counting.Thrust, "countdown");
            play.Start();
            var active = play.Referee.Gate(raw);
            Assert.IsTrue(active.Steer == -0.5f && active.Thrust, "active");
            play.Send(ContactKind.Hazard);
            play.Step();
            var recovering = play.Referee.Gate(raw);
            Assert.IsTrue(recovering.Steer == -0.5f && !recovering.Thrust, "recovering steers only");
            play.Step(6);
            play.Send(ContactKind.Finish);
            play.Step();
            var over = play.Referee.Gate(raw);
            Assert.IsTrue(over.Steer == 0 && !over.Thrust && over.ActionSerial == 9, "finished");
        }

        [Test]
        public void EnergyNeverGoesBelowZeroAndThrustIsRefused()
        {
            var rules = Rules() with { EnergyStart = 1, MinEnergyToThrust = 1, ThrustDrainPerSecond = 600, RegenDelaySeconds = 1 };
            var play = Started(rules);
            var raw = new RaftIntent(0, true);
            play.Step(1, raw);
            Assert.AreEqual(0, play.Energy.Value, "clamped");
            Assert.IsFalse(play.Energy.CanThrust);
            play.Step(1, raw);
            Assert.IsFalse(play.Applied.Thrust, "refused");
            play.Step(200, raw);
            Assert.GreaterOrEqual(play.Energy.Value, 0);
            Assert.AreEqual(RunPhase.Active, play.Phase, "empty does not end the run");
        }

        [Test]
        public void AfterEmptyThrustWaitsForTheMinimum()
        {
            var rules = Rules() with { MinEnergyToThrust = 10 };
            var energy = new EnergyModel(rules);
            energy.Set(5);
            Assert.IsTrue(energy.CanThrust, "above zero and never ran out");
            energy.Set(0);
            energy.Set(9);
            Assert.IsFalse(energy.CanThrust, "still waiting");
            energy.Set(10);
            Assert.IsTrue(energy.CanThrust, "back");
            energy.Set(double.NaN);
            Assert.AreEqual(10, energy.Value, "not a number is ignored");
        }

        [Test]
        public void RefillWaitsThenClampsWithOneEventPerVisibleChange()
        {
            var rules = Rules() with { EnergyStart = 99, PassiveRegenPerSecond = 30, RegenDelaySeconds = 0.5, ThrustDrainPerSecond = 60 };
            var play = Started(rules);
            play.Step(1, new RaftIntent(0, true));
            Assert.AreEqual(1, play.EnergyEvents.Count, "one drop shown");
            play.Step(29);
            Assert.AreEqual(98, play.Energy.Value, 1e-9, "nothing during the delay");
            play.Step(200);
            Assert.AreEqual(100, play.Energy.Value, "clamped");
            Assert.AreEqual(3, play.EnergyEvents.Count, "98, 99, 100");
            play.Step(60);
            Assert.AreEqual(3, play.EnergyEvents.Count, "full and idle announces nothing");
        }

        [Test]
        public void AFinishAndALosingHitInOneTickFollowTheRule([Values(true, false)] bool winFirst)
        {
            var rules = Rules() with { AttemptLimit = 1, WinBeatsFail = winFirst };
            var play = Started(rules);
            play.Send(ContactKind.Finish, 2);
            play.Send(ContactKind.Hazard, 3);
            play.Step();
            Assert.AreEqual(winFirst ? RunPhase.Won : RunPhase.Lost, play.Phase);
            Assert.AreEqual(1, play.Results.Count);
        }

        [Test]
        public void TheOrderOfArrivalDoesNotMatter()
        {
            var outcomes = new List<string>();
            foreach (var reversed in new[] { false, true })
            {
                var play = Started();
                var kinds = new List<ContactKind> { ContactKind.Pickup, ContactKind.Hazard, ContactKind.Checkpoint };
                if (reversed) kinds.Reverse();
                foreach (var kind in kinds) play.Send(kind, 5, -3, 0);
                play.Step();
                outcomes.Add($"{play.Energy.Value} {play.Phase} {play.Hits.Count} {play.Pickups.Count} {play.Checkpoints.Count}");
            }
            Assert.AreEqual(outcomes[0], outcomes[1]);
        }

        [Test]
        public void OneResultWhateverFollows()
        {
            var play = Started();
            play.Send(ContactKind.Finish, 1);
            play.Send(ContactKind.Finish, 2);
            play.Step();
            play.Send(ContactKind.Finish, 3);
            play.Send(ContactKind.Hazard, 4);
            Assert.IsFalse(play.Referee.Force(RunOutcome.Lost), "no force after the end");
            play.Step(3);
            Assert.AreEqual(1, play.Results.Count);
            Assert.AreEqual(RunPhase.Won, play.Phase);
        }

        [Test]
        public void NothingChangesAfterLosing()
        {
            var play = Started();
            Assert.IsTrue(play.Referee.Force(RunOutcome.Lost), "accepted while active");
            play.Step();
            play.Send(ContactKind.Finish);
            play.Step(3);
            Assert.AreEqual(RunPhase.Lost, play.Phase);
            Assert.AreEqual(1, play.Results.Count);
            Assert.AreEqual(RunOutcome.Lost, play.Results[0].Outcome);
        }

        [Test]
        public void TheThirdHitOfThreeLosesAndZeroMeansUnlimited([Values(3, 0)] int limit)
        {
            var rules = Rules() with { AttemptLimit = limit };
            var play = Started(rules);
            for (var number = 0; number < 3; number++)
            {
                play.Send(ContactKind.Hazard, number);
                play.Step();
                if (number >= 2 && limit != 0) continue;
                Assert.AreEqual(RunPhase.Recovering, play.Phase, "recovering " + number);
                play.Step(6);
                Assert.AreEqual(RunPhase.Active, play.Phase, "back " + number);
            }
            Assert.AreEqual(limit == 3 ? RunPhase.Lost : RunPhase.Active, play.Phase);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, play.Hits);
        }

        [Test]
        public void HitsWhileRecoveringAndTwiceInATickCountOnce()
        {
            var rules = Rules() with { PassiveRegenPerSecond = 0 };
            var play = Started(rules);
            play.Send(ContactKind.Hazard, 1, -10);
            play.Send(ContactKind.Hazard, 2, -10);
            play.Step();
            play.Send(ContactKind.Hazard, 3, -10);
            play.Step();
            Assert.AreEqual(1, play.Referee.HitCount);
            Assert.AreEqual(90, play.Energy.Value);
        }

        [Test]
        public void OutOfBoundsAsksForARespawnOnce()
        {
            var play = Started();
            Assert.AreEqual(RunReferee.NoRespawn, play.Referee.TakeRespawn());
            play.Send(ContactKind.OutOfBounds);
            play.Step();
            Assert.AreEqual(-1, play.Referee.TakeRespawn(), "to the start");
            Assert.AreEqual(RunReferee.NoRespawn, play.Referee.TakeRespawn(), "once");
            play.Send(ContactKind.OutOfBounds);
            play.Step();
            Assert.AreEqual(-1, play.Referee.TakeRespawn(), "respawns while recovering");
            Assert.AreEqual(1, play.Referee.HitCount, "without counting");
        }

        [Test]
        public void ABlastRespawnsWithoutUsingATry()
        {
            var play = Started();
            for (var index = 0; index < 5; index++)
            {
                play.Send(ContactKind.Blast);
                play.Step();
                Assert.AreEqual(-1, play.Referee.TakeRespawn());
                while (play.Phase == RunPhase.Recovering) play.Step();
            }
            Assert.AreEqual(0, play.Referee.HitCount, "no try used");
            Assert.AreEqual(5, play.Hits.Count, "each one is announced");
            Assert.AreEqual(RunPhase.Active, play.Phase);
        }

        [Test]
        public void OnlyForwardCheckpointsCount()
        {
            var play = Started();
            foreach (var index in new[] { 1, 1, 0, 3, 2 })
            {
                play.Send(ContactKind.Checkpoint, index, 0, index);
                play.Step();
            }
            CollectionAssert.AreEqual(new[] { 1, 3 }, play.Checkpoints);
            Assert.AreEqual(3, play.Referee.CheckpointIndex);
        }

        [Test]
        public void APickupIsGivenOnce()
        {
            var rules = Rules() with { EnergyStart = 50, PassiveRegenPerSecond = 0 };
            var play = Started(rules);
            play.Send(ContactKind.Pickup, 4, 25);
            play.Send(ContactKind.Pickup, 4, 25);
            play.Step();
            play.Send(ContactKind.Pickup, 4, 25);
            play.Step();
            Assert.AreEqual(75, play.Energy.Value);
            Assert.AreEqual(1, play.Referee.PickupCount);
        }

        [Test]
        public void AFinishWhileRecoveringWinsOneTickAfterTheReturn()
        {
            var play = Started();
            play.Send(ContactKind.Hazard);
            play.Step();
            play.Send(ContactKind.Finish);
            play.Step(5);
            Assert.AreEqual(RunPhase.Recovering, play.Phase);
            play.Step();
            Assert.AreEqual(RunPhase.Active, play.Phase, "active first");
            Assert.IsEmpty(play.Results);
            play.Step();
            Assert.AreEqual(RunPhase.Won, play.Phase);
        }

        [Test]
        public void QuittingWhileAFinishIsLatchedProducesNoResult()
        {
            var play = Started();
            play.Send(ContactKind.Hazard);
            play.Step();
            play.Send(ContactKind.Finish);
            play.Step();
            Assert.AreEqual(RunPhase.Recovering, play.Phase);
            play.Machine.TryMove(RunPhase.Leaving);
            play.Step(20);
            Assert.IsEmpty(play.Results);
            Assert.AreEqual(RunPhase.Leaving, play.Phase);
        }

        [Test]
        public void ForceIsRefusedOutsideActive() =>
            Assert.IsFalse(new Play(Rules()).Referee.Force(RunOutcome.Won));

        [Test]
        public void ForceInTheCountdownOrAfterLosingIsRefusedAndLogged()
        {
            var play = new Play(Rules());
            Assert.AreEqual(RunPhase.Countdown, play.Phase);
            Assert.IsFalse(play.Referee.Force(RunOutcome.Won));
            Assert.That(play.Log.Lines.Exists(line => line.Contains("refused")), "the refusal is logged");
            Assert.AreEqual(RunPhase.Countdown, play.Phase, "nothing moved");
            play.Start();
            Assert.IsTrue(play.Referee.Force(RunOutcome.Lost));
            play.Step(3);
            Assert.AreEqual(RunPhase.Lost, play.Phase);
            play.Log.Lines.Clear();
            Assert.IsFalse(play.Referee.Force(RunOutcome.Won), "no force after the end");
            Assert.That(play.Log.Lines.Exists(line => line.Contains("refused")));
            play.Step(3);
            Assert.AreEqual(RunPhase.Lost, play.Phase, "a refused force changes nothing");
        }

        [Test]
        public void EmptyEnergyCanEndTheRunIfTheRulesSaySo()
        {
            var rules = Rules() with { EmptyEnergyEndsRun = true, EnergyStart = 1, MinEnergyToThrust = 0, ThrustDrainPerSecond = 600 };
            var play = Started(rules);
            play.Step(1, new RaftIntent(0, true));
            Assert.AreEqual(RunPhase.Lost, play.Phase);
        }

        [Test]
        public void TheResultIsTheSameWithNobodyWatching()
        {
            var seen = new List<string>();
            foreach (var observed in new[] { true, false })
            {
                var play = new Play(Rules(), observed).Start();
                play.Send(ContactKind.Hazard, 1, -10);
                play.Step(8, new RaftIntent(0, true));
                play.Send(ContactKind.Pickup, 2, 5);
                play.Send(ContactKind.Finish, 3);
                play.Step();
                var result = play.Referee.Result;
                Assert.AreEqual(9, result.Ticks, "ticks of play, countdown not counted");
                seen.Add($"{result.Outcome} {result.HitCount} {result.PickupCount} {result.CheckpointIndex} {result.LevelId} {result.RunId.Text} {play.Energy.Value}");
            }
            Assert.AreEqual(seen[0], seen[1]);
        }

        [Test]
        public void InvalidRulesAreNamed()
        {
            Assert.IsEmpty(new RunRules().Problems());
            var rules = new RunRules { EnergyStart = 200, ThrustDrainPerSecond = -1, AttemptLimit = -1 };
            Assert.AreEqual(3, rules.Problems().Count);
        }
    }

    /// <summary>U-01 to U-03: the run state machine.</summary>
    public sealed class RunStateMachineTests
    {
        /// <summary>Every legal move, written out on purpose rather than read from the machine.</summary>
        static readonly (RunPhase, RunPhase)[] Legal =
        {
            (RunPhase.Preparing, RunPhase.Countdown), (RunPhase.Preparing, RunPhase.Leaving),
            (RunPhase.Countdown, RunPhase.Active), (RunPhase.Countdown, RunPhase.Leaving),
            (RunPhase.Active, RunPhase.Recovering), (RunPhase.Active, RunPhase.Won),
            (RunPhase.Active, RunPhase.Lost), (RunPhase.Active, RunPhase.Leaving),
            (RunPhase.Recovering, RunPhase.Active), (RunPhase.Recovering, RunPhase.Leaving),
            (RunPhase.Won, RunPhase.Leaving), (RunPhase.Lost, RunPhase.Leaving),
        };

        [Test]
        public void EveryLegalMoveSucceedsAndIsPublished()
        {
            foreach (var (from, to) in Legal)
            {
                var events = new RunEvents(new RecordingLog());
                var machine = new RunStateMachine(events, new RecordingLog(), from);
                var seen = new List<(RunPhase, RunPhase)>();
                events.PhaseChanged.Subscribe(change => seen.Add((change.From, change.To)));
                Assert.IsTrue(machine.TryMove(to), $"{from} to {to}");
                Assert.AreEqual(to, machine.Phase);
                CollectionAssert.AreEqual(new[] { (from, to) }, seen);
            }
        }

        [Test]
        public void EveryOtherPairIsRefusedAndLogged()
        {
            foreach (RunPhase from in System.Enum.GetValues(typeof(RunPhase)))
                foreach (RunPhase to in System.Enum.GetValues(typeof(RunPhase)))
                {
                    if (System.Array.IndexOf(Legal, (from, to)) >= 0) continue;
                    var log = new RecordingLog();
                    var machine = new RunStateMachine(new RunEvents(log), log, from);
                    Assert.IsFalse(machine.TryMove(to), $"{from} to {to}");
                    Assert.AreEqual(from, machine.Phase);
                    Assert.AreEqual(1, log.Lines.Count);
                }
        }

        [Test]
        public void ActionsRunInOrderAndHandlersCannotMoveAtOnce()
        {
            var log = new RecordingLog();
            var events = new RunEvents(log);
            var machine = new RunStateMachine(events, log);
            var order = new List<string>();
            machine.ExitActions[RunPhase.Preparing] = () => order.Add("exit");
            machine.EntryActions[RunPhase.Countdown] = () => order.Add("entry");
            var nested = new List<bool>();
            events.PhaseChanged.Subscribe(_ =>
            {
                order.Add("published");
                nested.Add(machine.TryMove(RunPhase.Active));
            });
            Assert.IsTrue(machine.TryMove(RunPhase.Countdown));
            CollectionAssert.AreEqual(new[] { "exit", "entry", "published" }, order);
            CollectionAssert.AreEqual(new[] { false }, nested);
            Assert.AreEqual(RunPhase.Countdown, machine.Phase);
            events.Dispose();
            Assert.AreEqual(0, events.PhaseChanged.SubscriberCount);
        }
    }

    public sealed class EventSignalTests
    {
        [Test]
        public void PublishCallsHandlersInOrder()
        {
            var signal = new EventSignal<int>("t");
            var seen = new List<string>();
            signal.Subscribe(v => seen.Add("a" + v));
            signal.Subscribe(v => seen.Add("b" + v));
            signal.Publish(1);
            CollectionAssert.AreEqual(new[] { "a1", "b1" }, seen);
        }

        [Test]
        public void ADisposedBagCallsNothingAndDisposesLateItems()
        {
            var signal = new EventSignal<int>("t");
            var calls = 0;
            var bag = new SubscriptionBag();
            bag.Add(signal.Subscribe(_ => calls++));
            bag.Dispose();
            bag.Add(signal.Subscribe(_ => calls++));
            signal.Publish(1);
            Assert.AreEqual(0, calls);
            Assert.AreEqual(0, signal.SubscriberCount);
        }

        [Test]
        public void UnsubscribeAndSubscribeDuringPublish()
        {
            var signal = new EventSignal<int>("t");
            var calls = new int[3];
            System.IDisposable second = null;
            var added = false;
            signal.Subscribe(_ =>
            {
                calls[0]++;
                second.Dispose();
                if (added) return;
                added = true;
                signal.Subscribe(__ => calls[2]++);
            });
            second = signal.Subscribe(_ => calls[1]++);
            signal.Publish(1);
            Assert.AreEqual(0, calls[2], "added handlers wait for the next publish");
            signal.Publish(2);
            CollectionAssert.AreEqual(new[] { 2, 0, 1 }, calls);
        }

        [Test]
        public void AFailingHandlerDoesNotStopTheOthers()
        {
            var log = new RecordingLog();
            var signal = new EventSignal<int>("t", log);
            var calls = 0;
            signal.Subscribe(_ => throw new System.InvalidOperationException("broken"));
            signal.Subscribe(_ => calls++);
            signal.Publish(1);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(1, log.Lines.Count);
        }

        [Test]
        public void RecursivePublishStopsAtTheDepthLimit()
        {
            var log = new RecordingLog();
            var signal = new EventSignal<int>("loop", log);
            var calls = 0;
            signal.Subscribe(v => { calls++; signal.Publish(v); });
            signal.Publish(1);
            Assert.AreEqual(EventSignal<int>.MaxDepth, calls);
            Assert.AreEqual(1, log.Lines.Count);
            StringAssert.Contains("loop", log.Lines[0]);
        }

        [Test]
        public void PublishAfterDisposeIsIgnored()
        {
            var signal = new EventSignal<int>("t");
            var calls = 0;
            signal.Subscribe(_ => calls++);
            signal.Dispose();
            signal.Publish(1);
            signal.Subscribe(_ => calls++);
            signal.Publish(2);
            Assert.AreEqual(0, calls);
        }
    }
}
