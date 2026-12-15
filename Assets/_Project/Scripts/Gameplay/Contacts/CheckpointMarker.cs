using Game.Core.Run;
using UnityEngine;
using UnityEngine.Serialization;

namespace Game.Gameplay.Contacts
{
    /// <summary>A point the raft can be put back at.</summary>
    public sealed class CheckpointMarker : ContactZone
    {
        [SerializeField, FormerlySerializedAs("index")] int _index;

        /// <summary>Its place in the course, from 0.</summary>
        public int Index => _index;

        public override ContactReport MakeReport() =>
            new ContactReport(ContactKind.Checkpoint, EntityId, 0, _index);
    }
}
