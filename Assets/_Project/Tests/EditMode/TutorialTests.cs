using System.Collections.Generic;
using System.Linq;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Profile;
using Game.Core.Run;
using Game.Core.Tutorial;
using Game.Editor.Build;
using Game.Gameplay.Content;
using NUnit.Framework;
using UnityEngine;

namespace Game.Tests.EditMode
{
    /// <summary>Phase 22: the tutorial observes a run; these tests drive its rules without a scene.</summary>
    public sealed class TutorialTests
    {
        static List<TutorialStep> Basics() => new List<TutorialStep>
        {
            new TutorialStep("thrust", TutorialCondition.Thrust, 1f, 12f, "t.thrust", "thrust", ""),
            new TutorialStep("steer", TutorialCondition.SteerBothWays, 0.3f, 12f, "t.steer", "steer", ""),
            new TutorialStep("energy", TutorialCondition.EnergyDipAndRecover, 0.6f, 15f, "t.energy", "energy", ""),
            new TutorialStep("collect", TutorialCondition.Collect, 1f, 20f, "t.collect", "course", ""),
            new TutorialStep("finish", TutorialCondition.Finish, 0f, 0f, "t.finish", "none", ""),
        };

        static TutorialFacts Active(bool thrust = false, float steer = 0f, float energy = 1f, int pickups = 0) =>
            new TutorialFacts(RunPhase.Active, thrust, steer, energy, pickups, false);

        static TutorialSequence Started()
        {
            var sequence = new TutorialSequence(Basics());
            sequence.Start();
            return sequence;
        }

        // ---- the sequence ----

        [Test]
        public void Sequence_ConditionMet_AdvancesOnce()
        {
            var sequence = Started();
            for (var index = 0; index < 5; index++) sequence.Tick(Active(thrust: true), 0.25f);
            Assert.That(sequence.Index, Is.EqualTo(1), "one second of thrust moves on, and only one step");
            Assert.That(sequence.LastTimedOut, Is.False);
        }

        [Test]
        public void Sequence_Timeout_Advances()
        {
            var sequence = Started();
            sequence.Tick(Active(), 11.9f);
            Assert.That(sequence.Index, Is.EqualTo(0));
            sequence.Tick(Active(), 0.2f);
            Assert.That(sequence.Index, Is.EqualTo(1));
            Assert.That(sequence.LastTimedOut, Is.True);
        }

        [Test]
        public void TimersRunOnlyWhileTheRunIsActive()
        {
            var sequence = Started();
            foreach (var phase in new[] { RunPhase.Countdown, RunPhase.Recovering, RunPhase.Preparing })
                sequence.Tick(new TutorialFacts(phase, true, 0f, 1f, 0, false), 100f);
            Assert.That(sequence.Index, Is.EqualTo(0), "nothing moved outside Active");
            sequence.Tick(Active(), 0f);
            Assert.That(sequence.Index, Is.EqualTo(0), "a paused game gives no time");
        }

        [Test]
        public void SteeringMustBeSeenBothWays()
        {
            var sequence = Started();
            sequence.Tick(Active(thrust: true), 1f);
            sequence.Tick(Active(steer: 0.9f), 0.1f);
            Assert.That(sequence.Index, Is.EqualTo(1), "one way is not enough");
            sequence.Tick(Active(steer: -0.9f), 0.1f);
            Assert.That(sequence.Index, Is.EqualTo(2));
        }

        [Test]
        public void EnergyMustFallAndThenRecover()
        {
            var sequence = Started();
            sequence.Tick(Active(thrust: true), 1f);
            sequence.Tick(Active(steer: 0.9f), 0.1f);
            sequence.Tick(Active(steer: -0.9f), 0.1f);
            sequence.Tick(Active(energy: 0.9f), 0.1f);
            Assert.That(sequence.Index, Is.EqualTo(2), "high from the start is not a recovery");
            sequence.Tick(Active(energy: 0.4f), 0.1f);
            Assert.That(sequence.Index, Is.EqualTo(2));
            sequence.Tick(Active(energy: 0.8f), 0.1f);
            Assert.That(sequence.Index, Is.EqualTo(3));
        }

