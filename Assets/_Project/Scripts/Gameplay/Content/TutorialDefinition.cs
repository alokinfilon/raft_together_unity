using System;
using System.Collections.Generic;
using Game.Core.Tutorial;
using UnityEngine;

namespace Game.Gameplay.Content
{
    /// <summary>The steps of a tutorial, as authored data. A run reads it and never writes it; the
    /// per-run progress lives in a <see cref="TutorialSequence"/>.</summary>
    public sealed class TutorialDefinition : ContentDefinition
    {
        [Serializable]
        public sealed class Step
        {
            [SerializeField] string _id;
            [SerializeField] TutorialCondition _condition;
            [SerializeField] float _threshold;
            [SerializeField] float _timeoutSeconds;
            [SerializeField] string _textKey;
            [SerializeField] string _control;
            [SerializeField] string _cueId;

            public string Id => _id;
            public TutorialCondition Condition => _condition;
            public float Threshold => _threshold;
            public float TimeoutSeconds => _timeoutSeconds;
            public string TextKey => _textKey;
            public string Control => _control;
            public string CueId => _cueId;
        }

        [SerializeField] List<Step> _steps = new List<Step>();
        [SerializeField] string _milestoneId = Game.Core.Profile.Milestones.TutorialBasics;

        public IReadOnlyList<Step> Steps => _steps;
        /// <summary>The profile milestone written when it is finished or skipped.</summary>
        public string MilestoneId => _milestoneId;

        /// <summary>Immutable Core values, one per step.</summary>
        public List<TutorialStep> ToSteps()
        {
            var steps = new List<TutorialStep>(_steps.Count);
            foreach (var one in _steps)
                steps.Add(new TutorialStep(one.Id, one.Condition, one.Threshold, one.TimeoutSeconds, one.TextKey, one.Control, one.CueId));
            return steps;
        }
    }
}
