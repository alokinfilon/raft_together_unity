using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Boot.Root;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Profile;
using Game.Core.Run;
using Game.Systems.Persistence;
using Game.Systems.Platform;
using NUnit.Framework;

namespace Game.Tests.EditMode
{
    /// <summary>Docs 30, 33 and 34: the analytics door, the crash door, the log, and the rules that
    /// keep a result from being counted twice.</summary>
    public sealed class DiagnosticsTests
    {
        sealed class Recording : IAnalytics
        {
            public readonly List<AnalyticsEvent> Events = new List<AnalyticsEvent>();
            public int Flushes;
            public void Track(in AnalyticsEvent evt) => Events.Add(evt);
            public Task FlushAsync(CancellationToken ct) { Flushes++; return Task.CompletedTask; }
        }

        sealed class Throwing : IAnalytics
        {
            public void Track(in AnalyticsEvent evt) => throw new InvalidOperationException("vendor fault");
            public Task FlushAsync(CancellationToken ct) => throw new InvalidOperationException("vendor fault");
        }

        sealed class Hanging : IAnalytics
        {
            public void Track(in AnalyticsEvent evt) { }
            public Task FlushAsync(CancellationToken ct) => new TaskCompletionSource<bool>().Task;
        }

        sealed class Reporter : ICrashReporter
        {
            public readonly List<string> Got = new List<string>();
            public bool Throws;
            public Task<OpStatus> StartAsync(CancellationToken ct) { Got.Add("start"); return Task.FromResult(OpStatus.Succeeded); }
            public void SetEnabled(bool enabled) => Got.Add("enabled " + enabled);
            public void RecordException(Exception exception, string context) { Fault(); Got.Add("exception " + context); }
            public void Breadcrumb(string message) { Fault(); Got.Add("crumb " + message); }
            public void SetKey(string key, string value) { Fault(); Got.Add("key " + key); }
            void Fault() { if (Throws) throw new InvalidOperationException("vendor fault"); }
        }

        static ConsentService Consent(params ConsentCategory[] allowed)
        {
            var consent = new ConsentService();
            foreach (var one in allowed) consent.SetAllowed(one, true);
            return consent;
        }

        // ---- doc 30: analytics ----

        [Test]
        public void AnAdapterThatThrowsDoesNotReachTheGame()
        {
            var log = new RecordingLog();
            var gated = new ConsentGatedAnalytics(new Throwing(), Consent(ConsentCategory.Analytics), log);
            Assert.DoesNotThrow(() => gated.Track(new AnalyticsEvent(AnalyticsKind.AppReady)));
            Assert.That(log.Lines.Any(line => line.Contains("vendor fault")), "and the fault is logged");
            Assert.DoesNotThrow(() => gated.FlushAsync(CancellationToken.None).Wait(2000));
        }

        [Test]
        public void AFlushThatNeverEndsEndsAtItsDeadline()
        {
            var log = new RecordingLog();
            var gated = new ConsentGatedAnalytics(new Hanging(), Consent(ConsentCategory.Analytics), log, 50);
            Assert.IsTrue(gated.FlushAsync(CancellationToken.None).Wait(3000), "the caller gets its answer");
            Assert.That(log.Lines.Any(line => line.Contains("deadline")));
        }

        [Test]
        public void DeniedConsentFlushesNothingAndGrantingLaterReplaysNothing()
        {
            var consent = new ConsentService();
            var spy = new Recording();
            var gated = new ConsentGatedAnalytics(spy, consent);
            gated.Track(new AnalyticsEvent(AnalyticsKind.RunStarted, "level.a", 1));
            gated.FlushAsync(CancellationToken.None).Wait(1000);
            consent.SetAllowed(ConsentCategory.Analytics, true);
            Assert.AreEqual(0, spy.Events.Count);
            Assert.AreEqual(0, spy.Flushes);
            gated.Track(new AnalyticsEvent(AnalyticsKind.RunStarted, "level.a", 2));
            gated.FlushAsync(CancellationToken.None).Wait(1000);
            Assert.AreEqual(1, spy.Events.Count);
            Assert.AreEqual(2, spy.Events[0].Value, "only what came after the grant");
            Assert.AreEqual(1, spy.Flushes);
        }

