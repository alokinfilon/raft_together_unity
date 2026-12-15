using System;
using System.Collections.Generic;
using Game.Core.Common;

namespace Game.Core.Run
{
    /// <summary>There is no paused value: pause is a set of holds.</summary>
    public enum RunPhase { Preparing, Countdown, Active, Recovering, Won, Lost, Leaving }

    /// <summary>Quitting is not an outcome and produces no result.</summary>
    public enum RunOutcome { Won, Lost }

    /// <summary>The order of the values is the order in which one tick's contacts are judged.</summary>
    public enum ContactKind { Pickup, Hazard, OutOfBounds, Blast, Checkpoint, Finish }

    /// <summary>A fact from the world. What it means is decided by the referee.</summary>
    public readonly struct ContactReport
    {
        public readonly ContactKind Kind;
        public readonly int EntityId;
        public readonly double EnergyDelta;
        public readonly int CheckpointIndex;

        public ContactReport(ContactKind kind, int entityId = 0, double energyDelta = 0, int checkpointIndex = -1)
        {
            Kind = kind;
            EntityId = entityId;
            EnergyDelta = energyDelta;
            CheckpointIndex = checkpointIndex;
        }
    }

    public readonly struct PhaseChange
    {
        public readonly RunPhase From, To;
        public PhaseChange(RunPhase from, RunPhase to) { From = from; To = to; }
    }

    public readonly struct EnergyChange
    {
        public readonly double Value, Maximum;
        public double Normalised => Maximum > 0 ? Value / Maximum : 0;
        public EnergyChange(double value, double maximum) { Value = value; Maximum = maximum; }
    }

    public readonly struct HazardHit
    {
        public readonly int EntityId, HitCount;
        public readonly double EnergyDelta;
        public HazardHit(int entityId, int hitCount, double energyDelta) { EntityId = entityId; HitCount = hitCount; EnergyDelta = energyDelta; }
    }

    public readonly struct CheckpointReached
    {
        public readonly int Index, EntityId, Tick;
        public CheckpointReached(int index, int entityId, int tick) { Index = index; EntityId = entityId; Tick = tick; }
    }

    public readonly struct PickupCollected
    {
        public readonly int EntityId, Tick;
        public readonly double EnergyDelta;
        public PickupCollected(int entityId, double energyDelta, int tick) { EntityId = entityId; EnergyDelta = energyDelta; Tick = tick; }
    }

    /// <summary>A random 128-bit value that identifies a result, never a device or a player.</summary>
    public sealed class RunId : IEquatable<RunId>
    {
        public string Text { get; }
        public RunId(byte[] bytes) => Text = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        public bool Equals(RunId other) => other != null && other.Text == Text;
        public override bool Equals(object other) => Equals(other as RunId);
        public override int GetHashCode() => Text.GetHashCode();
    }

    /// <summary>How one run ended. Built once.</summary>
    public sealed class RunResult
    {
        public RunId RunId;
        public string LevelId;
        public RunOutcome Outcome;
        /// <summary>Ticks and seconds of play, not counting the countdown or time paused.</summary>
        public int Ticks;
        public double Seconds;
        public int HitCount;
        public int PickupCount;
        /// <summary>-1 when no checkpoint was reached.</summary>
        public int CheckpointIndex;
        /// <summary>0 for a lost run, up to StarRating.Max.</summary>
        public int Stars;
    }

    /// <summary>The values of one run. Set when it is built and never changed afterwards; a test that needs
    /// a variation makes a copy with <c>with</c>.</summary>
    public sealed record RunRules
    {
        public double CountdownSeconds { get; init; } = 3.0;
        public double RecoverySeconds { get; init; } = 1.5;
        /// <summary>Hits that lose the run. 0 means unlimited.</summary>
        public int AttemptLimit { get; init; }
        public bool WinBeatsFail { get; init; } = true;
        public double EnergyMax { get; init; } = 100;
        public double EnergyStart { get; init; } = 100;
        public double ThrustDrainPerSecond { get; init; } = 12;
        public double PassiveRegenPerSecond { get; init; } = 8;
        public double RegenDelaySeconds { get; init; } = 0.75;
        /// <summary>After running empty, thrust stays off until energy is back to this.</summary>
        public double MinEnergyToThrust { get; init; } = 10;
        public bool EmptyEnergyEndsRun { get; init; }
        /// <summary>What this level asks for its stars.</summary>
        public StarTargets Stars { get; init; } = new StarTargets();

        /// <summary>Empty when the values make sense.</summary>
        public List<string> Problems()
        {
            var found = new List<string>();
            NotNegative(found, nameof(CountdownSeconds), CountdownSeconds);
            NotNegative(found, nameof(RecoverySeconds), RecoverySeconds);
            NotNegative(found, nameof(ThrustDrainPerSecond), ThrustDrainPerSecond);
            NotNegative(found, nameof(PassiveRegenPerSecond), PassiveRegenPerSecond);
            NotNegative(found, nameof(RegenDelaySeconds), RegenDelaySeconds);
            if (AttemptLimit < 0) found.Add("AttemptLimit is negative");
            if (!(Finite(EnergyMax) && EnergyMax > 0)) found.Add("EnergyMax is not above zero");
            if (!(EnergyStart >= 0 && EnergyStart <= EnergyMax)) found.Add("EnergyStart is outside 0 to EnergyMax");
            if (!(MinEnergyToThrust >= 0 && MinEnergyToThrust <= EnergyMax)) found.Add("MinEnergyToThrust is outside 0 to EnergyMax");
            return found;
        }

        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

