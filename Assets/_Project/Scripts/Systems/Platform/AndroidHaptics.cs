using Game.Core.Ports;
using UnityEngine;

namespace Game.Systems.Platform
{
    /// <summary>A short touch-feedback buzz through the window's own view. It needs no permission, and
    /// it follows the player's system setting for touch feedback, so a phone with that off stays quiet.
    /// Anywhere else it does nothing.</summary>
    public sealed class AndroidHaptics : IHaptics
    {
        // android.view.HapticFeedbackConstants: KEYBOARD_TAP, VIRTUAL_KEY, LONG_PRESS
        const int Tap = 3, Key = 1, Long = 0;

        public void Pulse(HapticKind kind)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var constant = kind == HapticKind.Light ? Tap : kind == HapticKind.Medium ? Key : Long;
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                using (var view = window.Call<AndroidJavaObject>("getDecorView"))
                    view.Call<bool>("performHapticFeedback", constant);
            }
            catch (System.Exception)
            {
            }
#endif
        }
    }
}
