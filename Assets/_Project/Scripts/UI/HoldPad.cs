using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>A round button that stays pressed for as long as its finger stays down.</summary>
    public sealed class HoldPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, ICanvasRaycastFilter
    {
        const int Nobody = int.MinValue;

        public Action<bool> Held;
        public Text Label { get; private set; }

        int _finger = Nobody;
        Image _image;

        public static HoldPad Make(Transform parent, string name, Color fill, bool puff, int fontSize)
        {
            var image = Ui.Node(parent, name).gameObject.AddComponent<Image>();
            image.sprite = Art.Button(fill, puff);
            var pad = image.gameObject.AddComponent<HoldPad>();
            pad._image = image;
            pad.Label = Ui.Label(image.transform, "Text", fontSize);
            var text = Ui.Stretch(pad.Label.rectTransform);
            if (puff) text.anchorMax = new Vector2(1f, 0.55f);
            Ui.Outline(pad.Label, new Color(0f, 0f, 0f, 0.5f), 2f);
            return pad;
        }

        /// <summary>Only the circle answers, not the corners of its square.</summary>
        public bool IsRaycastLocationValid(Vector2 point, Camera eye)
        {
            var area = (RectTransform)transform;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(area, point, eye, out var at)
                && Vector2.Distance(at, area.rect.center) <= area.rect.width / 2f;
        }

        public void OnPointerDown(PointerEventData pointer)
        {
            if (_finger != Nobody) return;
            _finger = pointer.pointerId;
            Show(true);
            Held?.Invoke(true);
        }

        public void OnPointerUp(PointerEventData pointer)
        {
            if (pointer.pointerId == _finger) Release();
        }

        public void Release()
        {
            if (_finger == Nobody) return;
            _finger = Nobody;
            Show(false);
            Held?.Invoke(false);
        }

        void OnDisable() => Release();

        void Show(bool held)
        {
            _image.color = held ? new Color(0.75f, 0.75f, 0.75f) : Color.white;
            transform.localScale = Vector3.one * (held ? 0.94f : 1f);
        }
    }
}
