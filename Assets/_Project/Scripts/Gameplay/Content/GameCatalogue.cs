using System.Collections.Generic;
using Game.Core.Run;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Content
{
    /// <summary>The levels and the things to wear, in order.</summary>
    public sealed class GameCatalogue : ScriptableObject
    {
        public List<LevelDefinition> levels = new List<LevelDefinition>();
        public List<CosmeticDefinition> cosmetics = new List<CosmeticDefinition>();
        /// <summary>Ids that once existed and were taken out. A saved profile may still name them, so
        /// an id is never reused for something else; the content check fails if one comes back.</summary>
        public List<string> retiredIds = new List<string>();

        /// <summary>Null when there is none with that id.</summary>
        public CosmeticDefinition Cosmetic(string id) =>
            string.IsNullOrEmpty(id) ? null : cosmetics.Find(one => one != null && one.id == id);
    }
}
