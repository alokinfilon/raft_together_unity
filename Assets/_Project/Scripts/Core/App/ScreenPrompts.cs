using System;
using System.Collections.Generic;

namespace Game.Core.App
{
    /// <summary>Messages and yes-or-no questions, one at a time; a second waits its turn.</summary>
    public sealed class ScreenPrompts
    {
        sealed class Request
        {
            public ScreenId Screen;
            public string Key;
            public Action OnYes;
        }

        readonly ScreenRouter _router;
        readonly Queue<Request> _waiting = new Queue<Request>();
        Request _current;

        public ScreenPrompts(ScreenRouter router) => _router = router;

        public bool IsAsking => _current != null;

        /// <summary>The text key on screen, or empty.</summary>
        public string Showing => _current != null ? _current.Key : "";

        /// <summary>onClosed is called when the player has seen it.</summary>
        public void Notice(string key, Action onClosed = null) => Ask(ScreenId.Notice, key, onClosed);

        public void Confirm(string key, Action onYes) => Ask(ScreenId.Confirm, key, onYes);

        public void Answer(bool yes)
        {
            if (_current == null) return;
            var done = _current;
            _current = null;
            _router.Remove(done.Screen);
            if (yes) done.OnYes?.Invoke();
            Next();
        }

        void Ask(ScreenId screen, string key, Action onYes)
        {
            if (Showing == key) return;
            foreach (var request in _waiting)
                if (request.Key == key) return;
            _waiting.Enqueue(new Request { Screen = screen, Key = key, OnYes = onYes });
            Next();
        }

        void Next()
        {
            while (_current == null && _waiting.Count > 0)
            {
                _current = _waiting.Dequeue();
                if (!_router.Push(_current.Screen)) _current = null;
            }
        }
    }
}
