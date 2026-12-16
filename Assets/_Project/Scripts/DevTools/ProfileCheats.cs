using System;
using System.Collections.Generic;
using Game.Core.Ports;
using Game.Core.Run;

namespace Game.DevTools
{
    /// <summary>Progress shortcuts for the dev panel. A win is written through the same rule a real win
    /// goes through (<see cref="IProfileRepository.ApplyRunResult"/>, with a new run id each), so the
    /// profile owner stays the only writer and nothing here can make a state a real run could not.</summary>
    public static class ProfileCheats
    {
        /// <summary>A recorded win for each of the first <paramref name="count"/> levels. Returns how many were written.</summary>
        public static int Unlock(IProfileRepository profile, IReadOnlyList<string> levelIds, int count)
        {
            var written = 0;
            for (var index = 0; index < levelIds.Count && index < count; index++)
            {
                var result = new RunResult
                {
                    RunId = new RunId(Guid.NewGuid().ToByteArray()), LevelId = levelIds[index],
                    Outcome = RunOutcome.Won, Seconds = 60, Stars = 1, CheckpointIndex = -1,
                };
                if (profile.ApplyRunResult(result)) written++;
            }
            if (written > 0) profile.Commit(CommitReason.Milestone);
            return written;
        }

        public static int UnlockAll(IProfileRepository profile, IReadOnlyList<string> levelIds) =>
            Unlock(profile, levelIds, levelIds.Count);

        /// <summary>Erases the progress, as the reset in the settings does but without asking twice.</summary>
        public static bool Reset(IProfileRepository profile) => profile.Reset();
    }
}
