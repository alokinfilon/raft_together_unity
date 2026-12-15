using System;
using Game.Core.Common;
using UnityEngine;

namespace Game.Boot.Root
{
    /// <summary>The only receiver of the engine's lifecycle notices. Duplicates and either order are
    /// reduced to one state. The handler is called first, then the fact is published.</summary>
    public sealed class LifecycleRelay : MonoBehaviour
    {
        public LifecycleState State { get; private set; } = LifecycleState.Foreground;
        public Action<LifecycleState> Handler;
        public AppEvents Events;

        bool _paused, _focused = true;

        void OnEnable() => Application.lowMemory += MemoryWarning;
        void OnDisable() => Application.lowMemory -= MemoryWarning;

        /// <summary>The engine calls this; so may a development tool, so the signal still has one publisher.</summary>
        public void MemoryWarning() => Events?.LowMemory.Publish(MemoryPressure.Low);

        /// <summary>Resuming implies focus, so a missing focus notice cannot leave the game stuck.</summary>
        void OnApplicationPause(bool paused)
        {
            _paused = paused;
            if (!paused) _focused = true;
            Refresh();
        }

        void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            Refresh();
        }

        void Refresh()
        {
            var next = _paused ? LifecycleState.Background
                : !_focused ? LifecycleState.Interrupted : LifecycleState.Foreground;
            if (next == State || Events == null) return;
            State = next;
            Handler?.Invoke(next);
            Events.LifecycleChanged.Publish(next);
        }
    }
}
