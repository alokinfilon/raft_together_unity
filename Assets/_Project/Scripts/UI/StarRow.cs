using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Three stars in a row, the first few lit. Earned and not earned differ by shape of
    /// light and dark, and the number is also written wherever it matters.</summary>
    public sealed class StarRow
    {
        public const int Count = 3;

        readonly Image[] _stars = new Image[Count];
        public RectTransform Root { get; }

        public StarRow(Transform parent, string name, float size)
        {
            Root = Ui.Node(parent, name);
            Root.sizeDelta = new Vector2(size * Count * 1.1f, size);
            for (var index = 0; index < Count; index++)
            {
                var star = Ui.Node(Root, "Star" + index).gameObject.AddComponent<Image>();
                star.raycastTarget = false;
                star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                star.rectTransform.pivot = new Vector2(0f, 0.5f);
                star.rectTransform.sizeDelta = new Vector2(size, size);
                star.rectTransform.anchoredPosition = new Vector2(index * size * 1.1f, 0f);
                _stars[index] = star;
            }
            Show(0);
        }

        public void Show(int earned)
        {
            for (var index = 0; index < Count; index++) _stars[index].sprite = Art.Star(index < earned);
        }
    }
}
