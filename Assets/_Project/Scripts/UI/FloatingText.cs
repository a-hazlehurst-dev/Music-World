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
            public int FontSize;
        }

        static readonly List<Entry> Entries = new List<Entry>();
        static GUIStyle _bubbleStyle;
        static GUIStyle _popupStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Entries.Clear();

        /// <summary>A speech bubble that follows a character, e.g. "I LOVE THIS!".</summary>
        public static void Bubble(Transform follow, string text, Color textColor, float life = 2.2f, int fontSize = 18)
        {
            Entries.Add(new Entry
            {
                Follow = follow, Position = follow.position, Text = text, Color = textColor,
                Life = life, IsBubble = true, FontSize = fontSize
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
                float t = e.Age / e.Life;
                Vector3 world = e.Position + Vector3.up * (e.IsBubble ? 0.75f : 0.5f + t * 0.8f);
                Vector3 screen = cam.WorldToScreenPoint(world);
                if (screen.z < 0f) continue;

                // IMGUI's y axis points down; screen space points up.
                Vector2 guiPos = new Vector2(screen.x, Screen.height - screen.y);
                float alpha = t < 0.75f ? 1f : 1f - (t - 0.75f) / 0.25f;
                var style = e.IsBubble ? _bubbleStyle : _popupStyle;
                style.fontSize = Mathf.RoundToInt(e.FontSize * uiScale);
                var content = new GUIContent(e.Text);
                Vector2 size = style.CalcSize(content);
                var rect = new Rect(guiPos.x - size.x * 0.5f, guiPos.y - size.y, size.x, size.y);

                var old = GUI.color;
                if (e.IsBubble)
                {
                    GUI.color = new Color(1f, 1f, 1f, alpha);
                    // Little tail under the bubble.
                    GUI.DrawTexture(new Rect(guiPos.x - 4 * uiScale, rect.yMax - 2, 8 * uiScale, 8 * uiScale), PlaceholderArt.White);
                    style.normal.textColor = e.Color;
                    GUI.Label(rect, content, style);
                }
                else
                {
                    // Cheap outline: draw the text offset in black first.
                    style.normal.textColor = new Color(0f, 0f, 0f, alpha * 0.8f);
                    GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), content, style);
                    style.normal.textColor = new Color(e.Color.r, e.Color.g, e.Color.b, alpha);
                    GUI.Label(rect, content, style);
                }
                GUI.color = old;
            }
        }

        static void EnsureStyles()
        {
            if (_bubbleStyle != null) return;
            _bubbleStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                padding = new RectOffset(10, 10, 5, 5),
                wordWrap = false
            };
            _bubbleStyle.normal.background = PlaceholderArt.White;
            _popupStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                wordWrap = false
            };
        }
    }
}
