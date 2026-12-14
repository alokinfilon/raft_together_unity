using System;
using System.Collections.Generic;
using Game.Gameplay.Contacts;
using UnityEngine;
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

        public GameObject actor;
        /// <summary>How many may be alive at once.</summary>
        public int maxLive = 1;
        /// <summary>When all are out: take back the oldest, or refuse.</summary>
        public bool recycleOldest;
        public float firstAfterSeconds = 1f;
        public float everySeconds = 5f;
        public float lifetimeSeconds = 7f;
        /// <summary>Each one starts up to this far before or behind the spawner, along its Z.</summary>
        public float spread;
        /// <summary>Clear everything when the raft is put back at a checkpoint.</summary>
        public bool resetOnRespawn;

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
            _next = firstAfterSeconds;
            // made ahead of need, so nothing is created during play
            while (_idle.Count + _out.Count < maxLive)
            {
                var made = Instantiate(actor, transform);
                made.SetActive(false);
                _idle.Push(made);
            }
        }

        public void Tick(float runTime)
        {
            for (var index = _out.Count - 1; index >= 0; index--)
                if (runTime - _out[index].Born + Slack >= lifetimeSeconds) Return(index);
            if (runTime + Slack >= _next)
            {
                // counted from the schedule, so there is never a burst to catch up
                _next += everySeconds;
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
                if (!recycleOldest || _out.Count == 0) return;
                Return(0);
            }
            var node = _idle.Pop();
            node.transform.localPosition = new Vector3(0f, 0f, (float)(_dice.NextDouble() * 2.0 - 1.0) * spread);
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
