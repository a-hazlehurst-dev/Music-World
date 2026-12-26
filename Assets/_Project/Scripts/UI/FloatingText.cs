using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>
    /// Speech bubbles and damage numbers drawn with IMGUI above world objects.
    /// Call Bubble/Popup from anywhere; BuskingHUD calls Draw each frame.
    /// </summary>
    public static class FloatingText
    {
        sealed class Entry
        {
            public Transform Follow;
            public Vector3 Position;
            public string Text;
            public Color Color;
            public float Age;
            public float Life;
            public bool IsBubble;
            public bool Heart;
            public int FontSize;
            public float Drift; // how far to the side it goes as it rises
        }

        static readonly List<Entry> Entries = new List<Entry>();
        static GUIStyle _bubbleStyle;
        static GUIStyle _popupStyle;
        static GUIStyle _plainStyle;
        static Texture2D _tail;
        static Texture2D _heart;

        const float BubbleHeight = 1.75f; // world units above a character's feet
        const float PopupHeight = 1.15f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Entries.Clear();

        /// <summary>A speech bubble that follows a character, e.g. "I LOVE THIS!".</summary>
        /// <param name="delay">Seconds before it appears, for back-and-forth conversations.</param>
        public static void Bubble(Transform follow, string text, Color textColor, float life = 2.2f, int fontSize = 18,
            bool heart = false, float delay = 0f)
        {
            Entries.Add(new Entry
            {
                Follow = follow, Position = follow.position, Text = text, Color = textColor,
                Life = life, IsBubble = true, Heart = heart, FontSize = fontSize, Age = -delay
            });
        }

        /// <summary>A small number or word that floats up and fades, e.g. damage dealt.</summary>
        public static void Popup(Vector3 worldPosition, string text, Color color, int fontSize = 16)
        {
            Entries.Add(new Entry
            {
                Position = worldPosition + new Vector3(Random.Range(-0.2f, 0.2f), 0.3f, 0f),
                Text = text, Color = color, Life = 0.8f, FontSize = fontSize
            });
        }

        /// <summary>A sleeper's "z": it drifts slowly up and a little to the side as it fades.</summary>
        public static void Zs(Vector3 worldPosition, string text, int fontSize)
        {
            Entries.Add(new Entry
            {
                Position = worldPosition + new Vector3(Random.Range(-0.1f, 0.15f), 0f, 0f),
                Text = text, Color = new Color(0.82f, 0.88f, 1f), Life = 2f, FontSize = fontSize, Drift = 0.35f
            });
        }

        public static void Clear() => Entries.Clear();

        public static void Tick(float deltaTime)
        {
            for (int i = Entries.Count - 1; i >= 0; i--)
            {
                var e = Entries[i];
                e.Age += deltaTime;
                if (e.Follow != null) e.Position = e.Follow.position;
                if (e.Age >= e.Life) Entries.RemoveAt(i);
            }
        }

        /// <summary>Draws all entries. Call inside OnGUI with GUI.matrix at identity.</summary>
        public static void Draw(Camera cam, float uiScale)
        {
            if (cam == null) return;
            EnsureStyles();

            foreach (var e in Entries)
            {
                if (e.Age < 0f) continue; // not said yet
                float t = e.Age / e.Life;
                Vector3 world = e.Position + Vector3.up * (e.IsBubble ? BubbleHeight : PopupHeight + t * 0.8f) + new Vector3(e.Drift * t, 0f, 0f);
                Vector3 screen = cam.WorldToScreenPoint(world);
                if (screen.z < 0f) continue;

                // IMGUI's y axis points down; screen space points up.
                Vector2 guiPos = new Vector2(screen.x, Screen.height - screen.y);
                float alpha = t < 0.75f ? 1f : 1f - (t - 0.75f) / 0.25f;
                var style = e.IsBubble ? _bubbleStyle : _popupStyle;
                style.fontSize = Mathf.RoundToInt(e.FontSize * uiScale);
                var content = new GUIContent(e.Text);
                Vector2 size = style.CalcSize(content);
                float heartSize = e.Heart ? size.y * 0.6f : 0f;
                float width = size.x + (e.Heart ? heartSize + 4f * uiScale : 0f);
                // Pop in: a quick scale-up over the first tenth of a second.
                // (Never 0: a zero scale makes GUI.matrix non-invertible, which Unity rejects with an error.)
                float pop = e.IsBubble ? Mathf.Clamp(e.Age / 0.1f, 0.05f, 1f) : 1f;
                var rect = new Rect(guiPos.x - width * 0.5f, guiPos.y - size.y, width, size.y);

                var old = GUI.color;
                var oldMatrix = GUI.matrix;
                if (e.IsBubble)
                {
                    GUIUtility.ScaleAroundPivot(new Vector2(pop, pop), new Vector2(guiPos.x, guiPos.y + 10f * uiScale));
                    GUI.color = new Color(1f, 1f, 1f, alpha);
                    // Tail pointing down at the speaker.
                    float tail = 12f * uiScale;
                    if (_tail != null) GUI.DrawTexture(new Rect(guiPos.x - tail * 0.5f - 6f * uiScale, rect.yMax - 1f, tail, tail), _tail);
                    // Speech bubbles are white: darken the text colour as needed for 4.5:1, and never change on hover.
                    var bubbleText = Palette.Readable(e.Color, Color.white);
                    style.normal.textColor = bubbleText;
                    Palette.NoHover(style);
                    if (e.Heart)
                    {
                        // Bubble background, then the text on the left and a heart after it.
                        GUI.Box(rect, GUIContent.none, _bubbleStyle);
                        _plainStyle.fontSize = style.fontSize;
                        _plainStyle.normal.textColor = bubbleText;
                        Palette.NoHover(_plainStyle);
                        var textRect = new Rect(rect.x, rect.y, size.x, size.y);
                        GUI.Label(textRect, content, _plainStyle);
                        if (_heart != null) GUI.DrawTexture(new Rect(textRect.xMax - 10f, rect.y + (size.y - heartSize) / 2f, heartSize, heartSize), _heart);
                    }
                    else
                    {
                        GUI.Label(rect, content, style);
                    }
                }
                else
                {
                    // A full dark outline all round, so the numbers stand out on any background.
                    style.normal.textColor = new Color(Palette.UiText.r, Palette.UiText.g, Palette.UiText.b, alpha);
                    Palette.NoHover(style);
                    float o = 1.5f * uiScale;
                    GUI.Label(new Rect(rect.x - o, rect.y, rect.width, rect.height), content, style);
                    GUI.Label(new Rect(rect.x + o, rect.y, rect.width, rect.height), content, style);
                    GUI.Label(new Rect(rect.x, rect.y - o, rect.width, rect.height), content, style);
                    GUI.Label(new Rect(rect.x, rect.y + o, rect.width, rect.height), content, style);
                    GUI.Label(new Rect(rect.x + o, rect.y + o, rect.width, rect.height), content, style);
                    style.normal.textColor = new Color(e.Color.r, e.Color.g, e.Color.b, alpha);
                    Palette.NoHover(style);
                    GUI.Label(rect, content, style);
                }
                GUI.color = old;
                GUI.matrix = oldMatrix;
            }
        }

        static Texture2D SpriteToTexture(Sprite sprite) => sprite.texture;

        static void EnsureStyles()
        {
            // Unity can destroy the generated textures (e.g. after leaving play mode or unloading
            // unused assets) while these statics still point at them: rebuild whenever one is gone.
            if (_bubbleStyle != null && _tail != null && _heart != null && _bubbleStyle.normal.background != null) return;
            _bubbleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(14, 14, 7, 7),
                border = new RectOffset(14, 14, 14, 14),
                wordWrap = false
            };
            _bubbleStyle.normal.background = PlaceholderArt.RoundedTexture(32, 14);
            _plainStyle = new GUIStyle(_bubbleStyle);
            _plainStyle.normal.background = null;
            _tail = SpriteToTexture(PlaceholderArt.Triangle);
            _heart = SpriteToTexture(PlaceholderArt.Heart);
            _popupStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                wordWrap = false
            };
        }
    }
}
