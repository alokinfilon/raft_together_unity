using Game.Core.Run;
using Game.Gameplay.Level;
using Game.Gameplay.Vehicle;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Content
{
    /// <summary>What makes a level. It holds its prefab directly, so every level's prefab is
    /// resident as soon as the catalogue is (see decision 0002). Only one is ever instantiated.</summary>
    public sealed class LevelDefinition : ContentDefinition
    {
        [SerializeField, FormerlySerializedAs("displayName")] string _displayName;
        [SerializeField, FormerlySerializedAs("nameKey")] string _nameKey;
        [SerializeField, FormerlySerializedAs("thumbnail")] Texture2D _thumbnail;
        [SerializeField, FormerlySerializedAs("alwaysOpen")] bool _alwaysOpen;
        [SerializeField, FormerlySerializedAs("tuning")] TuningProfile _tuning;
        [SerializeField, FormerlySerializedAs("raft")] RaftDefinition _raft;
        [SerializeField, FormerlySerializedAs("prefab")] LevelRoot _prefab;
        [SerializeField, FormerlySerializedAs("starMaxHits")] int _starMaxHits = 5;
        [SerializeField, FormerlySerializedAs("starParSeconds")] float _starParSeconds;
        [SerializeField] LevelTargets _targets = new LevelTargets();
        [SerializeField] TutorialDefinition _tutorial;

        public string DisplayName => _displayName;
        /// <summary>The key of the name the player reads.</summary>
        public string NameKey => _nameKey;
        /// <summary>The picture in the level list; may be empty.</summary>
        public Texture2D Thumbnail => _thumbnail;
        public bool AlwaysOpen => _alwaysOpen;
        public TuningProfile Tuning => _tuning;
        public RaftDefinition Raft => _raft;
        public LevelRoot Prefab => _prefab;
        /// <summary>The second star: finish with no more hits than this.</summary>
        public int StarMaxHits => _starMaxHits;
        /// <summary>The third star: finish within this many seconds. 0 means no third star.</summary>
        public float StarParSeconds => _starParSeconds;

        /// <summary>The band and ranges this level is measured against (phase 25).</summary>
        public LevelTargets Targets => _targets ?? new LevelTargets();
        /// <summary>The tutorial played on this level for a first-time player; may be empty.</summary>
        public TutorialDefinition Tutorial => _tutorial;

        public StarTargets StarTargets() => new StarTargets { MaxHits = _starMaxHits, ParSeconds = _starParSeconds };
    }
}