        static void NotNegative(List<string> found, string what, double value)
        {
            if (!(Finite(value) && value >= 0)) found.Add(what + " is negative or not a number");
        }
    }

    /// <summary>The raft's energy. It decides whether thrust is possible, never whether the run
    /// is over.</summary>
    public sealed class EnergyModel
    {
        const double Epsilon = 0.0001;

        public double Value { get; private set; }
        public double Maximum { get; }

        readonly RunRules _rules;
        double _rested;
        bool _exhausted;

        public EnergyModel(RunRules rules)
        {
            _rules = rules;
            Maximum = rules.EnergyMax;
            Value = rules.EnergyStart;
            _exhausted = Value < rules.MinEnergyToThrust || Value <= 0;
            _rested = rules.RegenDelaySeconds;
        }

        public bool CanThrust => !_exhausted && Value > 0;

        /// <summary>One tick: thrust drains; rest refills after a delay.</summary>
        public void Consume(double deltaSeconds, bool thrusting)
        {
            if (thrusting)
            {
                _rested = 0;
                Set(Value - _rules.ThrustDrainPerSecond * deltaSeconds);
                return;
            }
            _rested += deltaSeconds;
            if (_rested + Epsilon >= _rules.RegenDelaySeconds) Set(Value + _rules.PassiveRegenPerSecond * deltaSeconds);
        }

        /// <summary>What a pickup gives or a hit takes.</summary>
        public void Add(double amount) => Set(Value + amount);

        /// <summary>Clamped. Publishes nothing; the referee announces changes.</summary>
        public void Set(double next)
        {
            if (double.IsNaN(next) || double.IsInfinity(next)) return;
            Value = Math.Min(Math.Max(next, 0), Maximum);
            if (Value <= Epsilon)
            {
                Value = 0;
                _exhausted = true;
            }
            else if (Value + Epsilon >= _rules.MinEnergyToThrust) _exhausted = false;
        }
    }

    /// <summary>Facts about one run. Disposed with the run.</summary>
    public sealed class RunEvents : IDisposable
    {
        /// <summary>Publisher: RunStateMachine. The rest are published by RunReferee.</summary>
        public readonly EventSignal<PhaseChange> PhaseChanged;
        /// <summary>Only when the whole number shown would change.</summary>
        public readonly EventSignal<EnergyChange> EnergyChanged;
        public readonly EventSignal<HazardHit> HazardHit;
        public readonly EventSignal<CheckpointReached> CheckpointReached;
        public readonly EventSignal<PickupCollected> PickupCollected;
        /// <summary>Once per run.</summary>
        public readonly EventSignal<RunResult> RunFinished;
        /// <summary>The tick the action boost fired.</summary>
        public readonly EventSignal<int> ActionUsed;

        public RunEvents(ILog log)
        {
            PhaseChanged = new EventSignal<PhaseChange>("phase_changed", log);
            EnergyChanged = new EventSignal<EnergyChange>("energy_changed", log);
            HazardHit = new EventSignal<HazardHit>("hazard_hit", log);
            CheckpointReached = new EventSignal<CheckpointReached>("checkpoint_reached", log);
            PickupCollected = new EventSignal<PickupCollected>("pickup_collected", log);
            RunFinished = new EventSignal<RunResult>("run_finished", log);
            ActionUsed = new EventSignal<int>("action_used", log);
        }

        public int SubscriberCount => PhaseChanged.SubscriberCount + EnergyChanged.SubscriberCount
            + HazardHit.SubscriberCount + CheckpointReached.SubscriberCount + PickupCollected.SubscriberCount
            + RunFinished.SubscriberCount + ActionUsed.SubscriberCount;

        /// <summary>One line for each signal: its name and how many handlers it has.</summary>
        public string DescribeSubscribers() =>
            $"phase {PhaseChanged.SubscriberCount}, energy {EnergyChanged.SubscriberCount}, hazard {HazardHit.SubscriberCount}, "
            + $"checkpoint {CheckpointReached.SubscriberCount}, pickup {PickupCollected.SubscriberCount}, "
            + $"finished {RunFinished.SubscriberCount}, action {ActionUsed.SubscriberCount}";

        /// <summary>Development builds: tells the observer of every publication.</summary>
        public void Observe(IEventObserver observer)
        {
            PhaseChanged.Observer = observer;
            EnergyChanged.Observer = observer;
            HazardHit.Observer = observer;
            CheckpointReached.Observer = observer;
            PickupCollected.Observer = observer;
            RunFinished.Observer = observer;
            ActionUsed.Observer = observer;
        }

        public void Dispose()
        {
            PhaseChanged.Dispose();
            EnergyChanged.Dispose();
            HazardHit.Dispose();
            CheckpointReached.Dispose();
            PickupCollected.Dispose();
            RunFinished.Dispose();
            ActionUsed.Dispose();
        }
    }
}
