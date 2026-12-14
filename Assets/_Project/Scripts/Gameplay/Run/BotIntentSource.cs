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

        IReadOnlyList<Vector3> _path;
        RaftMotor _motor;

        public void Bind(IReadOnlyList<Vector3> path, RaftMotor motor)
        {
            _path = path;
            _motor = motor;
            Next = 1;
        }

        public void Unbind()
        {
            _path = null;
            _motor = null;
        }

        public RaftIntent Sample(int tick)
        {
            if (_motor == null || _path == null || _path.Count < 2) return default;
            var at = _motor.Position;
            if (Vector3.Distance(at, _path[Next]) > Lost) Next = Nearest(at);
            while (Next < _path.Count - 1 && Vector3.Distance(at, _path[Next]) < Reached) Next++;
            var aim = (_path[Next] - at).normalized;
            var sliding = _motor.Velocity - aim * Vector3.Dot(_motor.Velocity, aim);
            var to = aim - sliding * Damping;
            var ahead = _motor.Forward;
            var right = new Vector3(ahead.z, 0f, -ahead.x);
            // the rider goes opposite to where the raft should go
            var wanted = Mathf.Atan2(-Vector3.Dot(to, right), Vector3.Dot(to, ahead));
            var error = Mathf.DeltaAngle(_motor.RiderAngle * Mathf.Rad2Deg, wanted * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            return new RaftIntent(Mathf.Clamp(error * SteerGain, -1f, 1f), Mathf.Abs(error) < Aim);
        }

        public void Reset() { } // it holds no input

        int Nearest(Vector3 at)
        {
            var best = 1;
            for (var index = 2; index < _path.Count; index++)
                if (Vector3.Distance(at, _path[index]) < Vector3.Distance(at, _path[best])) best = index;
            return best;
        }
    }
}
