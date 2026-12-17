using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.Player;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>
    /// Placeholder UI drawn with IMGUI (no Canvas or prefabs needed):
    /// the in-set HUD, genre buttons, permit briefing, end-of-set tally and upgrade shop.
    /// </summary>
    public class BuskingHUD : MonoBehaviour
    {
        const float RefHeight = 1080f;

        BuskingSession _session;
        Busker _busker;
        Camera _cam;

        GUIStyle _label, _big, _title, _small, _button, _panel;
        float _scale;
        float _w, _h;

        public void Init(BuskingSession session, Busker busker, Camera cam)
        {
            _session = session;
            _busker = busker;
            _cam = cam;
        }

        void OnGUI()
        {
            if (_session == null) return;
            EnsureStyles();

            _scale = Screen.height / RefHeight;
            GUI.matrix = Matrix4x4.identity;
            FloatingText.Draw(_cam, _scale);

            // Lay everything else out on a virtual 1080-high canvas.
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(_scale, _scale, 1f));
            _w = Screen.width / _scale;
            _h = RefHeight;

            DrawTopBar();
            switch (_session.CurrentPhase)
            {
                case BuskingSession.Phase.Playing:
                    DrawGenreButtons();
                    break;
                case BuskingSession.Phase.Briefing:
                    DrawBriefing();
                    break;
                case BuskingSession.Phase.Results:
                    DrawResults();
                    break;
            }
        }

        void DrawTopBar()
        {
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(new Rect(0, 0, _w, 64), PlaceholderArt.White);
            GUI.color = Color.white;

            GUI.Label(new Rect(20, 10, 700, 44),
                $"{_session.LocationName}  ·  {_session.DayName}  ·  Permit {_session.PermitSlot}", _label);

            if (_session.IsPlaying)
            {
                var centre = new GUIStyle(_big) { alignment = TextAnchor.MiddleCenter };
                GUI.Label(new Rect(_w / 2 - 150, 4, 300, 56), _session.Clock, centre);
            }

            var right = new GUIStyle(_label) { alignment = TextAnchor.MiddleRight };
            string setPart = _session.IsPlaying ? $"Tips this set ${_session.SetTips}    " : "";
            var synth = GuitarSynth.Instance;
            if (synth != null)
            {
                GUI.backgroundColor = synth.MusicOn ? new Color(0.5f, 0.9f, 0.5f) : new Color(0.6f, 0.6f, 0.6f);
                if (GUI.Button(new Rect(_w - 210, 8, 195, 48), synth.MusicOn ? "Music: On" : "Music: Off", _button))
                    synth.MusicOn = !synth.MusicOn;
                GUI.backgroundColor = Color.white;
            }

            GUI.Label(new Rect(_w - 1030, 10, 800, 44),
                $"{setPart}Cash ${Career.Cash}    Fans {Career.Fans}", right);
        }

        void DrawGenreButtons()
        {
            const float bw = 190, bh = 64, gap = 14;
            float total = Genres.All.Length * bw + (Genres.All.Length - 1) * gap;
            float x = (_w - total) / 2f;
            float y = _h - bh - 56;

            for (int i = 0; i < Genres.All.Length; i++)
            {
                var g = Genres.All[i];
                bool selected = _busker.CurrentGenre == g;
                Color c = Genres.ColorOf(g);
                GUI.backgroundColor = selected ? c : Color.Lerp(c, Color.gray, 0.6f);
                var rect = new Rect(x + i * (bw + gap), y - (selected ? 8 : 0), bw, bh);
                if (GUI.Button(rect, selected ? $"> [{i + 1}] {g} <" : $"[{i + 1}] {g}", _button))
                    _busker.SetGenre(g);
            }
            GUI.backgroundColor = Color.white;

            int listening = 0;
            foreach (var p in PasserBy.All)
                if (p.CurrentState == PasserBy.State.Listening) listening++;

            var hint = new GUIStyle(_small) { alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(0, _h - 46, _w, 36),
                $"Crowd: {listening}   ·   Everyone secretly likes one style: big coloured numbers mean you've found it. Grey means they don't care.   ·   M: music on/off",
                hint);
        }

        void DrawBriefing()
        {
            var rect = CentredPanel(1100, 840);
            GUILayout.BeginArea(rect, _panel);
            GUILayout.Label("Busking permit", _title);
            GUILayout.Label($"{_session.LocationName}, {_session.DayName}, {_session.PermitSlot}", _big);
            GUILayout.Space(8);
            GUILayout.Label(
                "You can't move: your music does the work. Notes fly at passers-by and wear down their " +
                "resistance. When it hits zero they stop to listen and tip you. Beat someone with a " +
                "critical hit and they become a fan.\n\n" +
                "Pick the style with the buttons or keys 1-4. Each passer-by likes one style: the right " +
                "one hits harder and keeps listeners around, the wrong one makes them wander off. " +
                "Your crowd slows down everyone walking past.", _label);
            GUILayout.Space(10);
            DrawShop();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Start set", _button, GUILayout.Height(70)))
                _session.StartSet();
            GUILayout.EndArea();
        }

        void DrawResults()
        {
            var rect = CentredPanel(1100, 880);
            GUILayout.BeginArea(rect, _panel);
            GUILayout.Label("Set over: time's up on the permit", _title);
            GUILayout.Label(
                $"Tips earned:  ${_session.SetTips}\n" +
                $"Stopped to listen:  {_session.SetListeners}  ({_session.SetLikedIt} loved the style)\n" +
                $"New fans:  {_session.SetNewFans}   (total {Career.Fans})\n" +
                $"Walked off bored:  {_session.SetWalkedAway}\n" +
                $"Walked straight past:  {_session.SetPassedBy}", _big);
            GUILayout.Space(6);
            GUILayout.Label(VenueLine(), _small);
            GUILayout.Space(10);
            DrawShop();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Apply for the next permit", _button, GUILayout.Height(70)))
                _session.BackToBriefing();
            GUILayout.EndArea();
        }

        void DrawShop()
        {
            GUILayout.Label($"Upgrades (cash ${Career.Cash})", _big);
            foreach (var def in UpgradeDef.All)
            {
                int level = Career.Level(def.Id);
                bool maxed = level >= def.MaxLevel;
                int cost = def.CostForLevel(level);
                GUILayout.BeginHorizontal();
                GUILayout.Label($"{def.Name}  (Lv {level})\n<size={Mathf.RoundToInt(_small.fontSize)}>{def.Description}</size>",
                    _label, GUILayout.Width(760));
                GUI.enabled = !maxed && Career.Cash >= cost;
                if (GUILayout.Button(maxed ? "Maxed" : $"Buy ${cost}", _button, GUILayout.Width(220), GUILayout.Height(56)))
                    Career.TryBuy(def);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }
        }

        static string VenueLine()
        {
            var sb = new System.Text.StringBuilder("Venues:  ");
            foreach (var (name, fans) in Career.Venues)
            {
                bool open = Career.Fans >= fans;
                sb.Append(open ? $"{name} (open)   " : $"{name} ({fans} fans)   ");
            }
            sb.Append("\nNew venues are just a preview for now.");
            return sb.ToString();
        }

        Rect CentredPanel(float width, float height)
        {
            width = Mathf.Min(width, _w - 40);
            return new Rect((_w - width) / 2f, 84 + (_h - 84 - height) / 2f, width, height);
        }

        void EnsureStyles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 24, wordWrap = true, richText = true };
            _label.normal.textColor = Color.white;
            _small = new GUIStyle(_label) { fontSize = 19 };
            _small.normal.textColor = new Color(0.85f, 0.85f, 0.85f);
            _big = new GUIStyle(_label) { fontSize = 30, fontStyle = FontStyle.Bold };
            _title = new GUIStyle(_label) { fontSize = 44, fontStyle = FontStyle.Bold };
            _title.normal.textColor = new Color(1f, 0.85f, 0.35f);
            _button = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
            _panel = new GUIStyle(GUI.skin.box) { padding = new RectOffset(36, 36, 28, 28) };
            var bg = new Texture2D(1, 1);
            bg.SetPixel(0, 0, new Color(0.08f, 0.08f, 0.12f, 0.92f));
            bg.Apply();
            _panel.normal.background = bg;
        }
    }
}
