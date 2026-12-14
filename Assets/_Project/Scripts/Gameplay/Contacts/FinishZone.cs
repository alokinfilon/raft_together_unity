using Game.Core.Run;

namespace Game.Gameplay.Contacts
{
    /// <summary>The end of the course.</summary>
    public sealed class FinishZone : ContactZone
    {
        public override ContactReport MakeReport() => new ContactReport(ContactKind.Finish, EntityId);
    }
}
