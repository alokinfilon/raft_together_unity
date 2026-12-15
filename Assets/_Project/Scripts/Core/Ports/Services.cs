using Game.Core.Common;

namespace Game.Core.Ports
{
    /// <summary>Where the game reports a failure it could not handle. What is sent, and whether
    /// anything is sent, is for the adapter and the player's consent to decide.</summary>
    public interface ICrashReporter
    {
        void Record(string where, string detail);
    }

    /// <summary>What stands in until a real reporter is added, and when consent is denied.</summary>
    public sealed class NullCrashReporter : ICrashReporter
    {
        public void Record(string where, string detail) { }
    }

    /// <summary>Values that may be changed after release without a new build. Every question
    /// carries its answer for when nothing has been set.</summary>
    public interface IRemoteConfig
    {
        int GetInt(string key, int fallback);
        bool GetBool(string key, bool fallback);
    }

    /// <summary>Always the fallback: the game plays the same with no network.</summary>
    public sealed class DefaultRemoteConfig : IRemoteConfig
    {
        public int GetInt(string key, int fallback) => fallback;
        public bool GetBool(string key, bool fallback) => fallback;
    }

    /// <summary>Takes events and keeps none.</summary>
    public sealed class NullAnalytics : IAnalytics
    {
        public void Track(AnalyticsEvent analyticsEvent) { }
    }
}
