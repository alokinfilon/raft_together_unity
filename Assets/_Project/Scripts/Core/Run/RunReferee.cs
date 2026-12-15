using System;
using System.Collections.Generic;
using Game.Core.Common;
using Game.Core.Intent;

namespace Game.Core.Run
{
    /// <summary>The one judge of a run: contacts, timers and the outcome. It is the only one that
    /// asks for Recovering, Won or Lost. Time is counted in ticks, so a pause freezes it.</summary>
    public sealed class RunReferee
    {
        /// <summary>TakeRespawn's answer when there is nothing to do. -1 means "to the start".</summary>
        public const int NoRespawn = -2;
        const double Epsilon = 0.0001;
        const double ActionCost = 20;
        const double ActionCooldown = 2;

        public int HitCount { get; private set; }
        public int PickupCount { get; private set; }
        public int CheckpointIndex { get; private set; } = -1;
        /// <summary>Null until the run is won or lost.</summary>
        public RunResult Result { get; private set; }
        /// <summary>Hits that lose the run; 0 means no limit.</summary>
        public int AttemptLimit => _rules.AttemptLimit;
        public double CountdownLeftSeconds { get; private set; }

        readonly RunRules _rules;
        readonly EnergyModel _energy;
        readonly RunStateMachine _machine;
        readonly RunEvents _events;
        readonly RunId _runId;
        readonly string _levelId;
        readonly ILog _log;
        List<ContactReport> _reports = new List<ContactReport>();
        List<ContactReport> _judging = new List<ContactReport>();
        readonly HashSet<int> _collected = new HashSet<int>();
        readonly HashSet<RunOutcome> _forced = new HashSet<RunOutcome>();
        readonly List<PickupCollected> _pickups = new List<PickupCollected>();
        bool _finishReached;
        int _respawn = NoRespawn;
        /// <summary>Ticks spent in the countdown or the current recovery.</summary>
        int _timerTicks;
        int _playTicks;
        double _playSeconds;
        int _shownEnergy;
        int _lastActionSerial;
        double _actionCooldown;
        bool _actionPending;

        public RunReferee(RunRules rules, EnergyModel energy, RunStateMachine machine, RunEvents events,
            RunId runId, string levelId, ILog log)
        {
            _rules = rules;
            _energy = energy;
            _machine = machine;
            _events = events;
            _runId = runId;
            _levelId = levelId;
            _log = log;
            CountdownLeftSeconds = rules.CountdownSeconds;
            _shownEnergy = Whole(energy.Value);
        }

        /// <summary>Removes the control the rules do not allow. The action press always passes.</summary>
        public RaftIntent Gate(RaftIntent raw)
        {
            switch (_machine.Phase)
            {
                case RunPhase.Active:
                    return new RaftIntent(raw.Steer, raw.Thrust && _energy.CanThrust, raw.ActionSerial);
                case RunPhase.Recovering:
                    return new RaftIntent(raw.Steer, false, raw.ActionSerial);
                default:
                    return new RaftIntent(0, false, raw.ActionSerial);
            }
        }

        /// <summary>Kept until the next step. Ignored unless the run is being played.</summary>
        public void Report(ContactReport contact)
        {
            if (Playing) _reports.Add(contact);
        }

        /// <summary>For development tools. Judged like any other fact, and only while Active.</summary>
        public bool Force(RunOutcome outcome)
        {
            if (_machine.Phase != RunPhase.Active)
            {
                _log.Write(LogCategory.Run, LogLevel.Warning, $"Forced {outcome} refused in {_machine.Phase}");
                return false;
            }
            _forced.Add(outcome);
            return true;
        }

        /// <summary>The checkpoint to put the raft back at, once, or NoRespawn.</summary>
        public int TakeRespawn()
        {
            var at = _respawn;
            _respawn = NoRespawn;
            return at;
        }

        public bool TakeAction()
        {
            var due = _actionPending;
            _actionPending = false;
            return due;
        }

        /// <summary>Runs after the physics step of the tick. It asks for one phase change at most.</summary>
        public void Step(int tick, double deltaSeconds, RaftIntent applied)
        {
            if (_machine.Phase == RunPhase.Countdown)
            {
                _lastActionSerial = applied.ActionSerial;
                CountDown(deltaSeconds);
                AnnounceEnergy();
            }
            else if (Playing) Judge(tick, deltaSeconds, applied);
        }

        bool Playing => _machine.Phase == RunPhase.Active || _machine.Phase == RunPhase.Recovering;

        static int Whole(double energy) => (int)Math.Ceiling(energy - Epsilon);

        void CountDown(double deltaSeconds)
        {
            _timerTicks++;
            CountdownLeftSeconds = Math.Max(0, _rules.CountdownSeconds - _timerTicks * deltaSeconds);
            if (CountdownLeftSeconds > Epsilon) return;
            _timerTicks = 0;
            _machine.TryMove(RunPhase.Active);
        }

