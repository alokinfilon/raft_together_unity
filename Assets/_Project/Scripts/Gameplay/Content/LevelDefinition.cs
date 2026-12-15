using System.Collections.Generic;
using Game.Core.Run;
using Game.Gameplay.Level;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Content
{
    /// <summary>What makes a level. It holds its prefab directly, so every level's prefab is
    /// resident as soon as the catalogue is (see decision 0002). Only one is ever instantiated.</summary>
    public sealed class LevelDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        /// <summary>The key of the name the player reads.</summary>
        public string nameKey;
        /// <summary>The picture in the level list; may be empty.</summary>
        public Texture2D thumbnail;
        public bool alwaysOpen;
        public TuningProfile tuning;
        public RaftDefinition raft;
        public LevelRoot prefab;
        /// <summary>The second star: finish with no more hits than this.</summary>
        public int starMaxHits = 5;
        /// <summary>The third star: finish within this many seconds. 0 means no third star.</summary>
        public float starParSeconds;

        public StarTargets StarTargets() => new StarTargets { MaxHits = starMaxHits, ParSeconds = starParSeconds };
    }
}
