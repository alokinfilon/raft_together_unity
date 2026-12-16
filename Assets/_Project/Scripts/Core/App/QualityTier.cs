using System.Collections.Generic;

namespace Game.Core.App
{
    public enum TierLevel { Low, Standard }

    /// <summary>A phone model that is known to need a tier whatever its numbers say.</summary>
    public readonly struct DeviceException
    {
        public readonly string ModelContains;
        public readonly TierLevel Level;

        public DeviceException(string modelContains, TierLevel level)
        {
            ModelContains = modelContains;
            Level = level;
        }
    }

    /// <summary>What a quality level changes. The platform policy is the only one to apply it.</summary>
    public sealed class QualityTier
    {
        public static readonly QualityTier Low = new QualityTier(TierLevel.Low, 0.8f, 0f, 30, 0.6f, 0.5f);
        public static readonly QualityTier Standard = new QualityTier(TierLevel.Standard, 1f, 50f, 60, 1f, 1f);

        /// <summary>A phone reporting this much memory or less counts as weak.</summary>
        public const int WeakMemoryMegabytes = 3500;
        public const int WeakProcessors = 4;

        public QualityTier(TierLevel level, float renderScale, float shadowDistance, int maxFrameRate, float particleScale, float decorationDensity)
        {
            Level = level;
            RenderScale = renderScale;
            ShadowDistance = shadowDistance;
            MaxFrameRate = maxFrameRate;
            ParticleScale = particleScale;
            DecorationDensity = decorationDensity;
        }

        public TierLevel Level { get; }
        /// <summary>Share of the screen's pixels the scene is drawn at.</summary>
        public float RenderScale { get; }
        /// <summary>0 means no real-time shadows.</summary>
        public float ShadowDistance { get; }
        /// <summary>The cap, whatever the player asks for.</summary>
        public int MaxFrameRate { get; }
        /// <summary>Share of each effect burst that is made.</summary>
        public float ParticleScale { get; }
        /// <summary>Share of the scenery pieces that are drawn (0..1); gameplay objects are never thinned.</summary>
        public float DecorationDensity { get; }

        public static QualityTier Of(TierLevel level) => level == TierLevel.Low ? Low : Standard;

        /// <summary>The player's choice first (0 automatic, 1 Low, 2 Standard), then a model on the
        /// exception list, then the numbers of the phone, and Low whenever the phone cannot say. A
        /// computer is Standard. The reason says which rule decided, for the log.</summary>
        public static QualityTier Choose(int playerChoice, string model, bool mobile, int memoryMegabytes,
            int processors, string gpu, IReadOnlyList<DeviceException> exceptions, out string reason, System.Func<TierLevel, QualityTier> tiers = null)
        {
            QualityTier T(TierLevel level) => (tiers != null ? tiers(level) : null) ?? Of(level);
            if (playerChoice == 1) { reason = "the player chose Low"; return T(TierLevel.Low); }
            if (playerChoice == 2) { reason = "the player chose Standard"; return T(TierLevel.Standard); }
            if (!mobile) { reason = "not a phone"; return T(TierLevel.Standard); }
            if (exceptions != null && !string.IsNullOrEmpty(model))
                foreach (var one in exceptions)
                    if (model.IndexOf(one.ModelContains, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        reason = "on the exception list: " + one.ModelContains;
                        return T(one.Level);
                    }
            if (memoryMegabytes <= 0 || processors <= 0) { reason = "the phone did not say what it has"; return T(TierLevel.Low); }
            if (memoryMegabytes <= WeakMemoryMegabytes) { reason = memoryMegabytes + " MB of memory"; return T(TierLevel.Low); }
            if (processors <= WeakProcessors) { reason = processors + " processor cores"; return T(TierLevel.Low); }
            if (WeakGpu(gpu)) { reason = "weak graphics chip " + gpu; return T(TierLevel.Low); }
            reason = "memory, cores and graphics are enough";
            return T(TierLevel.Standard);
        }

        /// <summary>Old chip families that cannot carry the water and the effects at a steady rate.</summary>
        public static bool WeakGpu(string gpu)
        {
            if (string.IsNullOrEmpty(gpu)) return false;
            foreach (var family in new[] { "Mali-4", "Mali-T6", "Mali-T7", "Adreno (TM) 3", "Adreno (TM) 4", "PowerVR SGX", "VideoCore" })
                if (gpu.IndexOf(family, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
