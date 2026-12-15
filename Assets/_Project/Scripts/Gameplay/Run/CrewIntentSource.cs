using Game.Core.Intent;
using Game.Gameplay.Vehicle;
using UnityEngine;

namespace Game.Gameplay.Run
{
    /// <summary>Remembers what the player's source said this tick, so the crew can read it without
    /// asking the source again. It is the first source of a run.</summary>
    public sealed class LeaderTap : IIntentSource
    {
        readonly IIntentSource _inner;
        int _tick = -1;

        public LeaderTap(IIntentSource inner) => _inner = inner;

        /// <summary>What the player wanted at the last sample.</summary>
        public RaftIntent Last { get; private set; }

        public RaftIntent Sample(int tick)
        {
            if (tick != _tick)
            {
                _tick = tick;
                Last = _inner.Sample(tick);
            }
            return Last;
        }

        public void Reset()
        {
            _inner.Reset();
            _tick = -1;
            Last = default;
        }
    }

    /// <summary>One crew mate. It rows with the player: it takes a seat beside the player's rider,
    /// and when the player pushes it pushes too, in strokes, a little late and not every time. It
    /// never sets a course of its own, so the player stays the one who steers the raft. All its
    /// choices come from a seed, so a level plays the same way each time.</summary>
    public sealed class CrewIntentSource : IIntentSource
    {
        /// <summary>Seconds a stroke lasts, and the rest between strokes.</summary>
        const float StrokeSeconds = 0.9f, RestSeconds = 0.45f;
        /// <summary>How quickly the crew mate follows the player's rider, a share a second.</summary>
        const float Follow = 5f;
        const float SteerGain = 4f;
        /// <summary>It pushes only when its rider is within this many radians of its seat.</summary>
        const float Aim = 0.35f;
        /// <summary>The seats, in radians from the player's rider.</summary>
        static readonly float[] Seats = { 0.6f, -0.6f, 1.2f };

        readonly LeaderTap _leader;
        readonly RaftMotor _motor;
        readonly int _rider;
        readonly System.Random _random;
        readonly float _skill;
        readonly float _delay;
        float _followed;
        float _clock;
        float _strokeLeft, _restLeft;
        float _side = 1f;
        bool _thrustingBefore;
        float _wantsSince = -1f;

        /// <summary>The crew mate that sits in this rider's place (1 to 3).</summary>
        public CrewIntentSource(LeaderTap leader, RaftMotor motor, int rider, int seed)
        {
            _leader = leader;
            _motor = motor;
            _rider = rider;
            _random = new System.Random(seed);
            _skill = 0.7f + 0.25f * (float)_random.NextDouble();
            _delay = 0.15f + 0.25f * (float)_random.NextDouble();
            _side = rider == 3 ? 1f : Mathf.Sign(Seats[rider - 1]);
            _restLeft = (float)_random.NextDouble() * RestSeconds;
        }

        /// <summary>The seat for a crew mate, for placing riders before the run starts.</summary>
        public static float SeatOf(int rider) => Seats[Mathf.Clamp(rider - 1, 0, Seats.Length - 1)];

        public RaftIntent Sample(int tick)
        {
            var delta = Time.fixedDeltaTime;
            _clock += delta;
            var lead = _motor.AngleOf(0);
            // trails the player's rider a little, as a person would
            _followed = Mathf.LerpAngle(_followed * Mathf.Rad2Deg, lead * Mathf.Rad2Deg,
                1f - Mathf.Exp(-Follow * delta)) * Mathf.Deg2Rad;
            var seat = _rider == 3 ? 1.2f * _side : Seats[_rider - 1];
            var wanted = _followed + seat;
            var error = Mathf.DeltaAngle(_motor.AngleOf(_rider) * Mathf.Rad2Deg, wanted * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            var steer = Mathf.Clamp(error * SteerGain * _skill, -1f, 1f);

            // the player pushing is what starts a stroke, after the crew mate has noticed
            var leading = _leader.Last.Thrust;
            if (leading && _wantsSince < 0f) _wantsSince = _clock;
            if (!leading) _wantsSince = -1f;
            var noticed = _wantsSince >= 0f && _clock - _wantsSince >= _delay;

            var thrust = false;
            if (noticed)
            {
                if (_strokeLeft > 0f)
                {
                    _strokeLeft -= delta;
                    thrust = Mathf.Abs(error) < Aim;
                    if (_strokeLeft <= 0f) _restLeft = RestSeconds * (0.6f + 0.8f * (float)_random.NextDouble());
                }
                else
                {
                    _restLeft -= delta;
                    if (_restLeft <= 0f)
                    {
                        // now and then a stroke is missed
                        if (_random.NextDouble() < _skill) _strokeLeft = StrokeSeconds;
                        else _restLeft = RestSeconds;
                        if (_rider == 3) _side = -_side; // the odd rower changes sides, so the push evens out
                    }
                }
            }
            else _strokeLeft = 0f;
            _thrustingBefore = thrust;
            return new RaftIntent(steer, thrust);
        }

        public void Reset()
        {
            _strokeLeft = 0f;
            _wantsSince = -1f;
            _thrustingBefore = false;
        }

        /// <summary>For tests: whether the last sample was a push.</summary>
        public bool WasPushing => _thrustingBefore;
    }
}
