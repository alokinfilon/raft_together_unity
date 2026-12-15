using System;
using System.Collections.Generic;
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

        sealed class Live
        {
            public GameObject Node;
            public float Born;
        }

        readonly List<Live> _out = new List<Live>();
        readonly Stack<GameObject> _idle = new Stack<GameObject>();
        Action<ContactZone> _register, _release;
        Random _dice;
        float _next;

        public int LiveCount => _out.Count;

        /// <summary>register gives a zone its id before it can be touched.</summary>
        public void Construct(Action<ContactZone> register, Action<ContactZone> release, int seed)
        {
            _register = register;
            _release = release;
            _dice = new Random(seed);
            _next = _firstAfterSeconds;
            // made ahead of need, so nothing is created during play
            while (_idle.Count + _out.Count < _maxLive)
            {
                var made = Instantiate(_actor, transform);
                made.SetActive(false);
                _idle.Push(made);
            }
        }

        public void Tick(float runTime)
        {
            for (var index = _out.Count - 1; index >= 0; index--)
                if (runTime - _out[index].Born + Slack >= _lifetimeSeconds) Return(index);
            if (runTime + Slack >= _next)
            {
                // counted from the schedule, so there is never a burst to catch up
                _next += _everySeconds;
                Spawn(runTime);
            }
            foreach (var one in _out)
                if (one.Node.TryGetComponent<RunMover>(out var mover)) mover.PoseAt(runTime - one.Born);
        }

        public void ReturnAll()
        {
            for (var index = _out.Count - 1; index >= 0; index--) Return(index);
        }

        void Spawn(float runTime)
        {
            if (_idle.Count == 0)
            {
                if (!_recycleOldest || _out.Count == 0) return;
                Return(0);
            }
            var node = _idle.Pop();
            node.transform.localPosition = new Vector3(0f, 0f, (float)(_dice.NextDouble() * 2.0 - 1.0) * _spread);
            _register(node.GetComponentInChildren<ContactZone>(true));
            node.SetActive(true);
            if (node.TryGetComponent<RunMover>(out var mover)) mover.Construct();
            _out.Add(new Live { Node = node, Born = runTime });
        }

        void Return(int index)
        {
            var node = _out[index].Node;
            _out.RemoveAt(index);
            _release(node.GetComponentInChildren<ContactZone>(true));
            node.SetActive(false);
            _idle.Push(node);
        }
    }
}
