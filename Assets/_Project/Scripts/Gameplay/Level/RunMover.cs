using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Level
{
    /// <summary>Something the run ticker poses in the pre step of every tick. Where it is depends
    /// on run time alone, so a pause holds it and a retry repeats it.</summary>
    public abstract class RunMover : MonoBehaviour, IPooledActor
    {
        [SerializeField, FormerlySerializedAs("periodSeconds")] float _periodSeconds = 4f;
        [SerializeField, FormerlySerializedAs("phase")] float _phase;

        /// <summary>For movers, the time there and back or once round.</summary>
        public float PeriodSeconds => _periodSeconds;
        /// <summary>Where in the period it starts, 0 to 1.</summary>
        public float Phase => _phase;

        /// <summary>The part that moves, and so the one that carries the kinematic body: colliders
        /// below it move with it, and the physics engine is told they are moving.</summary>
        public abstract Transform Moving { get; }

        public virtual void Construct() => PoseAt(0f);
        public virtual void ResetForReuse() => PoseAt(0f);
        public abstract void PoseAt(float runTime);
        /// <summary>Metres a second at the fastest point.</summary>
        public abstract float Speed();
    }
}
