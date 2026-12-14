using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace Game.Systems.Input
{
    /// <summary>Feeds the collector from keys, fingers and the mouse, and draws plain stand-in
    /// buttons: two steering arrows at the bottom left, thrust at the bottom right. The real HUD
    /// replaces the drawing in the screens phase.</summary>
    public sealed class DeviceControls : MonoBehaviour
    {
        const int Mouse = -2;
        const int Nobody = -1;

        public IntentCollector Collector { get; } = new IntentCollector();

        int _steerFinger = Nobody;
        int _thrustFinger = Nobody;
        float _steerValue;
        Texture2D _disc;

        /// <summary>One design unit in pixels: the layout is made for a screen 720 high.</summary>
        static float Unit => Screen.height / 720f;
        static Rect SteerArea => new Rect(0f, 0f, 400f * Unit, 260f * Unit);
        static Vector2 ThrustCentre => new Vector2(Screen.width - 150f * Unit, 150f * Unit);
        static float ThrustRadius => 100f * Unit;

        void Update()
        {
            var keys = Keyboard.current;
            if (keys != null)
            {
                SteerKey(keys.aKey, "a", -1f);
                SteerKey(keys.leftArrowKey, "left", -1f);
                SteerKey(keys.dKey, "d", 1f);
                SteerKey(keys.rightArrowKey, "right", 1f);
                ThrustKey(keys.wKey, "w");
                ThrustKey(keys.spaceKey, "space");
                ThrustKey(keys.upArrowKey, "up");
                if (keys.eKey.wasPressedThisFrame) Collector.PressAction();
            }

            var touch = Touchscreen.current;
            if (touch != null)
            {
                foreach (var finger in touch.touches)
                {
                    var phase = finger.phase.ReadValue();
                    if (phase == TouchPhase.None) continue;
                    // a tap can begin and end between two frames
                    Finger(finger.touchId.ReadValue(), finger.position.ReadValue(),
                        finger.press.wasPressedThisFrame,
                        phase == TouchPhase.Ended || phase == TouchPhase.Canceled);
                }
            }

            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && (touch == null || !Application.isMobilePlatform))
            {
                var button = mouse.leftButton;
                Finger(Mouse, mouse.position.ReadValue(), button.wasPressedThisFrame, button.wasReleasedThisFrame);
            }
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

        /// <summary>Each control belongs to one finger at a time.</summary>
        void Finger(int id, Vector2 at, bool pressed, bool released)
        {
            if (pressed)
            {
                if (_steerFinger == Nobody && SteerArea.Contains(at)) _steerFinger = id;
                else if (_thrustFinger == Nobody && Vector2.Distance(at, ThrustCentre) <= ThrustRadius)
                {
                    _thrustFinger = id;
                    Collector.Thrust("screen", true);
                }
            }
            if (id == _steerFinger)
            {
                // the finger's side of the middle steers fully that way; it may slide across
                var from = at.x - SteerArea.center.x;
                _steerValue = released || Mathf.Abs(from) < 8f * Unit ? 0f : Mathf.Sign(from);
                Collector.Steer("screen", _steerValue);
                if (released) _steerFinger = Nobody;
            }
            if (id == _thrustFinger && released)
            {
                _thrustFinger = Nobody;
                Collector.Thrust("screen", false);
            }
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus) Release();
        }

        void OnDisable() => Release();

        void Release()
        {
            _steerFinger = _thrustFinger = Nobody;
            _steerValue = 0f;
            Collector.Reset();
        }

        void OnGUI()
        {
            if (_disc == null) _disc = Disc();
            var middle = SteerArea.center.x;
            Button(new Vector2(middle - 100f * Unit, 130f * Unit), 92f * Unit, "<", _steerValue < 0f);
            Button(new Vector2(middle + 100f * Unit, 130f * Unit), 92f * Unit, ">", _steerValue > 0f);
            Button(ThrustCentre, ThrustRadius, "PUSH", _thrustFinger != Nobody);
        }

        /// <summary>centre is measured from the bottom left, as the input is.</summary>
        void Button(Vector2 centre, float radius, string label, bool held)
        {
            var area = new Rect(centre.x - radius, Screen.height - centre.y - radius, radius * 2f, radius * 2f);
            var before = GUI.color;
            GUI.color = held ? new Color(0.05f, 0.3f, 0.6f, 0.85f) : new Color(0.09f, 0.47f, 0.9f, 0.7f);
            GUI.DrawTexture(area, _disc);
            GUI.color = Color.white;
            var style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.RoundToInt(radius * (label.Length > 1 ? 0.4f : 0.9f)),
            };
            GUI.Label(area, label, style);
            GUI.color = before;
        }

        static Texture2D Disc()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var from = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size, size) / 2f);
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(size / 2f - from)));
                }
            texture.Apply();
            return texture;
        }
    }
}
