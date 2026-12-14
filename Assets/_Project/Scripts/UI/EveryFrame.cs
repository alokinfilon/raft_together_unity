using System;
using UnityEngine;

namespace Game.UI
{
    /// <summary>Calls back once a frame with real seconds, so it runs while the game is paused.</summary>
    public sealed class EveryFrame : MonoBehaviour
    {
        public Action<float> Ticked;
        void Update() => Ticked?.Invoke(Time.unscaledDeltaTime);
    }
}