        void Judge(int tick, double deltaSeconds, RaftIntent applied)
        {
            var recovering = _machine.Phase == RunPhase.Recovering;
            _playTicks++;
            _playSeconds += deltaSeconds;
            _energy.Consume(deltaSeconds, applied.Thrust);
            if (_actionCooldown > 0) _actionCooldown = Math.Max(0, _actionCooldown - deltaSeconds);
            var actionFired = false;
            if (!recovering && applied.ActionSerial != _lastActionSerial)
            {
                _lastActionSerial = applied.ActionSerial;
                if (_actionCooldown <= 0 && _energy.Value >= ActionCost)
                {
                    _energy.Add(-ActionCost);
                    _actionCooldown = ActionCooldown;
                    _actionPending = true;
                    actionFired = true;
                }
            }
            else if (recovering) _lastActionSerial = applied.ActionSerial;

            // the order contacts arrived in must not matter
            var contacts = _reports;
            _reports = _judging;
            _reports.Clear();
            _judging = contacts;
            contacts.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : a.EntityId.CompareTo(b.EntityId));

            _pickups.Clear();
            HazardHit? hit = null;
            CheckpointReached? checkpoint = null;
            var blasted = false;
            foreach (var contact in contacts)
            {
                switch (contact.Kind)
                {
                    case ContactKind.Pickup:
                        if (!_collected.Add(contact.EntityId)) break;
                        PickupCount++;
                        _energy.Add(contact.EnergyDelta);
                        _pickups.Add(new PickupCollected(contact.EntityId, contact.EnergyDelta, tick));
                        break;
                    case ContactKind.Hazard:
                    case ContactKind.OutOfBounds:
                        if (contact.Kind == ContactKind.OutOfBounds) _respawn = CheckpointIndex;
                        // recovering is a grace period, and one tick holds one hit
                        if (!recovering && hit == null)
                        {
                            HitCount++;
                            _energy.Add(contact.EnergyDelta);
                            hit = new HazardHit(contact.EntityId, HitCount, contact.EnergyDelta);
                        }
                        break;
                    case ContactKind.Blast:
                        // back to the checkpoint, and no try is used up. One blast until the raft is moved.
                        if (_respawn != NoRespawn) break;
                        _respawn = CheckpointIndex;
                        if (hit == null)
                        {
                            hit = new HazardHit(contact.EntityId, HitCount, 0);
                            blasted = true;
                        }
                        break;
                    case ContactKind.Checkpoint:
                        if (contact.CheckpointIndex <= CheckpointIndex) break;
                        CheckpointIndex = contact.CheckpointIndex;
                        checkpoint = new CheckpointReached(CheckpointIndex, contact.EntityId, tick);
                        break;
                    case ContactKind.Finish:
                        _finishReached = true;
                        break;
                }
            }

            // announced by the step that reaches it, and only by that step
            var had = Result;
            Decide(recovering, hit != null, blasted, deltaSeconds);

            foreach (var info in _pickups) _events.PickupCollected.Publish(info);
            if (hit != null) _events.HazardHit.Publish(hit.Value);
            if (checkpoint != null) _events.CheckpointReached.Publish(checkpoint.Value);
            AnnounceEnergy();
            if (actionFired) _events.ActionUsed.Publish(tick);
            if (had == null && Result != null) _events.RunFinished.Publish(Result);
        }

        void Decide(bool recovering, bool wasHit, bool blasted, double deltaSeconds)
        {
            if (recovering)
            {
                // a finish reached now stays remembered until the run is Active again
                _timerTicks++;
                if (_timerTicks * deltaSeconds + Epsilon >= _rules.RecoverySeconds)
                {
                    _timerTicks = 0;
                    _machine.TryMove(RunPhase.Active);
                }
                return;
            }
            var win = _finishReached || _forced.Contains(RunOutcome.Won);
            var lose = _forced.Contains(RunOutcome.Lost)
                || (wasHit && !blasted && _rules.AttemptLimit > 0 && HitCount >= _rules.AttemptLimit)
                || (_rules.EmptyEnergyEndsRun && _energy.Value <= 0);
            _forced.Clear();
            if (win && (_rules.WinBeatsFail || !lose)) End(RunOutcome.Won);
            else if (lose) End(RunOutcome.Lost);
            else if (wasHit)
            {
                _timerTicks = 0;
                _machine.TryMove(RunPhase.Recovering);
            }
        }

        void End(RunOutcome outcome)
        {
            if (!_machine.TryMove(outcome == RunOutcome.Won ? RunPhase.Won : RunPhase.Lost)) return;
            _respawn = NoRespawn;
            Result = new RunResult
            {
                RunId = _runId,
                LevelId = _levelId,
                Outcome = outcome,
                Ticks = _playTicks,
                Seconds = _playSeconds,
                HitCount = HitCount,
                PickupCount = PickupCount,
                CheckpointIndex = CheckpointIndex,
                Stars = StarRating.Rate(outcome, HitCount, _playSeconds, _rules.Stars),
            };
        }

        void AnnounceEnergy()
        {
            var now = Whole(_energy.Value);
            if (now == _shownEnergy) return;
            _shownEnergy = now;
            _events.EnergyChanged.Publish(new EnergyChange(_energy.Value, _energy.Maximum));
        }
    }
}
