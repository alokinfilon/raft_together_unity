using UnityEngine;

namespace Game.Gameplay.Content
{
    public enum HatKind { None, Cap, Cone, TopHat, Crown }

    /// <summary>One thing to wear. Its look is made in code from a colour and a hat shape, so
    /// there is no art to ship for it.</summary>
    public sealed class CosmeticDefinition : ScriptableObject
    {
        public string id;
        /// <summary>One of Game.Core.Profile.CosmeticSlots.</summary>
        public string slot;
        public string nameKey;
        /// <summary>Coins; 0 is owned from the start.</summary>
        public int price;
        /// <summary>Multiplies the picture of the tube or the rider. White leaves it as drawn.</summary>
        public Color tint = Color.white;
        public HatKind hat;
        /// <summary>Colour of a hat.</summary>
        public Color hatColour = Color.white;
    }
}
