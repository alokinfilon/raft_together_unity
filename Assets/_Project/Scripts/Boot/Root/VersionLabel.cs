using UnityEngine;

namespace Game.Boot.Root
{
    /// <summary>Shows that the app started and which build it is. Replaced when the menu arrives.</summary>
    public sealed class VersionLabel : MonoBehaviour
    {
        GUIStyle _style;

        void Awake() => Application.targetFrameRate = 30;

        void OnGUI()
        {
            _style ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            _style.fontSize = Screen.height / 16;
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height),
                $"{Application.productName} {Application.version}", _style);
        }
    }
}
