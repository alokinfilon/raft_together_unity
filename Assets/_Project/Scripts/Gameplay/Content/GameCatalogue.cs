using System.Collections.Generic;
using Game.Core.Run;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Content
{
    /// <summary>The levels of the game, in order.</summary>
    public sealed class GameCatalogue : ScriptableObject
    {
        public const string Path = "Definitions/Catalogue";
        public List<LevelDefinition> levels = new List<LevelDefinition>();
    }
}
