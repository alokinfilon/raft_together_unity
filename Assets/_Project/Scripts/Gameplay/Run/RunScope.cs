using System;
using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Contacts;
using Game.Gameplay.Level;
using Game.Gameplay.Vehicle;

namespace Game.Gameplay.Run
{
    /// <summary>One attempt: everything in it is created together and disposed together.</summary>
    public sealed class RunScope : IDisposable
    {
        public readonly RunEvents Events;
        public readonly RunStateMachine Machine;
        public readonly SubscriptionBag Bag = new SubscriptionBag();
        public readonly ContactResolver Contacts;
        public RunTicker Ticker;
        public IIntentSource Intent;
        public RaftMotor Motor;
        public LevelRoot Level;
        public EnergyModel Energy;
        public RunReferee Referee;
        public RunPhase Phase => Machine.Phase;
        public bool IsDisposed { get; private set; }

        readonly List<Action> _releases = new List<Action>();
        /// <summary>Contact zones by entity id. An id is never used twice in a run.</summary>
        readonly Dictionary<int, ContactZone> _entities = new Dictionary<int, ContactZone>();
        int _lastId;

        public RunScope(RunEvents events, RunStateMachine machine, ILog log)
        {
            Events = events;
            Machine = machine;
            Contacts = new ContactResolver(log);
        }

        /// <summary>Starts the countdown. Everything that steps or judges the run must exist by now;
        /// a half-built run fails here and says what is missing, not later as a null.</summary>
        public void Begin()
        {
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

        public void Dispose()
        {
            if (IsDisposed) return;
            IsDisposed = true;
            if (Ticker != null) Ticker.Stop();
            Intent?.Reset();
            if (Machine.Phase != RunPhase.Leaving) Machine.TryMove(RunPhase.Leaving);
            Bag.Dispose();
            for (var index = _releases.Count - 1; index >= 0; index--) _releases[index]();
            _releases.Clear();
            Events.Dispose();
            _entities.Clear();
        }
    }
}
