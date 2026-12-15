using Game.Core.Run;

namespace Game.Core.Tutorial
{
    /// <summary>What a step waits for. Each is judged from <see cref="TutorialFacts"/> only.</summary>
    public enum TutorialCondition
    {
        /// <summary>Thrust granted for a total of Threshold seconds.</summary>
        Thrust,
        /// <summary>Steering past Threshold to the left and to the right, in any order.</summary>
        SteerBothWays,
        /// <summary>Energy ratio falls below Threshold, then rises back above it by a margin.</summary>
        EnergyDipAndRecover,
        /// <summary>At least Threshold pickups taken in this run. Counts from the start of the run,
        /// so a coin taken early is not missed.</summary>
        Collect,
        /// <summary>The run is won. Never times out.</summary>
        Finish,
    }

    /// <summary>One thing to show and what ends it. Immutable.</summary>
    public sealed class TutorialStep
    {
        public string Id { get; }
        public TutorialCondition Condition { get; }
        public float Threshold { get; }
        /// <summary>Seconds of play after which the step moves on by itself; 0 means never.</summary>
        public float TimeoutSeconds { get; }
        public string TextKey { get; }
        /// <summary>Which control to point at: thrust, steer, energy, course or none.</summary>
        public string Control { get; }
        public string CueId { get; }

        public TutorialStep(string id, TutorialCondition condition, float threshold, float timeoutSeconds,
            string textKey, string control, string cueId)
        {
            Id = id ?? "";
            Condition = condition;
            Threshold = threshold;
            TimeoutSeconds = timeoutSeconds;
            TextKey = textKey ?? "";
            Control = control ?? "";
            CueId = cueId ?? "";
        }
    }

    /// <summary>What the sequence is told every frame, read from the run and never from touch.</summary>
    public readonly struct TutorialFacts
    {
        public readonly RunPhase Phase;
        public readonly bool ThrustGranted;
        public readonly float Steer;
        public readonly float EnergyRatio;
        public readonly int Pickups;
        public readonly bool Won;

        public TutorialFacts(RunPhase phase, bool thrustGranted, float steer, float energyRatio, int pickups, bool won)
        {
            Phase = phase;
            ThrustGranted = thrustGranted;
            Steer = steer;
            EnergyRatio = energyRatio;
            Pickups = pickups;
            Won = won;
        }
    }
}
