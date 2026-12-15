namespace Game.Core.Profile
{
    /// <summary>The places something can be worn. Saved with the profile, so never renamed.</summary>
    public static class CosmeticSlots
    {
        public const string Tube = "tube";
        public const string Fur = "fur";
        public const string Hat = "hat";
        public static readonly string[] All = { Tube, Fur, Hat };
    }
}
