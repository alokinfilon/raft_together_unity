using System.Collections.Generic;
using UnityEngine;

namespace Game.UI
{
    /// <summary>The flat shapes of the interface, drawn once in code so there are no picture files
    /// to keep in step.</summary>
    public static class Art
    {
        static readonly Dictionary<string, Sprite> Made = new Dictionary<string, Sprite>();
        static readonly Color Rim = new Color(0.93f, 0.76f, 0.5f);
        static readonly Color Blue = new Color(0.09f, 0.47f, 0.9f);
        static readonly Color Gold = new Color(0.98f, 0.72f, 0.12f);

        struct Shape
        {
            public Vector2 Centre;
            public float Radius, Inner;
            public Vector2[] Corners;
            public Color Colour;
        }

        static Shape Disc(float x, float y, float radius, Color colour, float inner = 0f) =>
            new Shape { Centre = new Vector2(x, y), Radius = radius, Inner = inner, Colour = colour };

        /// <summary>A white disc, or a ring when hollow.</summary>
        public static Sprite Pip(bool filled) => Picture(filled ? "disc" : "ring", 64,
            new[] { Disc(32f, 32f, 30f, Color.white, filled ? 0f : 24f) });

        /// <summary>A five-pointed star: gold when earned, dark when not.</summary>
        public static Sprite Star(bool earned)
        {
            var outer = new Vector2[10];
            var inner = new Vector2[10];
            for (var point = 0; point < 10; point++)
            {
                var turn = point * Mathf.PI / 5f;
                var far = point % 2 == 0;
                outer[point] = new Vector2(32f + Mathf.Sin(turn) * (far ? 31f : 13.5f), 33f + Mathf.Cos(turn) * (far ? 31f : 13.5f));
                inner[point] = new Vector2(32f + Mathf.Sin(turn) * (far ? 26f : 11f), 33f + Mathf.Cos(turn) * (far ? 26f : 11f));
            }
            return Picture(earned ? "star_on" : "star_off", 64, new[]
            {
                new Shape { Corners = outer, Colour = earned ? new Color(0.62f, 0.4f, 0.05f) : new Color(0.12f, 0.16f, 0.22f, 0.9f) },
                new Shape { Corners = inner, Colour = earned ? Gold : new Color(0.3f, 0.35f, 0.42f, 0.9f) },
            });
        }

        /// <summary>A rounded square that stretches to any size.</summary>
        public static Sprite Panel
        {
            get
            {
                if (Made.TryGetValue("panel", out var made)) return made;
                const int size = 64;
                const float corner = 20f;
                var texture = New(size);
                for (var y = 0; y < size; y++)
                    for (var x = 0; x < size; x++)
                    {
                        var dx = Mathf.Max(corner - (x + 0.5f), x + 0.5f - (size - corner), 0f);
                        var dy = Mathf.Max(corner - (y + 0.5f), y + 0.5f - (size - corner), 0f);
                        texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(corner - Mathf.Sqrt(dx * dx + dy * dy))));
                    }
                texture.Apply();
                return Made["panel"] = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
                    100f, 0, SpriteMeshType.FullRect, new Vector4(24f, 24f, 24f, 24f));
            }
        }

        /// <summary>A round arrow button; side is -1 for left and 1 for right.</summary>
        public static Sprite Arrow(float side)
        {
            const float r = 88f;
            var outline = new[] { new Vector2(0.55f, 0f), new Vector2(0.02f, 0.52f), new Vector2(0.02f, 0.22f),
                new Vector2(-0.52f, 0.22f), new Vector2(-0.52f, -0.22f), new Vector2(0.02f, -0.22f), new Vector2(0.02f, -0.52f) };
            var corners = new Vector2[outline.Length];
            for (var index = 0; index < outline.Length; index++)
                corners[index] = new Vector2(96f + outline[index].x * side * r, 100f + outline[index].y * r);
            var shapes = Round(r, Blue, new Color(0.35f, 0.68f, 1f, 0.45f), Rim);
            shapes.Add(new Shape { Corners = corners, Colour = Color.white });
            return Picture("arrow" + side, 192, shapes);
        }

        /// <summary>The round push or boost button, with a puff of gas on the push one.</summary>
        public static Sprite Button(Color fill, bool puff)
        {
            const float r = 88f;
            var shine = Color.Lerp(fill, Color.white, 0.35f);
            shine.a = 0.45f;
            var shapes = Round(r, fill, shine, Gold);
            if (puff)
                foreach (var blob in new[] { new Vector3(0.02f, 0.14f, 0.24f), new Vector3(0.27f, 0f, 0.19f),
                             new Vector3(-0.17f, -0.04f, 0.17f), new Vector3(0.07f, -0.11f, 0.21f) })
                    shapes.Add(Disc(96f + blob.x * r, 100f + (0.14f + blob.y) * r, blob.z * r, Color.white));
            return Picture("button" + ColorUtility.ToHtmlStringRGB(fill) + puff, 192, shapes);
        }

        static List<Shape> Round(float r, Color fill, Color shine, Color rim) => new List<Shape>
        {
            Disc(96f, 93f, r, new Color(0f, 0f, 0f, 0.25f)),
            Disc(96f, 100f, r, rim),
            Disc(96f, 100f, r * 0.86f, fill),
            Disc(96f, 100f + r * 0.22f, r * 0.56f, shine),
        };

        static Texture2D New(int size) => new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
        };

        static Sprite Picture(string name, int size, IReadOnlyList<Shape> shapes)
        {
            if (Made.TryGetValue(name, out var made)) return made;
            var texture = New(size);
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    var at = new Vector2(x + 0.5f, y + 0.5f);
                    var colour = Color.clear;
                    foreach (var shape in shapes)
                    {
                        float cover;
                        if (shape.Corners != null) cover = Inside(shape.Corners, at) ? 1f : 0f;
                        else
                        {
                            var from = Vector2.Distance(at, shape.Centre);
                            cover = Mathf.Clamp01(shape.Radius - from);
                            if (shape.Inner > 0f) cover *= Mathf.Clamp01(from - shape.Inner);
                        }
                        var alpha = shape.Colour.a * cover;
                        if (alpha <= 0f) continue;
                        var total = alpha + colour.a * (1f - alpha);
                        var mixed = (shape.Colour * alpha + colour * (colour.a * (1f - alpha))) / total;
                        mixed.a = total;
                        colour = mixed;
                    }
                    pixels[y * size + x] = colour;
                }
            texture.SetPixels(pixels);
            texture.Apply();
            return Made[name] = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        static bool Inside(Vector2[] corners, Vector2 at)
        {
            var inside = false;
            for (int index = 0, last = corners.Length - 1; index < corners.Length; last = index++)
                if (corners[index].y > at.y != corners[last].y > at.y
                    && at.x < Mathf.Lerp(corners[index].x, corners[last].x,
                        Mathf.InverseLerp(corners[index].y, corners[last].y, at.y)))
                    inside = !inside;
            return inside;
        }
    }
}
