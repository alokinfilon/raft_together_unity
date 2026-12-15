using UnityEngine;

namespace Game.UI
{
    /// <summary>What one tile of the level list shows.</summary>
    public struct LevelTile
    {
        public string Id, Name, Status;
        public Texture2D Picture;
        public bool Completed, Open;
        /// <summary>The best stars earned here, 0 to 3.</summary>
        public int Stars;
    }
}
