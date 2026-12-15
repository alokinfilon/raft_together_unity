using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Game.Core.App;
using Game.Core.Common;
using Game.Core.Ports;

namespace Game.DevTools
{
    public enum LoadFault { None, Fail, TimedOut, Hang }

    /// <summary>The faults that can be switched on while the game runs. Each is a decorator in front
    /// of a real port; with every switch off they pass everything straight through.</summary>
    public sealed class DevFaults
    {
        public LoadFault Load;
        public bool AnalyticsThrows, AnalyticsHangs, CrashThrows;

        public void Clear()
        {
            Load = LoadFault.None;
            AnalyticsThrows = AnalyticsHangs = CrashThrows = false;
        }

        public string Describe() =>
            $"load {Load}, analytics throws {AnalyticsThrows}, analytics hangs {AnalyticsHangs}, crash reporter throws {CrashThrows}";
    }

    /// <summary>A level that fails, runs out of time, or never answers. The real host is not asked.</summary>
    public sealed class FaultingRunHost : IRunHost
    {
        readonly IRunHost _inner;
        readonly DevFaults _faults;
        Action<OpStatus> _hanging;

        public FaultingRunHost(IRunHost inner, DevFaults faults) { _inner = inner; _faults = faults; }

        public void Load(string levelId, Action<OpStatus> done)
        {
            switch (_faults.Load)
            {
                case LoadFault.Fail: done(OpStatus.Failed); return;
                case LoadFault.TimedOut: done(OpStatus.TimedOut); return;
                case LoadFault.Hang: _hanging = done; return;
                default: _inner.Load(levelId, done); return;
            }
        }

        public void Reload(Action<OpStatus> done) => _inner.Reload(done);

        public void CancelLoad()
        {
            if (_hanging == null) { _inner.CancelLoad(); return; }
            var done = _hanging;
            _hanging = null;
            done(OpStatus.Cancelled);
        }

        public void Begin() => _inner.Begin();
        public void Leave() => _inner.Leave();
        public void Unload(Action done) => _inner.Unload(done);
    }

    public sealed class FaultingAnalytics : IAnalytics
    {
        readonly IAnalytics _inner;
        readonly DevFaults _faults;
        public FaultingAnalytics(IAnalytics inner, DevFaults faults) { _inner = inner; _faults = faults; }

        public void Track(in AnalyticsEvent evt)
        {
            if (_faults.AnalyticsThrows) throw new InvalidOperationException("dev fault: analytics adapter");
            _inner.Track(evt);
        }

        public Task FlushAsync(CancellationToken ct)
        {
            if (_faults.AnalyticsThrows) throw new InvalidOperationException("dev fault: analytics adapter");
            return _faults.AnalyticsHangs ? Task.Delay(Timeout.Infinite, ct) : _inner.FlushAsync(ct);
        }
    }

    public sealed class FaultingCrashReporter : ICrashReporter
    {
        readonly ICrashReporter _inner;
        readonly DevFaults _faults;
        public FaultingCrashReporter(ICrashReporter inner, DevFaults faults) { _inner = inner; _faults = faults; }

        void Maybe() { if (_faults.CrashThrows) throw new InvalidOperationException("dev fault: crash adapter"); }
        public Task<OpStatus> StartAsync(CancellationToken ct) { Maybe(); return _inner.StartAsync(ct); }
        public void SetEnabled(bool enabled) { Maybe(); _inner.SetEnabled(enabled); }
        public void RecordException(Exception exception, string context) { Maybe(); _inner.RecordException(exception, context); }
        public void Breadcrumb(string message) { Maybe(); _inner.Breadcrumb(message); }
        public void SetKey(string key, string value) { Maybe(); _inner.SetKey(key, value); }
    }

    /// <summary>A boot stage that never answers, for one start: the name of the stage is kept in a file.</summary>
    public static class StageHang
    {
        public const string Preference = "dev_stage_hang.txt";

        public static void Ask(string folder, string stage) => File.WriteAllText(Path.Combine(folder, Preference), stage);

        public static string Take(string folder)
        {
            var path = Path.Combine(folder, Preference);
            if (!File.Exists(path)) return "";
            var stage = File.ReadAllText(path).Trim();
            File.Delete(path);
            return stage;
        }
    }
}
