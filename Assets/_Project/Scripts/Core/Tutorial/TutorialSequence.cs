using System;
using System.Collections.Generic;

namespace Game.Core.Tutorial
{
    public enum TutorialState { Idle, Running, Finished, Skipped }

    /// <summary>Walks the steps while a normal run is played. It observes: it changes no phase, asks for
    /// no outcome, holds no pause and gates no input. Timers run only while the run is Active, it moves at
    /// most one step per tick, and never backwards.</summary>
    public sealed class TutorialSequence
    {
        /// <summary>The rise above the threshold that counts as recovered.</summary>
        public const float RecoverMargin = 0.15f;

        readonly IReadOnlyList<TutorialStep> _steps;
        float _elapsed, _thrustSeconds;
        bool _sawLeft, _sawRight, _sawLow;

        public TutorialState State { get; private set; } = TutorialState.Idle;
        public int Index { get; private set; }
        /// <summary>Counts every change of step, so a view redraws only when it differs.</summary>
        public int Changes { get; private set; }
        /// <summary>True when the last step change came from a timeout, not from the player.</summary>
        public bool LastTimedOut { get; private set; }
        public TutorialStep Current => State == TutorialState.Running ? _steps[Index] : null;
        public bool IsRunning => State == TutorialState.Running;
        public bool IsOver => State == TutorialState.Finished || State == TutorialState.Skipped;

        public TutorialSequence(IReadOnlyList<TutorialStep> steps)
        {
            _steps = steps ?? throw new ArgumentNullException(nameof(steps));
        }

        public void Start()
        {
            if (State != TutorialState.Idle) return;
            if (_steps.Count == 0) { State = TutorialState.Finished; return; }
            State = TutorialState.Running;
            Index = 0;
            Changes++;
            Reset();
        }

        public void Skip()
        {
            if (State == TutorialState.Running || State == TutorialState.Idle) State = TutorialState.Skipped;
        }

        public void Tick(in TutorialFacts facts, float deltaSeconds)
        {
            if (State != TutorialState.Running) return;
            // winning ends it, whichever step it was on
            if (facts.Won) { State = TutorialState.Finished; return; }
            if (facts.Phase != Game.Core.Run.RunPhase.Active) return;
            var step = _steps[Index];
            _elapsed += deltaSeconds;
            if (facts.ThrustGranted) _thrustSeconds += deltaSeconds;
            if (facts.Steer > step.Threshold) _sawRight = true;
            if (facts.Steer < -step.Threshold) _sawLeft = true;
            if (facts.EnergyRatio < step.Threshold) _sawLow = true;

            if (Met(step, facts)) Advance(false);
            else if (step.TimeoutSeconds > 0f && _elapsed >= step.TimeoutSeconds) Advance(true);
        }

        bool Met(TutorialStep step, in TutorialFacts facts)
        {
            switch (step.Condition)
            {
                case TutorialCondition.Thrust: return _thrustSeconds >= step.Threshold;
                case TutorialCondition.SteerBothWays: return _sawLeft && _sawRight;
                case TutorialCondition.EnergyDipAndRecover:
                    return _sawLow && facts.EnergyRatio >= step.Threshold + RecoverMargin;
                case TutorialCondition.Collect: return facts.Pickups >= step.Threshold;
                default: return false; // Finish waits for a win
            }
        }

        void Advance(bool timedOut)
        {
            LastTimedOut = timedOut;
            if (Index + 1 >= _steps.Count)
            {
                State = TutorialState.Finished;
                return;
            }
            Index++;
            Changes++;
            Reset();
        }

        void Reset()
        {
            _elapsed = _thrustSeconds = 0f;
            _sawLeft = _sawRight = _sawLow = false;
        }
    }
}
