using Unity.Profiling;

namespace Game.Gameplay.Run
{
    /// <summary>Named spans for the profiler: what a tick costs, and where. They cost nothing when no
    /// profiler is attached.</summary>
    public static class RunMarkers
    {
        public static readonly ProfilerMarker Tick = new ProfilerMarker("Raft.RunTick");
        public static readonly ProfilerMarker Referee = new ProfilerMarker("Raft.RefereeAndContacts");
        public static readonly ProfilerMarker Spawners = new ProfilerMarker("Raft.Spawners");
        public static readonly ProfilerMarker PoolPrewarm = new ProfilerMarker("Raft.PoolPrewarm");
    }
}
