using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Core.App;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>How the application starts and how it ends: stages with their own limits, and a scope
    /// that lets go of things in the reverse of the order it took them.</summary>
    public sealed class BootTests
    {
        sealed class Probe : IDisposable
        {
            readonly List<string> _order;
            readonly string _name;
            readonly bool _throws;
            public Probe(List<string> order, string name, bool throws = false) { _order = order; _name = name; _throws = throws; }
            public void Dispose()
            {
                _order.Add(_name);
                if (_throws) throw new InvalidOperationException("on purpose");
            }
        }

        RecordingLog _log;
        List<string> _ran;

        [SetUp]
        public void SetUp()
        {
            _log = new RecordingLog();
            _ran = new List<string>();
        }

        /// <summary>On a pool thread, so the editor's own thread is not what the stages wait for.</summary>
        static BootReport Wait(BootSequence sequence, CancellationToken token) =>
            Task.Run(() => sequence.RunAsync(token)).GetAwaiter().GetResult();

        BootReport Run(CancellationToken token, params IBootStage[] stages) =>
            Wait(new BootSequence(stages, _log), token);

        BootReport Run(params IBootStage[] stages) => Run(CancellationToken.None, stages);

        DelegateStage Ok(string name, bool required = false) =>
            new DelegateStage(name, required, () => _ran.Add(name), () => _ran.Add(name + " fallback"), 2f);

        DelegateStage Hangs(string name, bool required = false) =>
            new DelegateStage(name, required, token => new TaskCompletionSource<bool>().Task,
                () => _ran.Add(name + " fallback"), 0.05f);

        DelegateStage Throws(string name, bool required = false) =>
            new DelegateStage(name, required, () => throw new InvalidOperationException("on purpose"),
                () => _ran.Add(name + " fallback"), 2f);

        // ---- the scope ----

        [Test]
        public void AScopeLetsGoInTheReverseOfTheOrderItTookAndCancelsFirst()
        {
            var scope = new AppScope(_log);
            scope.Add(new Probe(_ran, "first"));
            scope.Add(new Probe(_ran, "second"));
            scope.Add(() => _ran.Add("action"));
            var token = scope.Token;
            Assert.That(token.IsCancellationRequested, Is.False);
            scope.Dispose();
            Assert.That(token.IsCancellationRequested, Is.True);
            Assert.That(_ran, Is.EqualTo(new[] { "action", "second", "first" }));
            scope.Dispose();
            Assert.That(_ran.Count, Is.EqualTo(3), "once");
        }

        [Test]
        public void AThingThatThrowsOnTheWayOutDoesNotKeepTheRestIn()
        {
            var scope = new AppScope(_log);
            scope.Add(new Probe(_ran, "kept"));
            scope.Add(new Probe(_ran, "bad", true));
            scope.Dispose();
            Assert.That(_ran, Is.EqualTo(new[] { "bad", "kept" }));
            Assert.That(_log.Lines.Any(line => line.Contains("on purpose")), Is.True, "and it is logged");
        }

        [Test]
        public void AThingAddedAfterTheScopeEndedIsLetGoOfAtOnce()
        {
            var scope = new AppScope(_log);
            scope.Dispose();
            scope.Add(new Probe(_ran, "late"));
            Assert.That(_ran, Is.EqualTo(new[] { "late" }));
        }

        [Test]
        public void CancellingTellsWorkToStopWithoutLettingGoOfAnything()
        {
            var scope = new AppScope(_log);
            scope.Add(new Probe(_ran, "held"));
            scope.Cancel();
            Assert.That(scope.IsCancelled, Is.True);
            Assert.That(_ran, Is.Empty);
            scope.Dispose();
            Assert.That(_ran, Is.EqualTo(new[] { "held" }));
        }

        // ---- the stages ----

        [Test]
        public void StagesRunInOrderAndEachDurationIsLogged()
        {
            var report = Run(Ok("one"), Ok("two", true), Ok("three"));
            Assert.That(report.Succeeded, Is.True);
            Assert.That(_ran, Is.EqualTo(new[] { "one", "two", "three" }));
            Assert.That(report.Stages.Select(stage => stage.Outcome), Is.All.EqualTo(StageOutcome.Done));
            foreach (var name in new[] { "one", "two", "three" })
                Assert.That(_log.Lines.Any(line => line.StartsWith("Stage " + name) && line.Contains(" ms")), Is.True, name);
        }

        [Test]
        public void AnOptionalStageThatHangsIsReplacedByItsFallbackAndTheStartGoesOn()
        {
            var report = Run(Ok("before"), Hangs("slow"), Ok("after", true));
            Assert.That(report.Succeeded, Is.True);
            Assert.That(_ran, Is.EqualTo(new[] { "before", "slow fallback", "after" }));
            Assert.That(report.Stages[1].Outcome, Is.EqualTo(StageOutcome.TimedOut));
        }

        [Test]
        public void AnOptionalStageThatThrowsIsReplacedByItsFallbackAndTheStartGoesOn()
        {
            var report = Run(Throws("bad"), Ok("after", true));
            Assert.That(report.Succeeded, Is.True);
            Assert.That(_ran, Is.EqualTo(new[] { "bad fallback", "after" }));
            Assert.That(report.Stages[0].Outcome, Is.EqualTo(StageOutcome.Failed));
        }

        [Test]
        public void AFallbackThatThrowsDoesNotStopTheStart()
        {
            var stage = new DelegateStage("bad", false, () => throw new InvalidOperationException("one"),
                () => throw new InvalidOperationException("two"), 2f);
            var report = Run(stage, Ok("after"));
            Assert.That(report.Succeeded, Is.True);
            Assert.That(_ran, Is.EqualTo(new[] { "after" }));
        }

        [Test]
        public void ARequiredStageThatFailsEndsTheStartAndNamesItself()
        {
            var report = Run(Ok("before"), Throws("must", true), Ok("after"));
            Assert.That(report.Succeeded, Is.False);
            Assert.That(report.FailedStage, Is.EqualTo("must"));
            Assert.That(_ran, Is.EqualTo(new[] { "before" }), "no fallback for a required one, nothing after it");
            Assert.That(report.Stages[2].Outcome, Is.EqualTo(StageOutcome.NotReached));
        }

        [Test]
        public void ARequiredStageThatHangsEndsTheStart()
        {
            var report = Run(Hangs("must", true), Ok("after"));
            Assert.That(report.Succeeded, Is.False);
            Assert.That(report.FailedStage, Is.EqualTo("must"));
            Assert.That(report.Stages[0].Outcome, Is.EqualTo(StageOutcome.TimedOut));
        }

        [Test]
        public void AStartCanBeTriedAgainAfterARequiredStageFailed()
        {
            var attempts = 0;
            var flaky = new DelegateStage("flaky", true, () =>
            {
                if (++attempts == 1) throw new InvalidOperationException("not yet");
            }, null, 2f);
            var sequence = new BootSequence(new IBootStage[] { flaky, Ok("after") }, _log);
            Assert.That(Wait(sequence, CancellationToken.None).Succeeded, Is.False);
            Assert.That(Wait(sequence, CancellationToken.None).Succeeded, Is.True);
            Assert.That(_ran, Is.EqualTo(new[] { "after" }));
        }

        [Test]
        public void ACancelledStartStopsWithoutFallbacks()
        {
            using (var source = new CancellationTokenSource())
            {
                var report = Run(source.Token,
                    new DelegateStage("stop", false, () => source.Cancel(), () => _ran.Add("stop fallback"), 2f),
                    Ok("after"));
                Assert.That(report.WasCancelled, Is.True);
                Assert.That(report.Succeeded, Is.False);
                Assert.That(_ran, Is.Empty);
                Assert.That(report.Stages.Last().Outcome, Is.EqualTo(StageOutcome.NotReached));
            }
        }
    }
}
