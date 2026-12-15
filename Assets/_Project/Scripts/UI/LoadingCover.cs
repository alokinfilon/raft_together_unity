using Game.Core.Ports;
using Game.Core.App;
using UnityEngine;

namespace Game.UI
{
    /// <summary>Covers the screen while loading and blocks touches.</summary>
    public sealed class LoadingCover
    {
        readonly GameObject _root;
        readonly RectTransform _bar;

        public LoadingCover(Transform parent, ITextSource texts)
        {
            var root = Ui.Stretch(Ui.Node(parent, "Loading"));
            _root = root.gameObject;
            Ui.Fill(root, "Cover", new Color(0.07f, 0.11f, 0.16f), true);
            var label = Ui.Label(root, "Text", 56);
            label.text = texts.Text("common.loading");
            Ui.Stretch(label.rectTransform);
            var track = Ui.Node(root, "Track");
            Ui.Pin(track, new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(640f, 20f));
            Ui.Fill(track, "Back", new Color(1f, 1f, 1f, 0.15f));
            _bar = Ui.Fill(track, "Bar", new Color(0.55f, 1f, 0.35f)).rectTransform;
            Show(false);
        }

        public bool IsShown => _root.activeSelf;

        public void Show(bool shown)
        {
            if (shown) Progress(0f);
            _root.SetActive(shown);
        }

        /// <summary>0 to 1.</summary>
        public void Progress(float fraction) => _bar.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
    }
}
