using System.Collections.Generic;
using Game.Core.Run;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Content
{
    /// <summary>What touching a kind of hazard costs. Read only during a run.</summary>
    public sealed class HazardDefinition : ScriptableObject
    {
        public string id;
        /// <summary>The raft is also put back at its last checkpoint.</summary>
        public bool outOfBounds;
        /// <summary>A touch blows the raft up: it vanishes for a moment before it is put back.</summary>
        public bool blasts;
        /// <summary>Energy changed by one touch: zero or less.</summary>
        public float energyDelta = -10f;
        public string cue = "";
    }
}
