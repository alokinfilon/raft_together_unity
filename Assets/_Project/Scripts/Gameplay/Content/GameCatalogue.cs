using System.Collections.Generic;
using Game.Gameplay.Vehicle;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Content
{
    /// <summary>Every piece of authored content, in order, and the ids that were taken out. A
    /// definition not listed here, or reached from something listed, is reported by the content check.</summary>
    public sealed class GameCatalogue : ScriptableObject
    {
        [SerializeField, FormerlySerializedAs("levels")] List<LevelDefinition> _levels = new List<LevelDefinition>();
        [SerializeField, FormerlySerializedAs("cosmetics")] List<CosmeticDefinition> _cosmetics = new List<CosmeticDefinition>();
        [SerializeField] List<RaftDefinition> _rafts = new List<RaftDefinition>();
        [SerializeField] List<HazardDefinition> _hazards = new List<HazardDefinition>();
        [SerializeField] List<PickupDefinition> _pickups = new List<PickupDefinition>();
        [SerializeField] List<TuningProfile> _tunings = new List<TuningProfile>();
        [SerializeField] List<TutorialDefinition> _tutorials = new List<TutorialDefinition>();
        [SerializeField] List<QualityTierDefinition> _tiers = new List<QualityTierDefinition>();
        [SerializeField] List<DeviceTierException> _deviceExceptions = new List<DeviceTierException>();
        [SerializeField, FormerlySerializedAs("retiredIds")] List<string> _retiredIds = new List<string>();

        public IReadOnlyList<LevelDefinition> Levels => _levels;
        public IReadOnlyList<CosmeticDefinition> Cosmetics => _cosmetics;
        public IReadOnlyList<RaftDefinition> Rafts => _rafts;
        public IReadOnlyList<HazardDefinition> Hazards => _hazards;
        public IReadOnlyList<PickupDefinition> Pickups => _pickups;
        public IReadOnlyList<TuningProfile> Tunings => _tunings;
        public IReadOnlyList<TutorialDefinition> Tutorials => _tutorials;
        public IReadOnlyList<QualityTierDefinition> Tiers => _tiers;
        /// <summary>Models that need a given tier whatever their numbers say; empty until one is measured wrong.</summary>
        public IReadOnlyList<DeviceTierException> DeviceExceptions => _deviceExceptions;
        /// <summary>Ids that once existed and were taken out. A saved profile may still name them, so
        /// an id is never reused for something else; the content check fails if one comes back.</summary>
        public IReadOnlyList<string> RetiredIds => _retiredIds;

        /// <summary>Null when there is none with that id.</summary>
        public CosmeticDefinition Cosmetic(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var one in _cosmetics)
                if (one != null && one.Id == id) return one;
            return null;
        }

        /// <summary>Null when there is none with that id.</summary>
        public LevelDefinition Level(string id)
        {
            foreach (var one in _levels)
                if (one != null && one.Id == id) return one;
            return null;
        }
    }
}
