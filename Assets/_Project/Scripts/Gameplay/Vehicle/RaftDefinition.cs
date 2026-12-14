using UnityEngine;

namespace Game.Gameplay.Vehicle
{
    /// <summary>How one kind of raft handles. Read, never changed, during a run.</summary>
    [CreateAssetMenu(menuName = "Raft/Raft definition")]
    public sealed class RaftDefinition : ScriptableObject
    {
        public string id = "raft.basic.01";
        public RaftMotor prefab;
        public float mass = 10f;
        public float thrustForce = 144f;
        /// <summary>Water drag while pushing.</summary>
        public float drag = 18f;
        /// <summary>Water drag while gliding, so the raft does not stop at once.</summary>
        public float coastDrag = 3f;
        public float maxSpeed = 12f;
    }
}
