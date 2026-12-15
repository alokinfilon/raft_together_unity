using System;
using System.Collections.Generic;
using System.Threading;
using Game.Core.Common;

namespace Game.Core.App
{
    /// <summary>Everything that lives as long as the application: one cancellation token for
    /// work in flight, and the things to let go of, in the reverse of the order they were added.
    /// A run has its own, shorter scope.</summary>
    public sealed class AppScope : IDisposable
    {
        readonly CancellationTokenSource _source = new CancellationTokenSource();
        readonly List<IDisposable> _owned = new List<IDisposable>();
        readonly ILog _log;
        bool _disposed;

        public AppScope(ILog log) { _log = log; }

        /// <summary>Cancelled when the application is going away.</summary>
        public CancellationToken Token => _source.Token;
        public bool IsCancelled => _source.IsCancellationRequested;
        public int Count => _owned.Count;

        /// <summary>Handed back so a call can read as <c>x = scope.Add(new X())</c>. Added after the
        /// scope is gone, it is let go of at once.</summary>
        public T Add<T>(T owned) where T : IDisposable
        {
            if (owned == null) return owned;
            if (_disposed) Release(owned);
            else _owned.Add(owned);
            return owned;
        }

        /// <summary>A step to run when the scope ends.</summary>
        public void Add(Action onEnd) => Add(new Ending(onEnd));

        /// <summary>Tells work in flight to stop. Nothing is let go of yet.</summary>
        public void Cancel()
        {
            if (!_disposed && !_source.IsCancellationRequested) _source.Cancel();
        }

        /// <summary>Cancels, then lets go of everything, last added first. One that throws does not
        /// stop the rest.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            Cancel();
            _disposed = true;
            for (var at = _owned.Count - 1; at >= 0; at--) Release(_owned[at]);
            _owned.Clear();
            _source.Dispose();
        }

        void Release(IDisposable owned)
        {
            try { owned.Dispose(); }
            catch (Exception error) { _log?.Failure(LogCategory.Boot, "scope", error.ToString()); }
        }

        sealed class Ending : IDisposable
        {
            readonly Action _action;
            public Ending(Action action) { _action = action; }
            public void Dispose() => _action?.Invoke();
        }
    }
}
