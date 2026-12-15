using System;
using System.Collections.Generic;
using System.Threading;
using Game.Core.Common;
using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Contacts;
using Game.Gameplay.Level;
using Game.Gameplay.Vehicle;

namespace Game.Gameplay.Run
{
    /// <summary>One attempt: everything in it is created together and disposed together. The
    /// parts that judge and step the run are handed over once, by <see cref="Assemble"/>, and
    /// never replaced.</summary>
    public sealed class RunScope : IDisposable
    {
        public readonly RunId RunId;
        public readonly RunEvents Events;
        public readonly RunStateMachine Machine;
        public readonly SubscriptionBag Bag = new SubscriptionBag();
        public readonly ContactResolver Contacts;
        /// <summary>The effects of this run, if it has any.</summary>
        public Game.Gameplay.Vfx.VfxDirector Effects { get; internal set; }
        /// <summary>The camera that follows this run; empty in a test with no camera.</summary>
        public Game.Gameplay.Cameras.FollowCamera View { get; internal set; }
        public RunTicker Ticker { get; private set; }
        public IIntentSource Intent { get; private set; }
        public RaftMotor Motor { get; private set; }
        public LevelRoot Level { get; private set; }
        public EnergyModel Energy { get; private set; }
        public RunReferee Referee { get; private set; }
        public RunPhase Phase => Machine.Phase;
        public bool IsDisposed { get; private set; }
        public bool IsAssembled { get; private set; }
        /// <summary>Cancelled when the run ends, so work started for it stops with it.</summary>
        public CancellationToken Token { get; }

        readonly List<Action> _releases = new List<Action>();
        readonly CancellationTokenSource _cancel = new CancellationTokenSource();
        readonly ILog _log;
        /// <summary>Contact zones by entity id. An id is never used twice in a run.</summary>
        readonly Dictionary<int, ContactZone> _entities = new Dictionary<int, ContactZone>();
        int _lastId;

        public RunScope(RunId runId, RunEvents events, RunStateMachine machine, ILog log)
        {
            RunId = runId;
            Events = events;
            Machine = machine;
            Token = _cancel.Token; // stays readable after the source is disposed
            _log = log;
            Contacts = new ContactResolver(log);
        }

        /// <summary>Once, when everything that steps and judges the run has been built.</summary>
        public void Assemble(RunTicker ticker, IIntentSource intent, RaftMotor motor, LevelRoot level,
            EnergyModel energy, RunReferee referee)
        {
            if (IsAssembled) throw new InvalidOperationException("The run was already assembled");
            Ticker = ticker;
            Intent = intent;
            Motor = motor;
            Level = level;
            Energy = energy;
            Referee = referee;
            IsAssembled = true;
        }

        /// <summary>Starts the countdown. Everything that steps or judges the run must exist by now;
        /// a half-built run fails here and says what is missing, not later as a null.</summary>
        public void Begin()
        {
            if (!IsAssembled) throw new InvalidOperationException("The run began before it was built");
            var missing = new List<string>();
            if (Ticker == null) missing.Add(nameof(Ticker));
            if (Intent == null) missing.Add(nameof(Intent));
            if (Motor == null) missing.Add(nameof(Motor));
            if (Level == null) missing.Add(nameof(Level));
            if (Energy == null) missing.Add(nameof(Energy));
            if (Referee == null) missing.Add(nameof(Referee));
            if (missing.Count > 0)
                throw new InvalidOperationException("The run began before it was built: " + string.Join(", ", missing));
            Machine.TryMove(RunPhase.Countdown);
        }

        /// <summary>The run stops being played, before it is taken down.</summary>
        public void Leave()
        {
            if (IsDisposed) return;
            Ticker?.Stop();
            Machine.TryMove(RunPhase.Leaving);
        }

        public void Register(ContactZone zone)
        {
            zone.EntityId = ++_lastId;
            GameLayers.Put(zone.gameObject, GameLayers.Of(zone));
            _entities[zone.EntityId] = zone;
        }

        public void Release(ContactZone zone) => _entities.Remove(zone.EntityId);

        /// <summary>Null when nothing in the run has the id now.</summary>
        public ContactZone Entity(int id) => _entities.TryGetValue(id, out var zone) ? zone : null;

        /// <summary>Released after the subscriptions, newest first.</summary>
        public void Own(Action release)
        {
            if (IsDisposed) release();
            else _releases.Add(release);
        }

        /// <summary>Disposed after the subscriptions, newest first. Handed back for chaining.</summary>
        public T Own<T>(T item) where T : IDisposable
        {
            if (item != null) Own(item.Dispose);
            return item;
        }

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;
            Ticker?.Stop();
            Intent?.Reset();
            _cancel.Cancel();
            if (Machine.Phase != RunPhase.Leaving) Machine.TryMove(RunPhase.Leaving);
            Bag.Dispose();
            for (var index = _releases.Count - 1; index >= 0; index--)
            {
                try { _releases[index](); }
                catch (Exception error) { _log?.Failure(LogCategory.Run, "dispose", error.ToString()); }
            }
            _releases.Clear();
            var left = Events.SubscriberCount;
            if (left > 0) _log?.Write(LogCategory.Events, LogLevel.Warning, $"A run ended with {left} subscriber(s) still on its events");
            Events.Dispose();
            _entities.Clear();
            _cancel.Dispose();
        }
    }
}
