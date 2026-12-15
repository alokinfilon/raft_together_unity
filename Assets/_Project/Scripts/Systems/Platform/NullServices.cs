using System;
using System.Threading;
using System.Threading.Tasks;
using Game.Core.Common;
using Game.Core.Ports;

namespace Game.Systems.Platform
{
    /// <summary>Takes events and keeps none. The only analytics adapter until a vendor is approved.</summary>
    public sealed class NullAnalytics : IAnalytics
    {
        public void Track(in AnalyticsEvent evt) { }
        public Task FlushAsync(CancellationToken ct) => Task.CompletedTask;
    }

    /// <summary>What stands in until a real reporter is added.</summary>
    public sealed class NullCrashReporter : ICrashReporter
    {
        public Task<OpStatus> StartAsync(CancellationToken ct) => Task.FromResult(OpStatus.Unavailable);
        public void SetEnabled(bool enabled) { }
        public void RecordException(Exception exception, string context) { }
        public void Breadcrumb(string message) { }
        public void SetKey(string key, string value) { }
    }
}
