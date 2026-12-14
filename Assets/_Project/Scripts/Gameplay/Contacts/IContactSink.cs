using Game.Core.Run;

namespace Game.Gameplay.Contacts
{
    /// <summary>Where the raft tells what happened to it in the world.</summary>
    public interface IContactSink
    {
        void Report(ContactReport contact);
    }
}
