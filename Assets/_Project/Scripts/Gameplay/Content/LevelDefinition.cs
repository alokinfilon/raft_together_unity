using System.Collections.Generic;
using Game.Core.Run;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Content
{
    /// <summary>What makes a level. It names its prefab instead of holding it, so only the level
    /// being played is loaded.</summary>
    public sealed class LevelDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public bool alwaysOpen;
        public TuningProfile tuning;
        public RaftDefinition raft;
        /// <summary>Path under a Resources folder.</summary>
        public string prefabPath;
    }
}
