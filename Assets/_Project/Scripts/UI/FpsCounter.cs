using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>Frames a second, small in the bottom left corner of every screen. Switched on and off in Options.</summary>
    public class FpsCounter : MonoBehaviour
    {
        const string ShownKey = "MusicWorld.ShowFps";
        /// <summary>On to begin with. Remembered between sessions, like the sound options.</summary>
        public static bool Shown
        {
            get => PlayerPrefs.GetInt(ShownKey, 1) == 1;
            set => PlayerPrefs.SetInt(ShownKey, value ? 1 : 0);
        }

        /// <summary>Seconds each reading is averaged over, so the number can be read.</summary>
        const float Every = 0.5f;
        float _time;
        int _frames;
        string _text = "";
        GUIStyle _box, _label;

        void Update()
        {
            // Real time, so it carries on while the game is paused.
            _time += Time.unscaledDeltaTime;
            _frames++;
            if (_time < Every) return;
            _text = $"{Mathf.RoundToInt(_frames / _time)} fps";
            _time = 0f;
            _frames = 0;
        }

        /// <summary>Called by the HUD at the very end of its drawing, on its own canvas (this high), so the counter's on
        /// top of every screen.</summary>
        public void Draw(float canvasHeight)
        {
            if (Event.current.type != EventType.Repaint || _text == "" || !Shown) return;
            if (_box == null)
            {
                _box = new GUIStyle { border = new RectOffset(6, 6, 6, 6) };
                _box.normal.background = PlaceholderArt.RoundedTexture(16, 6);
                _label = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleCenter, wordWrap = false };
                _label.normal.textColor = Color.white;
                Palette.NoHover(_label);
            }
            var rect = new Rect(12f, canvasHeight - 42f, 84f, 30f);
            var old = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.16f, 0.17f, 0.22f, 0.8f);
            GUI.Box(rect, GUIContent.none, _box);
            GUI.backgroundColor = old;
            GUI.Label(rect, _text, _label);
        }
    }
}
