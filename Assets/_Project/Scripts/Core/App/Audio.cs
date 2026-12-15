namespace Game.Core.App
{
    /// <summary>The names of every sound.</summary>
    public static class AudioCues
    {
        public const string UiClick = "ui.click";
        public const string UiBack = "ui.back";
        public const string Countdown = "run.countdown";
        public const string Go = "run.go";
        public const string Checkpoint = "run.checkpoint";
        public const string Win = "run.win";
        public const string Lose = "run.lose";
        public const string HazardBlock = "hazard.block";
        public const string HazardSweeper = "hazard.sweeper";
        public const string HazardOutOfBounds = "hazard.outofbounds";
        public const string PickupEnergy = "pickup.energy";
        public const string Thrust = "raft.thrust";
        public const string MenuMusic = "music.menu";
        public const string RunMusic = "music.run";

        public static readonly string[] All =
        {
            UiClick, UiBack, Countdown, Go, Checkpoint, Win, Lose, HazardBlock, HazardSweeper,
            HazardOutOfBounds, PickupEnergy, Thrust, MenuMusic, RunMusic,
        };
    }

    /// <summary>What the rest of the game asks of the sound: cue ids, never clips.</summary>
    public interface IAudioCues
    {
        void PlaySfx(string cue);
        /// <summary>Asking for the music already playing does not restart it.</summary>
        void PlayMusic(string cue);
        void StopMusic();
        /// <summary>A sound that goes on until stopped. It must be held now and then, or it ends by
        /// itself.</summary>
        IAudioLoop StartLoop(string cue);
        /// <summary>Once a frame: ends the loops no one holds.</summary>
        void Tick();
    }
}
