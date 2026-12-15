using Game.Gameplay.Content;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Vehicle
{
    /// <summary>How one kind of raft handles. Read, never changed, during a run.</summary>
    [CreateAssetMenu(menuName = "Raft/Raft definition")]
    public sealed class RaftDefinition : ContentDefinition
    {
        [SerializeField, FormerlySerializedAs("prefab")] RaftMotor _prefab;
        [SerializeField, FormerlySerializedAs("mass")] float _mass = 10f;
        [SerializeField, FormerlySerializedAs("thrustForce")] float _thrustForce = 144f;
        [SerializeField, FormerlySerializedAs("drag")] float _drag = 18f;
        [SerializeField, FormerlySerializedAs("coastDrag")] float _coastDrag = 3f;
        [SerializeField, FormerlySerializedAs("maxSpeed")] float _maxSpeed = 12f;
        [SerializeField, FormerlySerializedAs("crewShare")] float _crewShare = 0.2f;

        public RaftMotor Prefab => _prefab;
        public float Mass => _mass;
        public float ThrustForce => _thrustForce;
        /// <summary>Water drag while pushing.</summary>
        public float Drag => _drag;
        /// <summary>Water drag while gliding, so the raft does not stop at once.</summary>
        public float CoastDrag => _coastDrag;
        public float MaxSpeed => _maxSpeed;
        /// <summary>How much of the first rider's push each crew mate gives. 0.2 each makes three crew
        /// worth 0.6 of the player.</summary>
        public float CrewShare => _crewShare;
    }
}