        [Test]
        public void TrackingThroughAHangingAdapterReturnsAtOnce()
        {
            var gated = new ConsentGatedAnalytics(new Hanging(), Consent(ConsentCategory.Analytics), new RecordingLog(), 50);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (var count = 0; count < 100; count++) gated.Track(new AnalyticsEvent(AnalyticsKind.RunStarted, "level.a", count));
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(200), "the menu is never waiting on the adapter");
            Assert.IsTrue(gated.FlushAsync(CancellationToken.None).Wait(3000), "and a flush ends at its deadline");
        }

        [Test]
        public void TheEventCarriesOnlyTheApprovedFields()
        {
            var members = typeof(AnalyticsEvent).GetMembers(BindingFlags.Public | BindingFlags.Instance)
                .Where(one => one.MemberType == MemberTypes.Field || one.MemberType == MemberTypes.Property)
                .Select(one => one.Name).OrderBy(one => one).ToArray();
            Assert.That(members, Is.EqualTo(new[] { "ContentId", "DurationMs", "Kind", "Value" }));
            Assert.That(Enum.GetNames(typeof(AnalyticsKind)), Is.EqualTo(new[]
                { "AppReady", "RunStarted", "RunFinished", "CheckpointReached", "LoadFailed", "SaveRecovered", "SettingsChanged" }));
        }

        [Test]
        public void TheAppMapperSendsTheFactsOfTheApplicationAsCodes()
        {
            var events = new AppEvents(new RecordingLog());
            var seen = new Recording();
            using (new AppAnalyticsMapper(events, seen, () => null, () => "level.a", () => 2.5, name => 1))
            {
                events.AppStateChanged.Publish(AppState.Menu);
                events.AppStateChanged.Publish(AppState.Menu);
                events.LoadFailed.Publish(new LoadFailure("level.b", OpStatus.TimedOut));
                events.SettingsChanged.Publish(new SettingChange("settings.audio.mute"));
            }
            Assert.That(seen.Events.Select(one => one.Kind), Is.EqualTo(new[]
                { AnalyticsKind.AppReady, AnalyticsKind.LoadFailed, AnalyticsKind.SettingsChanged }), "ready once");
            Assert.AreEqual(2, seen.Events[0].Value, "2.5 s is in the 2 to 4 second step");
            Assert.AreEqual("level.b", seen.Events[1].ContentId);
            Assert.AreEqual((int)OpStatus.TimedOut, seen.Events[1].Value);
            Assert.AreEqual("settings.audio.mute", seen.Events[2].ContentId);
            Assert.AreEqual(1, seen.Events[2].Value);
        }

