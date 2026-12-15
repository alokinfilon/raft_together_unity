using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Content
{
    /// <summary>What a kind of pickup gives.</summary>
    public sealed class PickupDefinition : ContentDefinition
    {
        [SerializeField, FormerlySerializedAs("energyDelta")] float _energyDelta = 25f;
        [SerializeField, FormerlySerializedAs("cue")] string _cue = "";

        /// <summary>Energy given: more than zero.</summary>
        public float EnergyDelta => _energyDelta;
        public string Cue => _cue;
    }
}
