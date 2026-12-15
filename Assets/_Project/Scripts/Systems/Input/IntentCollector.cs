using System;
using System.Collections.Generic;
using Game.Core.Intent;
using Game.Core.Ports;

namespace Game.Systems.Input
{
    /// <summary>Shipped defaults for steering.</summary>
    public static class InputConditioning
    {
        public const float DeadZone = 0.15f;
        /// <summary>1 is linear; higher is gentler near the middle.</summary>
        public const float Curve = 1f;

        public static float Steer(float raw)
        {
            var size = Math.Min(Math.Abs(raw), 1f);
            if (size <= DeadZone) return 0f;
            return Math.Sign(raw) * (float)Math.Pow((size - DeadZone) / (1f - DeadZone), Curve);
        }
    }

    /// <summary>Turns presses and releases into intent. State comes only from those edges, so a
    /// reset cannot be undone by a finger still down. Each control says where a press came from:
    /// two keys share an action, and letting go of one must not release the other.</summary>
    public sealed class IntentCollector : IIntentSource, IControlSink
    {
        readonly Dictionary<string, float> _left = new Dictionary<string, float>();
        readonly Dictionary<string, float> _right = new Dictionary<string, float>();
        readonly HashSet<string> _thrust = new HashSet<string>();
        /// <summary>Remembers a tap shorter than a tick.</summary>
        bool _tapped;
        int _serial;

        /// <summary>Negative is left, positive right, zero lets go.</summary>
        public void Steer(string origin, float value)
        {
            if (value < 0f) _left[origin] = -value; else _left.Remove(origin);
            if (value > 0f) _right[origin] = value; else _right.Remove(origin);
        }

        public void Thrust(string origin, bool down)
        {
            if (!down)
            {
                _thrust.Remove(origin);
                return;
            }
            _thrust.Add(origin);
            _tapped = true;
        }

        public void PressAction() => _serial = (_serial + 1) % 256;

        public RaftIntent Sample(int tick)
        {
            var steer = Strongest(_right) - Strongest(_left);
            var intent = new RaftIntent(InputConditioning.Steer(steer), _tapped || _thrust.Count > 0, _serial);
            _tapped = false;
            return intent;
        }

        public void Reset()
        {
            _left.Clear();
            _right.Clear();
            _thrust.Clear();
            _tapped = false;
        }

        static float Strongest(Dictionary<string, float> held)
        {
            var strongest = 0f;
            foreach (var strength in held.Values) strongest = Math.Max(strongest, strength);
            return strongest;
        }
    }
}
