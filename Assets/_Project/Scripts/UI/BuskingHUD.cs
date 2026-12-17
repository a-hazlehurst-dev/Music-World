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
        Texture2D _circle;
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
                case BuskingSession.Phase.Map:
                    DrawMap();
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
            string where = $"{Career.BuskerName}, {Career.BuskerAge}  ·  {_session.LocationName}  ·  {GameClock.DateText}  ·  {(_session.IsPlaying ? _session.PermitSlot : GameClock.TimeText)}";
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

            string hint = $"Crowd: {listening}   ·   Big coloured numbers mean they like the style   ·   Click someone to focus on them   ·   Keys 1-4: style   ·   M: music   ·   N: effects";
            float hw = _small.CalcSize(new GUIContent(hint)).x + 40;
            var hintRect = new Rect((_w - hw) / 2f, _h - 52, hw, 38);
            Pill(hintRect, new Color(Palette.Cream.r, Palette.Cream.g, Palette.Cream.b, 0.9f));
            GUI.Label(hintRect, hint, Centred(_small));
        }

        // ---------- Panels ----------

        void DrawChooseStyle()
        {
            var panel = Panel(1180, 900);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 34;

            // Who the busker is.
            GUI.Label(new Rect(x, y, w, 56), "Your busker", _title);
            y += 66;
            GUI.Label(new Rect(x, y, 120, 54), "<b>Name</b>", _text);
            Pill(new Rect(x + 110, y, 360, 54), Card);
            string name = GUI.TextField(new Rect(x + 128, y, 330, 54), Career.BuskerName, 16, _field);
            Career.BuskerName = name;
            GUI.Label(new Rect(x + 500, y, 130, 54), "<b>Gender</b>", _text);
            (World.Gender g, string label)[] genders = { (World.Gender.Female, "Female"), (World.Gender.Male, "Male") };
            for (int i = 0; i < genders.Length; i++)
            {
                bool on = Career.BuskerGender == genders[i].g;
                if (Button(new Rect(x + 620 + i * 150, y + 2, 140, 50), genders[i].label, on ? Palette.Butter : Card, true))
                {
                    Career.BuskerGender = genders[i].g;
                    _busker.RebuildLook();
                }
            }
            y += 62;
            GUI.Label(new Rect(x, y, w, 30), $"Age {Career.BuskerAge}: just starting out, with a second-hand acoustic guitar.", _small);
            y += 50;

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

            bool named = !string.IsNullOrWhiteSpace(Career.BuskerName);
            if (Button(new Rect(panel.x + 44, panel.yMax - 100, panel.width - 88, 66),
                    named ? $"Start busking with {_session.PreviewGenre}" : "Give your busker a name", named ? Palette.Coral : Disabled, named))
            {
                Career.BuskerName = Career.BuskerName.Trim();
                _session.ChooseStartingStyle(_session.PreviewGenre);
            }
        }

        // ---------- Town map ----------

        static readonly Color MapGrass = new Color(0.82f, 0.91f, 0.76f);
        static readonly Color MapRoad = new Color(0.98f, 0.96f, 0.91f);
        static readonly Color MapRiver = new Color(0.62f, 0.83f, 0.89f);
        static readonly Color MapPark = new Color(0.66f, 0.85f, 0.6f);

        static Color VenueColor(VenueTheme theme)
        {
            switch (theme)
            {
                case VenueTheme.StationUnderpass: return Palette.Teal;
                case VenueTheme.ParkBandstand: return Palette.Leaf;
                case VenueTheme.Riverside: return Palette.Lavender;
                default: return Palette.Coral;
            }
        }

        void DrawMap()
        {
            var panel = Panel(1500, 960);
            float x = panel.x + 40, w = panel.width - 80, y = panel.y + 28;
            GUI.Label(new Rect(x, y, w, 56), "Town map", _title);
            GUI.Label(new Rect(x + 290, y, 520, 56), $"<b>{GameClock.DateText}  ·  {GameClock.TimeText}</b>", _text);

            // Time controls.
            bool late = GameClock.Hour >= GameClock.BedtimeHour;
            if (Button(new Rect(panel.xMax - 40 - 190, y + 2, 190, 52), _showCalendar ? "Map" : "Calendar", Card, true))
                _showCalendar = !_showCalendar;
            if (Button(new Rect(panel.xMax - 40 - 190 - 12 - 200, y + 2, 200, 52), "Go home, sleep", Palette.Lavender, true))
                _session.GoHomeAndSleep();
            if (Button(new Rect(panel.xMax - 40 - 190 - 12 - 200 - 12 - 180, y + 2, 180, 52), "Wait 1 hour", late ? Disabled : ButtonTeal, !late))
                _session.WaitAnHour();
            y += 64;
            GUI.Label(new Rect(x, y, w, 30), late
                ? "It's late. Time to go home and sleep."
                : $"Click an open venue to apply for a permit. A set takes 1 hour; going to a different venue takes {GameClock.TravelMinutes} minutes.", _small);
            y += 36;

            var map = new Rect(x, y, w, panel.yMax - y - 30);
            if (_showCalendar)
            {
                DrawCalendar(map);
                return;
            }
            Pill(map, MapGrass);

            // Scenery: river, park, roads and blocks of buildings. Positions are fractions of the map.
            Pill(Sub(map, 0f, 0.88f, 1f, 0.1f), MapRiver);
            Pill(Sub(map, 0.04f, 0.55f, 0.3f, 0.3f), MapPark);
            for (int i = 0; i < 7; i++)
                Dot(Sub(map, 0.06f + (i % 4) * 0.065f, 0.58f + (i / 4) * 0.12f, 0.05f, 0.08f), Palette.Leaf);
            Pill(Sub(map, 0.0f, 0.4f, 1f, 0.05f), MapRoad);
            Pill(Sub(map, 0.4f, 0.0f, 0.04f, 0.9f), MapRoad);
            Pill(Sub(map, 0.76f, 0.0f, 0.04f, 0.9f), MapRoad);
            Pill(Sub(map, 0.4f, 0.74f, 0.6f, 0.04f), MapRoad);
            Pill(Sub(map, 0.55f, 0.82f, 0.05f, 0.18f), MapRoad); // bridge
            Color[] blocks = { Palette.Coral, Palette.Butter, Palette.Teal, Palette.Lavender, Palette.Peach };
            Rect[] blockRects =
            {
                Sub(map, 0.05f, 0.06f, 0.14f, 0.12f), Sub(map, 0.22f, 0.06f, 0.15f, 0.12f), Sub(map, 0.05f, 0.22f, 0.32f, 0.13f),
                Sub(map, 0.47f, 0.06f, 0.25f, 0.13f), Sub(map, 0.47f, 0.24f, 0.11f, 0.11f), Sub(map, 0.61f, 0.24f, 0.11f, 0.11f),
                Sub(map, 0.84f, 0.48f, 0.13f, 0.22f), Sub(map, 0.47f, 0.5f, 0.25f, 0.2f), Sub(map, 0.83f, 0.06f, 0.14f, 0.1f),
            };
            for (int i = 0; i < blockRects.Length; i++)
                Pill(blockRects[i], Color.Lerp(blocks[i % blocks.Length], Palette.Cream, 0.35f));

            // Venue pins.
            Venue hovered = null;
            for (int i = 0; i < Venue.All.Length; i++)
            {
                var v = Venue.All[i];
                bool open = _session.CanPlayAt(i);
                var centre = new Vector2(map.x + v.MapPosition.x * map.width, map.y + v.MapPosition.y * map.height);
                bool hover = new Rect(centre.x - 90, centre.y - 50, 180, 120).Contains(Event.current.mousePosition);
                if (hover) hovered = v;
                float size = hover && open ? 80 : 68;
                Color c = open ? VenueColor(v.Theme) : Disabled;

                Dot(new Rect(centre.x - size / 2 + 3, centre.y - size / 2 + 6, size, size), new Color(0.24f, 0.26f, 0.34f, 0.2f));
                Dot(new Rect(centre.x - size / 2 - 5, centre.y - size / 2 - 5, size + 10, size + 10), Palette.Cream);
                Dot(new Rect(centre.x - size / 2, centre.y - size / 2, size, size), c);
                GUI.Label(new Rect(centre.x - size / 2, centre.y - size / 2, size, size), open ? (i + 1).ToString() : "?", _bigCentre);

                string status = !v.IsOpen(Career.Fans) ? $"Needs {v.FansNeeded} fans"
                    : open ? (i == Career.VenueIndex ? "Open · you're here" : $"Open · {GameClock.TravelMinutes} min away")
                    : v.IsClosedAllDay(GameClock.Weekday) ? "Closed today" : $"Closed · today {v.HoursText(GameClock.Weekday)}";
                string label = $"<b>{v.Name}</b>\n<size=17>{status}</size>";
                float lw = Mathf.Max(_text.CalcSize(new GUIContent(v.Name)).x + 40, 170);
                var labelRect = new Rect(centre.x - lw / 2, centre.y + size / 2 + 10, lw, 62);
                Pill(labelRect, Palette.Cream);
                GUI.Label(labelRect, label, _textCentre);

                if (open && GUI.Button(new Rect(centre.x - 90, centre.y - 50, 180, 130), GUIContent.none, GUIStyle.none))
                    _session.SelectVenue(i);
            }

            // Info card for the venue under the mouse.
            if (hovered != null)
            {
                var info = new Rect(map.x + 16, map.y + 16, 450, 150);
                Pill(info, Palette.Cream);
                GUI.Label(new Rect(info.x + 20, info.y + 10, info.width - 40, 36), $"<b>{hovered.Name}</b>", _text);
                GUI.Label(new Rect(info.x + 20, info.y + 44, info.width - 40, 56), hovered.Blurb, _small);
                string stats = $"Today {hovered.HoursText(GameClock.Weekday)}   ·   Crowd x{hovered.SpawnMultiplier * hovered.CrowdAt(GameClock.Hour):0.#}   ·   Tips x{hovered.TipMultiplier:0.#}" +
                               (hovered.IsOpen(Career.Fans) ? "" : $"   ·   {hovered.FansNeeded - Career.Fans} more fans");
                GUI.Label(new Rect(info.x + 20, info.y + 106, info.width - 40, 30), stats, _small);
            }
        }

        bool _showCalendar;

        /// <summary>The week ahead: which venues are open when, with today highlighted.</summary>
        void DrawCalendar(Rect area)
        {
            Pill(area, Card);
            float labelW = 260f;
            float colW = (area.width - labelW - 40f) / 7f;
            float rowH = 92f;
            float top = area.y + 24f;
            int today = GameClock.Weekday;

            // Days across the top, starting from today.
            for (int d = 0; d < 7; d++)
            {
                int weekday = (today + d) % 7;
                var col = new Rect(area.x + 20 + labelW + d * colW, top, colW - 8, 60);
                Pill(col, d == 0 ? Palette.Butter : Palette.Cream);
                string label = d == 0 ? $"<b>Today</b>\n<size=16>{GameClock.ShortDayNames[weekday]}, day {GameClock.DayNumber}</size>"
                    : $"<b>{GameClock.ShortDayNames[weekday]}</b>\n<size=16>day {GameClock.DayNumber + d}</size>";
                GUI.Label(col, label, _textCentre);
            }

            for (int i = 0; i < Venue.All.Length; i++)
            {
                var v = Venue.All[i];
                float y = top + 76 + i * rowH;
                var name = new Rect(area.x + 20, y, labelW - 12, rowH - 12);
                Pill(name, Color.Lerp(VenueColor(v.Theme), Palette.Cream, 0.3f));
                GUI.Label(new Rect(name.x + 18, name.y, name.width - 24, name.height), $"<b>{v.Name}</b>", _text);

                for (int d = 0; d < 7; d++)
                {
                    int weekday = (today + d) % 7;
                    bool closed = v.IsClosedAllDay(weekday);
                    var cell = new Rect(area.x + 20 + labelW + d * colW, y, colW - 8, rowH - 12);
                    Pill(cell, closed ? Disabled : Color.Lerp(VenueColor(v.Theme), Palette.Cream, 0.6f));
                    GUI.Label(cell, v.HoursText(weekday), Centred(closed ? _small : _text));
                }
            }

            GUI.Label(new Rect(area.x + 24, top + 76 + Venue.All.Length * rowH + 4, area.width - 48, 60),
                "Opening hours for the week ahead. Busy times: the Underpass at rush hour (7-10, 16-19), the Market at lunchtime, " +
                "the Park in the afternoon and the Riverside late in the evening.", _small);
        }

        static Rect Sub(Rect r, float x, float y, float w, float h) =>
            new Rect(r.x + x * r.width, r.y + y * r.height, w * r.width, h * r.height);

        void Dot(Rect rect, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _circle);
            GUI.color = old;
        }

        void DrawBriefing()
        {
            var panel = Panel(1120, 970);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 34;

            GUI.Label(new Rect(x, y, w, 56), "Busking permit", _title);
            y += 62;
            GUI.Label(new Rect(x, y, w, 30), _session.CurrentVenue.Blurb, _small);
            y += 32;
            string slot = $"{_session.LocationName}, {GameClock.DateText}, {_session.PermitSlot}";
            GUI.Label(new Rect(x, y, w, 40), slot, _statNumber);
            y += 44;
            if (_session.IsEvening)
            {
                GUI.Label(new Rect(x, y, w, 30), "Evening slot: the lamps are on and the street glows at dusk.", _small);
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

            if (Button(new Rect(panel.x + 44, panel.yMax - 100, 260, 66), "Back to map", Card, true))
                _session.ShowMap();
            if (Button(new Rect(panel.x + 44 + 280, panel.yMax - 100, panel.width - 88 - 280, 66), "Start set", Palette.Coral, true))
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

            GUI.Label(new Rect(x, y, w, 30), NextVenueLine(), _small);
            y += 42;

            y = DrawShop(x, y, w);

            if (Button(new Rect(panel.x + 44, panel.yMax - 100, panel.width - 88, 66), "Apply for the next permit", Palette.Coral, true))
                _session.ShowMap();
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

        static string NextVenueLine()
        {
            foreach (var v in Venue.All)
                if (!v.IsOpen(Career.Fans))
                    return $"Next venue: {v.Name} opens at {v.FansNeeded} fans (you have {Career.Fans}).";
            return "Every venue in town is open to you.";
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
        GUIStyle _field;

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

            _field = new GUIStyle(_text) { fontSize = 26, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            _field.focused.textColor = Palette.Ink;
            _field.hover.textColor = Palette.Ink;
            _box = new GUIStyle { border = new RectOffset(18, 18, 18, 18) };
            _box.normal.background = PlaceholderArt.RoundedTexture(48, 18);

            _heart = PlaceholderArt.Heart.texture;
            _circle = PlaceholderArt.Circle.texture;
        }
    }
}
