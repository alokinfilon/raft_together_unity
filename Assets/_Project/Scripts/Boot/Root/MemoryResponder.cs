using System;
using Game.Core.Common;

namespace Game.Boot.Root
{
    /// <summary>What the game does when the system says memory is short. Only cheap, safe things, and
    /// nothing that unloads while a run is being played: that would stall it. Safety against being
    /// killed comes from the save policy, not from this.</summary>
    public sealed class MemoryResponder : IDisposable
    {
        readonly Func<AppState> _state;
        readonly Func<string> _level;
        readonly Func<int> _trimScreens;
        readonly Action _lightenEffects;
        readonly Action _unloadUnused;
        readonly ILog _log;
        readonly IDisposable _subscription;

        public MemoryResponder(AppEvents events, Func<AppState> state, Func<string> level, Func<int> trimScreens,
            Action lightenEffects, Action unloadUnused, ILog log)
        {
            _state = state;
            _level = level;
            _trimScreens = trimScreens;
            _lightenEffects = lightenEffects;
            _unloadUnused = unloadUnused;
            _log = log;
            _subscription = events.LowMemory.Subscribe(Respond);
        }

        void Respond(MemoryPressure pressure)
        {
            var state = _state();
            var trimmed = _trimScreens();
            _lightenEffects();
            // never during a run: unloading stalls a frame
            var unloaded = state == AppState.Menu || state == AppState.LoadingLevel;
            if (unloaded) _unloadUnused();
            _log.Write(LogCategory.Perf, LogLevel.Warning,
                $"low memory ({pressure}) in {state}, level '{_level()}': {trimmed} screens dropped, effects thinned, unload {(unloaded ? "done" : "skipped")}");
        }

        public void Dispose() => _subscription.Dispose();
    }
}
