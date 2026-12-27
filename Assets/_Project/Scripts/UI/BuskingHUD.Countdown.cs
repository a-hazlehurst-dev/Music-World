using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>Big numbers counting down the last five seconds of a set.</summary>
    public partial class BuskingHUD
    {
        const int CountdownFrom = 5;
        const float CountdownHeight = 150f;
        GUIStyle _countdown;

        /// <summary>Just text near the top of the screen, clear of the hero, so it takes no clicks. It goes by the set's own time, so
        /// it waits while the game's paused and goes when the set ends early.</summary>
        void DrawCountdown()
        {
            float left = _session.TimeLeft;
            if (NothingToDraw || _session.Asleep || left <= 0f || left > CountdownFrom) return;
            int number = Mathf.CeilToInt(left);
            float since = number - left; // seconds this number's been up

            _countdown ??= new GUIStyle(_title) { alignment = TextAnchor.MiddleCenter, wordWrap = false, fontSize = 120 };
            // Each one lands big, settles, and fades just before the next.
            float size = Mathf.Lerp(1.25f, 1f, since / 0.2f);
            float alpha = Mathf.Clamp01((1f - since) / 0.25f);
            // Under the reporter's bar, whether or not it's there.
            var rect = new Rect(_w / 2f - 150f, 200f, 300f, CountdownHeight);
            var oldMatrix = GUI.matrix;
            GUI.matrix = oldMatrix * Matrix4x4.TRS(rect.center * (1f - size), Quaternion.identity, new Vector3(size, size, 1f)); // about its middle
            var ink = new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, alpha);
            foreach (var offset in CountdownOutline)
                DrawCountdownText(new Rect(rect.x + offset.x, rect.y + offset.y, rect.width, rect.height), number, ink);
            var fill = number > 3 ? Palette.Cream : Palette.Butter;
            DrawCountdownText(rect, number, new Color(fill.r, fill.g, fill.b, alpha));
            GUI.matrix = oldMatrix;
        }

        static readonly Vector2[] CountdownOutline =
        {
            new Vector2(-4f, 0f), new Vector2(4f, 0f), new Vector2(0f, -4f), new Vector2(0f, 4f),
            new Vector2(-3f, -3f), new Vector2(3f, -3f), new Vector2(-3f, 3f), new Vector2(3f, 5f)
        };

        void DrawCountdownText(Rect rect, int number, Color color)
        {
            _countdown.normal.textColor = color;
            GUI.Label(rect, number.ToString(), _countdown);
        }
    }
}
