using System.Collections.Generic;
using Game.Core.Run;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Content
{
    /// <summary>What a kind of pickup gives.</summary>
    public sealed class PickupDefinition : ScriptableObject
    {
        public string id;
        /// <summary>Energy given: more than zero.</summary>
        public float energyDelta = 25f;
        public string cue = "";
    }
}
