namespace Game.Core.App
{
    public enum TierLevel { Low, Standard }

    /// <summary>What a quality level changes. The platform policy is the only one to apply it.</summary>
    public sealed class QualityTier
    {
        public static readonly QualityTier Low = new QualityTier(TierLevel.Low, 0.75f, 25f, 30);
        public static readonly QualityTier Standard = new QualityTier(TierLevel.Standard, 1f, 50f, 60);

        QualityTier(TierLevel level, float renderScale, float shadowDistance, int maxFrameRate)
        {
            Level = level;
            RenderScale = renderScale;
            ShadowDistance = shadowDistance;
            MaxFrameRate = maxFrameRate;
        }

        public TierLevel Level { get; }
        /// <summary>Share of the screen's pixels the scene is drawn at.</summary>
        public float RenderScale { get; }
        public float ShadowDistance { get; }
        /// <summary>The cap, whatever the player asks for.</summary>
        public int MaxFrameRate { get; }

        /// <summary>A computer is always Standard. A phone is Low when it has little memory or few cores.</summary>
        public static QualityTier For(bool mobile, int memoryMegabytes, int processors) =>
            mobile && (memoryMegabytes < 3000 || processors <= 4) ? Low : Standard;
    }
}
