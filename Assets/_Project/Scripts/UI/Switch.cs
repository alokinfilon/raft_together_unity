using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>A row with its name on the left and a switch on the right. Where the knob sits
    /// says whether it is on, not only the colour.</summary>
    public sealed class Switch
    {
        static readonly Color Off = new Color(0.3f, 0.35f, 0.42f);
        static readonly Color On = new Color(0.2f, 0.68f, 0.25f);

        public bool Value { get; private set; }

        readonly Image _track;
        readonly RectTransform _knob;

        public Switch(Transform parent, string name, string label, Action<bool> changed)
        {
            var button = Ui.Button(parent, name, 1, new Vector2(760f, 96f), null);
            var text = Ui.Label(button.transform, "Name", 42, null, TextAnchor.MiddleLeft);
            text.text = label;
            Ui.Stretch(text.rectTransform).offsetMin = new Vector2(32f, 0f);
            _track = Ui.Node(button.transform, "Track").gameObject.AddComponent<Image>();
            _track.sprite = Art.Panel;
            _track.type = Image.Type.Sliced;
            _track.raycastTarget = false;
            Ui.Pin(_track.rectTransform, new Vector2(1f, 0.5f), new Vector2(-32f, 0f), new Vector2(120f, 56f));
            var knob = Ui.Node(_track.transform, "Knob").gameObject.AddComponent<Image>();
            knob.sprite = Art.Pip(true);
            knob.raycastTarget = false;
            _knob = knob.rectTransform;
            button.onClick.AddListener(() =>
            {
                Show(!Value);
                changed(Value);
            });
            Show(false);
        }

        public void Show(bool value)
        {
            Value = value;
            _track.color = value ? On : Off;
            Ui.Pin(_knob, new Vector2(value ? 1f : 0f, 0.5f), new Vector2(value ? -6f : 6f, 0f), new Vector2(46f, 46f));
        }
    }
}
