using Game.Core.Ports;
using UnityEngine;

namespace Game.Systems.Platform
{
    /// <summary>Asks Android whether power-saving mode is on. Anywhere else, or if the question
    /// fails, the answer is no.</summary>
    public sealed class AndroidPowerProbe : IPowerProbe
    {
        public bool IsPowerSave
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                try
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var manager = activity.Call<AndroidJavaObject>("getSystemService", "power"))
                        return manager.Call<bool>("isPowerSaveMode");
                }
                catch (System.Exception)
                {
                    return false;
                }
#else
                return false;
#endif
            }
        }
    }
}
