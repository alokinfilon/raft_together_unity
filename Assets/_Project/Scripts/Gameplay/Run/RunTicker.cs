using System.Collections.Generic;
using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Run
{
    /// <summary>The only gameplay object stepped by the physics loop. Unity delivers the contacts
    /// of a physics step after FixedUpdate, so the judging of tick N runs at the start of the next
    /// one, first. One intent source for each rider.</summary>
    public sealed class RunTicker : MonoBehaviour, IContactSink
    {
        /// <summary>The run clock: ticks stepped so far. Wall time is never used for rules.</summary>
        public int Tick { get; private set; }
        /// <summary>The first rider's intent in force for the current tick.</summary>
        public RaftIntent Applied { get; private set; }

        RunStateMachine _machine;
        RunReferee _referee;
        RaftMotor _motor;
        IReadOnlyList<IIntentSource> _sources;
        RaftIntent[] _intents;
        bool _postDue;
        bool _stopped = true;

        public void Construct(RunStateMachine machine, RunReferee referee, RaftMotor motor,
            IReadOnlyList<IIntentSource> sources)
        {
            _machine = machine;
            _referee = referee;
            _motor = motor;
            _sources = sources;
            _intents = new RaftIntent[sources.Count];
            Tick = 0;
            _postDue = false;
            _stopped = false;
        }

        public void Report(ContactReport contact) => _referee?.Report(contact);

        public void Stop()
        {
            _stopped = true;
            _postDue = false;
        }

        void FixedUpdate() => Step(Time.fixedDeltaTime);

        /// <summary>One tick, up to the physics step.</summary>
        public void Step(float delta)
        {
            if (_stopped) return;
            if (_postDue)
            {
                _postDue = false;
                // thrust by any rider costs the raft's shared energy
                var thrust = false;
                foreach (var one in _intents) thrust |= one.Thrust;
                _referee.Step(Tick, delta, new RaftIntent(Applied.Steer, thrust, Applied.ActionSerial));
            }
            var phase = _machine.Phase;
            if (phase != RunPhase.Countdown && phase != RunPhase.Active && phase != RunPhase.Recovering) return;
            Tick++;
            for (var index = 0; index < _sources.Count; index++)
                _intents[index] = _referee.Gate(_sources[index].Sample(Tick));
            if (_referee.TakeRespawn() != RunReferee.NoRespawn)
            {
                _motor.Respawn();
                foreach (var source in _sources) source.Reset(); // nothing held carries over
            }
            Applied = _intents[0];
            _motor.Apply(_intents, delta);
            if (_referee.TakeAction()) _motor.ApplyBurst();
            _postDue = true;
        }
    }
}
