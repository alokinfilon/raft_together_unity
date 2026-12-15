using Game.Core.Run;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Content
{
    /// <summary>The values a level is played with. Mapped to the immutable RunRules at the start of
    /// each run.</summary>
    public sealed class TuningProfile : ContentDefinition
    {
        [SerializeField, FormerlySerializedAs("countdownSeconds")] float _countdownSeconds = 3f;
        [SerializeField, FormerlySerializedAs("recoverySeconds")] float _recoverySeconds = 1.5f;
        [SerializeField, FormerlySerializedAs("attemptLimit")] int _attemptLimit;
        [SerializeField, FormerlySerializedAs("winBeatsFail")] bool _winBeatsFail = true;
        [SerializeField, FormerlySerializedAs("energyMax")] float _energyMax = 100f;
        [SerializeField, FormerlySerializedAs("energyStart")] float _energyStart = 100f;
        [SerializeField, FormerlySerializedAs("thrustDrainPerSecond")] float _thrustDrainPerSecond = 12f;
        [SerializeField, FormerlySerializedAs("passiveRegenPerSecond")] float _passiveRegenPerSecond = 8f;
        [SerializeField, FormerlySerializedAs("regenDelaySeconds")] float _regenDelaySeconds = 0.75f;
        [SerializeField, FormerlySerializedAs("minEnergyToThrust")] float _minEnergyToThrust = 10f;
        [SerializeField, FormerlySerializedAs("emptyEnergyEndsRun")] bool _emptyEnergyEndsRun;

        public float CountdownSeconds => _countdownSeconds;
        public float RecoverySeconds => _recoverySeconds;
        public int AttemptLimit => _attemptLimit;
        public bool WinBeatsFail => _winBeatsFail;
        public float EnergyMax => _energyMax;
        public float EnergyStart => _energyStart;
        public float ThrustDrainPerSecond => _thrustDrainPerSecond;
        public float PassiveRegenPerSecond => _passiveRegenPerSecond;
        public float RegenDelaySeconds => _regenDelaySeconds;
        public float MinEnergyToThrust => _minEnergyToThrust;
        public bool EmptyEnergyEndsRun => _emptyEnergyEndsRun;

        public RunRules ToRules(StarTargets stars = null) => new RunRules
        {
            Stars = stars ?? new StarTargets(),
            CountdownSeconds = _countdownSeconds,
            RecoverySeconds = _recoverySeconds,
            AttemptLimit = _attemptLimit,
            WinBeatsFail = _winBeatsFail,
            EnergyMax = _energyMax,
            EnergyStart = _energyStart,
            ThrustDrainPerSecond = _thrustDrainPerSecond,
            PassiveRegenPerSecond = _passiveRegenPerSecond,
            RegenDelaySeconds = _regenDelaySeconds,
            MinEnergyToThrust = _minEnergyToThrust,
            EmptyEnergyEndsRun = _emptyEnergyEndsRun,
        };
    }
}
