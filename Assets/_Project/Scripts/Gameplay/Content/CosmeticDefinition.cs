using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Content
{
    public enum HatKind { None, Cap, Cone, TopHat, Crown }

    /// <summary>One thing to wear. Its look is made in code from a colour and a hat shape, so
    /// there is no art to ship for it.</summary>
    public sealed class CosmeticDefinition : ContentDefinition
    {
        [SerializeField, FormerlySerializedAs("slot")] string _slot;
        [SerializeField, FormerlySerializedAs("nameKey")] string _nameKey;
        [SerializeField, FormerlySerializedAs("price")] int _price;
        [SerializeField, FormerlySerializedAs("tint")] Color _tint = Color.white;
        [SerializeField, FormerlySerializedAs("hat")] HatKind _hat;
        [SerializeField, FormerlySerializedAs("hatColour")] Color _hatColour = Color.white;

        /// <summary>One of Game.Core.Profile.CosmeticSlots.</summary>
        public string Slot => _slot;
        public string NameKey => _nameKey;
        /// <summary>Coins; 0 is owned from the start.</summary>
        public int Price => _price;
        /// <summary>Multiplies the picture of the tube or the rider. White leaves it as drawn.</summary>
        public Color Tint => _tint;
        public HatKind Hat => _hat;
        /// <summary>Colour of a hat.</summary>
        public Color HatColour => _hatColour;
    }
}
