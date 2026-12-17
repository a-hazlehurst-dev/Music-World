using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.Player;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>
    /// The game's UI, drawn with IMGUI (no Canvas or prefabs needed) in the flat pastel style:
    /// cream rounded pills and panels, ink text, pastel buttons. Covers the in-set HUD, genre
    /// buttons, permit briefing, end-of-set tally and upgrade shop.
    /// </summary>
    public class BuskingHUD : MonoBehaviour
    {
        const float RefHeight = 1080f;

        BuskingSession _session;
        Busker _busker;
        Camera _cam;

        GUIStyle _text, _textCentre, _textRight, _small, _bigCentre, _title, _statNumber, _statLabel, _buttonText, _box;
        Texture2D _heart;
        float _scale;
        float _w, _h;

        static readonly Color PanelShadow = new Color(0.24f, 0.26f, 0.34f, 0.18f);
        static readonly Color Card = new Color(0.95f, 0.92f, 0.86f);
        static readonly Color ButtonTeal = new Color(0.35f, 0.66f, 0.70f);
        static readonly Color Disabled = new Color(0.82f, 0.80f, 0.77f);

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
                case BuskingSession.Phase.ChooseStyle:
                    DrawChooseStyle();
                    break;
                case BuskingSession.Phase.Briefing:
                    DrawBriefing();
                    break;
                case BuskingSession.Phase.Results:
                    DrawResults();
                    break;
            }
        }

        // ---------- HUD ----------

        void DrawTopBar()
        {
            // Left: where and when.
            string where = $"{_session.LocationName}  ·  {_session.DayName} {_session.TimeOfDayName}  ·  {_session.PermitSlot}";
            float leftWidth = _text.CalcSize(new GUIContent(where)).x + 44;
            Pill(new Rect(16, 14, leftWidth, 52), Palette.Cream);
            GUI.Label(new Rect(38, 14, leftWidth, 52), where, _text);

            // Centre: the clock and how much of the permit is left.
            if (_session.IsPlaying)
            {
                var clockRect = new Rect(_w / 2 - 110, 14, 220, 66);
                Pill(clockRect, Palette.Cream);
                GUI.Label(new Rect(clockRect.x, clockRect.y, clockRect.width, 52), _session.Clock, _bigCentre);
                float left01 = _session.TimeLeft / _session.setDuration;
                Pill(new Rect(clockRect.x + 30, clockRect.yMax - 16, clockRect.width - 60, 8), Palette.PavingTile);
                Pill(new Rect(clockRect.x + 30, clockRect.yMax - 16, (clockRect.width - 60) * left01, 8), Palette.Coral);
            }

            // Right: music toggle, then money and fans.
            var synth = GuitarSynth.Instance;
            float x = _w - 16;
            if (synth != null)
            {
                var effectsRect = new Rect(x - 190, 14, 190, 52);
                if (Button(effectsRect, synth.EffectsOn ? "Effects: On" : "Effects: Off",
                        synth.EffectsOn ? Palette.Leaf : Disabled, true))
                    synth.EffectsOn = !synth.EffectsOn;
                var musicRect = new Rect(effectsRect.x - 10 - 180, 14, 180, 52);
                if (Button(musicRect, synth.MusicOn ? "Music: On" : "Music: Off",
                        synth.MusicOn ? Palette.Leaf : Disabled, true))
                    synth.MusicOn = !synth.MusicOn;
                x = musicRect.x - 12;
            }

            string money = _session.IsPlaying ? $"Tips ${_session.SetTips}   ·   Cash ${Career.Cash}   ·   " : $"Cash ${Career.Cash}   ·   ";
            string fans = $"{Career.Fans} fans";
            float moneyW = _text.CalcSize(new GUIContent(money)).x;
            float fansW = _text.CalcSize(new GUIContent(fans)).x;
            float pillW = moneyW + fansW + 34 + 44;
            var pill = new Rect(x - pillW, 14, pillW, 52);
            Pill(pill, Palette.Cream);
            GUI.Label(new Rect(pill.x + 22, pill.y, moneyW, 52), money, _text);
            GUI.DrawTexture(new Rect(pill.x + 22 + moneyW, pill.y + 15, 24, 24), _heart);
            GUI.Label(new Rect(pill.x + 22 + moneyW + 30, pill.y, fansW + 10, 52), fans, _text);
        }

        void DrawGenreButtons()
        {
            const float bw = 200, bh = 66, gap = 16;
            float total = Genres.All.Length * bw + (Genres.All.Length - 1) * gap;
            float x = (_w - total) / 2f;
            float y = _h - bh - 70;

            for (int i = 0; i < Genres.All.Length; i++)
            {
                var g = Genres.All[i];
                bool selected = _busker.CurrentGenre == g;
                Color c = Genres.ColorOf(g);
                var rect = new Rect(x + i * (bw + gap), y - (selected ? 10 : 0), bw, bh);
                if (!Career.Knows(g))
                {
                    // Not learned yet: greyed out, with a hint to take lessons.
                    Button(rect, $"{g}  (locked)", Disabled, false);
                    continue;
                }
                if (selected)
                {
                    // Cream outline lifts the current style off the page.
                    Pill(new Rect(rect.x - 6, rect.y - 6, rect.width + 12, rect.height + 12), Palette.Cream);
                }
                if (Button(rect, $"{i + 1}   {g}", selected ? c : Color.Lerp(c, Palette.Cream, 0.45f), true))
                    _busker.SetGenre(g);
            }

            int listening = 0;
            foreach (var p in PasserBy.All)
                if (p.CurrentState == PasserBy.State.Listening) listening++;

            string hint = $"Crowd: {listening}   ·   Big coloured numbers mean they like the style   ·   Keys 1-4 change style   ·   M: music   ·   N: effects";
            float hw = _small.CalcSize(new GUIContent(hint)).x + 40;
            var hintRect = new Rect((_w - hw) / 2f, _h - 52, hw, 38);
            Pill(hintRect, new Color(Palette.Cream.r, Palette.Cream.g, Palette.Cream.b, 0.9f));
            GUI.Label(hintRect, hint, Centred(_small));
        }

        // ---------- Panels ----------

        void DrawChooseStyle()
        {
            var panel = Panel(1180, 720);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 34;

            GUI.Label(new Rect(x, y, w, 56), "What do you play?", _title);
            y += 62;
            GUI.Label(new Rect(x, y, w, 60),
                "Pick the style your busker knows at the start. You can learn the others later with lessons. " +
                "Click a style to hear it.", _text);
            y += 84;

            const float gap = 20;
            float cw = (w - gap * 3) / 4f, ch = 300;
            for (int i = 0; i < Genres.All.Length; i++)
            {
                var g = Genres.All[i];
                var style = GenreStyle.For(g);
                bool selected = _session.PreviewGenre == g;
                var card = new Rect(x + i * (cw + gap), y, cw, ch);
                Color c = Genres.ColorOf(g);
                if (selected) Pill(new Rect(card.x - 7, card.y - 7, card.width + 14, card.height + 14), Palette.Ink);
                Pill(card, selected ? c : Color.Lerp(c, Palette.Cream, 0.55f));
                GUI.Label(new Rect(card.x, card.y + 26, card.width, 50), g.ToString(), _bigCentre);
                var lesson = GenreLesson.For(g);
                GUI.Label(new Rect(card.x + 18, card.y + 96, card.width - 36, 80), lesson != null ? lesson.Description : "", _textCentre);
                GUI.Label(new Rect(card.x + 18, card.y + 190, card.width - 36, 40), $"{Mathf.RoundToInt(style.Bpm)} bpm", Centred(_small));
                if (selected)
                    GUI.Label(new Rect(card.x, card.y + ch - 64, card.width, 40), "Playing...", Centred(_small));
                if (GUI.Button(card, GUIContent.none, GUIStyle.none))
                    _session.PreviewStyle(g);
            }
            y += ch + 40;

            if (Button(new Rect(panel.x + 44, panel.yMax - 100, panel.width - 88, 66),
                    $"Start busking with {_session.PreviewGenre}", Palette.Coral, true))
                _session.ChooseStartingStyle(_session.PreviewGenre);
        }

        void DrawBriefing()
        {
            var panel = Panel(1120, 970);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 34;

            GUI.Label(new Rect(x, y, w, 56), "Busking permit", _title);
            y += 62;
            string slot = $"{_session.LocationName}, {_session.DayName} {_session.TimeOfDayName.ToLower()}, {_session.PermitSlot}";
            GUI.Label(new Rect(x, y, w, 40), slot, _statNumber);
            y += 44;
            if (_session.IsEvening)
            {
                GUI.Label(new Rect(x, y, w, 30), "Evening slot: the lamps are on and the square glows at dusk.", _small);
                y += 34;
            }
            y += 6;

            const string howTo =
                "You can't move: your music does the work. Notes fly at passers-by and wear down their " +
                "resistance. At zero they stop, listen and tip. Win someone over with a critical hit and they become a fan.\n" +
                "Everyone secretly likes one style. The right one hits harder and keeps listeners around; " +
                "the wrong one makes them wander off. Take lessons in the shop to learn more styles.";
            float hh = _text.CalcHeight(new GUIContent(howTo), w);
            GUI.Label(new Rect(x, y, w, hh), howTo, _text);
            y += hh + 18;

            y = DrawShop(x, y, w);

            if (Button(new Rect(panel.x + 44, panel.yMax - 100, panel.width - 88, 66), "Start set", Palette.Coral, true))
                _session.StartSet();
        }

        void DrawResults()
        {
            var panel = Panel(1120, 970);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 34;

            GUI.Label(new Rect(x, y, w, 56), "Time's up on the permit", _title);
            y += 70;

            // Stat cards.
            (string value, string label)[] stats =
            {
                ($"${_session.SetTips}", "tips"),
                ($"{_session.SetListeners}", "stopped to listen"),
                ($"{_session.SetLikedIt}", "loved the style"),
                ($"{_session.SetNewFans}", "new fans"),
                ($"{_session.SetWalkedAway}", "wandered off"),
                ($"{_session.SetPassedBy}", "walked past"),
            };
            const float gap = 12;
            float cw = (w - gap * (stats.Length - 1)) / stats.Length;
            for (int i = 0; i < stats.Length; i++)
            {
                var r = new Rect(x + i * (cw + gap), y, cw, 110);
                Pill(r, Card);
                GUI.Label(new Rect(r.x, r.y + 14, r.width, 48), stats[i].value, _statNumber);
                GUI.Label(new Rect(r.x + 6, r.y + 64, r.width - 12, 36), stats[i].label, _statLabel);
            }
            y += 126;

            GUI.Label(new Rect(x, y, w, 30), VenueLine(), _small);
            y += 42;

            y = DrawShop(x, y, w);

            if (Button(new Rect(panel.x + 44, panel.yMax - 100, panel.width - 88, 66), "Apply for the next permit", Palette.Coral, true))
                _session.BackToBriefing();
        }

        float DrawShop(float x, float y, float w)
        {
            GUI.Label(new Rect(x, y, w, 40), $"Shop   ·   cash ${Career.Cash}", _statNumberLeft);
            y += 44;

            // Music lessons for the styles the busker doesn't know yet. Each one costs more than the last.
            var price = Career.NextLessonPrice();
            foreach (var lesson in GenreLesson.All)
            {
                if (lesson.Genre == Career.StartingGenre) continue; // they already play this one
                bool known = Career.Knows(lesson.Genre);
                int cost = price?.cost ?? 0, fans = price?.fans ?? 0;
                bool enoughFans = Career.Fans >= fans;
                bool affordable = !known && price != null && enoughFans && Career.Cash >= cost;
                string label = known ? "Learned" : !enoughFans ? $"Need {fans} fans" : $"Learn ${cost}";
                string desc = !known && fans > 0 ? $"{lesson.Description}   ·   needs {fans} fans" : lesson.Description;
                if (ShopRow(x, y, w, $"<b>{lesson.Name}</b>", desc, label,
                        known ? Genres.ColorOf(lesson.Genre) : affordable ? ButtonTeal : Disabled, affordable))
                    Career.TryLearn(lesson);
                y += RowStep;
            }
            y += 6;

            foreach (var def in UpgradeDef.All)
            {
                int level = Career.Level(def.Id);
                bool maxed = level >= def.MaxLevel;
                int cost = def.CostForLevel(level);
                bool affordable = !maxed && Career.Cash >= cost;

                if (ShopRow(x, y, w, $"<b>{def.Name}</b>   <size=17>Lv {level}/{def.MaxLevel}</size>", def.Description,
                        maxed ? "Maxed" : $"Buy ${cost}", affordable ? ButtonTeal : Disabled, affordable))
                    Career.TryBuy(def);
                y += RowStep;
            }
            return y;
        }

        const float RowHeight = 60f;
        const float RowStep = 66f;

        bool ShopRow(float x, float y, float w, string title, string description, string buttonLabel, Color buttonColor, bool enabled)
        {
            var row = new Rect(x, y, w, RowHeight);
            Pill(row, Card);
            GUI.Label(new Rect(row.x + 22, row.y + 3, w - 300, 30), title, _text);
            GUI.Label(new Rect(row.x + 22, row.y + 31, w - 300, 26), description, _small);
            return Button(new Rect(row.xMax - 220, row.y + 8, 200, 44), buttonLabel, buttonColor, enabled);
        }

        static string VenueLine()
        {
            var sb = new System.Text.StringBuilder("Venues:   ");
            foreach (var (name, fans) in Career.Venues)
            {
                bool open = Career.Fans >= fans;
                sb.Append(open ? $"{name} (open)     " : $"{name} ({fans} fans)     ");
            }
            sb.Append("· preview only");
            return sb.ToString();
        }

        // ---------- Drawing helpers ----------

        Rect Panel(float width, float height)
        {
            width = Mathf.Min(width, _w - 40);
            height = Mathf.Min(height, _h - 110);
            var rect = new Rect((_w - width) / 2f, 84 + (_h - 84 - height) / 2f, width, height);
            Pill(new Rect(rect.x + 6, rect.y + 10, rect.width, rect.height), PanelShadow);
            Pill(rect, Palette.Cream);
            return rect;
        }

        void Pill(Rect rect, Color color)
        {
            if (rect.width <= 0f) return;
            var old = GUI.backgroundColor;
            GUI.backgroundColor = color;
            GUI.Box(rect, GUIContent.none, _box);
            GUI.backgroundColor = old;
        }

        bool Button(Rect rect, string label, Color color, bool enabled)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            Color fill = hover ? Color.Lerp(color, Color.white, 0.18f) : color;
            Pill(new Rect(rect.x, rect.y + 4, rect.width, rect.height), new Color(0.24f, 0.26f, 0.34f, 0.18f));
            Pill(rect, fill);
            GUI.Label(rect, label, _buttonText);
            if (!enabled) return false;
            // Invisible button on top does the clicking.
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        static GUIStyle Centred(GUIStyle s) => new GUIStyle(s) { alignment = TextAnchor.MiddleCenter };

        GUIStyle _statNumberLeft;

        void EnsureStyles()
        {
            if (_text != null) return;

            _text = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22, wordWrap = true, richText = true, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0)
            };
            _text.normal.textColor = Palette.Ink;
            _textCentre = new GUIStyle(_text) { alignment = TextAnchor.MiddleCenter };
            _textRight = new GUIStyle(_text) { alignment = TextAnchor.MiddleRight };
            _small = new GUIStyle(_text) { fontSize = 18 };
            _small.normal.textColor = new Color(0.42f, 0.44f, 0.52f);
            _bigCentre = new GUIStyle(_text) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _title = new GUIStyle(_text) { fontSize = 44, fontStyle = FontStyle.Bold };
            _title.normal.textColor = Palette.Coral;
            _statNumber = new GUIStyle(_text) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _statNumberLeft = new GUIStyle(_statNumber) { alignment = TextAnchor.MiddleLeft, fontSize = 26 };
            _statLabel = new GUIStyle(_small) { alignment = TextAnchor.UpperCenter };
            _buttonText = new GUIStyle(_text) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            _buttonText.normal.textColor = Palette.Ink;

            _box = new GUIStyle { border = new RectOffset(18, 18, 18, 18) };
            _box.normal.background = PlaceholderArt.RoundedTexture(48, 18);

            _heart = PlaceholderArt.Heart.texture;
        }
    }
}
