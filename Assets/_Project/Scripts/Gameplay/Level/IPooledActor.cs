namespace Game.Gameplay.Level
{
    /// <summary>Something that keeps state of its own while it is out and must put it back when it is
    /// returned, so the next use starts as a new one would.</summary>
    public interface IPooledActor
    {
        void ResetForReuse();
    }
}
