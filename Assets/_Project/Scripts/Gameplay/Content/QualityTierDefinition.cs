using Game.Core.App;
using UnityEngine;

namespace Game.Gameplay.Content
{
    /// <summary>The numbers of one quality level, as authored data. It holds rendering numbers only:
    /// no gameplay value is allowed here, so a tier can never change how a level plays.</summary>
    public sealed class QualityTierDefinition : ContentDefinition
    {
        [SerializeField] TierLevel _level;
        [SerializeField] float _renderScale = 1f;
        [SerializeField] float _shadowDistance = 50f;
        [SerializeField] int _maxFrameRate = 60;
        [SerializeField] float _particleScale = 1f;
        [SerializeField] float _decorationDensity = 1f;

        public TierLevel Level => _level;
        public float RenderScale => _renderScale;
        public float ShadowDistance => _shadowDistance;
        public int MaxFrameRate => _maxFrameRate;
        public float ParticleScale => _particleScale;
        public float DecorationDensity => _decorationDensity;

        /// <summary>The ranges a tier may have; the validator and the policy both use them.</summary>
        public bool InRange() =>
            _renderScale >= 0.5f && _renderScale <= 1f
            && _shadowDistance >= 0f && _shadowDistance <= 150f
            && _maxFrameRate >= 20 && _maxFrameRate <= 120
            && _particleScale >= 0f && _particleScale <= 1f
            && _decorationDensity > 0f && _decorationDensity <= 1f;

        public QualityTier ToTier() =>
            new QualityTier(_level, _renderScale, _shadowDistance, _maxFrameRate, _particleScale, _decorationDensity);
    }
}
