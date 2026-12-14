using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Game.Systems.Input
{
    /// <summary>Holds the collector and feeds it from the keyboard. Fingers reach it through the
    /// on-screen controls of the HUD.</summary>
    public sealed class DeviceControls : MonoBehaviour
    {
        public IntentCollector Collector { get; } = new IntentCollector();

        void Update()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            SteerKey(keys.aKey, "a", -1f);
            SteerKey(keys.leftArrowKey, "left", -1f);
            SteerKey(keys.dKey, "d", 1f);
            SteerKey(keys.rightArrowKey, "right", 1f);
            ThrustKey(keys.wKey, "w");
            ThrustKey(keys.spaceKey, "space");
            ThrustKey(keys.upArrowKey, "up");
            if (keys.eKey.wasPressedThisFrame) Collector.PressAction();
        }

        void SteerKey(KeyControl key, string origin, float value)
        {
            if (key.wasPressedThisFrame) Collector.Steer(origin, value);
            if (key.wasReleasedThisFrame) Collector.Steer(origin, 0f);
        }

        void ThrustKey(KeyControl key, string origin)
        {
            if (key.wasPressedThisFrame) Collector.Thrust(origin, true);
            if (key.wasReleasedThisFrame) Collector.Thrust(origin, false);
        }
    }
}
