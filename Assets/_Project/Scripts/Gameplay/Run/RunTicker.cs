using System;
using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Intent;
using Game.Core.Run;
using Game.Gameplay.Contacts;
using Game.Gameplay.Level;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Run
{
    /// <summary>The only gameplay object stepped by the physics loop. Unity delivers the contacts
    /// of a physics step after FixedUpdate, so the judging of tick N runs at the start of the next
    /// one, first. One intent source for each rider.</summary>
    public sealed class RunTicker : MonoBehaviour
    {
        /// <summary>The run clock: ticks stepped so far. Wall time is never used for rules.</summary>
        public int Tick { get; private set; }
        /// <summary>The first rider's intent in force for the current tick.</summary>
        public RaftIntent Applied { get; private set; }
        /// <summary>Ticks to wait, the raft held still, before a respawn that is due.</summary>
        public int HoldTicks { get; set; }
        /// <summary>Called when the raft has been put back somewhere.</summary>
        public Action Respawned;

        RunStateMachine _machine;
        RunReferee _referee;
        RaftMotor _motor;
        ContactResolver _contacts;
        IReadOnlyList<IIntentSource> _sources;
        /// <summary>Where each checkpoint puts the raft.</summary>
        IReadOnlyList<Pose> _checkpoints;
        IReadOnlyList<RunMover> _movers;
        IReadOnlyList<Spawner> _spawners;
        RaftIntent[] _intents;
        bool _postDue;
        bool _stopped = true;

        public void Construct(RunStateMachine machine, RunReferee referee, RaftMotor motor,
            ContactResolver contacts, IReadOnlyList<IIntentSource> sources,
            IReadOnlyList<Pose> checkpoints = null, IReadOnlyList<RunMover> movers = null,
            IReadOnlyList<Spawner> spawners = null)
        {
            _machine = machine;
            _referee = referee;
            _motor = motor;
            _contacts = contacts;
            _sources = sources;
            _checkpoints = checkpoints ?? Array.Empty<Pose>();
            _movers = movers ?? Array.Empty<RunMover>();
            _spawners = spawners ?? Array.Empty<Spawner>();
            _intents = new RaftIntent[sources.Count];
            Tick = 0;
            HoldTicks = 0;
            _postDue = false;
            _stopped = false;
        }

        public void Stop()
        {
            _stopped = true;
            _postDue = false;
        }

        /// <summary>Where a long frame is reported. Optional.</summary>
        public ILog Log { get; set; }
        /// <summary>Frames in which the engine had to catch up by the most it allows.</summary>
        public int Hitches { get; private set; }
        int _frame = -1, _ticksThisFrame;

        /// <summary>One fixed step arrived in the given frame. When as many arrive in one frame as the
        /// maximum allowed timestep holds, the frame was a hitch: it is counted and warned about once.
        /// The run goes on without a burst of extra ticks, because the engine itself stops catching up.</summary>
        public void CountTickIn(int frame, int mostPerFrame)
        {
            if (frame != _frame)
            {
                _frame = frame;
                _ticksThisFrame = 0;
            }
            if (++_ticksThisFrame != mostPerFrame) return;
            if (Hitches++ == 0)
                Log?.Write(LogCategory.Physics, LogLevel.Warning, $"a frame needed the most catch-up allowed ({mostPerFrame} ticks)");
        }

        void FixedUpdate()
        {
            CountTickIn(Time.frameCount, Mathf.Max(2, Mathf.RoundToInt(Time.maximumDeltaTime / Time.fixedDeltaTime)));
            Step(Time.fixedDeltaTime);
        }

        /// <summary>One tick, up to the physics step.</summary>
        public void Step(float delta)
        {
            if (_stopped) return;
            using (RunMarkers.Tick.Auto()) StepInner(delta);
        }

        void StepInner(float delta)
        {
            if (_postDue)
            {
                _postDue = false;
                using (RunMarkers.Referee.Auto())
                {
                    _contacts.Flush(_referee);
                    // only the first rider pays for thrust; the crew rows for free but stops with the energy
                    var thrust = _intents.Length > 0 && _intents[0].Thrust;
                    _referee.Step(Tick, delta, new RaftIntent(Applied.Steer, thrust, Applied.ActionSerial));
                }
            }
            var phase = _machine.Phase;
            if (phase != RunPhase.Countdown && phase != RunPhase.Active && phase != RunPhase.Recovering) return;
            Tick++;
            for (var index = 0; index < _sources.Count; index++)
                _intents[index] = _referee.Gate(_sources[index].Sample(Tick));
            var checkpoint = RunReferee.NoRespawn;
            if (HoldTicks > 0)
            {
                HoldTicks--;
                for (var index = 0; index < _intents.Length; index++) _intents[index] = default;
                _motor.Stop();
            }
            else checkpoint = _referee.TakeRespawn();
            if (checkpoint != RunReferee.NoRespawn)
            {
                if (checkpoint >= 0 && checkpoint < _checkpoints.Count)
                    _motor.Teleport(_checkpoints[checkpoint].position, Vector3.zero, null, _checkpoints[checkpoint].rotation.eulerAngles.y);
                else _motor.Respawn();
                foreach (var source in _sources) source.Reset(); // nothing held carries over
                Respawned?.Invoke();
            }
            Applied = _intents[0];
            _motor.Apply(_intents, delta);
            if (_referee.TakeAction()) _motor.ApplyBurst();
            var runTime = Tick * delta;
            foreach (var mover in _movers) mover.PoseAt(runTime);
            using (RunMarkers.Spawners.Auto())
                foreach (var spawner in _spawners) spawner.Tick(runTime);
            _postDue = true;
        }
    }
}