        [Test]
        public void ACoinTakenEarlyStillCounts()
        {
            var steps = new List<TutorialStep>
            {
                new TutorialStep("a", TutorialCondition.Thrust, 5f, 12f, "k", "", ""),
                new TutorialStep("collect", TutorialCondition.Collect, 1f, 20f, "k", "", ""),
                new TutorialStep("finish", TutorialCondition.Finish, 0f, 0f, "k", "", ""),
            };
            var sequence = new TutorialSequence(steps);
            sequence.Start();
            sequence.Tick(Active(thrust: true, pickups: 1), 5f);
            Assert.That(sequence.Index, Is.EqualTo(1));
            sequence.Tick(Active(pickups: 1), 0.02f);
            Assert.That(sequence.Index, Is.EqualTo(2), "counted from the start of the run");
        }

        [Test]
        public void WinningBeforeTheLastStepStillFinishesIt()
        {
            var sequence = Started();
            sequence.Tick(new TutorialFacts(RunPhase.Won, false, 0f, 1f, 0, true), 0f);
            Assert.That(sequence.State, Is.EqualTo(TutorialState.Finished));
        }

        [Test]
        public void SkipEndsItAtOnceAndNothingMovesAfterwards()
        {
            var sequence = Started();
            sequence.Skip();
            Assert.That(sequence.State, Is.EqualTo(TutorialState.Skipped));
            Assert.That(sequence.Current, Is.Null);
            var changes = sequence.Changes;
            sequence.Tick(Active(thrust: true), 5f);
            Assert.That(sequence.Changes, Is.EqualTo(changes));
        }

        [Test]
        public void AStepNeverGoesBackwardsAndTheLastNeverTimesOut()
        {
            var sequence = Started();
            var last = -1;
            for (var index = 0; index < 400; index++)
            {
                sequence.Tick(Active(thrust: index % 3 == 0, steer: index % 2 == 0 ? 0.9f : -0.9f, energy: index % 5 == 0 ? 0.2f : 0.9f, pickups: 1), 1f);
                Assert.That(sequence.Index, Is.GreaterThanOrEqualTo(last));
                last = sequence.Index;
            }
            Assert.That(sequence.IsRunning, Is.True, "still waiting for the finish");
            Assert.That(sequence.Current.Id, Is.EqualTo("finish"));
        }

        [Test]
        public void ADefinitionWithNoStepsIsFinishedAtOnce()
        {
            var sequence = new TutorialSequence(new List<TutorialStep>());
            sequence.Start();
            Assert.That(sequence.State, Is.EqualTo(TutorialState.Finished));
        }

        // ---- the gate ----

        [Test]
        public void Gate_FreshProfile_Runs() =>
            Assert.That(new TutorialGate().ShouldRun("tutorial.basics", false, false), Is.True);

        [Test]
        public void Gate_AnyLevelCompleted_DoesNotRun()
        {
            Assert.That(new TutorialGate().ShouldRun("tutorial.basics", false, true), Is.False, "an upgraded player");
            Assert.That(new TutorialGate().ShouldRun("tutorial.basics", true, false), Is.False, "already done");
            Assert.That(new TutorialGate().ShouldRun("", false, false), Is.False, "a level with no tutorial");
        }

        [Test]
        public void Gate_ReplayRequested_RunsUntilItIsSpent()
        {
            var gate = new TutorialGate();
            gate.RequestReplay("tutorial.basics");
            Assert.That(gate.ShouldRun("tutorial.basics", true, true), Is.True);
            Assert.That(gate.ShouldRun("tutorial.other", true, true), Is.False, "only the one asked for");
            Assert.That(gate.ShouldRun("tutorial.basics", true, true), Is.True, "a retry still shows it");
            gate.ClearReplay();
            Assert.That(gate.ShouldRun("tutorial.basics", true, true), Is.False, "the next normal run does not");
        }

        // ---- the profile ----

        [Test]
        public void TheMilestoneRoundTripsAndNoSchemaIsAdded()
        {
            var profile = new PlayerProfile();
            Assert.That(profile.HasMilestone(Milestones.TutorialBasics), Is.False);
            Assert.That(profile.MarkMilestone(Milestones.TutorialBasics), Is.True);
            var snapshot = profile.Snapshot();
            var again = new PlayerProfile(snapshot);
            Assert.That(again.HasMilestone(Milestones.TutorialBasics), Is.True);
            Assert.That(new ProfileMigrator().CurrentVersion, Is.EqualTo(1), "no format change");
        }

        [Test]
        public void ResettingProgressBringsTheTutorialBack()
        {
            var log = new RecordingLog();
            var serializer = new Game.Systems.Persistence.JsonProfileSerializer();
            var store = new MemorySaveStore();
            var profile = new ProfileRepository(store, serializer, new ProfileMigrator(), new ManualClock(), new AppEvents(log), log);
            profile.Load();
            profile.MarkMilestone(Milestones.TutorialBasics);
            Assert.That(profile.Current.HasMilestone(Milestones.TutorialBasics), Is.True);
            Assert.That(profile.Reset(), Is.True);
            Assert.That(profile.Current.HasMilestone(Milestones.TutorialBasics), Is.False);
        }

