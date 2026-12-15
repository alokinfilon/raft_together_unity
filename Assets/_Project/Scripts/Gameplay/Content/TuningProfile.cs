using System.Collections.Generic;
using Game.Core.Run;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Content
{
    /// <summary>The values a level is played with.</summary>
    public sealed class TuningProfile : ScriptableObject
    {
        public string id;
        public float countdownSeconds = 3f;
        public float recoverySeconds = 1.5f;
        public int attemptLimit;
        public bool winBeatsFail = true;
        public float energyMax = 100f;
        public float energyStart = 100f;
        public float thrustDrainPerSecond = 12f;
        public float passiveRegenPerSecond = 8f;
        public float regenDelaySeconds = 0.75f;
        public float minEnergyToThrust = 10f;
        public bool emptyEnergyEndsRun;

        public RunRules ToRules(StarTargets stars = null) => new RunRules
        {
            Stars = stars ?? new StarTargets(),
            CountdownSeconds = countdownSeconds,
            RecoverySeconds = recoverySeconds,
            AttemptLimit = attemptLimit,
            WinBeatsFail = winBeatsFail,
            EnergyMax = energyMax,
            EnergyStart = energyStart,
            ThrustDrainPerSecond = thrustDrainPerSecond,
            PassiveRegenPerSecond = passiveRegenPerSecond,
            RegenDelaySeconds = regenDelaySeconds,
            MinEnergyToThrust = minEnergyToThrust,
            EmptyEnergyEndsRun = emptyEnergyEndsRun,
        };
    }
}
