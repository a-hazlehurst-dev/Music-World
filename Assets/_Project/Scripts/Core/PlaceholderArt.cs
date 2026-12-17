using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// Generates simple shapes at runtime so the prototype needs no art assets.
    /// Every sprite is 1 world unit across; scale the GameObject to resize.
    /// </summary>
    public static class PlaceholderArt
    {
        static Sprite _square;
        static Sprite _circle;
        static Sprite _ring;
        static Texture2D _white;

        public static Sprite Square => _square != null ? _square : (_square = MakeSquare());
        public static Sprite Circle => _circle != null ? _circle : (_circle = MakeCircle(64, 0f));
        public static Sprite Ring => _ring != null ? _ring : (_ring = MakeCircle(256, 0.96f));

        /// <summary>A 1x1 white texture for IMGUI backgrounds.</summary>
        public static Texture2D White
        {
            get
            {
                if (_white == null)
                {
                    _white = new Texture2D(1, 1);
                    _white.SetPixel(0, 0, Color.white);
                    _white.Apply();
                }
                return _white;
            }
        }

        public static SpriteRenderer CreateShape(string name, Sprite sprite, Color color, Transform parent,
            Vector3 localPosition, Vector2 size, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        static Sprite MakeSquare()
        {
            var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        }

        /// <summary>Filled circle, or a ring when innerRadius (0-1) is above zero.</summary>
        static Sprite MakeCircle(int size, float innerRadius)
        {
            var tex = new Texture2D(size, size) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - r, dy = y + 0.5f - r;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                    float outer = Mathf.Clamp01((1f - d) * r);
                    float inner = innerRadius > 0f ? Mathf.Clamp01((d - innerRadius) * r) : 1f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, outer * inner);
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }
    }
}
