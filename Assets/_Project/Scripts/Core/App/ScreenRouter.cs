using System;
using System.Collections.Generic;
using Game.Core.Common;

namespace Game.Core.App
{
    public enum ScreenId { Home, LevelSelect, Settings, Privacy, Confirm, Notice, Pause, Result, Shop }

    /// <summary>A screen pushed above a popup goes on the popup layer.</summary>
    public enum ScreenLayer { Screens, Popups }

    /// <summary>What the system back gesture does on a screen.</summary>
    public enum BackBehaviour { Pop, Ignore, ConfirmQuit, Custom }

    public interface IScreen
    {
        ScreenLayer Layer { get; }
        BackBehaviour Back { get; }
        /// <summary>Render, then listen. False when the screen cannot be shown.</summary>
        bool Enter();
        /// <summary>The screen leaves the stack.</summary>
        void Exit();
        /// <summary>Used when the behaviour is Custom.</summary>
        void HandleBack();
        void Place(ScreenLayer layer);
        void BringToFront();
        void SetVisible(bool visible);
    }

    /// <summary>The one stack of screens, and the only thing that shows or hides them. A screen is
    /// made when first wanted and kept.</summary>
    public sealed class ScreenRouter : IDisposable
    {
        sealed class Entry
        {
            public ScreenId Id;
            public IScreen Screen;
        }

        /// <summary>Called when back is pressed on a screen that asks before quitting.</summary>
        public Action ConfirmQuit;
        /// <summary>Told true while a popup is on top, and false when it goes.</summary>
        public EventSignal<bool> ModalChanged { get; }
        /// <summary>Told after a screen comes or goes, with the one now on top.</summary>
        public EventSignal<ScreenId?> ScreenChanged { get; }

        readonly ILog _log;
        readonly Dictionary<ScreenId, Func<IScreen>> _factories = new Dictionary<ScreenId, Func<IScreen>>();
        readonly Dictionary<ScreenId, IScreen> _made = new Dictionary<ScreenId, IScreen>();
        readonly List<Entry> _stack = new List<Entry>();
        bool _modal;

        public ScreenRouter(ILog log)
        {
            _log = log;
            ModalChanged = new EventSignal<bool>("modal_changed", log);
            ScreenChanged = new EventSignal<ScreenId?>("screen_changed", log);
        }

        readonly HashSet<ScreenId> _rebuildable = new HashSet<ScreenId>();

        /// <summary>rebuildable: the screen holds nothing no one else holds, so it may be thrown away
        /// when memory is short and made again when wanted.</summary>
        public void Register(ScreenId id, Func<IScreen> factory, bool rebuildable = false)
        {
            _factories[id] = factory;
            if (rebuildable) _rebuildable.Add(id);
        }

        /// <summary>Destroys the rebuildable screens that are not on the stack. Returns how many.</summary>
        public int TrimHidden()
        {
            var gone = new List<ScreenId>();
            foreach (var pair in _made)
                if (_rebuildable.Contains(pair.Key) && !Holds(pair.Key)) gone.Add(pair.Key);
            foreach (var id in gone)
            {
                (_made[id] as IDisposable)?.Dispose();
                _made.Remove(id);
            }
            return gone.Count;
        }

        public ScreenId? Top => _stack.Count == 0 ? (ScreenId?)null : _stack[_stack.Count - 1].Id;

        public bool Holds(ScreenId id) => Index(id) >= 0;

        /// <summary>Whether a screen can be made for this id.</summary>
        public bool IsRegistered(ScreenId id) => _factories.ContainsKey(id);

        /// <summary>Null until the screen has been made.</summary>
        public IScreen ScreenOf(ScreenId id) => _made.TryGetValue(id, out var screen) ? screen : null;

        public bool Push(ScreenId id) => Insert(id, _stack.Count);

        /// <summary>Puts a screen under everything, so popups already up stay in front.</summary>
        public bool PushUnder(ScreenId id) => Insert(id, 0);

        public void Remove(ScreenId id)
        {
            var index = Index(id);
            if (index < 0) return;
            var entry = _stack[index];
            _stack.RemoveAt(index);
            entry.Screen.Exit();
            entry.Screen.SetVisible(false);
            Settle();
        }

        /// <summary>False when there is no screen to handle it.</summary>
        public bool Back()
        {
            if (_stack.Count == 0) return false;
            var entry = _stack[_stack.Count - 1];
            switch (entry.Screen.Back)
            {
                case BackBehaviour.Pop: Remove(entry.Id); break;
                case BackBehaviour.ConfirmQuit: ConfirmQuit?.Invoke(); break;
                case BackBehaviour.Custom: entry.Screen.HandleBack(); break;
            }
            return true;
        }

        public void Dispose()
        {
            while (_stack.Count > 0) Remove(_stack[_stack.Count - 1].Id);
            ModalChanged.Dispose();
            ScreenChanged.Dispose();
        }

        int Index(ScreenId id) => _stack.FindIndex(entry => entry.Id == id);

        bool Insert(ScreenId id, int at)
        {
            if (Holds(id)) return false; // one of each, so a double tap opens one
            if (!_made.TryGetValue(id, out var screen) && _factories.TryGetValue(id, out var factory))
                _made[id] = screen = factory();
            if (screen == null)
            {
                _log.Failure(LogCategory.UI, id.ToString(), "no screen for it");
                return false;
            }
            var layer = screen.Layer;
            for (var index = 0; index < at; index++)
                if (_stack[index].Screen.Layer == ScreenLayer.Popups) layer = ScreenLayer.Popups;
            screen.Place(layer);
            _stack.Insert(at, new Entry { Id = id, Screen = screen });
            // drawn in the order of the stack, also when a screen went in underneath
            foreach (var entry in _stack) entry.Screen.BringToFront();
            screen.SetVisible(true);
            if (!screen.Enter())
            {
                _log.Failure(LogCategory.UI, id.ToString(), "could not be shown");
                Remove(id);
                return false;
            }
            Settle();
            return true;
        }

        /// <summary>Visible: the top screen, and under popups everything down to the first full screen.</summary>
        void Settle()
        {
            var showing = true;
            for (var index = _stack.Count - 1; index >= 0; index--)
            {
                var screen = _stack[index].Screen;
                screen.SetVisible(showing);
                showing = showing && screen.Layer == ScreenLayer.Popups;
            }
            var modal = _stack.Count > 0 && _stack[_stack.Count - 1].Screen.Layer == ScreenLayer.Popups;
            if (modal != _modal)
            {
                _modal = modal;
                ModalChanged.Publish(modal);
            }
            ScreenChanged.Publish(Top);
        }
    }
}
