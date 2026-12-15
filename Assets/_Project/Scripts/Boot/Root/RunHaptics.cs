using System;
using Game.Core.Common;
using Game.Core.Ports;
using Game.Core.Run;

namespace Game.Boot.Root
{
    /// <summary>The buzzes of a run: light for a pickup and a checkpoint, medium for a hit, heavy
    /// for the result. Bound to one run and let go with it, like the sounds.</summary>
    public sealed class RunHaptics
    {
        readonly IHaptics _haptics;
        SubscriptionBag _bag;

        public RunHaptics(IHaptics haptics) => _haptics = haptics;

        public void Bind(RunEvents events)
        {
            Unbind();
            _bag = new SubscriptionBag();
            _bag.Add(events.PickupCollected.Subscribe(_ => _haptics.Pulse(HapticKind.Light)));
            _bag.Add(events.CheckpointReached.Subscribe(_ => _haptics.Pulse(HapticKind.Light)));
            _bag.Add(events.HazardHit.Subscribe(_ => _haptics.Pulse(HapticKind.Medium)));
            _bag.Add(events.PhaseChanged.Subscribe(change =>
            {
                if (change.To == RunPhase.Won || change.To == RunPhase.Lost) _haptics.Pulse(HapticKind.Heavy);
            }));
        }

        public void Unbind()
        {
            _bag?.Dispose();
            _bag = null;
        }
    }
}
