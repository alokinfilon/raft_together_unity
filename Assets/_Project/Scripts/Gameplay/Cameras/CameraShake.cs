using UnityEngine;

namespace Game.Gameplay.Cameras
{
    /// <summary>A decaying offset from impulses. Impulses add up to a cap; the offset fades on the
    /// time it is given, so a paused game freezes it; the whole thing is scaled by a factor that is
    /// zero when the player asked for a calmer screen.</summary>
    public sealed class CameraShake
    {
        const float Frequency = 42f;

        float _time, _duration, _strength, _phase;

        /// <summary>1 is full; 0 shows nothing at all.</summary>
        public float Factor { get; set; } = 1f;
        public bool IsShaking => _time > 0f;

        public void Add(float strength, float duration)
        {
            if (!(strength > 0f) || !(duration > 0f)) return;
            _strength = Mathf.Min(1f, Mathf.Max(_strength, strength));
            _duration = Mathf.Max(_duration, duration);
            _time = _duration;
        }

        public void Clear() => _time = _duration = _strength = 0f;

        public void Step(float delta)
        {
            if (_time <= 0f) return;
            _time = Mathf.Max(0f, _time - delta);
            _phase += delta * Frequency;
            if (_time <= 0f) _strength = _duration = 0f;
        }

        /// <summary>The offset in the camera's own right and up directions.</summary>
        public Vector2 Offset()
        {
            if (_time <= 0f || _duration <= 0f || Factor <= 0f) return Vector2.zero;
            var decay = _time / _duration;
            var amount = _strength * decay * decay * Factor;
            return new Vector2(Mathf.Sin(_phase) * amount, Mathf.Cos(_phase * 1.37f) * amount * 0.6f);
        }
    }
}