        // ---- the data ----

        [Test]
        public void TheShippedTutorialPassesItsChecks()
        {
            var catalogue = UnityEditor.AssetDatabase.LoadAssetAtPath<GameCatalogue>("Assets/_Project/Data/Catalogue/Catalogue.asset");
            Assert.That(catalogue.Tutorials.Count, Is.EqualTo(1));
            var level = catalogue.Levels.Single(one => one.Tutorial != null);
            Assert.That(level.Id, Is.EqualTo("level.greybox.01"), "the first level carries it");
            Assert.That(level.Tutorial.Id, Is.EqualTo("tutorial.basics"));
            Assert.That(level.Tutorial.MilestoneId, Is.EqualTo("milestone.tutorial.basics"));
            Assert.That(level.Tuning.AttemptLimit, Is.Zero, "no one is locked out of learning");
            Assert.That(ContentChecks.All(), Is.Empty);
        }

        [Test]
        public void ABrokenDefinitionFailsEachRule()
        {
            var texts = new TextTable("keys,en\nk,word\n", new NoLog());
            var tutorial = ScriptableObject.CreateInstance<TutorialDefinition>();
            void Steps(params (string Id, TutorialCondition Condition, float Threshold, float Timeout, string Key)[] steps)
            {
                var list = new List<object>();
                var field = typeof(TutorialDefinition).GetField("_steps", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var made = new List<TutorialDefinition.Step>();
                foreach (var one in steps)
                {
                    var step = new TutorialDefinition.Step();
                    void Set(string name, object value) => typeof(TutorialDefinition.Step)
                        .GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(step, value);
                    Set("_id", one.Id); Set("_condition", one.Condition); Set("_threshold", one.Threshold);
                    Set("_timeoutSeconds", one.Timeout); Set("_textKey", one.Key); Set("_control", "none"); Set("_cueId", "");
                    made.Add(step);
                }
                field.SetValue(tutorial, made);
            }
            List<string> Check(int attempts = 0) => TutorialChecks.Definition(tutorial, texts, null, attempts);

            Steps(("a", TutorialCondition.Thrust, 1f, 5f, "k"), ("fin", TutorialCondition.Finish, 0f, 0f, "k"));
            Assert.That(Check(), Is.Empty);
            Assert.That(Check(3), Has.Some.Contain("unlimited attempts"));
            Steps(("a", TutorialCondition.Thrust, 1f, 5f, "k"), ("a", TutorialCondition.Finish, 0f, 0f, "k"));
            Assert.That(Check(), Has.Some.Contain("twice"));
            Steps(("a", TutorialCondition.Thrust, 1f, 5f, "missing"), ("fin", TutorialCondition.Finish, 0f, 0f, "k"));
            Assert.That(Check(), Has.Some.Contain("text table"));
            Steps(("a", TutorialCondition.Thrust, 1f, 0f, "k"), ("fin", TutorialCondition.Finish, 0f, 0f, "k"));
            Assert.That(Check(), Has.Some.Contain("no timeout"));
            Steps(("a", TutorialCondition.Thrust, 1f, 5f, "k"), ("b", TutorialCondition.Thrust, 1f, 5f, "k"));
            Assert.That(Check(), Has.Some.Contain("finish"));
            Steps(("a", TutorialCondition.Thrust, 0f, 5f, "k"), ("fin", TutorialCondition.Finish, 0f, 0f, "k"));
            Assert.That(Check(), Has.Some.Contain("above zero"));
            Steps(("a", TutorialCondition.EnergyDipAndRecover, 0.95f, 5f, "k"), ("fin", TutorialCondition.Finish, 0f, 0f, "k"));
            Assert.That(Check(), Has.Some.Contain("room to recover"));
            Steps();
            Assert.That(Check(), Has.Some.Contain("no steps"));
            Object.DestroyImmediate(tutorial);
        }

        sealed class NoLog : Game.Core.Common.ILog
        {
            public bool IsEnabled(Game.Core.Common.LogCategory category, Game.Core.Common.LogLevel level) => false;
            public void Write(Game.Core.Common.LogCategory category, Game.Core.Common.LogLevel level, string message) { }
        }
    }
}
