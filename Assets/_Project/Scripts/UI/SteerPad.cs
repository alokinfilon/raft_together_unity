using Game.Systems.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Two arrow buttons. The finger's side of the middle steers fully that way, and it
    /// may slide from one to the other without lifting.</summary>
    public sealed class SteerPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        /// <summary>Nothing happens this close to the middle, on a pad 400 wide.</summary>
        const float Dead = 8f;
        const int Nobody = int.MinValue;

        public float Value { get; private set; }

        IntentCollector _intent;
        int _finger = Nobody;
        readonly Image[] _arrows = new Image[2];

        public static SteerPad Make(Transform parent, IntentCollector intent)
        {
            var area = Ui.Node(parent, "Steer");
            area.gameObject.AddComponent<Image>().color = Color.clear;
            var pad = area.gameObject.AddComponent<SteerPad>();
            pad._intent = intent;
            for (var side = 0; side < 2; side++)
            {
                var arrow = Ui.Node(area, side == 0 ? "Left" : "Right").gameObject.AddComponent<Image>();
                arrow.sprite = Art.Arrow(side == 0 ? -1f : 1f);
                arrow.raycastTarget = false;
                // centres a quarter in from each side, 130 up, on a 400 pad
                var node = arrow.rectTransform;
                node.anchorMin = new Vector2(side == 0 ? 0.01f : 0.51f, 0.0825f);
                node.anchorMax = new Vector2(side == 0 ? 0.49f : 0.99f, 0.5625f);
                node.offsetMin = node.offsetMax = Vector2.zero;
                pad._arrows[side] = arrow;
            }
            return pad;
        }

        public void OnPointerDown(PointerEventData pointer)
        {
            if (_finger != Nobody) return;
            _finger = pointer.pointerId;
            Follow(pointer);
        }

        public void OnDrag(PointerEventData pointer)
        {
            if (pointer.pointerId == _finger) Follow(pointer);
        }

        public void OnPointerUp(PointerEventData pointer)
        {
            if (pointer.pointerId == _finger) Release();
        }

        /// <summary>Lets go of the finger, so nothing stays held under a menu.</summary>
        public void Release()
        {
            _finger = Nobody;
            Set(0f);
        }

        void OnDisable() => Release();

        void Follow(PointerEventData pointer)
        {
            var area = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, pointer.position,
                    pointer.pressEventCamera, out var at)) return;
            var from = at.x - area.rect.center.x;
            Set(Mathf.Abs(from) < Dead * area.rect.width / 400f ? 0f : Mathf.Sign(from));
        }

        void Set(float next)
        {
            if (next == Value) return;
            Value = next;
            _intent.Steer("screen", next);
            for (var side = 0; side < 2; side++)
            {
                var held = next == (side == 0 ? -1f : 1f);
                _arrows[side].color = held ? new Color(0.75f, 0.75f, 0.75f) : Color.white;
                _arrows[side].rectTransform.localScale = Vector3.one * (held ? 0.94f : 1f);
            }
        }
    }
}
