using System;
using System.Collections.Generic;
using Game.Core.Run;
using Game.Gameplay.Contacts;
using UnityEngine;
using UnityEngine.Serialization;
using Random = System.Random;

namespace Game.Gameplay.Level
{
    /// <summary>Puts pooled things into the level on a schedule of run time, and takes them back
    /// when their time is up. The run ticker drives it, so a pause holds the schedule. The actor
    /// prefab holds a ContactZone, and may hold a mover.</summary>
    public sealed class Spawner : MonoBehaviour
    {
        /// <summary>Run time is a count of ticks times their length; this absorbs the rounding.</summary>
        const float Slack = 0.001f;

        [SerializeField, FormerlySerializedAs("actor")] GameObject _actor;
        [SerializeField, FormerlySerializedAs("maxLive")] int _maxLive = 1;
        [SerializeField, FormerlySerializedAs("recycleOldest")] bool _recycleOldest;
        [SerializeField, FormerlySerializedAs("firstAfterSeconds")] float _firstAfterSeconds = 1f;
        [SerializeField, FormerlySerializedAs("everySeconds")] float _everySeconds = 5f;
        [SerializeField, FormerlySerializedAs("lifetimeSeconds")] float _lifetimeSeconds = 7f;
        [SerializeField, FormerlySerializedAs("spread")] float _spread;
        [SerializeField, FormerlySerializedAs("resetOnRespawn")] bool _resetOnRespawn;

        public GameObject Actor => _actor;
        /// <summary>How many may be alive at once.</summary>
        public int MaxLive => _maxLive;
        public float FirstAfterSeconds => _firstAfterSeconds;
        public float EverySeconds => _everySeconds;
        public float LifetimeSeconds => _lifetimeSeconds;
        /// <summary>Clear everything when the raft is put back at a checkpoint.</summary>
        public bool ResetOnRespawn => _resetOnRespawn;

        /// <summary>An object of the pool and what has to be put back when it is returned.</summary>
        sealed class Piece
        {
            public GameObject Node;
            public ContactZone Zone;
            public RunMover Mover;
            public IPooledActor[] Actors;
            public Rigidbody[] Bodies;
            public ParticleSystem[] Particles;
            public TrailRenderer[] Trails;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;
            public float Born;
        }

        readonly List<Piece> _pieces = new List<Piece>();
        Action<ContactZone> _register, _release;
        Random _dice;
        float _next;
        SlotPool _pool;

        public int LiveCount => _pool == null ? 0 : _pool.Live;
        /// <summary>Its counters: most out at once, refusals, recycles.</summary>
        public SlotPool Pool => _pool;
        public OverflowRule Overflow => _recycleOldest ? OverflowRule.RecycleOldest : OverflowRule.RefuseAndLog;

        /// <summary>register gives a zone its id before it can be touched.</summary>
        public void Construct(Action<ContactZone> register, Action<ContactZone> release, int seed,
            Game.Core.Common.ILog log = null)
        {
            _register = register;
            _release = release;
            _dice = new Random(seed);
            _next = _firstAfterSeconds;
            using (Game.Gameplay.Run.RunMarkers.PoolPrewarm.Auto())
            {
                _pool = new SlotPool(name, _maxLive, Overflow, log);
                _pieces.Clear();
                // made ahead of need, so nothing is created during play
                for (var slot = 0; slot < _maxLive; slot++) _pieces.Add(Make());
            }
        }

        Piece Make()
        {
            var node = Instantiate(_actor, transform);
            node.SetActive(false);
            return new Piece
            {
                Node = node,
                Zone = node.GetComponentInChildren<ContactZone>(true),
                Mover = node.GetComponent<RunMover>(),
                Actors = node.GetComponentsInChildren<IPooledActor>(true),
                Bodies = node.GetComponentsInChildren<Rigidbody>(true),
                Particles = node.GetComponentsInChildren<ParticleSystem>(true),
                Trails = node.GetComponentsInChildren<TrailRenderer>(true),
                LocalPosition = node.transform.localPosition,
                LocalRotation = node.transform.localRotation,
            };
        }

        public void Tick(float runTime)
        {
            var live = _pool.LiveSlots;
            for (var index = live.Count - 1; index >= 0; index--)
            {
                var slot = live[index];
                if (runTime - _pieces[slot].Born + Slack >= _lifetimeSeconds) Return(slot);
            }
            if (runTime + Slack >= _next)
            {
                // counted from the schedule, so there is never a burst to catch up
                _next += _everySeconds;
                Spawn(runTime);
            }
            for (var index = 0; index < live.Count; index++)
            {
                var piece = _pieces[live[index]];
                if (piece.Mover != null) piece.Mover.PoseAt(runTime - piece.Born);
            }
        }

        public void ReturnAll()
        {
            if (_pool == null) return;
            var live = _pool.LiveSlots;
            for (var index = live.Count - 1; index >= 0; index--) Return(live[index]);
        }

        void Spawn(float runTime)
        {
            if (!_pool.TryRent(out var handle, out var recycled)) return;
            if (recycled >= 0) PutBack(_pieces[recycled]);
            while (_pieces.Count < _pool.Capacity) _pieces.Add(Make());
            var piece = _pieces[handle.Slot];
            piece.Node.transform.localPosition = new Vector3(0f, 0f, (float)(_dice.NextDouble() * 2.0 - 1.0) * _spread);
            _register(piece.Zone);
            piece.Node.SetActive(true);
            if (piece.Mover != null) piece.Mover.Construct();
            piece.Born = runTime;
        }

        void Return(int slot)
        {
            _pool.Return(_pool.HandleOf(slot));
            PutBack(_pieces[slot]);
        }

        /// <summary>The reset contract: nothing of the last use is left.</summary>
        void PutBack(Piece piece)
        {
            _release(piece.Zone);
            piece.Node.SetActive(false);
            foreach (var body in piece.Bodies)
            {
                if (body.isKinematic) continue;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            foreach (var particles in piece.Particles) particles.Clear(true);
            foreach (var trail in piece.Trails) trail.Clear();
            foreach (var actor in piece.Actors) actor.ResetForReuse();
            piece.Node.transform.SetLocalPositionAndRotation(piece.LocalPosition, piece.LocalRotation);
        }
    }
}
