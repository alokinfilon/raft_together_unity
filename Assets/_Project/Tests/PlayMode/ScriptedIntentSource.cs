using System.Collections.Generic;
using Game.Core.Intent;

namespace Game.Tests.PlayMode
{
    /// <summary>Intents by tick: the entry for a tick, neutral outside the table. Reset clears nothing
    /// the table holds and never moves the serial backwards.</summary>
    public sealed class ScriptedIntentSource : IIntentSource
    {
        readonly Dictionary<int, RaftIntent> _table = new Dictionary<int, RaftIntent>();
        public int Samples { get; private set; }
        public int Resets { get; private set; }

        public ScriptedIntentSource At(int tick, RaftIntent intent)
        {
            _table[tick] = intent;
            return this;
        }

        public RaftIntent Sample(int tick)
        {
            Samples++;
            return _table.TryGetValue(tick, out var intent) ? intent : default;
        }

        public void Reset() => Resets++;
    }
}
