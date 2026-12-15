using System.Collections.Generic;
using Game.Core.Common;

namespace Game.Core.Run
{
    /// <summary>What a pool does when every slot is in use.</summary>
    public enum OverflowRule
    {
        /// <summary>The slot that has been out longest is taken back and given to the new request.</summary>
        RecycleOldest,
        /// <summary>The request is refused and logged. For things the level must always have room for.</summary>
        RefuseAndLog,
        /// <summary>The pool grows and says so. Only while sizing a new category; the checks refuse it in a release.</summary>
        GrowAndLog,
    }

    /// <summary>Names one use of one slot. Once the slot goes back and is used again the handle is
    /// stale, so a late callback cannot give back something that is now somebody else's.</summary>
    public readonly struct PoolHandle
    {
        public readonly int Slot;
        public readonly int Generation;

        public PoolHandle(int slot, int generation)
        {
            Slot = slot;
            Generation = generation;
        }

        public bool IsNone => Generation == 0;
    }

    /// <summary>The bookkeeping of a pool: which slots are out, in what order, how often it ran out.
    /// The objects themselves are kept by whoever owns the pool, by slot number.</summary>
    public sealed class SlotPool
    {
        readonly string _name;
        readonly ILog _log;
        readonly List<int> _generation = new List<int>();
        readonly List<bool> _out = new List<bool>();
        /// <summary>Slots in the order they were rented, oldest first.</summary>
        readonly List<int> _order = new List<int>();
        readonly Stack<int> _free = new Stack<int>();

        public SlotPool(string name, int capacity, OverflowRule rule, ILog log)
        {
            _name = name;
            _log = log;
            Rule = rule;
            for (var slot = 0; slot < capacity; slot++) AddSlot();
        }

        public OverflowRule Rule { get; }
        public int Capacity => _generation.Count;
        public int Live => _order.Count;
        /// <summary>The most slots out at once.</summary>
        public int HighWater { get; private set; }
        public int Refusals { get; private set; }
        public int Recycles { get; private set; }
        public int Growths { get; private set; }

        /// <summary>Takes a slot. recycled is the slot taken back from its old user, or -1.</summary>
        public bool TryRent(out PoolHandle handle, out int recycled)
        {
            recycled = -1;
            if (_free.Count == 0)
            {
                switch (Rule)
                {
                    case OverflowRule.RefuseAndLog:
                        Refusals++;
                        _log?.Failure(LogCategory.Run, _name, "pool is full; the request is refused");
                        handle = default;
                        return false;
                    case OverflowRule.GrowAndLog:
                        Growths++;
                        _log?.Failure(LogCategory.Run, _name, "pool is full; it grows to " + (Capacity + 1));
                        AddSlot();
                        break;
                    default:
                        if (_order.Count == 0)
                        {
                            handle = default;
                            return false;
                        }
                        recycled = _order[0];
                        Recycles++;
                        Release(recycled);
                        break;
                }
            }
            var slot = _free.Pop();
            _out[slot] = true;
            _order.Add(slot);
            HighWater = System.Math.Max(HighWater, _order.Count);
            handle = new PoolHandle(slot, _generation[slot]);
            return true;
        }

        /// <summary>False, and logged, for a handle that is stale or was already given back.</summary>
        public bool Return(PoolHandle handle)
        {
            if (handle.IsNone || handle.Slot < 0 || handle.Slot >= Capacity
                || !_out[handle.Slot] || _generation[handle.Slot] != handle.Generation)
            {
                _log?.Failure(LogCategory.Run, _name, "a stale or repeated return was refused");
                return false;
            }
            Release(handle.Slot);
            return true;
        }

        /// <summary>The slots out now, oldest first.</summary>
        public IReadOnlyList<int> LiveSlots => _order;

        public PoolHandle HandleOf(int slot) => new PoolHandle(slot, _generation[slot]);

        public void ReturnAll()
        {
            for (var index = _order.Count - 1; index >= 0; index--) Release(_order[index]);
        }

        void AddSlot()
        {
            _generation.Add(1);
            _out.Add(false);
            _free.Push(_generation.Count - 1);
        }

        void Release(int slot)
        {
            _out[slot] = false;
            _generation[slot]++;
            _order.Remove(slot);
            _free.Push(slot);
        }
    }
}
