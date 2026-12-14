namespace Game.Core.Intent
{
    /// <summary>What a driver wants this tick, whoever the driver is. An action fires when
    /// ActionSerial differs from the last one seen; it wraps at 256.</summary>
    public readonly struct RaftIntent
    {
        /// <summary>-1 is hard left, 1 is hard right.</summary>
        public readonly float Steer;
        /// <summary>Held, or pressed at any time since the last sample.</summary>
        public readonly bool Thrust;
        public readonly int ActionSerial;

        public RaftIntent(float steer, bool thrust = false, int actionSerial = 0)
        {
            Steer = steer;
            Thrust = thrust;
            ActionSerial = actionSerial;
        }
    }

    /// <summary>The only way anything controls a rider: touch, keys, a test, a bot or later a
    /// remote player. The raft takes a list of these, one for now.</summary>
    public interface IIntentSource
    {
        /// <summary>At most once per physics tick.</summary>
        RaftIntent Sample(int tick);
        /// <summary>Releases held input. The action serial never goes back.</summary>
        void Reset();
    }
}
