using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Game.Core.Common;

namespace Game.Core.App
{
    /// <summary>One step of starting the application.</summary>
    public interface IBootStage
    {
        string Name { get; }
        /// <summary>A required stage that does not finish stops the start; an optional one is
        /// replaced by its fallback and the start goes on.</summary>
        bool Required { get; }
        /// <summary>How long it may take, in real seconds.</summary>
        float DeadlineSeconds { get; }
        Task RunAsync(CancellationToken token);
        /// <summary>What stands in for an optional stage that failed or ran out of time.</summary>
        void Fallback();
    }

    public enum StageOutcome { Done, Failed, TimedOut, Cancelled, NotReached }

    public readonly struct StageReport
    {
        public readonly string Name;
        public readonly bool Required;
        public readonly StageOutcome Outcome;
        public readonly long Milliseconds;

        public StageReport(string name, bool required, StageOutcome outcome, long milliseconds)
        {
            Name = name;
            Required = required;
            Outcome = outcome;
            Milliseconds = milliseconds;
        }
    }

    public sealed class BootReport
    {
        public readonly List<StageReport> Stages = new List<StageReport>();
        /// <summary>False when a required stage did not finish, or the start was cancelled.</summary>
        public bool Succeeded { get; internal set; } = true;
        /// <summary>The required stage that stopped the start; empty if none did.</summary>
        public string FailedStage { get; internal set; } = "";
        public bool WasCancelled { get; internal set; }
    }

    /// <summary>A stage written as functions.</summary>
    public sealed class DelegateStage : IBootStage
    {
        public const float OptionalSeconds = 3f;
        public const float RequiredSeconds = 15f;

        readonly Func<CancellationToken, Task> _run;
        readonly Action _fallback;

        public DelegateStage(string name, bool required, Func<CancellationToken, Task> run, Action fallback = null,
            float deadlineSeconds = 0f)
        {
            Name = name;
            Required = required;
            DeadlineSeconds = deadlineSeconds > 0f ? deadlineSeconds : required ? RequiredSeconds : OptionalSeconds;
            _run = run;
            _fallback = fallback;
        }

        public DelegateStage(string name, bool required, Action run, Action fallback = null, float deadlineSeconds = 0f)
            : this(name, required, token => { run(); return Task.CompletedTask; }, fallback, deadlineSeconds) { }

        public string Name { get; }
        public bool Required { get; }
        public float DeadlineSeconds { get; }
        public Task RunAsync(CancellationToken token) => _run(token);
        public void Fallback() => _fallback?.Invoke();
    }

    /// <summary>Runs the stages in order, each against its own deadline. What an optional stage
    /// does wrong is contained; what a required stage does wrong ends the start. Every stage's
    /// duration is logged.</summary>
    public sealed class BootSequence
    {
        readonly IReadOnlyList<IBootStage> _stages;
        readonly ILog _log;

        public BootSequence(IReadOnlyList<IBootStage> stages, ILog log)
        {
            _stages = stages;
            _log = log;
        }

        public async Task<BootReport> RunAsync(CancellationToken token)
        {
            var report = new BootReport();
            for (var at = 0; at < _stages.Count; at++)
            {
                var stage = _stages[at];
                if (token.IsCancellationRequested)
                {
                    report.Succeeded = false;
                    report.WasCancelled = true;
                    Skip(report, at);
                    break;
                }
                var clock = Stopwatch.StartNew();
                var outcome = await Attempt(stage, token);
                report.Stages.Add(new StageReport(stage.Name, stage.Required, outcome, clock.ElapsedMilliseconds));
                Write(stage, outcome, clock.ElapsedMilliseconds);
                if (outcome == StageOutcome.Done) continue;
                if (outcome == StageOutcome.Cancelled)
                {
                    report.Succeeded = false;
                    report.WasCancelled = true;
                    Skip(report, at + 1);
                    break;
                }
                if (stage.Required)
                {
                    report.Succeeded = false;
                    report.FailedStage = stage.Name;
                    Skip(report, at + 1);
                    break;
                }
                try { stage.Fallback(); }
                catch (Exception error) { _log?.Failure(LogCategory.Boot, stage.Name, "fallback: " + error); }
            }
            return report;
        }

        void Skip(BootReport report, int from)
        {
            for (var at = from; at < _stages.Count; at++)
                report.Stages.Add(new StageReport(_stages[at].Name, _stages[at].Required, StageOutcome.NotReached, 0));
        }

        async Task<StageOutcome> Attempt(IBootStage stage, CancellationToken token)
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                Task work;
                try { work = stage.RunAsync(timeout.Token); }
                catch (Exception error)
                {
                    _log?.Failure(LogCategory.Boot, stage.Name, error.ToString());
                    return StageOutcome.Failed;
                }
                var limit = Task.Delay(TimeSpan.FromSeconds(stage.DeadlineSeconds), timeout.Token);
                var first = await Task.WhenAny(work, limit);
                if (first == work)
                {
                    // the limit has no more to count
                    timeout.Cancel();
                    if (work.IsCanceled) return token.IsCancellationRequested ? StageOutcome.Cancelled : StageOutcome.Failed;
                    if (work.IsFaulted)
                    {
                        _log?.Failure(LogCategory.Boot, stage.Name, work.Exception?.GetBaseException().ToString() ?? "failed");
                        return StageOutcome.Failed;
                    }
                    return StageOutcome.Done;
                }
                // either the app is going away, or the stage had its time: tell it to stop
                timeout.Cancel();
                // whatever it does later must not go unobserved
                work.ContinueWith(late => { var ignored = late.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
                return token.IsCancellationRequested ? StageOutcome.Cancelled : StageOutcome.TimedOut;
            }
        }

        void Write(IBootStage stage, StageOutcome outcome, long milliseconds)
        {
            if (_log == null) return;
            var kind = stage.Required ? "required" : "optional";
            var level = outcome == StageOutcome.Done ? LogLevel.Info : stage.Required ? LogLevel.Error : LogLevel.Warning;
            _log.Write(LogCategory.Boot, level, $"Stage {stage.Name} ({kind}): {outcome} in {milliseconds} ms");
        }
    }
}
