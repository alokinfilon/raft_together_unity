using System.Collections.Generic;
using Game.Core.Intent;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Run
{
    /// <summary>Drives a course by itself, for tests: moves the rider to the side away from the
    /// next point, then pushes. It reads where the raft is and nothing of the rules.</summary>
    public sealed class BotIntentSource : IIntentSource
    {
        /// <summary>How near a point must be before the bot aims for the one after it.</summary>
        const float Reached = 10f;
        /// <summary>Farther than this, the raft has been sent back: aim at the points near it.</summary>
        const float Lost = 30f;
        const float SteerGain = 4f;
        /// <summary>It pushes only when the rider is within this of the wanted side.</summary>
        const float Aim = 1f;
        /// <summary>How much of the current speed it takes off the direction it wants.</summary>
        const float Damping = 0.3f;

        /// <summary>The point being steered for.</summary>
        public int Next { get; private set; } = 1;

        /// <summary>How the bot plays; the defaults are the original steady bot, so existing tests do not move.</summary>
        public BotStyle Style { get; set; } = new BotStyle();

        System.Random _noise;
        RaftIntent[] _late = System.Array.Empty<RaftIntent>();
        int _lateAt;
        float _share;

        IReadOnlyList<Vector3> _path;
        RaftMotor _motor;

        public void Bind(IReadOnlyList<Vector3> path, RaftMotor motor)
        {
            _path = path;
            _motor = motor;
            Next = 1;
            Restart();
        }

        public void Unbind()
        {
            _path = null;
            _motor = null;
        }

        public RaftIntent Sample(int tick) => Delayed(Decide());

        RaftIntent Decide()
        {
            if (_motor == null || _path == null || _path.Count < 2) return default;
            var at = _motor.Position;
            if (Vector3.Distance(at, _path[Next]) > Lost) Next = Nearest(at);
            while (Next < _path.Count - 1 && Vector3.Distance(at, _path[Next]) < Reached) Next++;
            var aimAt = Mathf.Min(Next + Style.LookAheadPoints, _path.Count - 1);
            var aim = (_path[aimAt] - at).normalized;
            var sliding = _motor.Velocity - aim * Vector3.Dot(_motor.Velocity, aim);
            var to = aim - sliding * Damping;
            var ahead = _motor.Forward;
            var right = new Vector3(ahead.z, 0f, -ahead.x);
            // the rider goes opposite to where the raft should go
            var wanted = Mathf.Atan2(-Vector3.Dot(to, right), Vector3.Dot(to, ahead));
            var error = Mathf.DeltaAngle(_motor.RiderAngle * Mathf.Rad2Deg, wanted * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            if (_noise != null && Style.SteerError > 0f) error += (float)(_noise.NextDouble() * 2.0 - 1.0) * Style.SteerError;
            return new RaftIntent(Mathf.Clamp(error * SteerGain, -1f, 1f), Mathf.Abs(error) < Aim && Spend());
        }

        public void Reset() => Restart();

        void Restart()
        {
            _noise = new System.Random(Style.Seed);
            _late = new RaftIntent[Mathf.Max(0, Style.ReactionTicks)];
            _lateAt = 0;
            _share = 0f;
        }

        /// <summary>Pushes only a share of the time it is aimed, evenly spread.</summary>
        bool Spend()
        {
            if (Style.ThrustShare >= 1f) return true;
            _share += Mathf.Max(0f, Style.ThrustShare);
            if (_share < 1f) return false;
            _share -= 1f;
            return true;
        }

        RaftIntent Delayed(RaftIntent now)
        {
            if (_late.Length == 0) return now;
            var before = _late[_lateAt];
            _late[_lateAt] = now;
            _lateAt = (_lateAt + 1) % _late.Length;
            return before;
        }

        int Nearest(Vector3 at)
        {
            var best = 1;
            for (var index = 2; index < _path.Count; index++)
                if (Vector3.Distance(at, _path[index]) < Vector3.Distance(at, _path[best])) best = index;
            return best;
        }
    }
}

namespace Game.Gameplay.Run
{
    /// <summary>How a measuring bot plays. The defaults are the steady bot the tests already use.
    /// All randomness comes from <see cref="Seed"/>, so a measurement can be repeated.</summary>
    public sealed class BotStyle
    {
        /// <summary>How many ticks late it reacts to what it sees.</summary>
        public int ReactionTicks;
        /// <summary>How many path points past the next one it aims at.</summary>
        public int LookAheadPoints;
        /// <summary>Largest aiming mistake in radians, drawn per tick from the seeded generator.</summary>
        public float SteerError;
        /// <summary>The share of aimed ticks on which it pushes: 1 always, 0.5 every other tick.</summary>
        public float ThrustShare = 1f;
        public int Seed = 1;
    }
}
