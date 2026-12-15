using System;
using System.Collections.Generic;
using Game.Core.Intent;
using Game.Core.Ports;

namespace Game.Systems.Input
{
    /// <summary>Dead zone and curve for steering. The defaults ship; the settings can change them.</summary>
    public static class InputConditioning
    {
        public const float DeadZone = 0.15f;
        /// <summary>1 is linear; higher is gentler near the middle.</summary>
        public const float Curve = 1f;

        public static float Steer(float raw) => Steer(raw, DeadZone, Curve);

        public static float Steer(float raw, float deadZone, float curve)
        {
            var size = Math.Min(Math.Abs(raw), 1f);
            if (size <= deadZone) return 0f;
            return Math.Sign(raw) * (float)Math.Pow((size - deadZone) / (1f - deadZone), curve);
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
        Func<float> _deadZone = () => InputConditioning.DeadZone;
        Func<float> _curve = () => InputConditioning.Curve;
        Func<float> _sensitivity = () => 1f;

        /// <summary>Where the dead zone and curve come from, read at every sample.</summary>
        public void Tune(Func<float> deadZone, Func<float> curve, Func<float> sensitivity = null)
        {
            _deadZone = deadZone ?? _deadZone;
            _curve = curve ?? _curve;
            _sensitivity = sensitivity ?? _sensitivity;
        }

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
            var steer = Math.Max(-1f, Math.Min(1f, (Strongest(_right) - Strongest(_left)) * _sensitivity()));
            var intent = new RaftIntent(InputConditioning.Steer(steer, _deadZone(), _curve()), _tapped || _thrust.Count > 0, _serial);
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
