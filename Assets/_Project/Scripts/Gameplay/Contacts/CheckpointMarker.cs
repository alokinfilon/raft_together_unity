using Game.Core.Run;

namespace Game.Gameplay.Contacts
{
    /// <summary>A point the raft can be put back at.</summary>
    public sealed class CheckpointMarker : ContactZone
    {
        /// <summary>Its place in the course, from 0.</summary>
        public int index;

        public override ContactReport MakeReport() =>
            new ContactReport(ContactKind.Checkpoint, EntityId, 0, index);
    }
}
