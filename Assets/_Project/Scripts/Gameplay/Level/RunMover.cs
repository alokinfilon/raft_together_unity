using UnityEngine;

namespace Game.Gameplay.Level
{
    /// <summary>Something the run ticker poses in the pre step of every tick. Where it is depends
    /// on run time alone, so a pause holds it and a retry repeats it.</summary>
    public abstract class RunMover : MonoBehaviour
    {
        /// <summary>For movers, the time there and back or once round.</summary>
        public float periodSeconds = 4f;
        /// <summary>Where in the period it starts, 0 to 1.</summary>
        public float phase;

        public virtual void Construct() => PoseAt(0f);
        public abstract void PoseAt(float runTime);
        /// <summary>Metres a second at the fastest point.</summary>
        public abstract float Speed();
    }
}
