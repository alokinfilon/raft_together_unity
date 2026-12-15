namespace Game.Core.Tutorial
{
    /// <summary>Decides whether a run shows the tutorial. It runs for a first-time player, and when the
    /// player asked to see it again; never for a returning one, so an upgrade does not interrupt anybody.
    /// The replay request lives in memory only.</summary>
    public sealed class TutorialGate
    {
        string _replay = "";

        /// <summary>True if the replay for this tutorial was asked and has not been finished or cleared.</summary>
        public bool ReplayRequested(string tutorialId) => tutorialId.Length > 0 && _replay == tutorialId;

        public void RequestReplay(string tutorialId) => _replay = tutorialId ?? "";

        /// <summary>Called when the tutorial finishes, is skipped, or the player leaves for the menu.</summary>
        public void ClearReplay() => _replay = "";

        /// <summary><paramref name="tutorialId"/> is empty for a level without one.</summary>
        public bool ShouldRun(string tutorialId, bool hasMilestone, bool anyLevelCompleted)
        {
            if (string.IsNullOrEmpty(tutorialId)) return false;
            if (ReplayRequested(tutorialId)) return true;
            return !hasMilestone && !anyLevelCompleted;
        }
    }
}
