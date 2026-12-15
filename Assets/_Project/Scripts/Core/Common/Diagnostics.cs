namespace Game.Core.Common
{
    /// <summary>The one static of the game: a way to log before the application root has composed
    /// anything. It only logs. It exposes no service and no state; the sink is assigned by the
    /// application root and nowhere else. Lines written before that are kept as one short text and
    /// handed over on assignment.</summary>
    public static class Diagnostics
    {
        const int EarlyLimit = 2000;
        static ILog _sink;
        static string _early = "";

        public static void Assign(ILog sink)
        {
            _sink = sink;
            if (sink != null && _early.Length > 0)
            {
                sink.Write(LogCategory.Boot, LogLevel.Warning, "before composition: " + _early.TrimEnd());
                _early = "";
            }
        }

        public static void Write(LogCategory category, LogLevel level, string message)
        {
            if (_sink != null) _sink.Write(category, level, message);
            else if (level >= LogLevel.Warning && _early.Length < EarlyLimit) _early += message + "\n";
        }
    }
}
