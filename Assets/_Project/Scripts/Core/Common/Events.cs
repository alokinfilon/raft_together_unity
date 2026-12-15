using System;
using System.Collections.Generic;

namespace Game.Core.Common
{
    public enum LogLevel { Verbose, Info, Warning, Error }
    public enum LogCategory { Boot, Flow, Run, Physics, Save, Input, UI, Audio, Content, Consent, Perf, Events }

    /// <summary>Logging port. Never pass personal data, device identifiers or typed text.</summary>
    public interface ILog
    {
        bool IsEnabled(LogCategory category, LogLevel level);
        void Write(LogCategory category, LogLevel level, string message);

        /// <summary>A fault with its type and stack. A sink that can forward it as a non-fatal
        /// overrides this; the default writes it as an error line.</summary>
        void Exception(LogCategory category, System.Exception exception, string context) =>
            Write(category, LogLevel.Error, context + ": " + exception);
    }

    public static class LogExtensions
    {
        public static void Failure(this ILog log, LogCategory category, string context, string detail) =>
            log.Write(category, LogLevel.Error, context + ": " + detail);
    }

    /// <summary>Told of every publication, in development builds only. Unset in a release build,
    /// where the cost of the hook is one null check.</summary>
    public interface IEventObserver
    {
        void Published(string signal, string payload, int subscribers);
    }

    /// <summary>A fact that zero or more listeners react to. Dispatch is synchronous.</summary>
    public sealed class EventSignal<T> : IDisposable
    {
        public const int MaxDepth = 8;

        sealed class Subscription : IDisposable
        {
            public Action<T> Handler;
            readonly EventSignal<T> _owner;

            public Subscription(EventSignal<T> owner, Action<T> handler) { _owner = owner; Handler = handler; }

            public void Dispose()
            {
                if (Handler == null) return;
                Handler = null;
                _owner.Released();
            }
        }

        readonly string _name;
        readonly ILog _log;
        readonly List<Subscription> _subscriptions = new List<Subscription>();
        int _depth;
        bool _disposed;
        bool _needsCompact;

        public EventSignal(string name = "", ILog log = null) { _name = name; _log = log; }

        public string Name => _name;
        public IEventObserver Observer { get; set; }

        public IDisposable Subscribe(Action<T> handler)
        {
            var subscription = new Subscription(this, handler);
            if (_disposed) subscription.Dispose();
            else _subscriptions.Add(subscription);
            return subscription;
        }

        public void Publish(T value)
        {
            if (_disposed) return;
            if (Observer != null) Observer.Published(_name, value?.ToString() ?? "", SubscriberCount);
            if (_depth >= MaxDepth)
            {
                _log?.Write(LogCategory.Flow, LogLevel.Error, $"Signal '{_name}' stopped at depth {MaxDepth}");
                return;
            }
            _depth++;
            // handlers added during this publish wait for the next one
            var count = _subscriptions.Count;
            for (var index = 0; index < count && index < _subscriptions.Count; index++)
            {
                var handler = _subscriptions[index].Handler;
                if (handler == null) continue;
                // a failing handler does not stop the others
                try { handler(value); }
                catch (Exception error)
                {
                    var owner = handler.Method.DeclaringType != null ? handler.Method.DeclaringType.Name : "?";
                    _log?.Failure(LogCategory.Events, _name, owner + "." + handler.Method.Name + ": " + error);
                }
            }
            _depth--;
            if (_depth == 0 && _needsCompact) Compact();
        }

        public int SubscriberCount
        {
            get
            {
                var count = 0;
                foreach (var one in _subscriptions) if (one.Handler != null) count++;
                return count;
            }
        }

        public void Dispose()
        {
            _disposed = true;
            _subscriptions.Clear();
        }

        void Released()
        {
            _needsCompact = true;
            if (_depth == 0) Compact();
        }

        void Compact()
        {
            _needsCompact = false;
            _subscriptions.RemoveAll(one => one.Handler == null);
        }
    }

    /// <summary>Owned by a scope or screen. Releases everything it holds, newest first. Once
    /// disposed it stays disposed: make a new one to start again.</summary>
    public sealed class SubscriptionBag : IDisposable
    {
        readonly List<IDisposable> _items = new List<IDisposable>();
        bool _disposed;

        public void Add(IDisposable item)
        {
            if (_disposed) item.Dispose();
            else _items.Add(item);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            for (var index = _items.Count - 1; index >= 0; index--) _items[index].Dispose();
            _items.Clear();
        }
    }
}
