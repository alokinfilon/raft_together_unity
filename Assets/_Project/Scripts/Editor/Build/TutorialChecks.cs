using System.Collections.Generic;
using Game.Core.Ports;
using Game.Core.Tutorial;
using Game.Gameplay.Content;
using Game.Gameplay.Level;

namespace Game.Editor.Build
{
    /// <summary>The checks on a tutorial and on the level that carries it (phase 22).</summary>
    public static class TutorialChecks
    {
        public static List<string> Definition(TutorialDefinition tutorial, ITextSource texts, LevelRoot root, int attemptLimit)
        {
            var found = new List<string>();
            if (tutorial.Steps.Count == 0) { found.Add("a tutorial with no steps"); return found; }
            if (string.IsNullOrEmpty(tutorial.MilestoneId)) found.Add("no milestone to record completion");
            var ids = new HashSet<string>();
            for (var index = 0; index < tutorial.Steps.Count; index++)
            {
                var step = tutorial.Steps[index];
                var last = index == tutorial.Steps.Count - 1;
                if (string.IsNullOrEmpty(step.Id) || !ids.Add(step.Id)) found.Add($"step {index}: its id is empty or used twice");
                if (string.IsNullOrEmpty(step.TextKey) || texts.Text(step.TextKey) == step.TextKey)
                    found.Add($"step {step.Id}: text key '{step.TextKey}' is not in the text table");
                if (!last && !(step.TimeoutSeconds > 0f)) found.Add($"step {step.Id}: only the last step may have no timeout");
                if (step.TimeoutSeconds < 0f) found.Add($"step {step.Id}: negative timeout");
                if (last != (step.Condition == TutorialCondition.Finish))
                    found.Add($"step {step.Id}: the last step, and only it, waits for the finish");
                switch (step.Condition)
                {
                    case TutorialCondition.Thrust when !(step.Threshold > 0f):
                        found.Add($"step {step.Id}: thrust seconds must be above zero"); break;
                    case TutorialCondition.SteerBothWays when !(step.Threshold > 0f && step.Threshold < 1f):
                        found.Add($"step {step.Id}: the steer threshold must be between 0 and 1"); break;
                    case TutorialCondition.EnergyDipAndRecover when !(step.Threshold > 0f && step.Threshold + TutorialSequence.RecoverMargin < 1f):
                        found.Add($"step {step.Id}: the energy threshold must leave room to recover"); break;
                    case TutorialCondition.Collect when !(step.Threshold >= 1f):
                        found.Add($"step {step.Id}: collect at least one"); break;
                }
                if (step.Condition == TutorialCondition.Collect && root != null && root.Pickups.Count == 0)
                    found.Add($"step {step.Id}: the level has nothing to collect");
            }
            if (attemptLimit != 0) found.Add("the level of a tutorial must allow unlimited attempts");
            return found;
        }
    }
}