        [Test]
        public void SettingsAreSentAsSwitchesAndMovedOrNotNeverExactValues()
        {
            var events = new AppEvents(new RecordingLog());
            var store = new JsonSettingsStore(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "none-" + Guid.NewGuid().ToString("N") + ".json"), events, new RecordingLog());
            store.Open();
            Assert.AreEqual(0, AnalyticsCodes.Setting(store, SettingKeys.AudioMute.Name));
            store.Set(SettingKeys.AudioMute, true);
            store.Set(SettingKeys.ControlsScale, 1.2);
            Assert.AreEqual(1, AnalyticsCodes.Setting(store, SettingKeys.AudioMute.Name));
            Assert.AreEqual(1, AnalyticsCodes.Setting(store, SettingKeys.ControlsScale.Name));
            Assert.AreEqual(0, AnalyticsCodes.Setting(store, SettingKeys.SteerCurve.Name), "left alone");
        }

        [Test]
        public void ASaveThatWasRecoveredIsToldByHowItWasRecovered()
        {
            var seen = new Recording();
            using (var mapper = new AppAnalyticsMapper(new AppEvents(new RecordingLog()), seen, () => null, () => ""))
            {
                mapper.ProfileLoaded(ProfileStatus.Healthy);
                mapper.ProfileLoaded(ProfileStatus.RecoveredFromBackup);
                mapper.ProfileLoaded(ProfileStatus.StartedFresh);
            }
            Assert.AreEqual(2, seen.Events.Count);
            Assert.AreEqual(AnalyticsCodes.SaveFromBackup, seen.Events[0].Value);
            Assert.AreEqual(AnalyticsCodes.SaveStartedFresh, seen.Events[1].Value);
        }

        // ---- doc 34: the log and the crash reporter ----

        [Test]
        public void TheLogKeepsTheLastLinesOldestFirst()
        {
            var sink = new UnityLogSink(LogLevel.Info, 3, (level, line) => { });
            for (var index = 1; index <= 5; index++) sink.Write(LogCategory.Boot, LogLevel.Info, "line " + index);
            Assert.That(sink.Recent(), Is.EqualTo(new[] { "[Boot] line 3", "[Boot] line 4", "[Boot] line 5" }));
            sink.Write(LogCategory.Boot, LogLevel.Verbose, "never kept");
            Assert.AreEqual(3, sink.Recent().Length);
        }

        [Test]
        public void AFaultIsLoggedWithItsTypeAndPassedToTheReporterAsOne()
        {
            var lines = new List<string>();
            var reporter = new Reporter();
            var sink = new UnityLogSink(LogLevel.Info, 10, (level, line) => lines.Add(level + " " + line)) { Reporter = reporter };
            sink.Exception(LogCategory.Save, new InvalidOperationException("boom"), "writing");
            Assert.That(lines.Single(line => line.StartsWith("Error")), Does.Contain("InvalidOperationException").And.Contain("writing"));
            Assert.That(reporter.Got, Does.Contain("exception writing"));
            Assert.That(reporter.Got.Any(one => one.StartsWith("crumb")), "the line is also a breadcrumb");
        }

        [Test]
        public void ADefaultLogStillTakesAnException()
        {
            var log = new RecordingLog();
            ((ILog)log).Exception(LogCategory.Boot, new InvalidOperationException("boom"), "context");
            Assert.That(log.Lines.Single(), Does.Contain("context").And.Contain("boom"));
        }

        [Test]
        public void TheStaticEntryOnlyLogsAndHandsEarlyLinesOver()
        {
            try
            {
                Diagnostics.Assign(null);
                Diagnostics.Write(LogCategory.Boot, LogLevel.Error, "too early");
                Diagnostics.Write(LogCategory.Boot, LogLevel.Info, "chatter is not kept");
                var log = new RecordingLog();
                Diagnostics.Assign(log);
                Assert.That(log.Lines.Single(), Does.Contain("too early"));
                Diagnostics.Write(LogCategory.Boot, LogLevel.Info, "later");
                Assert.AreEqual(2, log.Lines.Count);
            }
            finally { Diagnostics.Assign(null); }

            var exposed = typeof(Diagnostics).GetMembers(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Select(one => one.Name).OrderBy(one => one).ToArray();
            Assert.That(exposed, Is.EqualTo(new[] { "Assign", "Write" }), "it exposes no service and no state");
        }

        [Test]
        public void CrashReportingIsItsOwnConsentAndNothingElseOpensIt()
        {
            var inner = new Reporter();
            var analyticsOnly = new ConsentGatedCrashReporter(inner, Consent(ConsentCategory.Analytics));
            analyticsOnly.Breadcrumb("a");
            analyticsOnly.RecordException(new Exception(), "c");
            Assert.AreEqual(OpStatus.Unavailable, analyticsOnly.StartAsync(CancellationToken.None).Result);
            Assert.IsEmpty(inner.Got, "denied until crash reporting itself is allowed");

            var allowed = new ConsentGatedCrashReporter(inner, Consent(ConsentCategory.CrashReporting));
            allowed.Breadcrumb("a");
            Assert.That(inner.Got, Is.EqualTo(new[] { "crumb a" }));
        }

        [Test]
        public void OnlyTheApprovedKeysReachTheReporterAndItsFaultsStayInside()
        {
            var inner = new Reporter();
            var log = new RecordingLog();
            var gate = new ConsentGatedCrashReporter(inner, Consent(ConsentCategory.CrashReporting), log);
            gate.SetKey(CrashKeys.Build, "1");
            gate.SetKey(CrashKeys.Level, "x");
            gate.SetKey(CrashKeys.AppState, "Menu");
            gate.SetKey(CrashKeys.Tier, "Low");
            gate.SetKey("user_name", "no");
            gate.SetKey("device_id", "no");
            Assert.That(inner.Got, Is.EqualTo(new[] { "key build", "key level", "key app_state", "key tier" }));
            Assert.That(log.Lines.Any(line => line.Contains("refused")));
            inner.Throws = true;
            Assert.DoesNotThrow(() => gate.Breadcrumb("a"));
            Assert.DoesNotThrow(() => gate.RecordException(new Exception(), "c"));
        }

        [Test]
        public void AReportThatFailsWhileTheLogFeedsItDoesNotLoop()
        {
            var inner = new Reporter { Throws = true };
            var sink = new UnityLogSink(LogLevel.Info, 20, (level, line) => { });
            var gate = new ConsentGatedCrashReporter(inner, Consent(ConsentCategory.CrashReporting), sink);
            sink.Reporter = gate;
            Assert.DoesNotThrow(() => sink.Write(LogCategory.Boot, LogLevel.Info, "a line"));
            Assert.That(sink.Recent().Any(line => line.Contains("crash reporter failed")));
            Assert.Less(sink.Recent().Length, 5, "one failure, one warning");
        }

        [Test]
        public void ASwitchedOffReporterSaysNothing()
        {
            var inner = new Reporter();
            var gate = new ConsentGatedCrashReporter(inner, Consent(ConsentCategory.CrashReporting));
            gate.SetEnabled(false);
            gate.Breadcrumb("a");
            Assert.That(inner.Got, Is.EqualTo(new[] { "enabled False" }));
        }

        // ---- docs 32 and 33: a result counts once ----

        static RunResult Result(RunId id, string level = "level.a", bool won = true) => new RunResult
        {
            RunId = id, LevelId = level, Outcome = won ? RunOutcome.Won : RunOutcome.Lost, Seconds = 20, Stars = won ? 2 : 0,
        };

        static ProfileRepository Repository(MemorySaveStore store, RecordingLog log) =>
            new ProfileRepository(store, new JsonProfileSerializer(), new ProfileMigrator(), new ManualClock(), new AppEvents(log), log);

        [Test]
        public void TenThousandRunIdsAreUnique()
        {
            var seen = new HashSet<string>();
            for (var index = 0; index < 10000; index++) seen.Add(new RunId(Guid.NewGuid().ToByteArray()).Text);
            Assert.AreEqual(10000, seen.Count);
            Assert.That(seen.All(text => text.Length == 32), "128 bits as text");
        }

        [Test]
        public void TheSameResultAppliedTwiceChangesTheProfileOnce()
        {
            var log = new RecordingLog();
            var repository = Repository(new MemorySaveStore(), log);
            repository.Load();
            var result = Result(new RunId(Guid.NewGuid().ToByteArray()));
            Assert.IsTrue(repository.ApplyRunResult(result));
            var coins = repository.Current.Coins;
            Assert.Greater(coins, 0, "a win pays");
            Assert.IsFalse(repository.ApplyRunResult(result), "the second is refused");
            Assert.AreEqual(coins, repository.Current.Coins);
        }

        [Test]
        public void AResultAppliedBeforeARestartIsNotCountedAfterIt()
        {
            var store = new MemorySaveStore();
            var log = new RecordingLog();
            var first = Repository(store, log);
            first.Load();
            var result = Result(new RunId(Guid.NewGuid().ToByteArray()));
            first.ApplyRunResult(result);
            Assert.IsTrue(first.Commit(CommitReason.RunEnd));

            var second = Repository(store, log);
            second.Load();
            var coins = second.Current.Coins;
            Assert.IsFalse(second.ApplyRunResult(result), "the id survived the save");
            Assert.AreEqual(coins, second.Current.Coins);
        }

        /// <summary>The rule a later cloud save would follow: best per level, nothing taken away.</summary>
        [Test]
        public void ALaterWorseResultNeverTakesAwayWhatWasEarned()
        {
            var repository = Repository(new MemorySaveStore(), new RecordingLog());
            repository.Load();
            var good = Result(new RunId(Guid.NewGuid().ToByteArray())) ;
            good.Seconds = 10;
            good.Stars = 3;
            repository.ApplyRunResult(good);
            var worse = Result(new RunId(Guid.NewGuid().ToByteArray()), won: true);
            worse.Seconds = 50;
            worse.Stars = 1;
            repository.ApplyRunResult(worse);
            var level = repository.Current.FindLevel("level.a");
            Assert.AreEqual(10000, level.BestTimeMs);
            Assert.AreEqual(3, level.Stars);
            Assert.AreEqual(2, level.Attempts);
        }
    }
}
