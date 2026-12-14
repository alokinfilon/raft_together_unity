using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>Makes the pieces of a screen. Sizes are in units of a screen 1920 by 1080.</summary>
    public static class Ui
    {
        public static readonly Color ButtonColour = new Color(0.16f, 0.24f, 0.34f, 0.95f);
        public static readonly Color CardColour = new Color(0.1f, 0.16f, 0.23f, 1f);
        public static readonly Color Warning = new Color(1f, 0.85f, 0.4f);

        static Font _font;
        public static Font Font => _font != null ? _font : _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static RectTransform Node(Transform parent, string name)
        {
            var node = new GameObject(name, typeof(RectTransform));
            node.transform.SetParent(parent, false);
            return (RectTransform)node.transform;
        }

        /// <summary>Fills the parent.</summary>
        public static RectTransform Stretch(RectTransform node)
        {
            node.anchorMin = Vector2.zero;
            node.anchorMax = Vector2.one;
            node.offsetMin = node.offsetMax = Vector2.zero;
            return node;
        }

        /// <summary>Held to one point of the parent: anchor is 0 to 1 from the bottom left, and
        /// offset is from there to the same point of the node.</summary>
        public static RectTransform Pin(RectTransform node, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            node.anchorMin = node.anchorMax = node.pivot = anchor;
            node.anchoredPosition = offset;
            node.sizeDelta = size;
            return node;
        }

        public static Image Fill(Transform parent, string name, Color colour, bool blocks = false)
        {
            var image = Node(parent, name).gameObject.AddComponent<Image>();
            Stretch(image.rectTransform);
            image.color = colour;
            image.raycastTarget = blocks;
            return image;
        }

        public static Text Label(Transform parent, string name, int size, Color? colour = null,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            var text = Node(parent, name).gameObject.AddComponent<Text>();
            text.font = Font;
            text.fontSize = size;
            text.color = colour ?? Color.white;
            text.alignment = align;
            text.raycastTarget = false;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public static void Outline(Text text, Color colour, float width)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = colour;
            outline.effectDistance = new Vector2(width, -width);
        }

        public static Button Button(Transform parent, string name, int fontSize, Vector2 size, Action pressed)
        {
            var image = Node(parent, name).gameObject.AddComponent<Image>();
            image.sprite = Art.Panel;
            image.type = Image.Type.Sliced;
            image.color = ButtonColour;
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var label = Label(image.transform, "Text", fontSize);
            Stretch(label.rectTransform);
            image.rectTransform.sizeDelta = size;
            Size(image.gameObject, size.x, size.y);
            if (pressed != null) button.onClick.AddListener(() => pressed());
            return button;
        }

        public static void SetText(this Button button, string text) => button.GetComponentInChildren<Text>().text = text;

        /// <summary>The size a layout group gives this piece. Zero leaves it to the piece.</summary>
        public static void Size(GameObject node, float width, float height)
        {
            var element = node.GetComponent<LayoutElement>();
            if (element == null) element = node.AddComponent<LayoutElement>();
            if (width > 0f) element.preferredWidth = element.minWidth = width;
            if (height > 0f) element.preferredHeight = element.minHeight = height;
        }

        /// <summary>A column in the middle of the parent, as tall as what it holds.</summary>
        public static RectTransform Column(Transform parent, float width, float spacing)
        {
            var node = Node(parent, "Column");
            Pin(node, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 0f));
            var layout = node.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var fit = node.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return node;
        }

        /// <summary>Covers the parent with a picture, cut at the edges rather than stretched.</summary>
        public static void Picture(Transform parent, string resource)
        {
            var texture = Resources.Load<Texture2D>(resource);
            var image = Node(parent, "Backdrop").gameObject.AddComponent<RawImage>();
            Stretch(image.rectTransform);
            image.texture = texture;
            if (texture == null)
            {
                image.color = CardColour;
                return;
            }
            var fit = image.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = (float)texture.width / texture.height;
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }
    }
}
