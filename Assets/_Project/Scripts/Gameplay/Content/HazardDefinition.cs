using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Content
{
    /// <summary>What touching a kind of hazard costs. Read only during a run.</summary>
    public sealed class HazardDefinition : ContentDefinition
    {
        [SerializeField, FormerlySerializedAs("outOfBounds")] bool _outOfBounds;
        [SerializeField, FormerlySerializedAs("blasts")] bool _blasts;
        [SerializeField, FormerlySerializedAs("energyDelta")] float _energyDelta = -10f;
        [SerializeField, FormerlySerializedAs("cue")] string _cue = "";

        /// <summary>The raft is also put back at its last checkpoint.</summary>
        public bool OutOfBounds => _outOfBounds;
        /// <summary>A touch blows the raft up: it vanishes for a moment before it is put back.</summary>
        public bool Blasts => _blasts;
        /// <summary>Energy changed by one touch: zero or less.</summary>
        public float EnergyDelta => _energyDelta;
        public string Cue => _cue;
    }
}
