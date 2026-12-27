using System.Collections.Generic;
using System.Linq;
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
    /// buttons, town map, Town Hall permit desk, permit briefing, last-set summary and upgrade shop.
    /// </summary>
    public partial class BuskingHUD : MonoBehaviour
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
        /// <summary>Screen titles: a deep coral that reads at better than 4.5:1 on the cream panels.</summary>
        static readonly Color TitleColor = new Color(0.72f, 0.27f, 0.18f);

        public void Init(BuskingSession session, Busker busker, Camera cam)
        {
            _session = session;
            _busker = busker;
            _cam = cam;
            useGUILayout = false; // nothing here uses GUILayout, and without it the whole HUD is gone through once a frame, not twice
        }

        void OnGUI()
        {
            if (_session == null || Screen.height <= 0) return; // (a zero-height window would give a zero GUI scale)
            DrawScreen();
            // Last, so nothing covers it (the map fills the whole screen).
            if (_fps == null) _fps = FindAnyObjectByType<FpsCounter>();
            if (_fps != null) _fps.Draw(_h);
        }

        FpsCounter _fps;

        void DrawScreen()
        {
            EnsureStyles();
            if (_session.CurrentPhase != BuskingSession.Phase.Home) _songsOpen = false;
            Busker.TypingName = _songsOpen || _bandOpen || _session.CurrentPhase == BuskingSession.Phase.ChooseStyle;

            _scale = Screen.height / RefHeight;
            GUI.matrix = Matrix4x4.identity;
            FloatingText.Draw(_cam, _scale);

            // Lay everything else out on a virtual 1080-high canvas.
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(_scale, _scale, 1f));
            _w = Screen.width / _scale;
            _h = RefHeight;

            // The morning paper comes out at 6am and waits as an icon on every screen (sets included) until
            // it's clicked; clicking opens the paper. (Checked before the screen underneath is drawn, so the
            // click isn't taken by the map or a button behind the icon.)
            bool paperWaiting = Career.HasNewspaperToRead && !_newspaperOpen && !_optionsOpen &&
                _session.CurrentPhase != BuskingSession.Phase.ChooseStyle;
            if (paperWaiting && !Passing && Event.current.type == EventType.MouseDown && NewspaperIconRect.Contains(Event.current.mousePosition))
            {
                SetNewspaperOpen(true);
                paperWaiting = false;
                Event.current.Use();
            }
            if (!Career.HasNewspaperToRead && _newspaperOpen) SetNewspaperOpen(false);

            // Levelled up with points to spend: an icon on the left that opens the profile, where they're spent. (Home
            // shows them already, and during a set they wait.)
            bool levelUpIcon = Career.AttributePoints > 0 && !_optionsOpen && !_newspaperOpen && !PopupOpen && !_session.IsPlaying &&
                _session.CurrentPhase != BuskingSession.Phase.ChooseStyle && _session.CurrentPhase != BuskingSession.Phase.Home;
            if (levelUpIcon && !Passing && !Travelling && Event.current.type == EventType.MouseDown && LevelUpIconRect(paperWaiting).Contains(Event.current.mousePosition))
            {
                _profileOpen = true;
                levelUpIcon = false;
                Event.current.Use();
            }

            ClickNewSkill();

            // The last-set summary sits on top of the map: clicks on it are handled here first, so the venue
            // pins and the hero underneath (drawn, and so checked, earlier) don't take them.
            bool summaryUp = _session.CurrentPhase == BuskingSession.Phase.Map && _session.ShowLastSetSummary &&
                !PopupOpen && !_optionsOpen && !_newspaperOpen && !Passing && !Travelling;
            if (!summaryUp) _summaryCard = Rect.zero;
            else if ((Event.current.type == EventType.MouseDown || Event.current.type == EventType.ScrollWheel) &&
                     _summaryCard.Contains(Event.current.mousePosition))
            {
                if (Event.current.type == EventType.MouseDown && SummaryOkRect(_summaryCard).Contains(Event.current.mousePosition))
                    _session.ShowLastSetSummary = false;
                Event.current.Use();
            }

            // Clicking the hero on the map opens their profile (checked first, so the pin under them doesn't take it). It
            // opens on release, and only if the map wasn't dragged: they start in the middle, right where a drag begins.
            if (_session.CurrentPhase == BuskingSession.Phase.Map && !PopupOpen && !_optionsOpen && !_newspaperOpen && !Passing && !Travelling &&
                Event.current.type == EventType.MouseDown && Event.current.button == 0 && OverHero(Event.current.mousePosition - _mapOrigin) &&
                !OnMapPanel(Event.current.mousePosition))
            {
                StartMapDrag(Event.current.mousePosition);
                _pressedHero = true;
                Event.current.Use();
            }
            PressBandOnMap();
            // So does clicking the fan count in the top bar: the fans by level.
            if (_session.CurrentPhase != BuskingSession.Phase.Map) _fanLevelsOpen = false;
            else if (!PopupOpen && !_optionsOpen && !_newspaperOpen && !Passing && !Travelling &&
                Event.current.type == EventType.MouseDown && _fansButton.Contains(Event.current.mousePosition))
            {
                _fanLevelsOpen = true;
                Event.current.Use();
            }
            if (_session.IsPlaying) _profileOpen = _bandOpen = false;
            if (_session.CurrentPhase != BuskingSession.Phase.Map) _heroBadge = Rect.zero;

            if (_session.CurrentPhase != BuskingSession.Phase.Map) _choice = null;
            if (_session.CurrentPhase != BuskingSession.Phase.TownHall) _finesDesk = false;
            if (_session.CurrentPhase != BuskingSession.Phase.MusicStore) _storeTab = null;
            UpdatePassing();
            // Health or happiness ran out: the busker retires. Game over (once nothing is mid-way).
            if (Career.Retired && !_session.IsPlaying && !Passing && !Travelling && _session.CurrentPhase != BuskingSession.Phase.ChooseStyle)
            {
                DrawRetired();
                return;
            }
            // On the map the top bar goes on after it, as the map fills the screen underneath.
            bool mapFullScreen = _session.CurrentPhase == BuskingSession.Phase.Map && !_optionsOpen && !_newspaperOpen;
            if (!mapFullScreen) DrawTopBar();
            if (_optionsOpen)
            {
                DrawOptions();
                DrawCornerClock();
                return;
            }
            if (_newspaperOpen)
            {
                DrawNewspaper();
                DrawCornerClock();
                return;
            }
            if (PopupOpen)
            {
                if (mapFullScreen)
                {
                    // The profile (like the fans) is a popup over the map: the map stays behind it, dimmed and not clickable.
                    _mapInert = true;
                    var wasEnabled = GUI.enabled;
                    GUI.enabled = false;
                    DrawMap();
                    GUI.enabled = wasEnabled;
                    _mapInert = false;
                    Line(new Rect(0f, 0f, _w, _h), new Color(0.16f, 0.18f, 0.24f, 0.35f));
                    DrawTopBar();
                }
                if (_bandOpen) DrawBand();
                else if (_fanLevelsOpen) DrawFanLevels();
                else DrawProfile();
                DrawPassing(); // (points are spent here, and take time)
                DrawCornerClock();
                return;
            }
            switch (_session.CurrentPhase)
            {
                case BuskingSession.Phase.Playing:
                    DrawGenreButtons();
                    if (!_session.Asleep) DrawNowPlaying();
                    DrawReporterBar();
                    DrawCountdown();
                    break;
                case BuskingSession.Phase.ChooseStyle:
                    DrawChooseStyle();
                    break;
                case BuskingSession.Phase.Map:
                    _showVenueFans = false;
                    DrawMap();
                    DrawTopBar();
                    DrawPlaceTip();
                    DrawMapButtonTip();
                    DrawFineTip();
                    DrawCantPlayTip();
                    break;
                case BuskingSession.Phase.Briefing:
                    DrawBriefing();
                    break;
                case BuskingSession.Phase.Prep:
                    DrawPrep();
                    break;
                case BuskingSession.Phase.TownHall:
                    DrawTownHall();
                    break;
                case BuskingSession.Phase.MusicStore:
                    DrawMusicStore();
                    break;
                case BuskingSession.Phase.JobCentre:
                    DrawJobCentre();
                    break;
                case BuskingSession.Phase.Workplace:
                    DrawWorkplace();
                    break;
                case BuskingSession.Phase.Home:
                    DrawHome();
                    break;
            }
            if (paperWaiting) DrawNewspaperIcon();
            if (levelUpIcon) DrawLevelUpIcon(paperWaiting);
            DrawGrumpyNotice();
            DrawBandNotice();
            DrawNewSkill();
            DrawPassing();
            DrawCornerClock();
        }

        // ---------- HUD ----------

        void DrawTopBar()
        {
            // Left: where and when (the clock face sits in the corner, left of this; see DrawCornerClock).
            string where = $"{Career.BuskerName}, {Career.BuskerAge}  ·  {_session.LocationName}  ·  {GameClock.DateText}" +
                           (_session.IsPlaying ? $"  ·  {_session.PermitSlot}" : "");
            float leftWidth = _text.CalcSize(new GUIContent(where)).x + 44;
            Pill(new Rect(InfoLeft, 14, leftWidth, 52), Palette.Cream);
            GUI.Label(new Rect(InfoLeft + 22, 14, leftWidth, 52), where, _text);

            // Right: the Options button, then money and fans.
            float x = _w - 16;
            var optionsRect = new Rect(x - 170, 14, 170, 52);
            if (Button(optionsRect, _optionsOpen ? "Close" : "Options", _optionsOpen ? Palette.Butter : Card, true))
                SetOptionsOpen(!_optionsOpen);
            x = optionsRect.x - 12;

            string money = _session.IsPlaying ? $"Tips {Money.Text(_session.SetTips)}   ·   Cash {Money.Text(Career.Cash)}   ·   " : $"Cash {Money.Text(Career.Cash)}   ·   " + (HasBandCash ? $"Band {Money.Text(Career.BandCash)}   ·   " : "");
            // Mid-set, energy, food and sleepiness sit in a small pill under the left one. Off stage they're shown
            // as meters on the profile (and at home) instead, so the map stays clear.
            if (_session.IsPlaying)
            {
                // Energy and food as little meters too, like the rest.
                float EnergyFood(float ex, float ey, bool draw) =>
                    MeterSegment(ex, ey, 36, _small, draw, "Energy", Career.Energy / Career.MaxEnergy, Career.Energy < Career.TiredThreshold,
                        Palette.Leaf, Career.TiredThreshold / Career.MaxEnergy)
                    + MeterSegment(ex + MeterSegment(0, 0, 36, _small, false, "Energy", 0f, false, Palette.Leaf, 0f), ey, 36, _small, draw, "Food",
                        Career.Fullness / Career.MaxFullness, Career.Hungry, Palette.Butter, Career.HungryThreshold / Career.MaxFullness);
                float textW = EnergyFood(0, 0, false);
                float condW = textW + SleepySegment(0, 0, 36, _small, false) + 40;
                float condY = 72;
                float condX = InfoLeft;
                Pill(new Rect(condX, condY, condW, 36), Palette.Cream);
                EnergyFood(condX + 20, condY, true);
                SleepySegment(condX + 20 + textW, condY, 36, _small, true);
            }
            string fans = $"{Career.Fans} fan{(Career.Fans == 1 ? "" : "s")}";
            float moneyW = _text.CalcSize(new GUIContent(money)).x;
            const float sleepyW = 0f;
            float fansW = _text.CalcSize(new GUIContent(fans)).x;
            float pillW = moneyW + sleepyW + fansW + 34 + 44;
            var pill = new Rect(x - pillW, 14, pillW, 52);
            Pill(pill, Palette.Cream);
            GUI.Label(new Rect(pill.x + 22, pill.y, moneyW + 4, 52), money, _text);
            // On the map the fans are a button (see DrawFanLevels; the click is taken in OnGUI, before the map's).
            _fansButton = _session.CurrentPhase == BuskingSession.Phase.Map ? new Rect(pill.x + 22 + moneyW - 10, pill.y + 7, fansW + 30 + 24, 38) : Rect.zero;
            if (_fansButton.width > 0f)
                Pill(_fansButton, !PopupOpen && _fansButton.Contains(Event.current.mousePosition) ? Color.Lerp(Palette.Peach, Color.white, 0.3f) : Color.Lerp(Palette.Peach, Palette.Cream, 0.55f));
            GUI.DrawTexture(new Rect(pill.x + 22 + moneyW + sleepyW, pill.y + 15, 24, 24), _heart);
            GUI.Label(new Rect(pill.x + 22 + moneyW + sleepyW + 30, pill.y, fansW + 10, 52), fans, _text);

            // The timeline fills the gap between the two pills (or sits under them on a narrow screen).
            float lineLeft = InfoLeft + leftWidth + 12, lineRight = pill.x - 12;
            _topBarBottom = 66f;
            if (lineRight - lineLeft >= 300) DrawTimeline(new Rect(lineLeft, 14, lineRight - lineLeft, 52));
            else if (!_session.IsPlaying) { DrawTimeline(new Rect(InfoLeft, 68, _w - 16 - InfoLeft, 34)); _topBarBottom = 102f; }
        }

        const float SleepyBarWidth = 90f;

        /// <summary>
        /// "Sleepy" with a little progress bar for sleepiness (lavender, coral once grumpiness is a risk, with a
        /// tick where that starts), then "Grumpy" if they are. Returns its width; draws it only if asked.
        /// </summary>
        float SleepySegment(float x, float y, float height, GUIStyle style, bool draw)
        {
            const string label = "Sleepy ";
            string after = (Career.Grumpy ? "  <color=#B03A2E><b>Grumpy</b></color>" : "") + "   ·   ";
            float labelW = style.CalcSize(new GUIContent(label)).x;
            float afterW = style.CalcSize(new GUIContent(after)).x;
            if (draw)
            {
                GUI.Label(new Rect(x, y, labelW + 4, height), Career.Sleepy ? "<color=#B03A2E>Sleepy</color> " : label, style);
                var bar = new Rect(x + labelW, y + height / 2f - 7f, SleepyBarWidth, 14f);
                Pill(bar, Palette.PavingTile);
                float fill = Career.Sleepiness / 100f;
                FillBar(bar, fill, Career.Sleepy ? Palette.Coral : Palette.Lavender);
                Line(new Rect(bar.x + bar.width * Career.GrumpyFrom / 100f, bar.y - 2, 2, bar.height + 4), Palette.UiTextSoft);
                GUI.Label(new Rect(bar.xMax, y, afterW + 4, height), after, style);
            }
            float w = labelW + SleepyBarWidth + afterW;
            // Then happiness and health, each with a little bar (coral when low).
            w += MeterSegment(x + w, y, height, style, draw, "Happy", Career.Happiness / Career.MaxHappiness, Career.FeelingLow,
                Career.InGreatSpirits ? Palette.Heart : Palette.Peach, Career.LowHappiness / 100f);
            w += MeterSegment(x + w, y, height, style, draw, "Health", Career.Health / Career.MaxHealth, Career.Unwell,
                Palette.Teal, Career.UnwellHealth / 100f, true);
            return w;
        }

        /// <summary>"Label [bar]   ·   " for the top bar; the label and bar go coral when low. Returns its width.</summary>
        float MeterSegment(float x, float y, float height, GUIStyle style, bool draw, string name, float fill, bool low, Color color, float tick, bool last = false)
        {
            string label = name + " ";
            string after = last ? "" : "   ·   ";
            float labelW = style.CalcSize(new GUIContent(label)).x;
            float afterW = style.CalcSize(new GUIContent(after)).x;
            if (draw)
            {
                GUI.Label(new Rect(x, y, labelW + 4, height), low ? $"<color=#B03A2E>{name}</color> " : label, style);
                var bar = new Rect(x + labelW, y + height / 2f - 7f, SleepyBarWidth, 14f);
                Pill(bar, Palette.PavingTile);
                FillBar(bar, fill, low ? Palette.Coral : color);
                Line(new Rect(bar.x + bar.width * tick, bar.y - 2, 2, bar.height + 4), Palette.UiTextSoft);
                GUI.Label(new Rect(bar.xMax, y, afterW + 4, height), after, style);
            }
            return labelW + SleepyBarWidth + afterW;
        }

        // ---------- Time passing (waiting, resting, working, eating, lessons, sleep) ----------

        System.Action _passDone;
        System.Action<int> _passStop; // optional: stop early, with the whole minutes that have passed
        string _passLabel, _passStopLabel;
        float _passStart, _passDuration;
        int _passMinutes;
        bool Passing => _passDone != null;

        /// <summary>
        /// Lets game time run forward over a moment of real time instead of jumping: the clock hands and the
        /// timeline move along, then the action (which really moves the clock on) runs at the end.
        /// Buttons and the map wait until it's done.
        /// </summary>
        void PassTime(int minutes, string label, System.Action done, string stopLabel = null, System.Action<int> stopEarly = null)
        {
            if (Passing || Travelling) return;
            if (Career.HeroWalk.On) return; // on the road: they get there first (press Play)
            if (minutes <= 0) { done(); return; }
            _passDone = done;
            _passStop = stopEarly;
            _passStopLabel = stopLabel;
            _passLabel = label;
            _passMinutes = minutes;
            _passStart = Time.unscaledTime;
            // About 1.5 seconds an hour, between 1 and 5 seconds.
            _passDuration = Mathf.Clamp(minutes / 60f * 1.5f, 1f, 5f);
        }

        float PassProgress => Passing ? Mathf.Clamp01((Time.unscaledTime - _passStart) / _passDuration) : 0f;

        /// <summary>Game minutes still to be added to the clock by a walk or time passing that's being shown.</summary>
        float PendingMinutes =>
            OneJourney ? MinuteAtProgress(EaseInOut(Mathf.Clamp01((Time.unscaledTime - _travelStart) / _travelDuration)))
            : Passing ? EaseInOut(PassProgress) * _passMinutes
            : _session.Running ? _runMinute
            : 0f;

        static float EaseInOut(float t) => t * t * (3f - 2f * t);

        /// <summary>Runs the action once the time has finished passing.</summary>
        void UpdatePassing()
        {
            if (!Passing || PassProgress < 1f) return;
            var done = _passDone;
            _passDone = null;
            _passStop = null;
            done();
        }

        /// <summary>Stop part-way (e.g. wake up early): only the time that has passed so far counts.</summary>
        void StopPassingEarly()
        {
            if (!Passing || _passStop == null) return;
            int passed = Mathf.FloorToInt(PendingMinutes);
            var stop = _passStop;
            _passDone = null;
            _passStop = null;
            stop(passed);
        }

        /// <summary>A small card saying what's happening while time passes, with the time ticking on.</summary>
        void DrawPassing()
        {
            if (!Passing) return;
            float minute = (GameClock.MinuteOfDay + PendingMinutes) % GameClock.MinutesPerDay;
            var card = new Rect(_w / 2f - 230, 150, 460, _passStop != null ? 176 : 104);
            Pill(new Rect(card.x + 4, card.y + 8, card.width, card.height), PanelShadow);
            Pill(card, Palette.Cream);
            GUI.Label(new Rect(card.x, card.y + 10, card.width, 44), $"<b>{_passLabel}…</b>   {GameClock.Format(Mathf.FloorToInt(minute))}", _textCentre);
            var bar = new Rect(card.x + 30, card.y + 66, card.width - 60, 14);
            Pill(bar, Palette.PavingTile);
            Pill(new Rect(bar.x, bar.y, Mathf.Max(14f, bar.width * PassProgress), bar.height), Palette.Teal);

            // Stop early (e.g. "Wake up"). Drawn by hand: ordinary buttons are switched off while time passes.
            if (_passStop != null)
            {
                var btn = new Rect(card.x + (card.width - 240) / 2f, card.y + 100, 240, 56);
                Color fill = Palette.ReadableFill(Palette.Butter, Palette.UiText);
                if (btn.Contains(Event.current.mousePosition)) fill = Color.Lerp(fill, Color.white, 0.18f);
                Pill(new Rect(btn.x, btn.y + 4, btn.width, btn.height), new Color(0.24f, 0.26f, 0.34f, 0.18f));
                Pill(btn, fill);
                GUI.Label(btn, _passStopLabel ?? "Stop", _buttonText);
                if (GUI.Button(btn, GUIContent.none, GUIStyle.none)) StopPassingEarly();
            }
        }

        // ---------- Grumpy (too little sleep) ----------

        float _grumpyNoticeUntil;

        /// <summary>When the busker turns grumpy, say so for a few seconds: why, what it does, and how to fix it.</summary>
        void DrawGrumpyNotice()
        {
            if (Career.JustGotGrumpy)
            {
                Career.JustGotGrumpy = false;
                _grumpyNoticeUntil = Time.unscaledTime + 5f;
            }
            if (Time.unscaledTime > _grumpyNoticeUntil || !Career.Grumpy) return;
            var card = new Rect(_w / 2f - 320, 270, 640, 96);
            Pill(new Rect(card.x + 4, card.y + 8, card.width, card.height), PanelShadow);
            Pill(card, Palette.ReadableFill(Palette.Peach, Palette.UiText));
            GUI.Label(new Rect(card.x, card.y + 8, card.width, 40), "<b>Grumpy!</b>  Too sleepy for too long.", _textCentre);
            GUI.Label(new Rect(card.x, card.y + 48, card.width, 34),
                $"Powers -{Mathf.RoundToInt((1f - Career.GrumpyPowerFactor) * 100)}% until you sleep for an hour or more.", Centred(_small));
        }

        // ---------- Timeline: the next few hours ----------

        /// <summary>Hours shown on the timeline at once.</summary>
        const float TimelineHours = 5f;
        GUIStyle _timelineHour, _timelineBar;

        /// <summary>The game time right now, smoothly: mid-set it follows the set, and on the map it follows the walk.</summary>
        float SmoothGameMinutes
        {
            get
            {
                return GameClock.DayIndex * GameClock.MinutesPerDay + _session.ClockMinuteOfDay + PendingMinutes;
            }
        }

        /// <summary>
        /// A timeline of the next five hours, split into hours (9am, 10am, 11am...). The left edge is now, so it
        /// only moves when game time moves. Time you've booked shows as coloured bars: permits in coral, work
        /// shifts in green.
        /// </summary>
        void DrawTimeline(Rect r)
        {
            if (_timelineHour == null)
            {
                _timelineHour = new GUIStyle(_small) { alignment = TextAnchor.MiddleLeft, wordWrap = false, richText = true, fontSize = 15 };
                _timelineHour.normal.textColor = Palette.Cream;
                Palette.NoHover(_timelineHour);
                _timelineBar = new GUIStyle(_timelineHour) { alignment = TextAnchor.MiddleLeft };
                _timelineBar.normal.textColor = Palette.Ink;
                Palette.NoHover(_timelineBar);
            }

            Pill(new Rect(r.x + 2, r.y + 4, r.width, r.height), new Color(0.24f, 0.26f, 0.34f, 0.2f));
            Pill(r, Palette.Ink);

            var inner = new Rect(r.x + 14, r.y, r.width - 28, r.height);
            float t = SmoothGameMinutes;
            float pxPerMinute = inner.width / (TimelineHours * 60f);
            float X(float minute) => (minute - t) * pxPerMinute;
            float labelH = Mathf.Min(22f, r.height * 0.42f);
            var barRow = new Rect(0, labelH + 2, inner.width, r.height - labelH - 8);

            GUI.BeginGroup(inner);

            // Booked time: work shifts, then permits on top.
            float windowEnd = t + TimelineHours * 60f;
            int day = GameClock.DayIndex;
            for (int d = day - 1; d <= day + 1; d++)
            {
                foreach (int id in Career.Jobs)
                {
                    var job = JobCentre.All[id];
                    if (!job.WorksOn(((d % 7) + 7) % 7)) continue;
                    if (d == day && Career.WorkedShiftToday(id)) continue;
                    int start = d * GameClock.MinutesPerDay + job.StartHour * 60;
                    TimelineBar(barRow, X(start), X(start + job.ShiftHours * 60), Palette.Leaf, $"{job.Title}, {job.Workplace}");
                }
            }
            foreach (var p in Career.Permits)
                if (p.EndMinutes > t && p.StartMinutes < windowEnd)
                    TimelineBar(barRow, X(p.StartMinutes), X(p.EndMinutes), Palette.Coral, $"Permit: {Venue.All[p.VenueIndex].Name}");

            // The hours: a tick and a label for each.
            int firstHour = Mathf.FloorToInt(t / 60f);
            for (int h = firstHour; h <= firstHour + (int)TimelineHours + 1; h++)
            {
                float x = X(h * 60f);
                if (x > inner.width) break;
                if (x < -1f) continue; // this hour has started: it's gone off the left edge
                // A faint, almost see-through line on the hour, top to bottom (a plain rectangle, not a rounded pill).
                Line(new Rect(x, 0, 2, r.height), new Color(Palette.Cream.r, Palette.Cream.g, Palette.Cream.b, 0.12f));
                int hourOfDay = h % 24;
                string label = hourOfDay == 0 ? $"<b>{GameClock.ShortDayNames[(h / 24) % 7]}</b>" : GameClock.FormatHour(hourOfDay);
                GUI.Label(new Rect(x + 5, 2, 80, labelH), label, _timelineHour);
            }
            GUI.EndGroup();

            // Now: a butter line at the left edge.
            Line(new Rect(inner.x - 2, r.y + 6, 3, r.height - 12), Palette.Butter);
        }

        /// <summary>A plain filled rectangle (Pill's rounded corners make a mess of very thin shapes).</summary>
        static void Line(Rect rect, Color color)
        {
            if (_painting != null) { _painting.Box(rect, color); return; }
            if (NothingToDraw) return;
            var old = GUI.color;
            color.a *= _fade;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        /// <summary>How solid dots and lines are drawn: below 1 only while the hero's badge is blinking.</summary>
        static float _fade = 1f;

        /// <summary>One booked stretch on the timeline, clipped to what's visible, with its name if there's room.</summary>
        void TimelineBar(Rect row, float x0, float x1, Color color, string label)
        {
            x0 = Mathf.Max(x0, row.x);
            x1 = Mathf.Min(x1, row.xMax);
            if (x1 - x0 < 2f) return;
            var bar = new Rect(x0, row.y, x1 - x0, row.height);
            Pill(bar, Palette.ReadableFill(color, Palette.Ink));
            if (bar.width < 40f) return;
            GUI.BeginGroup(new Rect(bar.x + 6, bar.y, bar.width - 10, bar.height));
            GUI.Label(new Rect(0, 0, 600, bar.height), label, _timelineBar);
            GUI.EndGroup();
        }

        // ---------- Options ----------

        bool _optionsOpen;
        int _draggingSlider = -1;

        /// <summary>Opening the options mid-set pauses the game (the music keeps playing so you can hear the levels).</summary>
        void SetOptionsOpen(bool open)
        {
            _optionsOpen = open;
            _draggingSlider = -1;
            Time.timeScale = open ? 0f : 1f;
        }

        void OnDisable()
        {
            if (_optionsOpen || _newspaperOpen) Time.timeScale = 1f;
        }

        bool _eachSoundOpen;

        /// <summary>A tick box per sound the game makes, in two columns (the backing music, and what the busker plays),
        /// so each can be switched off to hear what's what.</summary>
        void DrawEachSound(GuitarSynth synth, float x, float y, float w)
        {
            bool drums = Career.Instrument == Instrument.Drums;
            (GuitarSynth.SoundPart part, string label)[] music =
            {
                (GuitarSynth.SoundPart.BackingGuitar, Career.Instrument == Instrument.Bass ? "Bass line" : Career.Instrument == Instrument.Keyboard ? "Keyboard chords" : "Guitar chords" + (drums ? "  (guitar only)" : "")),
                (GuitarSynth.SoundPart.BeatKick, "Beat: kick drum"),
                (GuitarSynth.SoundPart.BeatSnare, "Beat: snare"),
                (GuitarSynth.SoundPart.BeatHats, "Beat: hi-hats"),
                (GuitarSynth.SoundPart.BeatCymbals, "Beat: ride and crash"),
                (GuitarSynth.SoundPart.BeatToms, "Beat: tom fills"),
                (GuitarSynth.SoundPart.BeatPercussion, "Beat: rim, brushes, shaker"),
            };
            (GuitarSynth.SoundPart part, string label)[] effects =
            {
                (GuitarSynth.SoundPart.AttackNotes, drums ? "Counted hi-hats (attacks)" : "Melody notes (attacks)"),
                (GuitarSynth.SoundPart.Crits, "Crits"),
                (GuitarSynth.SoundPart.PowerSkill, drums ? "Drum Roll" : "Power Chord"),
                (GuitarSynth.SoundPart.ChainSkill, drums ? "Cymbal Crash" : "Chain Chord"),
                (GuitarSynth.SoundPart.Flam, "Flam" + (drums ? "" : "  (drums only)")),
                (GuitarSynth.SoundPart.Coins, "Tips (coin clink)"),
            };
            float cw = (w - 24) / 2f;
            GUI.Label(new Rect(x, y, cw, 32), "<b>Music</b>", _text);
            GUI.Label(new Rect(x + cw + 24, y, cw, 32), "<b>What you play</b>", _text);
            for (int col = 0; col < 2; col++)
            {
                var list = col == 0 ? music : effects;
                for (int i = 0; i < list.Length; i++)
                {
                    var row = new Rect(x + col * (cw + 24), y + 40 + i * 44, cw, 40);
                    bool on = synth.IsOn(list[i].part);
                    var box = new Rect(row.x, row.y + 4, 32, 32);
                    bool hover = row.Contains(Event.current.mousePosition);
                    Pill(box, Palette.UiText);
                    Pill(new Rect(box.x + 3, box.y + 3, box.width - 6, box.height - 6), hover ? Color.white : Palette.Cream);
                    if (on) Pill(new Rect(box.x + 8, box.y + 8, box.width - 16, box.height - 16), Palette.Leaf);
                    GUI.Label(new Rect(row.x + 44, row.y + 4, row.width - 44, 32), list[i].label, _small);
                    if (GUI.Button(row, GUIContent.none, GUIStyle.none)) synth.SetOn(list[i].part, !on);
                }
            }
            GUI.Label(new Rect(x + cw + 24, y + 40 + 6 * 44 + 6, cw, 30),
                _session.IsPlaying ? "Takes effect when you close this." : "Remembered next time you play.", _small);
        }

        string _saveMessage;
        float _saveMessageAt;
        int _quitArmed;      // 1 = quit to menu, 2 = quit game: waiting for the second click
        float _quitArmedAt;

        void QuitToMenu()
        {
            _quitArmed = 0;
            SetOptionsOpen(false);
            _profileOpen = _fanLevelsOpen = false;
            _newspaperOpen = false;
            _homeGenre = null;
            _choice = null;
            _travelArrive = null; // (a walk or train ride in progress is dropped, not finished)
            _passDone = null;
            _saveSummaryFrame = -1000;
            _session.QuitToMenu();
        }

        /// <summary>Game over: the busker has retired, worn down by ill health or too unhappy to carry on.</summary>
        void DrawRetired()
        {
            var panel = Panel(1000, 620);
            float x = panel.x + 50, w = panel.width - 100, y = panel.y + 40;
            GUI.Label(new Rect(x, y, w, 60), $"{Career.BuskerName} has retired", Centred(_title));
            y += 72;
            string kit = Career.Instrument == Instrument.Drums ? "drumsticks" : Instruments.NameOf(Career.Instrument);
            string why = Career.RetiredFromIllHealth
                ? $"Worn down and unwell (health {Career.HealthShown}), {Career.BuskerName} hangs up the {kit} for good."
                : $"Too miserable to carry on (happiness {Career.HappinessShown}), {Career.BuskerName} puts the {kit} away for good.";
            float wh = _text.CalcHeight(new GUIContent(why), w);
            GUI.Label(new Rect(x, y, w, wh), why, Centred(_text));
            y += wh + 10;
            GUI.Label(new Rect(x, y, w, 30), "<b>Game over.</b> Keep an eye on the health and happiness bars at home next time.", Centred(_small));
            y += 50;
            var best = Career.BestAttribute;
            (string value, string label)[] stats =
            {
                ($"{GameClock.DayNumber}", "days"),
                ($"{Career.SetsPlayed}", "sets played"),
                ($"{Career.Fans}", "fans"),
                ($"{Money.Text(Career.Cash)}", "cash"),
                ($"{Career.Attribute(best)}", $"{AttributeDef.For(best).Name.ToLowerInvariant()} (best)"),
            };
            float gap = 12, cw = (w - gap * (stats.Length - 1)) / stats.Length;
            for (int i = 0; i < stats.Length; i++)
            {
                var r = new Rect(x + i * (cw + gap), y, cw, 74);
                Pill(r, Card);
                GUI.Label(new Rect(r.x, r.y + 6, r.width, 36), stats[i].value, _statNumber);
                GUI.Label(new Rect(r.x, r.y + 42, r.width, 26), stats[i].label, _statLabel);
            }
            if (Button(new Rect(panel.center.x - 180, panel.yMax - 110, 360, 70), "Back to the start", Palette.Coral, true))
                QuitToMenu();
        }

        static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
        string _saveSummary;
        int _saveSummaryFrame = -1000;

        void DrawOptions()
        {
            var panel = Panel(960, 844);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 30;
            GUI.Label(new Rect(x, y, w, 56), _eachSoundOpen ? "Options: each sound" : "Options", _title);
            if (GuitarSynth.Instance != null &&
                Button(new Rect(panel.xMax - 44 - 260, y + 4, 260, 52), _eachSoundOpen ? "Back to volumes" : "Each sound...", Card, true))
                _eachSoundOpen = !_eachSoundOpen;
            y += 64;
            GUI.Label(new Rect(x, y, w, 30), _session.IsPlaying ? "The set is paused while this is open." : "Sound settings are remembered next time you play.", _small);
            y += 54;

            var synth = GuitarSynth.Instance;
            if (synth == null)
            {
                GUI.Label(new Rect(x, y, w, 40), "No sound device found.", _text);
            }
            else if (_eachSoundOpen)
            {
                DrawEachSound(synth, x, y - 6, w);
            }
            else
            {
                bool soundOn = synth.SoundOn;
                VolumeRow(ref y, x, w, 0, "Sound (master)", "Everything", synth.SoundOn, synth.MasterVolume, true,
                    on => synth.SoundOn = on, v => synth.MasterVolume = v);
                VolumeRow(ref y, x, w, 1, "Music", "Backing chords  ·  key M", synth.MusicOn, synth.MusicVolume, soundOn,
                    on => synth.MusicOn = on, v => synth.MusicVolume = v);
                VolumeRow(ref y, x, w, 2, "Sound effects", "Notes, crits, Power Chord  ·  key N", synth.EffectsOn, synth.EffectsVolume, soundOn,
                    on => synth.EffectsOn = on, v => synth.EffectsVolume = v);
            }

            DrawStyleBonusOption(new Rect(x, panel.yMax - 330, w, 62));
            if (OptionRow(new Rect(x, panel.yMax - 256, w, 62), FpsCounter.Shown, "Show FPS", "frames a second, in the bottom left corner")) FpsCounter.Shown = !FpsCounter.Shown;

            // Quitting: back to the start screen (a new game, or load the save), or close the game.
            // Either asks for a second click, since anything not saved is lost.
            bool armed = _quitArmed != 0 && Time.unscaledTime - _quitArmedAt < 3f;
            if (!armed) _quitArmed = 0;
            bool onMenu = _session.CurrentPhase == BuskingSession.Phase.ChooseStyle;
            float qw = (w - 16) / 2f, qy = panel.yMax - 180;
            if (Button(new Rect(x, qy, qw, 60), _quitArmed == 1 ? "Click again: unsaved progress is lost" : "Quit to main menu",
                    onMenu ? Disabled : _quitArmed == 1 ? Palette.Coral : Card, !onMenu))
            {
                if (_quitArmed == 1) QuitToMenu();
                else { _quitArmed = 1; _quitArmedAt = Time.unscaledTime; }
            }
            if (Button(new Rect(x + qw + 16, qy, qw, 60), _quitArmed == 2 ? "Click again to close the game" : "Quit game",
                    _quitArmed == 2 ? Palette.Coral : Card, true))
            {
                if (_quitArmed == 2 || onMenu) QuitGame();
                else { _quitArmed = 2; _quitArmedAt = Time.unscaledTime; }
            }

            // Save game: one slot, loaded from the start screen. Not mid-set, and not before the game has started.
            bool canSave = !_session.IsPlaying && _session.CurrentPhase != BuskingSession.Phase.ChooseStyle;
            if (Button(new Rect(x, panel.yMax - 100, 240, 66), "Save game", canSave ? Palette.Butter : Disabled, canSave))
            {
                _saveMessage = Career.Save(_busker.CurrentGenre) ? "Game saved." : "Couldn't save the game.";
                _saveMessageAt = Time.unscaledTime;
            }
            string saveNote = _saveMessage != null && Time.unscaledTime - _saveMessageAt < 4f ? _saveMessage
                : _session.IsPlaying ? "Finish the set to save." : !canSave ? "Start a game to save it." : "Replaces any earlier save.";
            GUI.Label(new Rect(x + 256, panel.yMax - 84, 360, 36), saveNote, _small);

            if (Button(new Rect(panel.xMax - 44 - 240, panel.yMax - 100, 240, 66), _session.IsPlaying ? "Back to the set" : "Done", ButtonTeal, true))
                SetOptionsOpen(false);
        }

        /// <summary>One row: an on/off checkbox, the name and what it does. True when it's clicked.</summary>
        bool OptionRow(Rect row, bool on, string name, string desc)
        {
            Pill(row, Card);
            var box = new Rect(row.x + 24, row.y + 13, 36, 36);
            Pill(box, Palette.UiText);
            Pill(new Rect(box.x + 4, box.y + 4, box.width - 8, box.height - 8), box.Contains(Event.current.mousePosition) ? Color.white : Palette.Cream);
            if (on) Pill(new Rect(box.x + 9, box.y + 9, box.width - 18, box.height - 18), Palette.Leaf);
            GUI.Label(new Rect(box.xMax + 20, row.y, row.width - 90, row.height), $"<b>{name}</b>   <size=18>{desc}</size>", _text);
            return GUI.Button(row, GUIContent.none, GUIStyle.none);
        }

        /// <summary>One row: an on/off checkbox, the name, a volume slider and the percentage.</summary>
        void VolumeRow(ref float y, float x, float w, int id, string name, string desc, bool on, float volume, bool parentOn,
            System.Action<bool> setOn, System.Action<float> setVolume)
        {
            var row = new Rect(x, y, w, 104);
            Pill(row, Card);

            // Checkbox.
            var box = new Rect(row.x + 24, row.y + 30, 44, 44);
            bool hover = box.Contains(Event.current.mousePosition);
            Pill(box, Palette.UiText);
            Pill(new Rect(box.x + 4, box.y + 4, box.width - 8, box.height - 8), hover ? Color.white : Palette.Cream);
            if (on) Pill(new Rect(box.x + 11, box.y + 11, box.width - 22, box.height - 22), Palette.Leaf);
            if (GUI.Button(new Rect(box.x - 6, box.y - 6, box.width + 12, box.height + 12), GUIContent.none, GUIStyle.none))
                setOn(!on);

            bool active = on && parentOn;
            GUI.Label(new Rect(box.xMax + 20, row.y + 14, 300, 40), $"<b>{name}</b>", _text);
            GUI.Label(new Rect(box.xMax + 20, row.y + 54, 360, 34), on ? desc : "Off", _small);

            // Slider.
            var track = new Rect(row.x + 430, row.y + 46, row.width - 430 - 130, 12);
            float v = Slider(track, volume, id);
            if (v != volume) setVolume(v);
            GUI.Label(new Rect(track.xMax + 20, row.y, 90, row.height), $"{Mathf.RoundToInt(v * 100)}%", _textRight);
            y += row.height + 16;
        }

        /// <summary>A horizontal slider: click or drag anywhere on it. Dimmed (but still usable) when its sound is off.</summary>
        float Slider(Rect track, float value, int id)
        {
            var e = Event.current;
            var hit = new Rect(track.x - 14, track.y - 22, track.width + 28, track.height + 44);
            if (e.type == EventType.MouseDown && e.button == 0 && hit.Contains(e.mousePosition))
            {
                _draggingSlider = id;
                value = Mathf.Clamp01((e.mousePosition.x - track.x) / track.width);
                e.Use();
            }
            else if (e.type == EventType.MouseDrag && _draggingSlider == id)
            {
                value = Mathf.Clamp01((e.mousePosition.x - track.x) / track.width);
                e.Use();
            }
            else if (e.type == EventType.MouseUp && _draggingSlider == id)
            {
                _draggingSlider = -1;
            }

            Pill(track, Palette.PavingTile);
            Pill(new Rect(track.x, track.y, track.width * value, track.height), Palette.Teal);
            float kx = track.x + track.width * value;
            bool hot = _draggingSlider == id || hit.Contains(e.mousePosition);
            float ks = hot ? 36 : 32;
            Dot(new Rect(kx - ks / 2, track.center.y - ks / 2, ks, ks), Palette.UiText);
            Dot(new Rect(kx - ks / 2 + 4, track.center.y - ks / 2 + 4, ks - 8, ks - 8), Palette.Cream);
            return value;
        }

        const float CornerClockSize = 100;
        GUIStyle _clockTab;
        /// <summary>Left edge of the top bar's info pill, to the right of the corner clock.</summary>
        static float InfoLeft => 16 + CornerClockSize + 14;

        /// <summary>
        /// The game clock: a 12-hour face in the top-left corner, all game long. During a set it follows the
        /// set's time, with a bar underneath for how much of the set is left, in game minutes. Drawn last, on top of panels.
        /// </summary>
        void DrawCornerClock()
        {
            var face = new Rect(16, 10, CornerClockSize, CornerClockSize);
            // While walking on the map, the hands move on through the trip.
            DrawClockFace(face, _session.ClockMinuteOfDay + PendingMinutes);
            if (!_session.IsPlaying) return;
            var bar = new Rect(face.x + 2, face.yMax + 14, face.width - 4, 22); // below the am/pm tab, above the newspaper
            float left01 = Mathf.Clamp01(_session.TimeLeft / _session.SetLength);
            Pill(new Rect(bar.x - 2, bar.y - 2, bar.width + 4, bar.height + 4), Palette.Cream);
            Pill(bar, Palette.PavingTile);
            // The full bar, cut off where the time's got to (so its round end stays round right down to nothing).
            GUI.BeginGroup(new Rect(bar.x, bar.y, bar.width * left01, bar.height));
            Pill(new Rect(0, 0, bar.width, bar.height), Palette.Coral);
            GUI.EndGroup();
            GUI.Label(bar, $"<size=15><b>{_session.SetMinutesLeft} min left</b></size>", _textCentre);
        }

        /// <summary>An analogue 12-hour clock: hour marks, hour and minute hands, and "am"/"pm".</summary>
        void DrawClockFace(Rect face, float minuteOfDay, bool amPmInside = true)
        {
            var c = face.center;
            float rad = face.width / 2f;
            float k = face.width / 112f; // sizes below are for a 112-wide face
            Dot(new Rect(face.x + 2 * k, face.y + 5 * k, face.width, face.height), new Color(0.24f, 0.26f, 0.34f, 0.2f)); // shadow
            Dot(face, Palette.Ink);                                                                                     // rim
            float rim = Mathf.Max(3f, 5 * k);
            Dot(new Rect(face.x + rim, face.y + rim, face.width - 2 * rim, face.height - 2 * rim), Palette.Cream);

            // Hour marks: bigger at 12, 3, 6 and 9.
            for (int h = 0; h < 12; h++)
            {
                float a = h * 30f * Mathf.Deg2Rad;
                bool major = h % 3 == 0;
                float r = rad - (major ? 15 : 13) * k, s = Mathf.Max(2.5f, (major ? 9 : 5) * k);
                var p = new Vector2(c.x + Mathf.Sin(a) * r, c.y - Mathf.Cos(a) * r);
                Dot(new Rect(p.x - s / 2, p.y - s / 2, s, s), major ? Palette.Ink : new Color(0.55f, 0.56f, 0.62f));
            }

            float minute = minuteOfDay % 60f;
            float hour12 = (minuteOfDay / 60f) % 12f;
            bool pm = (minuteOfDay % GameClock.MinutesPerDay) >= 12 * 60;
            int amPmSize = Mathf.Max(11, Mathf.RoundToInt(15 * k));


            ClockHand(c, hour12 * 30f, rad * 0.5f, Mathf.Max(3f, 7 * k), Palette.Ink);
            ClockHand(c, minute * 6f, rad * 0.74f, Mathf.Max(2f, 4 * k), Palette.Coral);
            float hub = Mathf.Max(6f, 12 * k);
            Dot(new Rect(c.x - hub / 2, c.y - hub / 2, hub, hub), Palette.Ink);
            if (amPmInside)
            {
                // A little tab on the bottom of the rim, clear of the hands.
                var tab = new Rect(c.x - 22 * k, face.yMax - 15 * k, 44 * k, 24 * k);
                Pill(tab, Palette.Ink);
                if (_clockTab == null)
                {
                    _clockTab = new GUIStyle(_textCentre);
                    _clockTab.normal.textColor = Palette.Cream;
                    Palette.NoHover(_clockTab);
                }
                GUI.Label(tab, $"<size={amPmSize}><b>{(pm ? "pm" : "am")}</b></size>", _clockTab);
            }
        }

        /// <summary>A hand pointing up from the centre, turned clockwise by degrees.</summary>
        void ClockHand(Vector2 centre, float degrees, float length, float width, Color color)
        {
            var oldMatrix = GUI.matrix;
            var oldColor = GUI.color;
            var pivot = new Vector3(centre.x, centre.y, 0f);
            GUI.matrix = oldMatrix * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, degrees), Vector3.one) *
                         Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
            GUI.color = color;
            GUI.DrawTexture(new Rect(centre.x - width / 2f, centre.y - length, width, length + width / 2f), Texture2D.whiteTexture);
            GUI.color = oldColor;
            GUI.matrix = oldMatrix;
        }

        void DrawGenreButtons()
        {
            const float bw = 230, bh = 80, gap = 16;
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
                // Label sits in the top part; the bottom strip is the xp bar towards the next level.
                bool clicked = Button(rect, "", selected ? c : Color.Lerp(c, Palette.Cream, 0.45f), true);
                GUI.Label(new Rect(rect.x, rect.y + 2, rect.width, rect.height - 22), $"{i + 1}   {g}  <size=17>Lv {Career.GenreLevel(g)}</size>", _buttonText);
                var (have, need) = Career.GenreProgress(g);
                var bar = new Rect(rect.x + 22, rect.yMax - 22, rect.width - 44, 12);
                Pill(bar, Palette.Cream);
                float frac = need > 0 ? Mathf.Clamp01(have / need) : 1f;
                if (frac > 0f) Pill(new Rect(bar.x, bar.y, Mathf.Max(bar.height, bar.width * frac), bar.height), Color.Lerp(c, Palette.Ink, 0.35f));
                if (clicked) _busker.SetGenre(g);
            }

            DrawPowerCooldowns(DrawSkillButtons(_h - 70, x - 20));
            DrawBandPanel(BandPanelRect(_w - 16f, _h - 70f, _w - 16f - (x + total) - 20f), false);

            int listening = 0;
            foreach (var p in PasserBy.All)
                if (p.CurrentState == PasserBy.State.Listening) listening++;

            string power = Career.PowersRemoved ? "" : Career.Level(UpgradeId.PowerChord, _busker.CurrentGenre) > 0
                ? $"{SkillName(UpgradeId.PowerChord)}: on   ·   "
                : $"No {SkillName(UpgradeId.PowerChord)} for {_busker.CurrentGenre} yet   ·   ";
            if (Career.Level(UpgradeId.ChainChord, _busker.CurrentGenre) > 0) power += $"{SkillName(UpgradeId.ChainChord)}: on   ·   ";
            if (Career.Instrument == Instrument.Drums && Career.Level(UpgradeId.Flam, _busker.CurrentGenre) > 0) power += $"{SkillName(UpgradeId.Flam)}: on   ·   ";
            var (story, buzz) = Career.NewsBuzz;
            string news = story != null ? $"In the paper: more {story.Genre} fans about   ·   " : "";
            string chairHint = _busker.ChairOut ? (_busker.IsSitting ? "C: stand up   ·   " : _busker.NearChair ? "C: sit on your chair   ·   " : "") : "";
            string hint = chairHint + power + news + $"Crowd: {listening}   ·   Big coloured numbers mean they like the style   ·   Click someone to focus on them   ·   " + (!Instruments.CanWalk ? "" : "WASD/arrows: walk   ·   ") + "Keys 1-4: style   ·   M: music   ·   N: effects";
            float hw = _small.CalcSize(new GUIContent(hint)).x + 40;
            var hintRect = new Rect((_w - hw) / 2f, _h - 52, hw, 38);
            Pill(hintRect, new Color(Palette.Cream.r, Palette.Cream.g, Palette.Cream.b, 0.9f));
            GUI.Label(hintRect, hint, Centred(_small));

            // Walking about, or playing worn out, weakens the powers: say so while it's happening.
            if (_busker.IsMoving || Career.WornOut || _busker.IsSitting || (_session.PlayingWithoutPermit && !_session.SetOfficerChecked))
            {
                string moving = string.Join("   ·   ", new[] {
                    _busker.IsMoving ? $"Walking: powers -{Mathf.RoundToInt((1f - _busker.movingPowerFactor) * 100)}%" : null,
                    Career.WornOut ? $"Worn out: powers -{Mathf.RoundToInt((1f - Career.WornOutFactor) * 100)}%" : null,
                    _session.PlayingWithoutPermit && !_session.SetOfficerChecked ? $"No permit: £{BuskingSession.NoPermitFine} fine ticket if the police check" : null,
                    _busker.IsSitting ? $"Sitting: range -{Mathf.RoundToInt((1f - Busker.SittingRangeFactor) * 100)}%, resting" : null }
                    .Where(t => t != null));
                float mw = _small.CalcSize(new GUIContent(moving)).x + 40;
                var movingRect = new Rect((_w - mw) / 2f, y - 64, mw, 38);
                Pill(movingRect, Palette.ReadableFill(Palette.Peach, Palette.UiText));
                GUI.Label(movingRect, $"<b>{moving}</b>", Centred(_small));
            }
        }

        /// <summary>
        /// Bottom left, during a set: a card for each power the busker has for this style, with a bar that fills as
        /// it recharges and the seconds left, turning bright with "READY" when it's about to go off.
        /// </summary>
        GUIStyle _smallRight;

        void DrawPowerCooldowns(float bottom)
        {
            var powers = new List<UpgradeId> { Career.Instrument == Instrument.Drums ? UpgradeId.Flam : UpgradeId.PowerChord, UpgradeId.ChainChord };
            powers.RemoveAll(id => Career.Level(id, _busker.CurrentGenre) <= 0);
            if (powers.Count == 0) return;

            const float cw = 270, ch = 54, gap = 8, x = 24;
            Color c = Genres.ColorOf(_busker.CurrentGenre);
            float y = bottom - powers.Count * ch - (powers.Count - 1) * gap;
            foreach (var id in powers)
            {
                var card = new Rect(x, y, cw, ch);
                float charge = _busker.PowerCharge(id);
                bool ready = charge >= 0.999f;
                Pill(card, ready ? Palette.ReadableFill(c, Palette.UiText) : new Color(Palette.Cream.r, Palette.Cream.g, Palette.Cream.b, 0.92f));
                string state = ready ? "READY" : $"{Mathf.CeilToInt(_busker.PowerSecondsLeft(id))}s";
                GUI.Label(new Rect(card.x + 16, card.y + 4, cw - 32, 26), $"<b>{SkillName(id)}</b>", _small);
                _smallRight ??= new GUIStyle(_small) { alignment = TextAnchor.UpperRight };
                _smallRight.fontSize = _small.fontSize;
                GUI.Label(new Rect(card.x + 16, card.y + 4, cw - 32, 26), ready ? $"<b>{state}</b>" : state, _smallRight);
                var bar = new Rect(card.x + 16, card.yMax - 18, cw - 32, 10);
                Pill(bar, ready ? Palette.Cream : new Color(0.82f, 0.8f, 0.76f));
                if (charge > 0f) Pill(new Rect(bar.x, bar.y, Mathf.Max(bar.height, bar.width * charge), bar.height), Color.Lerp(c, Palette.Ink, 0.35f));
                y += ch + gap;
            }
        }

        /// <summary>The reporter is a mini boss: while they're listening, a big bar at the top shows how close you are.</summary>
        void DrawReporterBar()
        {
            PasserBy reporter = null;
            foreach (var p in PasserBy.All)
                if (p != null && p.ReporterListening) { reporter = p; break; }
            if (reporter == null) return;

            var card = new Rect(_w / 2f - 330, 84, 660, 112);
            Pill(new Rect(card.x + 4, card.y + 8, card.width, card.height), PanelShadow);
            Pill(card, Palette.Cream);
            GUI.Label(new Rect(card.x + 24, card.y + 6, card.width - 48, 36),
                $"<b>THE DAILY STRUM</b>  ·  reporter {reporter.Profile.Name}", _text);
            int secs = Mathf.CeilToInt(reporter.ReportTimeLeft);
            var timeRect = new Rect(card.xMax - 190, card.y + 6, 166, 36);
            GUI.Label(timeRect, $"leaves in {secs}s", new GUIStyle(_small) { alignment = TextAnchor.MiddleRight });

            var bar = new Rect(card.x + 24, card.y + 46, card.width - 48, 22);
            Pill(bar, Palette.PavingTile);
            Pill(new Rect(bar.x, bar.y, Mathf.Max(22f, bar.width * reporter.Resistance01), bar.height), ReporterBarColor);
            GUI.Label(new Rect(card.x + 24, card.y + 72, card.width - 48, 32),
                "Hard to impress: play a style they like and keep at it, or they lose interest.", _small);
        }

        static readonly Color ReporterBarColor = new Color(0.32f, 0.36f, 0.5f);

        // ---------- Panels ----------

        void DrawChooseStyle()
        {
            var panel = Panel(1180, 900);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 34;

            // Who the busker is.
            GUI.Label(new Rect(x, y, w, 56), "Your busker", _title);
            // Exit: closes the game (nothing to lose on this screen, so no second click).
            if (Button(new Rect(panel.xMax - 44 - 160, y + 4, 160, 52), "Exit", Card, true))
                QuitGame();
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
            GUI.Label(new Rect(x, y, w, 30), $"Age {Career.BuskerAge}: just starting out, with " + (Career.Instrument == Instrument.Drums ? "a second-hand street drum kit." : Career.Instrument == Instrument.Bass ? "a second-hand bass guitar and a little battery amp." : Career.Instrument == Instrument.Keyboard ? "a second-hand keyboard on a wobbly stand." : "a second-hand acoustic guitar."), _small);
            y += 50;

            GUI.Label(new Rect(x, y, w, 56), "What do you play?", _title);
            // Instrument (changes the busker's look, the music and the attack sounds).
            var instruments = new[] { (Instrument.Guitar, "Guitar"), (Instrument.Bass, "Bass"), (Instrument.Keyboard, "Keyboard"), (Instrument.Drums, "Drums") };
            for (int i = 0; i < instruments.Length; i++)
            {
                var (inst, label) = instruments[i];
                bool on = Career.Instrument == inst;
                var r = new Rect(x + w - (instruments.Length - i) * 162, y + 2, 150, 52);
                if (on) Pill(new Rect(r.x - 5, r.y - 5, r.width + 10, r.height + 10), Palette.Ink);
                if (Button(r, label, on ? Palette.Butter : Card, true) && !on)
                {
                    Career.Instrument = inst;
                    _busker.RebuildLook();
                }
            }
            y += 62;
            GUI.Label(new Rect(x, y, w, 60),
                "Pick the instrument your busker owns and the style they know at the start. You can buy the other instruments and learn the " +
                "other styles later at the music store. Click a style to hear it.", _text);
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
                string blurb = Career.Instrument == Instrument.Drums ? DrumBeat.For(g).Description : Career.Instrument == Instrument.Bass ? BassGuitar.Describe(g) : Career.Instrument == Instrument.Keyboard ? KeyboardParts.For(g).Description : lesson != null ? lesson.Description : "";
                GUI.Label(new Rect(card.x + 18, card.y + 96, card.width - 36, 80), blurb, _textCentre);
                GUI.Label(new Rect(card.x + 18, card.y + 190, card.width - 36, 40), $"{Mathf.RoundToInt(style.Bpm)} bpm", Centred(_small));
                if (selected)
                    GUI.Label(new Rect(card.x, card.y + ch - 64, card.width, 40), "Playing...", Centred(_small));
                if (GUI.Button(card, GUIContent.none, GUIStyle.none))
                    _session.PreviewStyle(g);
            }
            y += ch + 40;

            // Load the saved game, if there is one (the summary is re-read now and then, not every frame).
            if (Time.frameCount - _saveSummaryFrame > 120)
            {
                _saveSummary = Career.HasSave ? Career.SaveSummary() : null;
                _saveSummaryFrame = Time.frameCount;
            }
            if (_saveSummary != null)
            {
                if (Button(new Rect(x, y, 300, 60), "Load saved game", ButtonTeal, true))
                {
                    _saveSummaryFrame = -1000;
                    _session.LoadGame();
                }
                GUI.Label(new Rect(x + 320, y + 14, w - 320, 36), _saveSummary, _small);
            }

            // Test mode tick box, left of the start button.
            var testBox = new Rect(panel.x + 44, panel.yMax - 89, 44, 44);
            bool testHover = new Rect(testBox.x - 6, testBox.y - 6, 330, 56).Contains(Event.current.mousePosition);
            Pill(testBox, Palette.UiText);
            Pill(new Rect(testBox.x + 4, testBox.y + 4, testBox.width - 8, testBox.height - 8), testHover ? Color.white : Palette.Cream);
            if (Career.TestMode) Pill(new Rect(testBox.x + 11, testBox.y + 11, testBox.width - 22, testBox.height - 22), Palette.Leaf);
            GUI.Label(new Rect(testBox.xMax + 14, panel.yMax - 100, 270, 36), "<b>Test mode</b>", _text);
            GUI.Label(new Rect(testBox.xMax + 14, panel.yMax - 66, 270, 30), $"All open, chain chord, £{Career.TestModeCash}", _small);
            if (GUI.Button(new Rect(testBox.x - 6, testBox.y - 6, 330, 56), GUIContent.none, GUIStyle.none))
                Career.TestMode = !Career.TestMode;

            bool named = !string.IsNullOrWhiteSpace(Career.BuskerName);
            if (Button(new Rect(panel.x + 44 + 340, panel.yMax - 100, panel.width - 88 - 340, 66),
                    named ? $"Start busking: {_session.PreviewGenre} {Instruments.NameOf(Career.Instrument)}" : "Give your busker a name", named ? Palette.Coral : Disabled, named))
            {
                Career.BuskerName = Career.BuskerName.Trim();
                _session.ChooseStartingStyle(_session.PreviewGenre);
            }
        }

        // ---------- Town map ----------

        static readonly Color MapGrass = new Color(0.82f, 0.91f, 0.76f);
        static readonly Color MapRoad = new Color(0.4f, 0.43f, 0.5f);       // tarmac
        static readonly Color MapKerb = new Color(0.82f, 0.84f, 0.87f);     // the kerbs either side
        static readonly Color MapLane = new Color(0.98f, 0.96f, 0.91f);     // dashed centre line
        static readonly Color MapFootpath = new Color(0.86f, 0.87f, 0.89f); // paving from a place to the road
        static readonly Color MapRiver = new Color(0.62f, 0.83f, 0.89f);
        static readonly Color MapPark = new Color(0.66f, 0.85f, 0.6f);

        static Color VenueColor(VenueTheme theme)
        {
            switch (theme)
            {
                case VenueTheme.StationUnderpass: return Palette.Teal;
                case VenueTheme.ParkBandstand: return Palette.Leaf;
                case VenueTheme.Riverside: return Palette.Lavender;
                case VenueTheme.NightStrip: return Palette.Heart;
                case VenueTheme.Pub: return Palette.Wood;
                case VenueTheme.StudentUnion: return new Color(0.4f, 0.58f, 0.86f);
                case VenueTheme.SkyTower: return new Color(0.3f, 0.5f, 0.78f);
                case VenueTheme.Docks: return new Color(0.36f, 0.47f, 0.62f);
                case VenueTheme.Footbridge: return new Color(0.78f, 0.6f, 0.38f);
                default: return Palette.Coral;
            }
        }

        // ---- Venue map icons: a little picture of each place, drawn from plain shapes ----

        void Tri(Rect r, Color color, bool up)
        {
            var old = GUI.color;
            GUI.color = color;
            // The triangle texture points down; flip it for one that points up.
            GUI.DrawTextureWithTexCoords(r, PlaceholderArt.Triangle.texture, up ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f));
            GUI.color = old;
        }

        /// <summary>A right-angled sail: half of an upward triangle, its upright edge on the mast (at x mast; the sail
        /// spreads to the left or right of it, `width` wide).</summary>
        void Sail(float mast, float top, float width, float height, Color color, bool left)
        {
            var clip = left ? new Rect(mast - width, top, width, height) : new Rect(mast, top, width, height);
            GUI.BeginGroup(clip);
            Tri(new Rect(left ? 0f : -width, 0f, width * 2f, height), color, true);
            GUI.EndGroup();
        }

        static readonly Color Beer = new Color(0.91f, 0.64f, 0.23f);
        static readonly Color Brick = new Color(0.86f, 0.62f, 0.5f);

        /// <summary>A train, head on (the stations' pin picture, and the train choice when travelling).</summary>
        void DrawTrainIcon(Rect r)
        {
            Rect S(float x, float y, float w, float h) => Sub(r, x, y, w, h);
            Color ink = Palette.Ink, cream = Palette.Cream;
            Dot(S(0.2f, 0.06f, 0.6f, 0.24f), cream);
            Line(S(0.2f, 0.18f, 0.6f, 0.56f), cream);
            Line(S(0.28f, 0.22f, 0.44f, 0.22f), Color.Lerp(Palette.Teal, ink, 0.55f));
            Line(S(0.2f, 0.62f, 0.6f, 0.06f), Palette.AwningRed);
            Dot(S(0.27f, 0.49f, 0.12f, 0.12f), Palette.Butter);
            Dot(S(0.61f, 0.49f, 0.12f, 0.12f), Palette.Butter);
            Line(S(0.3f, 0.74f, 0.07f, 0.1f), ink);
            Line(S(0.63f, 0.74f, 0.07f, 0.1f), ink);
            Line(S(0.08f, 0.84f, 0.84f, 0.05f), ink);
        }

        /// <summary>Someone walking, mid-stride, side on (the walk choice when travelling): one drawn picture,
        /// tinted, so it stays whole inside the map's scrolling group.</summary>
        void DrawWalkIcon(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, PlaceholderArt.Walker.texture);
            GUI.color = old;
        }

        /// <summary>The picture on a venue's map pin, inside the coloured circle (r is the square to draw in).</summary>
        void DrawVenueIcon(Venue v, Rect r)
        {
            Rect S(float x, float y, float w, float h) => Sub(r, x, y, w, h);
            Color ink = Palette.Ink, cream = Palette.Cream;
            // Every station underpass shares the train.
            string kind = v.Theme == VenueTheme.StationUnderpass ? "Central Station Underpass" : v.Name;
            switch (kind)
            {
                case "Market Square": // a market stall: striped awning, fruit on the counter
                    for (int k = 0; k < 4; k++) Line(S(0.1f + k * 0.2f, 0.16f, 0.2f, 0.22f), k % 2 == 0 ? Palette.AwningRed : cream);
                    for (int k = 0; k < 4; k++) Dot(S(0.1f + k * 0.2f, 0.31f, 0.2f, 0.14f), k % 2 == 0 ? Palette.AwningRed : cream);
                    Line(S(0.14f, 0.42f, 0.05f, 0.34f), ink);
                    Line(S(0.81f, 0.42f, 0.05f, 0.34f), ink);
                    Dot(S(0.22f, 0.5f, 0.16f, 0.16f), Palette.Leaf);
                    Dot(S(0.4f, 0.48f, 0.18f, 0.18f), Palette.Butter);
                    Dot(S(0.6f, 0.5f, 0.16f, 0.16f), Palette.AwningRed);
                    Line(S(0.1f, 0.64f, 0.8f, 0.14f), Palette.Wood);
                    break;
                case "Central Station Underpass": // a train, head on
                    DrawTrainIcon(r);
                    break;
                case "Old Quarter Underpass": // an old brick archway
                    Line(S(0.1f, 0.16f, 0.8f, 0.7f), Brick);
                    for (int row = 0; row < 5; row++)
                        for (int k = 0; k < 4; k++)
                            Line(S(0.1f + ((k + (row % 2) * 0.5f) % 4) * 0.2f, 0.16f + row * 0.14f, 0.02f, 0.14f), Color.Lerp(Brick, ink, 0.3f));
                    for (int row = 1; row < 5; row++) Line(S(0.1f, 0.16f + row * 0.14f, 0.8f, 0.02f), Color.Lerp(Brick, ink, 0.3f));
                    Dot(S(0.28f, 0.36f, 0.44f, 0.4f), ink);
                    Line(S(0.28f, 0.56f, 0.44f, 0.3f), ink);
                    Line(S(0.06f, 0.84f, 0.88f, 0.06f), cream);
                    break;
                case "University Underpass": // a stack of books under a mortarboard
                    Line(S(0.14f, 0.68f, 0.72f, 0.14f), Palette.Coral);
                    Line(S(0.2f, 0.53f, 0.62f, 0.14f), Palette.Butter);
                    Line(S(0.12f, 0.38f, 0.68f, 0.14f), Palette.Lavender);
                    Line(S(0.74f, 0.71f, 0.08f, 0.08f), cream);
                    Line(S(0.76f, 0.56f, 0.04f, 0.08f), cream);
                    Line(S(0.14f, 0.41f, 0.06f, 0.08f), cream);
                    Line(S(0.24f, 0.22f, 0.52f, 0.06f), ink);
                    Line(S(0.36f, 0.27f, 0.28f, 0.1f), ink);
                    Line(S(0.72f, 0.24f, 0.03f, 0.14f), Palette.Butter);
                    break;
                case "Southbank Underpass": // a skateboard, mid-roll
                    Line(S(0.04f, 0.32f, 0.16f, 0.04f), cream);
                    Line(S(0.0f, 0.42f, 0.2f, 0.04f), cream);
                    Line(S(0.04f, 0.52f, 0.16f, 0.04f), cream);
                    Dot(S(0.18f, 0.4f, 0.16f, 0.16f), Palette.Coral);
                    Dot(S(0.7f, 0.4f, 0.16f, 0.16f), Palette.Coral);
                    Line(S(0.26f, 0.44f, 0.52f, 0.12f), Palette.Coral);
                    Line(S(0.3f, 0.47f, 0.44f, 0.03f), Palette.Butter);
                    Line(S(0.32f, 0.56f, 0.06f, 0.06f), ink);
                    Line(S(0.62f, 0.56f, 0.06f, 0.06f), ink);
                    Dot(S(0.26f, 0.6f, 0.17f, 0.17f), ink);
                    Dot(S(0.57f, 0.6f, 0.17f, 0.17f), ink);
                    Dot(S(0.31f, 0.65f, 0.07f, 0.07f), cream);
                    Dot(S(0.62f, 0.65f, 0.07f, 0.07f), cream);
                    Line(S(0.1f, 0.8f, 0.8f, 0.05f), cream);
                    break;
                case "Park Bandstand": // a bandstand: red roof on white pillars
                    Line(S(0.49f, 0.02f, 0.03f, 0.12f), ink);
                    Tri(S(0.52f, 0.02f, 0.12f, 0.08f), Palette.Butter, false);
                    Tri(S(0.1f, 0.12f, 0.8f, 0.26f), Palette.AwningRed, true);
                    Line(S(0.12f, 0.36f, 0.76f, 0.07f), cream);
                    Line(S(0.18f, 0.43f, 0.06f, 0.3f), cream);
                    Line(S(0.47f, 0.43f, 0.06f, 0.3f), cream);
                    Line(S(0.76f, 0.43f, 0.06f, 0.3f), cream);
                    Line(S(0.18f, 0.6f, 0.64f, 0.03f), cream);
                    Line(S(0.08f, 0.72f, 0.84f, 0.14f), Palette.Wood);
                    Line(S(0.08f, 0.72f, 0.84f, 0.03f), Color.Lerp(Palette.Wood, cream, 0.4f));
                    break;
                case "Riverside": // a little sailing boat on the water
                    Sail(r.x + r.width * 0.48f, r.y + r.height * 0.12f, r.width * 0.3f, r.height * 0.44f, cream, true);
                    Sail(r.x + r.width * 0.52f, r.y + r.height * 0.2f, r.width * 0.24f, r.height * 0.36f, Palette.Butter, false);
                    Line(S(0.48f, 0.08f, 0.04f, 0.52f), ink);
                    Line(S(0.16f, 0.58f, 0.68f, 0.08f), Palette.Wood);
                    Tri(S(0.16f, 0.66f, 0.68f, 0.1f), Palette.Wood, false);
                    for (int k = 0; k < 4; k++) Dot(S(0.04f + k * 0.24f, 0.76f, 0.22f, 0.08f), cream);
                    for (int k = 0; k < 3; k++) Dot(S(0.16f + k * 0.24f, 0.86f, 0.2f, 0.07f), Color.Lerp(Palette.Teal, cream, 0.3f));
                    break;
                case "The Docks": // an anchor
                    Dot(S(0.4f, 0.06f, 0.2f, 0.2f), cream);
                    Dot(S(0.455f, 0.115f, 0.09f, 0.09f), VenueColor(VenueTheme.Docks));
                    Line(S(0.46f, 0.24f, 0.08f, 0.56f), cream);
                    Line(S(0.28f, 0.32f, 0.44f, 0.07f), cream);
                    Line(S(0.18f, 0.72f, 0.64f, 0.08f), cream);
                    Tri(S(0.12f, 0.56f, 0.14f, 0.2f), cream, true);
                    Tri(S(0.74f, 0.56f, 0.14f, 0.2f), cream, true);
                    break;
                case "The Footbridge": // a wooden bridge over the water
                    Line(S(0.06f, 0.36f, 0.88f, 0.06f), ink);
                    for (int k = 0; k < 5; k++) Line(S(0.1f + k * 0.19f, 0.36f, 0.05f, 0.2f), ink);
                    Line(S(0.06f, 0.54f, 0.88f, 0.12f), Palette.Wood);
                    Line(S(0.06f, 0.54f, 0.88f, 0.03f), Color.Lerp(Palette.Wood, cream, 0.4f));
                    Line(S(0.16f, 0.66f, 0.07f, 0.16f), Palette.Wood);
                    Line(S(0.77f, 0.66f, 0.07f, 0.16f), Palette.Wood);
                    for (int k = 0; k < 3; k++) Dot(S(0.1f + k * 0.28f, 0.84f, 0.22f, 0.07f), Color.Lerp(Palette.Teal, cream, 0.3f));
                    break;
                case "Neon Row": // a neon cocktail glass with sparkles
                    Tri(S(0.2f, 0.12f, 0.6f, 0.4f), cream, false);
                    Tri(S(0.28f, 0.17f, 0.44f, 0.26f), Palette.LampGlobe, false);
                    Line(S(0.2f, 0.12f, 0.6f, 0.04f), cream);
                    Line(S(0.48f, 0.5f, 0.04f, 0.24f), cream);
                    Line(S(0.32f, 0.73f, 0.36f, 0.06f), cream);
                    Line(S(0.61f, 0.02f, 0.02f, 0.2f), ink);
                    Dot(S(0.56f, 0.15f, 0.11f, 0.11f), Palette.Leaf);
                    Line(S(0.1f, 0.62f, 0.12f, 0.03f), Palette.Butter);
                    Line(S(0.145f, 0.575f, 0.03f, 0.12f), Palette.Butter);
                    Line(S(0.76f, 0.46f, 0.1f, 0.03f), Palette.Butter);
                    Line(S(0.795f, 0.425f, 0.03f, 0.1f), Palette.Butter);
                    break;
                case "The Local": // a pint with a foamy head
                    Line(S(0.68f, 0.34f, 0.14f, 0.06f), cream);
                    Line(S(0.76f, 0.34f, 0.06f, 0.32f), cream);
                    Line(S(0.68f, 0.6f, 0.14f, 0.06f), cream);
                    Line(S(0.28f, 0.2f, 0.42f, 0.66f), cream);
                    Line(S(0.32f, 0.34f, 0.34f, 0.48f), Beer);
                    Line(S(0.36f, 0.4f, 0.04f, 0.34f), Color.Lerp(Beer, cream, 0.45f));
                    Dot(S(0.24f, 0.12f, 0.22f, 0.2f), cream);
                    Dot(S(0.4f, 0.08f, 0.22f, 0.22f), cream);
                    Dot(S(0.54f, 0.12f, 0.2f, 0.18f), cream);
                    Line(S(0.28f, 0.22f, 0.42f, 0.12f), cream);
                    break;
                case "Student Union": // a mortarboard: a flat diamond top on a cap, with a tassel
                    Line(S(0.3f, 0.46f, 0.4f, 0.2f), ink);           // the cap
                    Tri(S(0.08f, 0.2f, 0.84f, 0.18f), ink, true);   // the board's back half
                    Tri(S(0.08f, 0.38f, 0.84f, 0.18f), ink, false); // the board's front half
                    Line(S(0.48f, 0.36f, 0.04f, 0.04f), Palette.Butter);
                    Line(S(0.5f, 0.37f, 0.26f, 0.03f), Palette.Butter); // the tassel's cord
                    Line(S(0.74f, 0.37f, 0.03f, 0.28f), Palette.Butter);
                    Line(S(0.72f, 0.62f, 0.07f, 0.1f), Palette.Butter);
                    break;
                case "The Sky Tower": // a glass tower with lit windows and a star over it
                    Line(S(0.3f, 0.2f, 0.4f, 0.72f), cream);
                    Line(S(0.36f, 0.26f, 0.28f, 0.6f), Color.Lerp(Palette.Teal, cream, 0.2f));
                    for (int k = 0; k < 4; k++) Line(S(0.4f, 0.3f + k * 0.14f, 0.2f, 0.06f), Palette.Butter);
                    Line(S(0.48f, 0.04f, 0.04f, 0.16f), cream);
                    Dot(S(0.44f, 0.02f, 0.12f, 0.08f), Palette.Butter);
                    break;
                default:
                    GUI.Label(r, v.Name.Substring(0, 1), _bigCentre);
                    break;
            }
        }

        /// <summary>Label for resting an hour where you are (less energy back away from home).</summary>
        static string RestHereLabel => Career.Energy >= Career.MaxEnergy ? "Rest 1 hour" : $"Rest 1 hour  +{Career.RestEnergyHere:0}";

        // The town is always drawn at this size (pixels), however big the screen: a bigger screen shows more of it.
        const float TownW = TownLanes.TownW, TownH = TownLanes.TownH;
        bool _mapInert; // the map is only a backdrop this frame (a popup such as the profile is over it)
        Rect _mapStrip;

        /// <summary>The map's controls strip under the top bar: Calendar, Go home, Rest here, and what to do now.
        /// Drawn after the map so the map never shows over it.</summary>
        // ---------- People strolling round the town (just for show) ----------

        /// <summary>
        /// The lines people stroll along, in town fractions, and how far either side of the line they walk (pixels):
        /// the paving either side of each street (between the kerb and the buildings), the riverside promenades and
        /// the footbridge. The east ring road stops short of the harbour drawbridge either side, so nobody walks over it.
        /// </summary>
        static readonly (Vector2 a, Vector2 b, float side)[] WalkLines =
        {
            // Streets: on the paving just outside each kerb (the side is the road's half-width and a few pixels).
            // Roads that cross the river stop at its banks, so nobody walks on the water.
            (new Vector2(-0.4f, 0.425f), new Vector2(1.4f, 0.425f), 27f),   // the high street
            (new Vector2(0.42f, -0.35f), new Vector2(0.42f, 0.74f), 41f),   // market street
            (new Vector2(0.78f, -0.35f), new Vector2(0.78f, 0.74f), 41f),   // station road
            (new Vector2(0.42f, 0.76f), new Vector2(1.0f, 0.76f), 23f),     // the river road
            (new Vector2(-0.4f, -0.18f), new Vector2(1.4f, -0.18f), 23f),   // north ring
            (new Vector2(-0.24f, -0.35f), new Vector2(-0.24f, 0.85f), 41f), // west ring, north of the river
            (new Vector2(-0.24f, 1.01f), new Vector2(-0.24f, 1.2f), 41f),   // west ring, south of it
            (new Vector2(1.24f, -0.35f), new Vector2(1.24f, 0.46f), 41f),   // east ring, down to the drawbridge
            (new Vector2(1.24f, 1.02f), new Vector2(1.24f, 1.2f), 41f),     // east ring, south of the drawbridge
            (new Vector2(-0.4f, 1.18f), new Vector2(1.4f, 1.18f), 23f),     // south ring
            // Walkways: on the paving itself.
            (new Vector2(-0.4f, 0.869f), new Vector2(1.0f, 0.869f), 5f),    // north bank promenade
            (new Vector2(-0.4f, 0.992f), new Vector2(1.4f, 0.992f), 5f),    // south bank promenade
            (new Vector2(-0.075f, 0.86f), new Vector2(-0.075f, 1.0f), 6f),  // the footbridge
            (new Vector2(0f, -0.15f), new Vector2(0f, 0.39f), 4f),          // the lane between the Old Quarter and the town centre
            (new Vector2(1.005f, -0.15f), new Vector2(1.005f, 0.39f), 4f),  // the lane beside the University
        };

        /// <summary>The first of WalkLines that's a walkway (promenades, footbridge and lanes) rather than a street.</summary>
        const int FirstWalkway = 10;

        /// <summary>How many people stroll round the town by day, and how many are still out late at night.</summary>
        const int MapWalkerCount = 18, MapWalkersAtNight = 6;

        struct MapWalker
        {
            public int Line, Side;      // which line, and which edge of it (-1 / +1)
            public float At, Dir;       // how far along the line (0..1), and which way they're going
            public float Speed, Pause;  // pixels a second; seconds left standing still
            public float Phase;         // the stride, for the legs
            public Color Shirt, Skin, Hair;
        }

        MapWalker[] _mapWalkers;

        float WalkLineLength(int line)
        {
            var (a, b, _) = WalkLines[line];
            return Mathf.Sqrt((b.x - a.x) * TownW * (b.x - a.x) * TownW + (b.y - a.y) * TownH * (b.y - a.y) * TownH);
        }

        /// <summary>
        /// A few little people walking the streets, the promenades and the footbridge, drawn under the buildings
        /// (so a roof in front hides them). They're only decoration: they take no clicks and nothing waits for them.
        /// Fewer are out late at night.
        /// </summary>
        const int WalkersBehind = 0, WalkersInFront = 1, WalkersOnWalkways = 2;

        /// <summary>
        /// Is someone standing here (their feet) behind a building or tree, so it should hide them? Only if their
        /// feet are on the building's plot, or above a tree's foot with the tree in front of them. Anyone whose feet
        /// are below a building's base is in front of it. 
        /// </summary>
        bool BehindSomething(float x, float y)
        {
            foreach (var r in _crowdBlocked)
                if (x > r.x && x < r.xMax && y > r.y + 3f && y < r.yMax - 1f) return true;
            foreach (var (r, foot) in _treesNow)
                if (x + 5f > r.x && x - 5f < r.xMax && y < foot - 1f && y > r.y + r.height * 0.3f) return true;
            return false;
        }

        /// <summary>The street walkers in two draws (those behind something before the buildings, the rest after),
        /// and the walkway walkers in a third. They move only in the first draw of each kind.</summary>
        void DrawMapWalkers(Rect town, int which)
        {
            bool streets = which != WalkersOnWalkways;
            if (_mapWalkers == null)
            {
                var rng = new System.Random(4242);
                _mapWalkers = new MapWalker[MapWalkerCount];
                for (int i = 0; i < MapWalkerCount; i++)
                {
                    // Spread them over the lines, more on the longer ones.
                    int line = i % WalkLines.Length;
                    _mapWalkers[i] = new MapWalker
                    {
                        Line = line, Side = rng.NextDouble() < 0.5 ? -1 : 1,
                        At = (float)rng.NextDouble(), Dir = rng.NextDouble() < 0.5 ? -1f : 1f,
                        Speed = 12f + 8f * (float)rng.NextDouble(), Phase = (float)rng.NextDouble() * 6f,
                        Shirt = Palette.Shirts[rng.Next(Palette.Shirts.Length)],
                        Skin = Palette.Skin[rng.Next(Palette.Skin.Length)],
                        Hair = Palette.Hair[rng.Next(Palette.Hair.Length)],
                    };
                }
            }
            int hour = GameClock.Hour;
            int count = hour >= 23 || hour < 6 ? MapWalkersAtNight : MapWalkerCount;
            bool tick = Event.current.type == EventType.Repaint && which != WalkersInFront;
            float dt = tick ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;
            for (int i = 0; i < count; i++)
            {
                ref var w = ref _mapWalkers[i];
                if ((w.Line < FirstWalkway) != streets) continue; // streets in one pass, walkways in the other
                var (a, b, side) = WalkLines[w.Line];
                if (tick)
                {
                    if (w.Pause > 0f) w.Pause -= dt;
                    else
                    {
                        w.At += w.Dir * w.Speed * dt / WalkLineLength(w.Line);
                        w.Phase += dt * w.Speed * 0.35f;
                        // At the end of the line (or now and then on the way), stop a moment and turn back.
                        if (w.At <= 0f || w.At >= 1f || Random.value < dt * 0.01f)
                        {
                            w.At = Mathf.Clamp01(w.At);
                            w.Dir = -w.Dir;
                            w.Pause = 1f + 2f * Random.value;
                        }
                    }
                }
                var p = Vector2.Lerp(a, b, w.At);
                bool across = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.y - a.y);
                float x = town.x + p.x * town.width + (across ? 0f : w.Side * side);
                // On the far (lower) side of a street, the person stands a bit further down so their body (drawn
                // upwards from their feet) clears the road, but not so far that they'd be standing on the plots.
                float y = town.y + RY(p.y) * town.height + (across ? w.Side * side + (w.Side > 0 && side > 10f ? 10f : 0f) : 0f);
                if (x < -20f || y < -30f || x > _mapGroupSize.x + 20f || y > _mapGroupSize.y + 20f) continue; // off screen
                if (streets && BehindSomething(x, y) != (which == WalkersBehind)) continue;
                MapPerson(x, y, w);
            }
        }

        // ---------- Cars driving round the town (just for show) ----------

        /// <summary>Which side of the road cars drive on: true for the left (as in the UK), false for the right.</summary>
        const bool DriveOnLeft = true;
        /// <summary>How many cars are out by day, and late at night.</summary>
        const int MapCarCount = 14, MapCarsAtNight = 4;
        /// <summary>How fast they go, an ordinary car's length, and the room between one and the next (pixels).</summary>
        const float CarSpeed = 42f, CarLength = 19f, CarSpace = 11f;

        /// <summary>What's out on the roads: each vehicle to start with (the first few are the ones out at night), and
        /// what the ones coming into town are picked from.</summary>
        static readonly CarKind[] Traffic =
        {
            CarKind.Taxi, CarKind.Saloon, CarKind.Bus, CarKind.Hatchback, CarKind.Van, CarKind.Sports, CarKind.Police,
            CarKind.Estate, CarKind.Lorry, CarKind.Convertible, CarKind.Pickup, CarKind.Saloon, CarKind.Hatchback, CarKind.Bus,
        };

        /// <summary>The roads cars use (TownMap.Roads: the streets and ring roads, not the footbridge, its walkway or
        /// the promenades), and how far a lane's centre is from the road's centre line, in pixels.</summary>
        static readonly int[] CarRoads = { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
        static readonly float[] CarLaneOffset = { 10f, 14f, 14f, 8f, 17f, 8f, 14f, 14f, 8f };

        struct MapCar
        {
            public int From, To, Road;   // driving from node to node along a road
            public int Next, NextRoad;   // the node it'll head for after To (chosen early, so it can turn smoothly)
            public float At;             // pixels along the way (past the stretch's length while turning at its end)
            public float Speed;          // eased towards the speed it wants
            public bool GoneIn;          // past the give-way line for the junction ahead, so it carries on through
            public CarKind Kind;
            public Color Colour;
            public float Length => CarArt.Size(Kind).y;
        }

        /// <summary>How far before and after a junction a car's turn starts and ends (pixels), and how fast it takes it.</summary>
        const float CarTurnRadius = 22f, CarTurnSpeed = 0.55f;
        /// <summary>How far short of the middle of a junction a car gives way to one crossing it, and how far past the
        /// middle a car is when it's out of everyone's way (pixels).</summary>
        const float CarGiveWay = 40f, CarClear = 32f;

        List<Vector2> _carNodes;
        List<List<(int to, int road)>> _carLinks;
        MapCar[] _mapCars;

        /// <summary>The road network as nodes (road ends and junctions, in town fractions) and links between neighbours.</summary>
        void BuildCarNetwork()
        {
            _carNodes = new List<Vector2>();
            _carLinks = new List<List<(int to, int road)>>();
            foreach (int r in CarRoads)
            {
                var (a, b) = TownMap.Roads[r];
                bool across = Mathf.Abs(b.y - a.y) < 0.0001f;
                var points = new List<Vector2> { a, b };
                foreach (int o in CarRoads)
                {
                    if (o == r) continue;
                    var (c, d) = TownMap.Roads[o];
                    bool oAcross = Mathf.Abs(d.y - c.y) < 0.0001f;
                    if (oAcross == across) continue;
                    var p = across ? new Vector2(c.x, a.y) : new Vector2(a.x, c.y);
                    const float e = 0.001f;
                    bool onThis = across ? p.x >= Mathf.Min(a.x, b.x) - e && p.x <= Mathf.Max(a.x, b.x) + e : p.y >= Mathf.Min(a.y, b.y) - e && p.y <= Mathf.Max(a.y, b.y) + e;
                    bool onOther = oAcross ? p.x >= Mathf.Min(c.x, d.x) - e && p.x <= Mathf.Max(c.x, d.x) + e : p.y >= Mathf.Min(c.y, d.y) - e && p.y <= Mathf.Max(c.y, d.y) + e;
                    if (onThis && onOther) points.Add(p);
                }
                points.Sort((p, q) => across ? p.x.CompareTo(q.x) : p.y.CompareTo(q.y));
                for (int i = 0; i + 1 < points.Count; i++)
                {
                    int n0 = CarNodeAt(points[i]), n1 = CarNodeAt(points[i + 1]);
                    if (n0 == n1) continue;
                    // The rings' short stubs past the south ring go nowhere: cars don't bother with them.
                    bool stub = CarLinkLength(n0, n1) < 40f && !IsEdgeNode(n0) && !IsEdgeNode(n1) && (i == 0 || i + 2 == points.Count);
                    if (stub) continue;
                    _carLinks[n0].Add((n1, r));
                    _carLinks[n1].Add((n0, r));
                }
            }
        }

        int CarNodeAt(Vector2 p)
        {
            for (int n = 0; n < _carNodes.Count; n++)
                if (Mathf.Abs(_carNodes[n].x - p.x) < 0.002f && Mathf.Abs(_carNodes[n].y - p.y) < 0.002f) return n;
            _carNodes.Add(p);
            _carLinks.Add(new List<(int to, int road)>());
            return _carNodes.Count - 1;
        }

        float CarLinkLength(int from, int to)
        {
            // (As drawn: the river takes up a little more room on the map than in the town's own measure.)
            float dx = (_carNodes[to].x - _carNodes[from].x) * TownW, dy = (RY(_carNodes[to].y) - RY(_carNodes[from].y)) * TownH;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// A few cars driving round the roads in their lane (on the left), turning at junctions at random (never
        /// straight back unless it's a dead end, where they U-turn), keeping a gap behind the car in front, and
        /// waiting at the harbour drawbridge while it's up. Each turn is a smooth curve from its lane into the new
        /// one, the car facing along the curve and slowing for it. Drawn on the roads, under everything else; they
        /// take no clicks.
        /// </summary>
        void DrawMapCars(Rect town)
        {
            if (_carNodes == null) BuildCarNetwork();
            if (_mapCars == null)
            {
                var rng = new System.Random(77);
                _mapCars = new MapCar[MapCarCount];
                for (int i = 0; i < MapCarCount; i++)
                {
                    int from = rng.Next(_carNodes.Count);
                    while (_carLinks[from].Count == 0) from = rng.Next(_carNodes.Count);
                    var link = _carLinks[from][rng.Next(_carLinks[from].Count)];
                    float len = CarLinkLength(from, link.to);
                    _mapCars[i] = new MapCar { From = from, To = link.to, Road = link.road, Speed = CarSpeed,
                        Kind = Traffic[i % Traffic.Length], Colour = CarArt.Paint(Traffic[i % Traffic.Length], i * 5 + 2),
                        At = Mathf.Min(len * 0.5f, CarTurnRadius + (float)rng.NextDouble() * Mathf.Max(0f, len - 3f * CarTurnRadius)) };
                    PickNextTurn(ref _mapCars[i]);
                }
            }
            int hour = GameClock.Hour;
            int count = hour >= 23 || hour < 6 ? MapCarsAtNight : MapCarCount;
            float dt = Event.current.type == EventType.Repaint ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0f;
            for (int i = 0; i < count; i++)
            {
                ref var car = ref _mapCars[i];
                float length = CarLinkLength(car.From, car.To);
                float r = CarR(car);
                if (dt > 0f)
                {
                    // Ease towards the speed it wants: slower through a turn (and just before it).
                    bool turning = car.Next >= 0 && !Straight(car.From, car.To, car.Next);
                    float want = turning && car.At > length - r - 18f ? CarSpeed * CarTurnSpeed : CarSpeed;
                    car.Speed = Mathf.MoveTowards(car.Speed, want, CarSpeed * 1.5f * dt);
                    float step = car.Speed * dt;
                    for (int j = 0; j < count; j++)
                    {
                        if (j == i) continue;
                        var o = _mapCars[j];
                        // Keep a gap behind the car in front, going the same way along the same stretch...
                        if (o.From == car.From && o.To == car.To && o.At > car.At) step = Mathf.Min(step, Mathf.Max(0f, o.At - car.At - CarGap(car, o)));
                        // ...and before turning, wait for room on the stretch it's turning into: clear of a car just
                        // pulling away there, and of another car turning into it.
                        bool aboutToTurn = car.At <= length - r && car.At + step > length - r - 2f;
                        if (!aboutToTurn) continue;
                        bool blocked = (o.From == car.To && o.To == car.Next && o.At < r + CarGap(car, o) - CarSpace)
                            || (o.To == car.To && o.Next == car.Next && o.At > CarLinkLength(o.From, o.To) - CarR(o));
                        if (blocked) step = Mathf.Min(step, Mathf.Max(0f, length - r - 2f - car.At));
                    }
                    // The drawbridge: stop short of it while it's up.
                    float stopAt = DrawbridgeStop(car.From, car.To);
                    if (stopAt >= 0f && DrawbridgeUp)
                    {
                        float across = stopAt + 2f * CarLength + (RY(TownMap.DrawbridgeBottom) - RY(TownMap.DrawbridgeTop)) * TownH, over = across;
                        if (car.At <= stopAt) step = Mathf.Min(step, stopAt - car.At);
                        // On it as it goes up (time can jump): it had just got across, behind anyone already there; or
                        // if they're queuing back to the bridge, it hadn't set off yet.
                        else if (car.At < across)
                        {
                            float back = stopAt;
                            for (int j = 0; j < count; j++)
                            {
                                var o = _mapCars[j];
                                if (j == i || o.From != car.From || o.To != car.To) continue;
                                if (o.At >= across) over = Mathf.Min(over, o.At - CarGap(car, o));
                                else if (o.At <= stopAt) back = Mathf.Min(back, o.At - CarGap(car, o));
                            }
                            if (over < across) over = Mathf.Max(0f, back);
                            car.At = over;
                            step = 0f;
                        }
                    }
                    // Give way: short of a junction, wait for anyone going across it.
                    float giveWay = length - CarGiveWay - (car.Length - CarLength) / 2f;
                    if (car.Next >= 0 && !car.GoneIn && car.At <= giveWay && car.At + step > giveWay)
                    {
                        if (JunctionBusy(i, count)) step = Mathf.Max(0f, giveWay - car.At);
                        else car.GoneIn = true;
                    }
                    if (step <= 0f) car.Speed = 0f;
                    car.At += step;
                    // Off the edge of the map: a new car comes in along another road from the edge (the same
                    // number on the map), starting out of sight.
                    if (car.Next == OffTheMap && car.At >= length + 50f)
                    {
                        var entries = EdgeNodes();
                        int e = entries[UnityEngine.Random.Range(0, entries.Count)];
                        var link = _carLinks[e][0];
                        // (Not on top of one just setting off from there: wait, and try again.)
                        var next = car;
                        next.Kind = Traffic[UnityEngine.Random.Range(0, Traffic.Length)];
                        next.Colour = CarArt.Paint(next.Kind, UnityEngine.Random.Range(0, 100));
                        bool room = true;
                        for (int j = 0; j < count; j++) if (j != i && _mapCars[j].From == e && _mapCars[j].At < CarGap(next, _mapCars[j]) - 50f) room = false;
                        if (!room) continue;
                        car = next;
                        car.From = e; car.To = link.to; car.Road = link.road; car.At = -50f; car.GoneIn = false;
                        PickNextTurn(ref car);
                        length = CarLinkLength(car.From, car.To);
                        r = CarR(car);
                    }
                    // Out of the turn: onto the new stretch, and choose the turn after that.
                    else if (car.Next >= 0 && car.At >= length + r)
                    {
                        float over = car.At - length;
                        car.From = car.To; car.To = car.Next; car.Road = car.NextRoad; car.At = over; car.GoneIn = false;
                        PickNextTurn(ref car);
                        length = CarLinkLength(car.From, car.To);
                        r = CarR(car);
                    }
                }
                Vector2 pos, facing;
                if (car.Next == OffTheMap || car.At < 0f)
                    pos = LanePoint(town, car.From, car.To, car.Road, car.At, out facing); // straight on, in or out of town
                else if (car.At > length - r)
                {
                    // In the turn: a smooth curve from its lane on this stretch into its lane on the next.
                    float u = Mathf.Clamp01((car.At - (length - r)) / (2f * r));
                    var p0 = LanePoint(town, car.From, car.To, car.Road, length - r, out var d0);
                    var p3 = LanePoint(town, car.To, car.Next, car.NextRoad, r, out var d1);
                    bool uTurn = d0.x * d1.x + d0.y * d1.y < -0.5f;
                    float k = uTurn ? r * 1.4f : r * 0.55f;
                    var p1 = p0 + d0 * k; var p2 = p3 - d1 * k;
                    float m = 1f - u;
                    pos = m * m * m * p0 + 3f * m * m * u * p1 + 3f * m * u * u * p2 + u * u * u * p3;
                    facing = 3f * m * m * (p1 - p0) + 6f * m * u * (p2 - p1) + 3f * u * u * (p3 - p2);
                    if (facing.x * facing.x + facing.y * facing.y < 1e-6f) facing = d0;
                }
                else pos = LanePoint(town, car.From, car.To, car.Road, Mathf.Max(0f, car.At), out facing);
                if (pos.x < -30f || pos.y < -30f || pos.x > _mapGroupSize.x + 30f || pos.y > _mapGroupSize.y + 30f) continue;
                float angle = Mathf.Atan2(facing.x, -facing.y) * Mathf.Rad2Deg; // 0 = nose up, turning clockwise
                DrawDrivingCar(pos, angle, car);
            }
        }

        /// <summary>Is another car on its way across the junction ahead of this one? (Not one just in front going straight
        /// on, one coming out into the other lane of this car's own road, or one coming straight the other way while
        /// this car goes straight on too. Making room on the road it's heading into is seen to separately.)</summary>
        bool JunctionBusy(int me, int count)
        {
            var car = _mapCars[me];
            bool straight = Straight(car.From, car.To, car.Next);
            for (int j = 0; j < count; j++)
            {
                if (j == me) continue;
                var o = _mapCars[j];
                if (o.To == car.To && o.From != car.From && o.GoneIn)
                {
                    if (straight && o.Next == car.From && Straight(o.From, o.To, o.Next)) continue;
                    return true;
                }
                if (o.To == car.To && o.From == car.From && o.GoneIn && !Straight(o.From, o.To, o.Next)) return true; // turning, just in front
                if (o.From == car.To && o.To != car.From && o.At < CarClear + (o.Length - CarLength) / 2f) return true;
            }
            return false;
        }

        /// <summary>Car.Next for a car driving off the edge of the map.</summary>
        const int OffTheMap = -2;

        /// <summary>From the middle of one vehicle to the middle of the one in front, when it's close behind.</summary>
        static float CarGap(MapCar car, MapCar front) => (car.Length + front.Length) / 2f + CarSpace;

        float CarR(MapCar car) => car.Next < 0 ? 0f : TurnRadius(car.From, car.To, car.Next);

        /// <summary>Is this node where a road runs off the map (as opposed to a dead end in town)?</summary>
        bool IsEdgeNode(int node)
        {
            var p = _carNodes[node];
            return p.x <= -MapMarginX + 0.001f || p.x >= 1f + MapMarginX - 0.001f || p.y <= -MapMarginY + 0.001f || p.y >= 1f + MapMarginY - 0.001f;
        }

        List<int> _edgeNodes;
        List<int> EdgeNodes()
        {
            if (_edgeNodes != null) return _edgeNodes;
            _edgeNodes = new List<int>();
            for (int i = 0; i < _carNodes.Count; i++) if (IsEdgeNode(i) && _carLinks[i].Count > 0) _edgeNodes.Add(i);
            return _edgeNodes;
        }

        /// <summary>At the end of its stretch, where the car goes next: another road at random (or straight on), never
        /// straight back unless it's a dead end.</summary>
        void PickNextTurn(ref MapCar car)
        {
            if (IsEdgeNode(car.To)) { car.Next = OffTheMap; return; } // drive on out of town
            var links = _carLinks[car.To];
            int pick = links.Count <= 1 ? 0 : UnityEngine.Random.Range(0, links.Count);
            if (links.Count > 1 && links[pick].to == car.From) pick = (pick + 1) % links.Count;
            car.Next = links[pick].to; car.NextRoad = links[pick].road;
        }

        bool Straight(int from, int via, int to)
        {
            var a = _carNodes[via] - _carNodes[from]; var b = _carNodes[to] - _carNodes[via];
            return Mathf.Abs(a.x * b.y - a.y * b.x) < 1e-6f && a.x * b.x + a.y * b.y > 0f;
        }

        /// <summary>How far from the junction a turn starts: the usual radius, less on short stretches.</summary>
        float TurnRadius(int from, int via, int to) =>
            Mathf.Min(CarTurnRadius, Mathf.Min(CarLinkLength(from, via), CarLinkLength(via, to)) * 0.4f);

        /// <summary>A point `along` pixels from `from` towards `to`, in the car's lane on that road; `dir` is the way along.</summary>
        Vector2 LanePoint(Rect town, int from, int to, int road, float along, out Vector2 dir)
        {
            var a = _carNodes[from]; var b = _carNodes[to];
            var pa = new Vector2(town.x + a.x * town.width, town.y + RY(a.y) * town.height);
            var pb = new Vector2(town.x + b.x * town.width, town.y + RY(b.y) * town.height);
            var d = pb - pa;
            float len = d.magnitude;
            dir = len > 1e-4f ? d / len : new Vector2(1f, 0f);
            var left = new Vector2(dir.y, -dir.x); // the driver's left, with the screen's y going down
            float lane = CarLaneOffset[System.Array.IndexOf(CarRoads, road)] * (DriveOnLeft ? 1f : -1f);
            return pa + dir * along + left * lane;
        }

        /// <summary>If this stretch crosses the harbour drawbridge, how far along it (pixels) a car stops while the bridge is up; otherwise -1.</summary>
        float DrawbridgeStop(int from, int to)
        {
            var a = _carNodes[from]; var b = _carNodes[to];
            if (Mathf.Abs(a.x - TownMap.DrawbridgeX) > 0.001f || Mathf.Abs(b.x - TownMap.DrawbridgeX) > 0.001f) return -1f;
            float lo = Mathf.Min(a.y, b.y), hi = Mathf.Max(a.y, b.y);
            if (lo > TownMap.DrawbridgeTop || hi < TownMap.DrawbridgeBottom) return -1f;
            float edge = a.y < b.y ? TownMap.DrawbridgeTop : TownMap.DrawbridgeBottom;
            return Mathf.Max(0f, Mathf.Abs(RY(edge) - RY(a.y)) * TownH - CarLength);
        }

        /// <summary>A vehicle from above, centred at `centre` and turned clockwise by `degrees` from nose-up.</summary>
        static void DrawDrivingCar(Vector2 centre, float degrees, MapCar car)
        {
            var oldMatrix = GUI.matrix;
            var pivot = new Vector3(centre.x, centre.y, 0f);
            GUI.matrix = oldMatrix * Matrix4x4.TRS(pivot, Quaternion.Euler(0f, 0f, degrees), Vector3.one) *
                         Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
            var size = CarArt.Size(car.Kind);
            var r = new Rect(centre.x - size.x / 2f, centre.y - size.y / 2f, size.x, size.y);
            var picture = CarArt.Get(car.Kind);
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.18f);
            GUI.DrawTexture(new Rect(r.x + 1f, r.y + 1.5f, r.width, r.height), picture);
            GUI.color = car.Colour;
            GUI.DrawTexture(r, picture);
            GUI.color = old;
            GUI.matrix = oldMatrix;
        }

        /// <summary>The most people gathered at any one venue on the map, and at all of them together.</summary>
        const int MaxCrowdPerVenue = 5, MaxCrowdOnMap = 20;

        /// <summary>
        /// A little crowd at each venue while it's busy, so you can see where's lively: none when it's closed or
        /// normal, one or two when it's a bit busy, up to five at its busiest (from the same busy times as the
        /// venue card, so the Docks only when a ship is in). They arrive: each fades in somewhere round the venue
        /// and walks up. At an outdoor venue they stand about for a while, then fade away for the next; at a
        /// building they go in at the door; at a station half arrive and half come out and walk off. Drawn under
        /// the pins and take no clicks.
        /// </summary>
        void DrawVenueCrowds(Rect town)
        {
            int total = 0;
            int now = GameClock.Minutes;
            for (int i = 0; i < Venue.All.Length && total < MaxCrowdOnMap; i++)
            {
                var v = Venue.All[i];
                if (!v.IsOpenAt(now)) continue;
                float busy = v.SpawnMultiplier * v.CrowdAt(GameClock.Hour);
                int n = Mathf.Clamp(Mathf.RoundToInt((busy - 0.85f) * 4f), 0, MaxCrowdPerVenue);
                n = Mathf.Min(n, MaxCrowdOnMap - total);
                if (n <= 0) continue;
                total += n;
                var at = TownMap.PositionOf(i);
                var pin = new Vector2(town.x + at.x * town.width, town.y + RY(at.y) * town.height);
                var kind = v.Theme == VenueTheme.StationUnderpass ? CrowdKind.Station : IsBuildingPlace(i) ? CrowdKind.Building : CrowdKind.Outdoor;
                var trips = CrowdTrips(town, i, pin, n, kind);
                for (int k = 0; k < trips.Count; k++)
                {
                    int seed = i * 31 + k * 7;
                    // Everyone on their own timing, so they don't come and go as a group.
                    float cycle = 15f * (0.85f + 0.3f * Rand(seed, 6));
                    float phase = Mathf.Repeat(Time.unscaledTime / cycle + Rand(seed, 4), 1f);
                    Vector2 from = pin + trips[k].From, to = pin + trips[k].To, spot;
                    float alpha;
                    bool walking;
                    if (kind == CrowdKind.Outdoor)
                    {
                        // Walk up, stand about a while (now and then shifting from foot to foot), then fade away
                        // so a new arrival can take their place.
                        const float walkEnd = 0.35f;
                        spot = Vector2.Lerp(from, to, Mathf.Clamp01(phase / walkEnd));
                        float t = Time.unscaledTime * 0.7f + seed;
                        walking = phase < walkEnd || Mathf.Sin(t) > 0.85f;
                        alpha = Mathf.Clamp01(Mathf.Min(phase / 0.06f, (1f - phase) / 0.1f));
                    }
                    else
                    {
                        // Building: walk to the door and go in. Station: half arrive like that, half come out and
                        // walk away.
                        bool leaving = kind == CrowdKind.Station && k % 2 == 1;
                        float s = Mathf.Clamp01(phase / 0.9f);
                        spot = leaving ? Vector2.Lerp(to, from, s) : Vector2.Lerp(from, to, s);
                        walking = phase < 0.9f;
                        alpha = Mathf.Clamp01(Mathf.Min(phase / 0.08f, (1f - phase) / 0.1f));
                    }
                    var old = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, alpha);
                    MapPerson(spot.x, spot.y, new MapWalker
                    {
                        Pause = walking ? 0f : 1f, Phase = Time.unscaledTime * 6f + seed,
                        Shirt = Palette.Shirts[seed % Palette.Shirts.Length], Skin = Palette.Skin[(seed / 3) % Palette.Skin.Length],
                        Hair = Palette.Hair[(seed / 5) % Palette.Hair.Length],
                    });
                    GUI.color = old;
                }
            }
        }

        // ---- Where a busy venue's crowd comes from and goes to ----

        enum CrowdKind { Outdoor, Building, Station }
        struct CrowdTrip { public Vector2 From, To; } // offsets from the venue's pin

        // Each venue's trips for n people. Worked out once (the ground doesn't move with the map, only the view
        // does), and again when the town changes (a new job's workplace, say).
        readonly Dictionary<int, List<CrowdTrip>> _crowdTrips = new Dictionary<int, List<CrowdTrip>>();
        int _crowdLayout = -1;

        /// <summary>
        /// Where each person appears and where they're heading. They head for a spot of open ground round an
        /// outdoor venue (not on tarmac, water, a building or under the pin, and not on anyone else), a building's
        /// door, or a station's entrance. They appear at a random point all round that, near or far, from where
        /// the way there is clear of buildings and water (crossing a road is fine).
        /// </summary>
        List<CrowdTrip> CrowdTrips(Rect town, int venue, Vector2 pin, int n, CrowdKind kind)
        {
            int layout = Career.Jobs.Count * 1000 + _crowdBlocked.Count;
            if (layout != _crowdLayout) { _crowdTrips.Clear(); _crowdLayout = layout; }
            int key = venue * 16 + n;
            if (_crowdTrips.TryGetValue(key, out var cached)) return cached;
            var trips = new List<CrowdTrip>();
            Vector2 entrance = Vector2.zero;
            if (kind == CrowdKind.Building)
            {
                var plot = PlaceBuildingPlot(town, venue);
                entrance = new Vector2(plot.x + 50f, plot.yMax + 6f) - pin; // the door's step
            }
            else if (kind == CrowdKind.Station)
            {
                var j = TownMap.PathJoin(venue);
                var join = new Vector2(town.x + j.x * town.width, town.y + RY(j.y) * town.height);
                var toPin = pin - join;
                entrance = toPin.magnitude > 40f ? toPin.normalized * -36f : join - pin; // under the pin, at its edge
            }
            for (int k = 0; k < n; k++)
            {
                int seed = venue * 131 + k * 17;
                Vector2 to = entrance;
                if (kind == CrowdKind.Outdoor)
                {
                    bool found = false;
                    for (int attempt = 0; attempt < 60 && !found; attempt++)
                    {
                        float angle = Rand(seed, 100 + attempt) * Mathf.PI * 2f;
                        float r = Mathf.Lerp(44f, 115f, Mathf.Sqrt(Rand(seed, 200 + attempt)));
                        var offset = new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r * 0.8f);
                        if (!CrowdGroundOk(town, pin + offset, pin)) continue;
                        bool clash = false;
                        foreach (var o in trips)
                            if (Mathf.Abs(o.To.x - offset.x) < 13f && Mathf.Abs(o.To.y - offset.y) < 10f) { clash = true; break; }
                        if (clash) continue;
                        to = offset;
                        found = true;
                    }
                    if (!found) continue;
                }
                // Where they come from: anywhere round it, 70-150 px off, with a clear way in.
                Vector2 from = to;
                bool way = false;
                for (int attempt = 0; attempt < 400 && !way; attempt++)
                {
                    float angle = Rand(seed, 300 + attempt) * Mathf.PI * 2f;
                    float r = Mathf.Lerp(70f, 150f, Mathf.Sqrt(Rand(seed, 400 + attempt)));
                    var offset = to + new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r * 0.8f);
                    if (!CrowdGroundOk(town, pin + offset, pin) || !CrowdWayClear(town, pin + offset, pin + to)) continue;
                    bool clash = false;
                    foreach (var o in trips)
                        if ((o.From - offset).magnitude < 16f) { clash = true; break; }
                    if (clash) continue;
                    from = offset;
                    way = true;
                }
                if (!way) continue; // nowhere to come from: better one fewer than somebody who doesn't walk
                trips.Add(new CrowdTrip { From = from, To = to });
            }
            _crowdTrips[key] = trips;
            return trips;
        }

        /// <summary>Is the straight way between two points clear of buildings, gardens, car parks and water? (Roads
        /// are fine: people cross them.) The last few pixels, at a door, are left out.</summary>
        bool CrowdWayClear(Rect town, Vector2 a, Vector2 b)
        {
            float length = (b - a).magnitude;
            for (float d = 0f; d < length - 8f; d += 5f)
            {
                var p = Vector2.Lerp(a, b, d / Mathf.Max(1f, length));
                var body = new Rect(p.x - 4f, p.y - 3f, 8f, 4f);
                foreach (var r in _crowdBlocked) if (Near(body, r, 0f)) return false;
                if (InWater(town, p, body)) return false;
            }
            return true;
        }

        bool InWater(Rect town, Vector2 feet, Rect body)
        {
            var deck = Sub(town, FootbridgeX, 0.85f, FootbridgeW, 0.16f);
            bool onDeck = feet.x > deck.x + 5f && feet.x < deck.xMax - 5f && feet.y > deck.y && feet.y < deck.yMax;
            var bridge = Sub(town, 0.55f, 0.74f, 0.05f, 0.26f); // the old bridge's road over the river (to cross)
            bool onBridge = feet.x > bridge.x + 4f && feet.x < bridge.xMax - 4f;
            var river = Sub(town, -MapMarginX, 0.88f, 1f + 2f * MapMarginX, 0.1f);
            if (!onDeck && !onBridge && Near(body, river, 2f)) return true;
            return Near(body, Sub(town, 1.02f, 0.5f, 0.38f, 0.48f), 2f); // the harbour
        }

        /// <summary>Can someone stand here (their feet) on the map? Not on a road, in the river or harbour (the
        /// footbridge's deck excepted), on a building, garden or car park, or hidden behind the pin.</summary>
        bool CrowdGroundOk(Rect town, Vector2 feet, Vector2 pin)
        {
            // Under the pin (and its cream ring): the person's middle must be clear of it.
            if ((new Vector2(feet.x, feet.y - 10f) - pin).magnitude < 48f) return false;
            // The figure's own footprint, a little wider than its feet.
            var body = new Rect(feet.x - 6f, feet.y - 4f, 12f, 6f);
            foreach (var road in _drawnRoads) if (Near(body, road, 3f)) return false;
            foreach (var r in _crowdBlocked) if (Near(body, r, 1f)) return false;
            if (InWater(town, feet, body)) return false;
            // Off the town's edge.
            if (feet.x < town.x - MapMarginX * town.width + 10f || feet.x > town.xMax + MapMarginX * town.width - 10f) return false;
            return true;
        }

        /// <summary>A little person on the map, standing at (x, y) (their feet): one outlined picture (see PlaceholderArt.MapPerson).</summary>
        void MapPerson(float x, float y, MapWalker w)
        {
            bool walking = w.Pause <= 0f;
            int frame = !walking ? 2 : Mathf.Sin(w.Phase) >= 0f ? 0 : 1;
            float bob = walking ? Mathf.Abs(Mathf.Sin(w.Phase)) * 0.6f : 0f;
            GUI.DrawTexture(new Rect(x - PlaceholderArt.MapPersonW / 2f, y - PlaceholderArt.MapPersonH + 1.5f - bob, PlaceholderArt.MapPersonW, PlaceholderArt.MapPersonH),
                PlaceholderArt.MapPerson(w.Shirt, w.Skin, w.Hair, frame));
        }

        /// <summary>
        /// The map's controls: three icon buttons in a little tray under the top bar (Calendar, Go home, Rest here),
        /// each with its name on hover. Beside them, only when something's wrong, a short warning (a fine to pay,
        /// or too starving, ill or spent to play).
        /// </summary>
        void DrawMapControls()
        {
            var tray = _mapIconTray;
            Pill(new Rect(tray.x + 3f, tray.y + 5f, tray.width, tray.height), new Color(0.24f, 0.26f, 0.34f, 0.14f));
            Pill(tray, Palette.Cream);
            float x = tray.x + MapIconPad;
            if (MapIconButton(new Rect(x, tray.y + MapIconPad, MapIconSize, MapIconSize), PlaceholderArt.CalendarIcon, _showCalendar ? Palette.Butter : Card,
                    _showCalendar ? "Back to the map" : "Calendar"))
                _showCalendar = !_showCalendar;
            x += MapIconSize + MapIconGap;
            if (MapIconButton(new Rect(x, tray.y + MapIconPad, MapIconSize, MapIconSize), PlaceholderArt.HomeIcon, Palette.Lavender, _session.Controlled != null ? $"Send {_session.Controlled.FirstName} home" : "Go home"))
                TravelThen(Career.Home, _session.GoHome);
            x += MapIconSize + MapIconGap;
            // Resting here is waiting with a bit of energy back (less than at home).
            if (MapIconButton(new Rect(x, tray.y + MapIconPad, MapIconSize, MapIconSize), PlaceholderArt.RestIcon, ButtonTeal,
                    _session.OrdersOn ? $"Tell {ControlledName} to rest" : Career.Energy >= Career.MaxEnergy ? "Rest here for an hour" : $"Rest here for an hour (+{Career.RestEnergyHere:0} energy)"))
            {
                if (_session.OrdersOn) _session.OrderDo(_session.Controlled, BandTask.Rest);
                else PassTime(60, "Resting", _session.RestHere);
            }
            x += MapIconSize + MapIconGap;
            DrawBandTile(new Rect(x, tray.y + MapIconPad, MapIconSize, MapIconSize));
            x += MapIconSize + MapIconGap;
            if (Career.Fines.Count > 0)
            {
                DrawFineTile(new Rect(x, tray.y + MapIconPad, MapIconSize, MapIconSize));
                x += MapIconSize + MapIconGap;
            }
            DrawCantPlayTiles(x, tray.y + MapIconPad);
        }

        const float MapIconSize = 64f, MapIconGap = 10f, MapIconPad = 8f;
        Rect _mapIconTray;

        /// <summary>A square icon button in the style of the map's pins: a cream rim, a coloured square and a picture.</summary>
        bool MapIconButton(Rect r, Texture2D icon, Color color, string tip)
        {
            bool hover = r.Contains(Event.current.mousePosition) && !Passing;
            if (hover) { _mapButtonTip = tip; _mapButtonTipAt = r; }
            var body = hover ? new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f) : r;
            Pill(new Rect(body.x + 2f, body.y + 4f, body.width, body.height), new Color(0.24f, 0.26f, 0.34f, 0.2f));
            Pill(body, hover ? Color.Lerp(color, Color.white, 0.25f) : color);
            float inset = body.width * 0.12f;
            GUI.DrawTexture(new Rect(body.x + inset, body.y + inset, body.width - 2f * inset, body.height - 2f * inset), icon);
            return GUI.Button(r, GUIContent.none, GUIStyle.none) && !Passing;
        }

        const float MapLeft = 176f; // the left edge for the map's cards, clear of the clock, newspaper and level-up icons
        float _topBarBottom = 102f; // the lowest edge of the top bar this frame (its timeline drops under it on narrow screens)
        Rect _mapContent;           // the part of the screen the map's own cards keep inside, clear of the top and bottom bars

        /// <summary>
        /// The town map fills the whole screen when you're not playing. The top bar, the clock and the icons float over it; the map's own controls sit in a strip under the top bar,
        /// the venue card below that on the left and the Open now list on the right.
        /// </summary>
        /// <summary>Windows to light up over the dark, gathered while the buildings are painted.</summary>
        readonly List<Rect> _litWindows = new List<Rect>();
        readonly List<(Rect pane, float slope)> _litSheared = new List<(Rect, float)>(); // slanting ones (the church's)
        static readonly Color MapNightShade = new Color(0.1f, 0.08f, 0.26f, 0.5f); // dusky blue-purple, like the scenes' evening light
        static readonly Color MapLitWindow = new Color(1f, 0.85f, 0.45f);

        /// <summary>From 6pm to 6am (when the outdoor scenes switch to their evening light) the map darkens and
        /// most windows glow.</summary>
        void DrawMapNight()
        {
            if (GameClock.IsEvening)
            {
                Line(new Rect(-10f, -10f, _w + 20f, _h + 20f), MapNightShade);
                if (_windowPicture == null && _windowShapes != null)
                {
                    _windowPicture = _windowShapes.Paint(_groundPicture.width, _groundPicture.height, _paintedScale);
                    _windowShapes = null;
                }
                DrawTownPicture(_windowPicture);
            }
        }

        void DrawMap()
        {
            var map = new Rect(0f, 0f, _w, _h);
            Line(map, MapGrass);

            // The controls: a tray of four icon buttons under the top bar, then a fine ticket while any are owed, a red
            // tile for each thing that stops you playing, and an amber one when food is low.
            float y = _topBarBottom + 10f;
            FindCantPlay();
            int icons = 4 + (Career.Fines.Count > 0 ? 1 : 0) + _cantPlay.Count;
            var strip = new Rect(MapLeft, y, icons * MapIconSize + (icons - 1) * MapIconGap + 2f * MapIconPad, MapIconSize + 2f * MapIconPad);
            _mapIconTray = strip;
            _mapStrip = strip;

            // Cards on the map keep inside this: below the strip, clear of the hint along the bottom.
            _mapContent = Rect.MinMaxRect(MapLeft, strip.yMax + 12f, _w - 16f, _h - 60f);
            UpdateOrders();
            _ordersRect = OrdersRect();
            _visitRect = VisitButtonRect();
            _placeTip = int.MinValue;
            _mapButtonTip = null;
            _mapOrigin = new Vector2(map.x, map.y); // the hero's badge is in the map group's coordinates
            if (_showCalendar)
            {
                _heroBadge = Rect.zero;
                DrawMapControls();
                DrawCalendar(new Rect(MapLeft, strip.yMax + 12f, _w - MapLeft - 24f, _h - 60f - strip.yMax - 12f));
                return;
            }
            // Each time the map opens, start with the hero in the middle of the view.
            if (Time.frameCount > _mapLastFrame + 2)
            {
                CentreMapOn(MapPositionOf(_session.ControlledLocation));
                _blinkWaits = true;
                _blinkReadyFrame = -1;
                _blinkFrom = float.NegativeInfinity;
            }
            _mapLastFrame = Time.frameCount;
            LayOutOpenList(map);
            HandleMapPanning(map);

            // Everything on the map scrolls inside this group (and is clipped to it).
            // `town` is the old town centre's rectangle in the group: positions are fractions of it,
            // and fractions outside 0..1 are the outskirts (-0.4..1.4 across, -0.35..1.35 down).
            GUI.BeginGroup(map);
            _openListLocal = new Rect(_openList.x - map.x, _openList.y - map.y, _openList.width, _openList.height);
            _bandPanelLocal = new Rect(_bandPanel.x - map.x, _bandPanel.y - map.y, _bandPanel.width, _bandPanel.height);
            _mapGroupSize = new Vector2(map.width, map.height);
            PaintTown();
            var town = new Rect((MapMarginX - _mapPan.x) * TownW, (MapMarginY - _mapPan.y) * TownH, TownW, TownH);
            _town = town;
            _townStatic = town;
            // The still parts come from pictures of the town, painted once; whatever moves goes on in between.
            PlaceTown(town);
            DrawTownPicture(_groundPicture);
            DrawMooredBoats(town);
            DrawHarbourBridge(town);
            DrawMapCars(town);
            DrawMapWalkers(town, WalkersBehind); // only those truly behind a building or tree: it hides them
            DrawTownPicture(_standingPicture);
            DrawSouthbankShips(town);
            DrawMapWalkers(town, WalkersOnWalkways); // on the promenades and the footbridge, over their paving
            DrawDistrictLabels(town);
            DrawTownPicture(_placePicture);
            _hoverPlace = int.MinValue;

            DrawMapWalkers(town, WalkersInFront); // everyone else on the streets, over the buildings behind them
            DrawVenueCrowds(town);
            DrawMapNight(); // evening and night: the town goes dark like the outdoor scenes (pins and labels stay bright)
            DrawAlleyNeon(town); // over the dark, so it glows

            // Venue pins.
            for (int i = 0; i < Venue.All.Length; i++)
            {
                var v = Venue.All[i];
                var centre = new Vector2(town.x + v.MapPosition.x * town.width, town.y + RY(v.MapPosition.y) * town.height);
                bool hover = _mouseInMap && new Rect(centre.x - 90, centre.y - 50, 180, 120).Contains(Event.current.mousePosition);
                if (hover) _hoverPlace = i;
                bool locked = !v.IsOpen(Career.Fans);
                float size = hover && !locked ? 80 : 68;
                Color c = locked ? Disabled : VenueColor(v.Theme);

                Dot(new Rect(centre.x - size / 2 + 3, centre.y - size / 2 + 6, size, size), new Color(0.24f, 0.26f, 0.34f, 0.2f));
                Dot(new Rect(centre.x - size / 2 - 5, centre.y - size / 2 - 5, size + 10, size + 10), Palette.Cream);
                Dot(new Rect(centre.x - size / 2, centre.y - size / 2, size, size), c);
                DrawVenueIcon(v, new Rect(centre.x - size * 0.36f, centre.y - size * 0.36f, size * 0.72f, size * 0.72f));

                // (Where the hero is, they're drawn over the hero.)
                if (HeroTravelling || i != Career.Location) DrawPinBadges(i, centre, size);
                if (hover) PointAtVenue(i, new Rect(centre.x + _mapOrigin.x - 52f, centre.y + _mapOrigin.y - 52f, 104f, 104f), false);

                if (!locked && !Travelling && _choice == null && (_mapClick = MapClick(new Rect(centre.x - 90, centre.y - 50, 180, 130))) != 0)
                {
                    int venueIndex = i;
                    TravelThen(venueIndex, () => _session.SelectVenue(venueIndex), _mapClick == 2);
                }
            }

            // Hovering a row of the open-now list shows that venue as if its pin were hovered: tooltip and route.
            if (_openListHover >= 0 && _choice == null)
            {
                _hoverPlace = _openListHover;
                PointAtVenue(_openListHover, OpenRow(_openNow.IndexOf(_openListHover)), true);
            }

            DrawTownHallPin(town);
            DrawJobCentrePin(town);
            DrawMusicStorePin(town);
            DrawWorkplacePins(town);
            DrawHomePin(town);
            DrawRailway(town);
            DrawRoutePreview(town);
            DrawBandOnMap(town);
            DrawHero(town);
            DrawTravelChoice(town);
            GUI.EndGroup();
            _openListLocal = Rect.zero;
            DrawMapControls(); // on top of the map
            if (Event.current.type == EventType.MouseUp) _mapDragging = false;
            if (!_session.ShowLastSetSummary && _choice == null) DrawOpenList();

            var hintRect = new Rect(map.xMax - 456, map.yMax - 44, 440, 32);
            Pill(hintRect, new Color(Palette.Cream.r, Palette.Cream.g, Palette.Cream.b, 0.85f));
            GUI.Label(hintRect, "Left-click and drag (or scroll) to explore the town", Centred(_small));
            DrawBandPanel(_bandPanel, true);
            if (!_session.ShowLastSetSummary) DrawVisitButton();
            DrawOrders();

            // How the last set went, until dismissed.
            if (_session.ShowLastSetSummary)
            {
                DrawSetSummary(map);
            }
        }

        /// <summary>The little marks round a venue's pin: open or not, the fans there and a permit.</summary>
        void DrawPinBadges(int i, Vector2 centre, float size)
        {
            var v = Venue.All[i];
            // Open now? A green dot if so, amber if it's off peak, red if closed (top right of the pin).
            bool openNow = v.IsOpenAt(GameClock.Minutes);
            var dot = new Rect(centre.x + size / 2 - 18, centre.y - size / 2 - 6, 24, 24);
            Dot(dot, Palette.Cream);
            Dot(new Rect(dot.x + 4, dot.y + 4, 16, 16), !openNow ? ClosedRed : v.IsPeakAt(GameClock.Minutes) ? OpenGreen : OffPeakAmber);

            // Fans from here: a little heart badge with the count, bottom right of the pin.
            int fansHere = Career.FansAt(i);
            if (fansHere > 0)
            {
                string n = fansHere.ToString();
                float bw = 38 + _small.CalcSize(new GUIContent(n)).x;
                var badge = new Rect(centre.x + size / 2 - 26, centre.y + size / 2 - 24, bw, 30);
                Pill(badge, Palette.Cream);
                var oldC = GUI.color;
                GUI.color = Palette.Heart;
                GUI.DrawTexture(new Rect(badge.x + 7, badge.y + 5, 20, 20), _heart);
                GUI.color = oldC;
                GUI.Label(new Rect(badge.x + 30, badge.y, bw - 32, 30), $"<b>{n}</b>", _small);
            }

            // Permit: a ticket on the top left, in colour if it's running now, greyed out if it's for later.
            var current = BuskingSession.CurrentPermit(i);
            var next = current == null ? BuskingSession.NextPermit(i) : null;
            if (current != null || next != null)
                DrawPermitTicket(new Rect(centre.x - size / 2 - 14, centre.y - size / 2 - 10, 38, 28), current != null);
        }

        // ---- Open now: a list down the right of the map ----

        Rect _openList, _openListLocal;
        int _openListHover = -1;
        readonly List<int> _openNow = new List<int>(), _openBefore = new List<int>();
        int _openButLocked;
        const float OpenListW = 340f, OpenRowH = 52f;

        readonly int[] _walkThere = new int[Venue.All.Length]; // minutes to walk to each venue, for sorting the list
        int _walkFrom = int.MinValue, _walkAt = -1;            // where from and when they were worked out

        /// <summary>Works out the walk to each venue again if the hero or the clock has moved on.</summary>
        void UpdateWalks()
        {
            if (_walkFrom == _session.ControlledLocation && _walkAt == GameClock.Minutes) return;
            _walkFrom = _session.ControlledLocation;
            _walkAt = GameClock.Minutes;
            for (int i = 0; i < _walkThere.Length; i++) _walkThere[i] = _session.WalkTo(i);
        }

        /// <summary>Does this venue go above that one in the open-now list? Busy ones do, then whichever is the shorter walk.</summary>
        bool ListedAbove(int venue, int other)
        {
            bool busy = BuskingSession.BusyNow(Venue.All[venue]) >= BuskingSession.BusyFrom;
            bool otherBusy = BuskingSession.BusyNow(Venue.All[other]) >= BuskingSession.BusyFrom;
            return busy != otherBusy ? busy : _walkThere[venue] < _walkThere[other];
        }

        /// <summary>Which venues are open this minute (and unlocked), and where the list sits: top right of the
        /// map, as tall as its rows, clear of the drag hint at the bottom. Also which row the mouse is over.</summary>
        void LayOutOpenList(Rect map)
        {
            _openNow.Clear();
            _openButLocked = 0;
            // Busy ones at the top, then the rest, the nearest to the hero first in each.
            UpdateWalks();
            for (int i = 0; i < Venue.All.Length; i++)
            {
                if (!Venue.All[i].IsOpenAt(GameClock.Minutes)) continue;
                if (!Venue.All[i].IsOpen(Career.Fans)) { _openButLocked++; continue; }
                int at = _openNow.Count;
                while (at > 0 && ListedAbove(i, _openNow[at - 1])) at--;
                _openNow.Insert(at, i);
            }
            // Not while they're pointing at it: the rows stay where they were, less any that have closed.
            if (_openList.Contains(Event.current.mousePosition))
            {
                _openBefore.RemoveAll(v => !_openNow.Contains(v));
                foreach (int v in _openNow) if (!_openBefore.Contains(v)) _openBefore.Add(v);
                _openNow.Clear();
                _openNow.AddRange(_openBefore);
            }
            _openBefore.Clear();
            _openBefore.AddRange(_openNow);
            float h = 52f + Mathf.Max(1, _openNow.Count) * OpenRowH + (_openButLocked > 0 ? 34f : 8f);
            float top = _topBarBottom + 10f;
            _bandPanel = _choice != null ? Rect.zero : BandPanelRect(map.xMax - 16f, map.yMax - 56f, _w > 1500f ? 600f : 440f, true);
            h = Mathf.Min(h, (_bandPanel.width > 0f ? _bandPanel.y - 10f : map.yMax - 60f) - top);
            _openList = _session.ShowLastSetSummary || _choice != null ? Rect.zero : new Rect(map.xMax - 16f - OpenListW, top, OpenListW, h);
            _openListHover = -1;
            var mouse = Event.current.mousePosition;
            if (!_mapInert && _openList.Contains(mouse))
                for (int r = 0; r < _openNow.Count; r++)
                    if (OpenRow(r).Contains(mouse)) _openListHover = _openNow[r];
        }

        Rect OpenRow(int r) => new Rect(_openList.x + 8f, _openList.y + 46f + r * OpenRowH, _openList.width - 16f, OpenRowH - 4f);

        /// <summary>
        /// The open-now list: each venue you can play at this minute, with its colour, when it closes (or its peak hours end) and how far
        /// it is. Locked ones are left out (a line at the bottom says how many). Hover a row to see the venue's
        /// card and the way there; click to go, right-click to choose walking or the train.
        /// </summary>
        void DrawOpenList()
        {
            if (_openList.width <= 0f) return;
            Pill(new Rect(_openList.x + 3f, _openList.y + 5f, _openList.width, _openList.height), new Color(0.24f, 0.26f, 0.34f, 0.14f));
            Pill(_openList, new Color(Palette.Cream.r, Palette.Cream.g, Palette.Cream.b, 0.96f));
            GUI.Label(new Rect(_openList.x + 18f, _openList.y + 8f, _openList.width - 36f, 34f), $"<b>Open now</b>  <size=17>{GameClock.TimeText}</size>", _text);
            if (_openNow.Count == 0)
                GUI.Label(new Rect(_openList.x + 18f, _openList.y + 50f, _openList.width - 36f, 40f), "Nowhere to play right now.", _small);
            var e = Event.current;
            for (int r = 0; r < _openNow.Count; r++)
            {
                var row = OpenRow(r);
                if (row.yMax > _openList.yMax - 4f) break;
                int i = _openNow[r];
                var v = Venue.All[i];
                if (_openListHover == i) Pill(row, Color.Lerp(Palette.Cream, VenueColor(v.Theme), 0.25f));
                // A small copy of the venue's pin: its colour, with its icon on it.
                var badge = new Rect(row.x + 2f, row.y + 6f, 34f, 34f);
                // Busy: a gold border round it.
                bool busyNow = BuskingSession.BusyNow(v) >= BuskingSession.BusyFrom;
                float edge = busyNow ? 4f : 2f;
                Dot(new Rect(badge.x - edge, badge.y - edge, badge.width + edge * 2f, badge.height + edge * 2f), busyNow ? BusyGold : Palette.Cream);
                Dot(badge, VenueColor(v.Theme));
                DrawVenueIcon(v, new Rect(badge.x + badge.width * 0.14f, badge.y + badge.height * 0.14f, badge.width * 0.72f, badge.height * 0.72f));
                int close = v.ClosingHour(GameClock.Minutes);
                string closes = close < 0 ? "off peak" : close >= 24 ? "all day" : close == 0 ? "till midnight" : $"till {GameClock.FormatHour(close)}";
                if (v.AlwaysOpen && close >= 0 && close < 24) closes = "peak " + closes; // (it doesn't close)
                if (v.Theme == VenueTheme.Docks && close >= 0) closes = Harbour.StatusText(true); // (busy only while a ship's in)
                string away = i == _session.ControlledLocation ? (_session.Controlled != null ? $"{_session.Controlled.FirstName}'s here" : "you're here") : $"{_session.WalkTo(i)} min away";
                // Long names (the underpasses) step down a size so they fit on one line inside the panel.
                string name = $"<b>{v.Name}</b>";
                float room = row.width - 52f;
                if (_small.CalcSize(new GUIContent(name)).x > room) name = $"<size=16><b>{v.Name}</b></size>";
                if (_small.CalcSize(new GUIContent(name)).x > room) name = $"<size=14><b>{v.Name}</b></size>";
                GUI.Label(new Rect(row.x + 44f, row.y + 1f, row.width - 48f, 26f), name, _small);
                GUI.Label(new Rect(row.x + 44f, row.y + 23f, row.width - 48f, 24f), $"<size=16>{closes} · {away}</size>", _small);
                if (Travelling || Passing || i == _session.ControlledLocation) continue;
                int venueIndex = i;
                if (_mapInert) continue;
                if (e.type == EventType.MouseDown && e.button == 1 && row.Contains(e.mousePosition))
                {
                    e.Use();
                    TravelThen(venueIndex, () => _session.SelectVenue(venueIndex), true);
                }
                else if (GUI.Button(row, GUIContent.none, GUIStyle.none))
                    TravelThen(venueIndex, () => _session.SelectVenue(venueIndex));
            }
            if (_openButLocked > 0)
                GUI.Label(new Rect(_openList.x + 18f, _openList.yMax - 32f, _openList.width - 36f, 26f),
                    $"<size=16>+{_openButLocked} more open, locked for now</size>", _small);
        }

        /// <summary>The info card's place on the map this frame (map-local), for other popups to avoid.</summary>

        bool _showCalendar;
        /// <summary>Calendar filter: only venues you hold permits for, and your shifts.</summary>
        bool _calendarMineOnly;

        static string FansHereText(int n) => n == 0 ? "no fans here yet" : n == 1 ? "1 fan from here" : $"{n} fans from here";

        /// <summary>A skill's name for the busker's instrument, without the "(skill)" tag.</summary>
        static string SkillName(UpgradeId id) => UpgradeDef.For(id).DisplayName.Replace(" (skill)", "");

        // ---------- A bigger town: panning and the outskirts ----------

        /// <summary>How far the town extends beyond the centre, as fractions of the centre's size.</summary>
        const float MapMarginX = 0.4f, MapMarginY = 0.35f;
        /// <summary>Scroll position, in centre-widths/heights from the town's top-left. Starts on the centre.</summary>
        Vector2 _mapPan = new Vector2(MapMarginX, MapMarginY);
        bool _mapDragging, _mouseInMap;
        int _mapLastFrame = -100;

        /// <summary>Scroll the map so a point (town fractions) is in the middle of the view.</summary>
        void CentreMapOn(Vector2 at)
        {
            _mapPan.x = MapMarginX + at.x - 0.5f * _w / TownW;
            _mapPan.y = MapMarginY + RY(at.y) - 0.5f * _h / TownH;
            ClampMapPan();
        }
        float _mapDragDistance, _mapDragStart;
        bool _mapHeldSeen, _pressedHero; // the button's been seen down since the press; the press was on the hero
        /// <summary>Moving less than this between press and release is a click, not a drag.</summary>
        const float MapClickSlop = 8f;
        /// <summary>Seconds the mouse's own state may lag behind the press.</summary>
        const float MapPressLag = 0.25f;
        Vector2 _lastMouse;

        /// <summary>A click on the map counts only if the mouse didn't drag the map around first.</summary>
        bool MapClickOk => _mouseInMap && _mapDragDistance < MapClickSlop && !Passing;

        /// <summary>The last map click: 1 left (walk there), 2 right (choose how to get there).</summary>
        int _mapClick;

        // ---- Visit: arriving somewhere leaves you outside it on the map; this button takes you in ----

        System.Action _visitAction; // what the trip that got you here was for (e.g. a style to open the shop on)
        int _visitFor = int.MinValue; // ...and where that was
        Rect _visitRect;            // where the button is this frame (Rect.zero when hidden)
        const float VisitButtonH = 64f;

        /// <summary>The place you're standing at, how to go in, and why you can't (null if you can).</summary>
        (string name, System.Action enter, string shut) PlaceHere()
        {
            if (_session.ControlledOnTheRoad) return (null, null, null);
            int at = _session.ControlledLocation;
            // A member can go in where there's an errand to run.
            if (_session.Controlled != null && at != Career.AtTownHall && at != Career.AtMusicStore) return (null, null, null);
            if (at == Career.Home) return ("home", _session.GoHome, null);
            if (at == Career.AtTownHall) return (TownHall.Name, _session.VisitTownHall, _session.CanVisitTownHall() ? null : "closed");
            if (at == Career.AtJobCentre) return (JobCentre.Name, _session.VisitJobCentre, _session.CanVisitJobCentre() ? null : "closed");
            if (at == Career.AtMusicStore) return (World.MusicStore.Name, _session.VisitMusicStore, _session.CanVisitMusicStore() ? null : "closed");
            if (Career.IsWorkplace(at))
            {
                var job = JobCentre.ByLocation(at);
                if (job == null || !Career.HasJob(job.Id)) return (null, null, null);
                return (job.Workplace, () => _session.GoToWork(job), null);
            }
            if (at >= 0 && at < Venue.All.Length)
            {
                var v = Venue.All[at];
                int index = at;
                if (!v.IsOpen(Career.Fans)) return (v.Name, null, $"locked, needs {v.FansNeeded} fans");
                // A closed venue can still be looked round (as before); the button just says it's shut.
                return (!v.IsOpenAt(GameClock.Minutes) ? v.Name + " (closed now)" : v.IsPeakAt(GameClock.Minutes) ? v.Name : v.Name + " (off peak)", () => _session.SelectVenue(index), null);
            }
            return (null, null, null);
        }

        string VisitLabel(string name, string shut) =>
            shut != null ? $"{char.ToUpper(name[0])}{name.Substring(1)}: {shut}" : $"Visit {name}";

        /// <summary>Bottom centre of the map, clear of the pins' labels, the Open now list and the drag hint.</summary>
        Rect VisitButtonRect()
        {
            if (Travelling || _choice != null || _showCalendar || _mapInert || _session.ShowLastSetSummary) return Rect.zero;
            var (name, enter, shut) = PlaceHere();
            if (name == null) return Rect.zero;
            float w = Mathf.Max(260f, _text.CalcSize(new GUIContent(VisitLabel(name, shut))).x + 64f);
            float left = MapLeft, right = _w - Mathf.Max(OpenListW, _bandPanel.width) - 40f;
            float x = Mathf.Clamp((_w - w) / 2f, left, Mathf.Max(left, right - w));
            return new Rect(x, (_ordersRect.width > 0f ? _ordersRect.y - 12f : _h - 44f - 20f) - VisitButtonH, w, VisitButtonH);
        }

        void DrawVisitButton()
        {
            if (_visitRect.width <= 0f) return;
            var (name, enter, shut) = PlaceHere();
            if (name == null) return;
            // A soft shadow lifts it off the map.
            Pill(new Rect(_visitRect.x + 3f, _visitRect.y + 5f, _visitRect.width, _visitRect.height), new Color(0.24f, 0.26f, 0.34f, 0.18f));
            if (Button(_visitRect, VisitLabel(name, shut), shut == null ? Palette.Coral : Disabled, shut == null))
            {
                // The trip's own errand (say, opening the shop on a style) if it was for this place; otherwise just go in.
                var go = _visitFor == _session.ControlledLocation && _visitAction != null ? _visitAction : enter;
                _visitAction = null;
                _visitFor = int.MinValue;
                go();
            }
        }

        /// <summary>A click on a place on the map: 0 none, 1 left click (walk), 2 right click (transport options).</summary>
        int MapClick(Rect hit)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 1 && _mouseInMap && !Passing && hit.Contains(e.mousePosition))
            {
                e.Use();
                return 2;
            }
            if (e.button != 0) return 0;
            if (_openListLocal.Contains(e.mousePosition) || _bandPanelLocal.Contains(e.mousePosition) || _mapStrip.Contains(e.mousePosition) || _visitRect.Contains(e.mousePosition) || _ordersRect.Contains(e.mousePosition)) return 0; // the open-now list or the controls are on top here
            return GUI.Button(hit, GUIContent.none, GUIStyle.none) && MapClickOk ? 1 : 0;
        }

        /// <summary>Over one of the panels on top of the map (the open-now list, the controls, the visit button).</summary>
        bool OnMapPanel(Vector2 mouse) => _openList.Contains(mouse) || _bandPanel.Contains(mouse) || _mapStrip.Contains(mouse) || _visitRect.Contains(mouse) || _ordersRect.Contains(mouse);

        void StartMapDrag(Vector2 mouse)
        {
            _mapDragging = true;
            _mapHeldSeen = false;
            _pressedHero = false;
            _pressedMember = null;
            _mapDragStart = Time.unscaledTime;
            _mapDragDistance = 0f;
            _lastMouse = mouse;
        }

        void HandleMapPanning(Rect map)
        {
            var e = Event.current;
            _mouseInMap = !_mapInert && map.Contains(e.mousePosition) && !OnMapPanel(e.mousePosition);
            if (_mapInert) return; // behind a popup: no dragging or scrolling
            if (e.type == EventType.MouseDown && e.button == 0 && _mouseInMap)
                StartMapDrag(e.mousePosition);
            else if (_mapDragging)
            {
                // Follow the mouse while the left button is held, read from the mouse itself: the map's buttons
                // (pins, buildings) take the click's own events, so drag and release events can't be relied on.
                var mouse = UnityEngine.InputSystem.Mouse.current;
                // The mouse itself can be a moment behind the press that started this, so "not held" only counts as
                // letting go once it has been seen held (or enough time has gone by).
                bool pressed = mouse != null && mouse.leftButton.isPressed;
                if (pressed) _mapHeldSeen = true;
                bool letGo = e.type == EventType.MouseUp ||
                    mouse != null && !pressed && (_mapHeldSeen || Time.unscaledTime - _mapDragStart > MapPressLag);
                if (letGo)
                {
                    _mapDragging = false;
                    if (_mapDragDistance < MapClickSlop && !Passing && !Travelling && (_pressedHero || _pressedMember != null)) ClickCharacter(_pressedMember);
                    _pressedHero = false;
                    _pressedMember = null;
                }
                else if (e.type == EventType.MouseDrag || e.type == EventType.Repaint)
                {
                    var delta = e.mousePosition - _lastMouse;
                    _lastMouse = e.mousePosition;
                    _mapDragDistance += delta.magnitude;
                    _mapPan.x -= delta.x / TownW;
                    _mapPan.y -= delta.y / TownH;
                }
            }
            else if (e.type == EventType.ScrollWheel && _mouseInMap)
            {
                // Wheel scrolls up and down; with Shift (or a sideways wheel), left and right.
                float dx = e.shift ? e.delta.y : e.delta.x, dy = e.shift ? 0f : e.delta.y;
                _mapPan.x += dx * 0.02f;
                _mapPan.y += dy * 0.02f;
                e.Use();
            }
            ClampMapPan();
        }

        /// <summary>Keep the view on the world (or centre the world if the screen is bigger than it).</summary>
        void ClampMapPan()
        {
            float maxX = 1f + 2f * MapMarginX - _w / TownW, maxY = 1f + 2f * MapMarginY + RiverExtra - _h / TownH;
            _mapPan.x = maxX < 0f ? maxX / 2f : Mathf.Clamp(_mapPan.x, 0f, maxX);
            _mapPan.y = maxY < 0f ? maxY / 2f : Mathf.Clamp(_mapPan.y, 0f, maxY);
        }

        void MapLabel(Rect town, Vector2 at, string text)
        {
            var r = new Rect(town.x + at.x * town.width - 120, town.y + RY(at.y) * town.height - 16, 240, 32);
            GUI.Label(r, $"<b>{text}</b>", Centred(_mapLabel));
        }

        /// <summary>
        /// Bridges wherever a road meets water: a stone deck a little wider than the road, with parapets
        /// down both sides. Drawn over the river (and the harbour) so the roads run on across.
        /// </summary>
        void DrawFixedBridges(Rect town) => DrawBridges(town, false);

        /// <summary>The drawbridge, drawn live as it opens and shuts.</summary>
        void DrawHarbourBridge(Rect town) => DrawBridges(town, true);

        /// <summary>The time of day the map is showing: the clock, plus how far into a walk or a wait we are.</summary>
        int MinuteShown => (GameClock.MinuteOfDay + Mathf.FloorToInt(PendingMinutes)) % GameClock.MinutesPerDay;
        bool DrawbridgeUp => TownMap.DrawbridgeDownAt(MinuteShown) >= 0;

        void DrawBridges(Rect town, bool drawbridge)
        {
            // (x, road width, top, length), in town fractions: the river runs 0.88-0.98 down, the harbour 0.5-0.98.
            (float x, float w, float top, float len, bool draw)[] spans =
            {
                (-0.26f, 0.04f, 0.865f, 0.13f, false), // west ring road
                (0.55f, 0.05f, 0.865f, 0.13f, false),  // the old bridge, to Southbank
                (1.22f, 0.04f, 0.485f, 0.51f, true),   // the harbour bridge (east ring road), a drawbridge
            };
            // All modern bridges: a dark deck with a dashed centre line and pale steel railings. The harbour one is
            // also a bascule drawbridge, seen from above: a dark asphalt deck with a dashed centre line and pale
            // steel railings, split across the middle where the two leaves meet (a dark seam with yellow warning
            // lines), and a slate tower on each bank, wider than the deck, with a red light on top.
            const float edge = 0.008f, rail = 0.004f;
            foreach (var b in spans)
            {
                if (b.draw != drawbridge) continue;
                float dx = b.x - edge, dw = b.w + 2f * edge;
                if (b.draw && DrawbridgeUp)
                {
                    DrawRaisedDrawbridge(town, b.x, b.w, b.top, b.len, dx, dw);
                    continue;
                }
                Line(Sub(town, dx, b.top, dw, b.len), BridgeDeck);
                Line(Sub(town, dx, b.top, rail, b.len), BridgeSteel);
                Line(Sub(town, dx + dw - rail, b.top, rail, b.len), BridgeSteel);
                // Dashed centre line.
                for (float y = b.top + 0.03f; y < b.top + b.len - 0.035f; y += 0.022f)
                    Line(Sub(town, b.x + b.w / 2f - 0.0015f, y, 0.003f, 0.011f), Palette.Cream);
                if (!b.draw) continue;
                // Where the two leaves meet.
                float mid = b.top + b.len / 2f;
                Line(Sub(town, dx, mid - 0.0045f, dw, 0.003f), Palette.Butter);
                Line(Sub(town, dx, mid - 0.0015f, dw, 0.003f), BridgeSeam);
                Line(Sub(town, dx, mid + 0.0015f, dw, 0.003f), Palette.Butter);
                DrawBridgeTowers(town, b.top, b.len, dx, dw, false);
            }
        }

        static readonly Color FootPaving = new Color(0.93f, 0.86f, 0.72f), FootEdge = new Color(0.74f, 0.66f, 0.54f), FootJoint = new Color(0.82f, 0.74f, 0.6f);
        static readonly Color Planks = new Color(0.78f, 0.6f, 0.42f), PlankLine = new Color(0.6f, 0.44f, 0.3f);

        /// <summary>
        /// The west bridge is for people on foot: a slim stone-paved walkway from the west ring road (bollards
        /// at the road), along where the lane used to be and down to a narrow wooden footbridge (planks across,
        /// white railings on posts, a lamp at each end), then a walkway lined with trees and lamps on to the
        /// south ring road.
        /// </summary>
        /// <summary>The footbridge's walkway across from the west ring road, just above the north promenade.</summary>
        Rect FootbridgeWalk(Rect town)
        {
            const float pw = 0.014f, px = FootbridgeX + (FootbridgeW - pw) / 2f;
            float ph = pw * town.width / town.height;
            return Sub(town, -0.22f, 0.84f - ph / 2f, px + pw - (-0.22f), ph);
        }

        Rect _treeBlock; // where a promenade tree would poke up through the footbridge walkway

        void DrawFootbridge(Rect town)
        {
            const float x = FootbridgeX, w = FootbridgeW;
            const float pw = 0.014f, px = x + (w - pw) / 2f;
            float ph = pw * town.width / town.height; // the same width in pixels, laid across
            const float laneY = 0.84f;
            // Across from the west ring road, then down to the bridge, and on from it to the south ring. All the
            // edges go down first, then the paving, then the joints (none in the corner), so the turn is clean.
            var across = FootbridgeWalk(town);
            // (They stop at the promenades, which run on past the bridge ends.)
            var down = Sub(town, px, laneY - ph / 2f, pw, 0.856f - (laneY - ph / 2f));
            var on = Sub(town, px, 1.006f, pw, 1.16f - 1.006f);
            var corner = new Rect(down.x, across.y, down.width, across.height);
            Line(new Rect(across.x, across.y - 1.5f, across.width + 1.5f, across.height + 3f), FootEdge);
            Line(new Rect(down.x - 1.5f, down.y - 1.5f, down.width + 3f, down.height + 1.5f), FootEdge);
            Line(new Rect(on.x - 1.5f, on.y, on.width + 3f, on.height), FootEdge);
            Line(across, FootPaving);
            Line(down, FootPaving);
            Line(on, FootPaving);
            for (float jx = across.x + 5f; jx < corner.x - 1f; jx += 6f)
                Line(new Rect(jx, across.y, 1f, across.height), FootJoint);
            for (float jy = corner.yMax + 4f; jy < down.yMax; jy += 6f)
                Line(new Rect(down.x, jy, down.width, 1f), FootJoint);
            for (float jy = on.y + 5f; jy < on.yMax; jy += 6f)
                Line(new Rect(on.x, jy, on.width, 1f), FootJoint);
            // Bollards where it leaves the west ring road.
            for (int i = 0; i < 3; i++)
                Dot(new Rect(across.x + 2f, across.y + across.height * (0.1f + 0.4f * i) - 2f, 4f, 4f), Palette.Ink);
            // Trees and lamps either side of the south walkway.
            var south = Sub(town, px, 0.98f, pw, 0.18f);
            for (float ty = south.y + 14f; ty < south.yMax - 10f; ty += 26f)
            {
                MapTree(new Vector2(south.x - 8f, ty + 5f), 16f, (int)ty);
                MapTree(new Vector2(south.xMax + 8f, ty + 5f), 16f, (int)ty + 1);
                Dot(new Rect(south.x - 6f, ty + 10f, 4f, 4f), Palette.Ink);
                Dot(new Rect(south.xMax + 2f, ty + 10f, 4f, 4f), Palette.Ink);
            }
            // The bridge: a little wider than the path where it meets the banks.
            const float bTop = 0.87f, bLen = 0.12f;
            var deck = Sub(town, x, bTop, w, bLen);
            Line(new Rect(deck.x + 3, deck.y + 4, deck.width, deck.height), new Color(0.2f, 0.3f, 0.4f, 0.22f)); // shadow on the water
            Line(deck, Planks);
            for (float py = deck.y + 3f; py < deck.yMax - 1f; py += 4f)
                Line(new Rect(deck.x, py, deck.width, 1f), PlankLine);
            // Railings: a white rail down each side with posts along it.
            foreach (float rx in new[] { deck.x - 2f, deck.xMax - 1f })
            {
                Line(new Rect(rx, deck.y, 3f, deck.height), Palette.Cream);
                for (float py = deck.y + 2f; py < deck.yMax; py += 10f)
                    Dot(new Rect(rx - 1f, py - 2.5f, 5f, 5f), Color.Lerp(Palette.Cream, Palette.Ink, 0.35f));
            }
            // A lamp post at each end.
            foreach (float ly in new[] { deck.y, deck.yMax })
            {
                Dot(new Rect(deck.xMax + 3f, ly - 4f, 8f, 8f), new Color(1f, 0.92f, 0.6f, 0.45f));
                Dot(new Rect(deck.xMax + 5f, ly - 2f, 4f, 4f), Palette.Ink);
            }
        }

        static readonly (float a, float b)[] NorthBankGaps = { (-0.268f, -0.212f), (0.542f, 0.608f) };
        // The footbridge (x, width): the promenade runs on past it, with an opening in the railing onto it.
        const float FootbridgeX = -0.0875f, FootbridgeW = 0.025f;

        /// <summary>A promenade along each bank of the river: stone paving with a railing at the water's edge,
        /// and lamps, benches and trees in turn. It stops at every bridge.</summary>
        void DrawPromenades(Rect town)
        {
            Promenade(town, -0.4f, 1.0f, NorthPromenadeTop, 0.882f, true, NorthBankGaps);
            QuayLanding(town); // the promenade carries on under the Harbour wharf's foot
            Promenade(town, -0.4f, 0.542f, 0.978f, 1.006f, false, SouthBankWestGaps);
            DrawSouthbankQuay(town); // east of the old bridge, Southbank's waterfront is a working harbour
        }

        /// <summary>Where the cargo ship ties up (town x of its middle), off the Southbank quay by The Docks.</summary>
        const float ShipBerthX = 1.1f;

        static readonly (float a, float b)[] SouthBankWestGaps = { (-0.268f, -0.212f) };

        /// <summary>
        /// Southbank's waterfront, from the old bridge east to the edge of the map (broken by the east ring's
        /// drawbridge): a concrete quay instead of the promenade, in the same view as the Docks quay. Its edge
        /// over the water has a yellow safety line and timber fenders; bollards along it; stacks of shipping
        /// containers; two dockside cranes reaching out over the water; a barge tied up in the river; and, while
        /// one is in, the cargo ship. Still walkable (the south bank's walkers keep using it). The Docks venue
        /// stands on it, and the Harbour Docks (the dock worker's job) just behind it.
        /// </summary>
        void DrawSouthbankQuay(Rect town)
        {
            var concrete = new Color(0.8f, 0.8f, 0.78f);
            var edge = new Color(0.58f, 0.6f, 0.62f);
            var ink = Color.Lerp(edge, Palette.Ink, 0.5f);
            foreach (var (x0, x1) in new[] { (0.608f, 1.212f), (1.268f, 1.4f + MapMarginX) })
            {
                var q = Sub(town, x0, 0.978f, x1 - x0, 1.006f - 0.978f);
                Line(new Rect(q.x, q.y - 1.5f, q.width, q.height + 3f), ink);
                Line(q, concrete);
                // Slab joints, a yellow line along the edge, and fenders hanging on the face above the water.
                for (float jx = q.x + 18f; jx < q.xMax; jx += 22f) Line(new Rect(jx, q.y, 1f, q.height), Color.Lerp(concrete, edge, 0.5f));
                Line(new Rect(q.x, q.y, q.width, 3f), edge);
                Line(new Rect(q.x, q.y + 4f, q.width, 1.5f), Palette.Butter);
                for (float fx = q.x + 10f; fx < q.xMax - 6f; fx += 30f)
                    Line(new Rect(fx, q.y - 4f, 5f, 4f), Color.Lerp(Palette.Wood, Palette.Ink, 0.35f));
                for (float bx = q.x + 24f; bx < q.xMax - 8f; bx += 60f)
                {
                    Dot(new Rect(bx + 1f, q.y + 7f, 6f, 4f), new Color(0.2f, 0.22f, 0.3f, 0.3f));
                    Dot(new Rect(bx, q.y + 4.5f, 6f, 6f), Palette.Ink);
                    Dot(new Rect(bx + 1f, q.y + 5f, 3f, 2.5f), Color.Lerp(Palette.Ink, Palette.Cream, 0.45f));
                }
            }
            // Containers stacked on the quay, clear of the crane legs.
            Color[] boxes = { Palette.AwningRed, Palette.Teal, Palette.Butter, new Color(0.35f, 0.5f, 0.75f), Palette.Leaf };
            foreach (var (cx, stack, seed) in new[] { (0.66f, 2, 1), (0.69f, 1, 2), (0.9f, 2, 3), (0.93f, 1, 4), (1.31f, 2, 5) })
            {
                var foot = Sub(town, cx, 0.978f, 0f, 0f);
                for (int k = 0; k < stack; k++)
                {
                    var c = boxes[(seed * 3 + k) % boxes.Length];
                    var box = new Rect(foot.x, foot.y + 10f - k * 6f, 18f, 9f);
                    if (k == 0) Line(new Rect(box.x + 3f, box.yMax - 1f, box.width, 3f), new Color(0.2f, 0.22f, 0.3f, 0.25f));
                    Line(new Rect(box.x - 1f, box.y - 1f, box.width + 2f, box.height + 2f), Color.Lerp(c, Palette.Ink, 0.55f));
                    Line(box, c);
                    Line(new Rect(box.x, box.y, box.width, 3f), Color.Lerp(c, Palette.Cream, 0.3f)); // its top
                    for (float rx = box.x + 3f; rx < box.xMax - 1f; rx += 3f) Line(new Rect(rx, box.y + 3f, 0.75f, box.height - 3f), Color.Lerp(c, Palette.Ink, 0.25f));
                }
            }
        }

        /// <summary>What moves along the Southbank quay: the barge and the cargo ship at their moorings, and the cranes over them.</summary>
        void DrawSouthbankShips(Rect town)
        {
            // A barge tied up in the river, and its mooring lines.
            var barge = Sub(town, 0.73f, 0.9525f, 0f, 0f); // (its cabin clear of the crane, which reaches over its containers)
            MapBoat(new Vector2(barge.x, barge.y), 120f, BoatKind.Cargo, false);
            float quayTop = town.y + RY(0.978f) * town.height;
            foreach (float off in new[] { -48f, 48f })
            {
                var a = new Vector2(barge.x + off, barge.y + 6f);
                var b = new Vector2(barge.x + off * 1.2f, quayTop + 6f);
                for (float t = 0f; t <= 1f; t += 0.1f)
                {
                    var p = Vector2.Lerp(a, b, t);
                    Line(new Rect(p.x - 0.6f, p.y - 0.6f, 1.4f, 1.4f), new Color(0.85f, 0.78f, 0.6f));
                }
            }
            // While a cargo ship is in (see Harbour) it ties up here, by The Docks, west of the drawbridge with the
            // east crane over its deck, its lines run out to the quay's bollards.
            if (Harbour.ShipInNow)
            {
                var berth = Sub(town, ShipBerthX, 0.95f, 0f, 0f);
                MapBoat(new Vector2(berth.x, berth.y), 190f, BoatKind.Cargo, false);
                foreach (float off in new[] { -80f, 76f })
                {
                    var a = new Vector2(berth.x + off, berth.y + 8f);
                    var b = new Vector2(berth.x + off * 1.25f, quayTop + 6f);
                    for (float t = 0f; t <= 1f; t += 0.08f)
                    {
                        var p = Vector2.Lerp(a, b, t);
                        Line(new Rect(p.x - 0.6f, p.y - 0.6f, 1.4f, 1.4f), new Color(0.85f, 0.78f, 0.6f));
                    }
                }
            }
            // Two dockside cranes: a yellow tower on the quay, its jib reaching out over the water with a hook.
            foreach (float cx in new[] { 0.75f, 1.1f })
            {
                var foot = Sub(town, cx, 0.998f, 0f, 0f);
                var yellow = new Color(0.98f, 0.78f, 0.3f);
                var dark = Color.Lerp(yellow, Palette.Ink, 0.55f);
                Line(new Rect(foot.x - 7f, foot.y - 1f, 18f, 4f), new Color(0.2f, 0.22f, 0.3f, 0.25f)); // shadow
                // Legs (a little portal over the quay), then the tower up to the cab.
                Line(new Rect(foot.x - 7f, foot.y - 10f, 2.5f, 10f), dark);
                Line(new Rect(foot.x + 5f, foot.y - 10f, 2.5f, 10f), dark);
                Line(new Rect(foot.x - 7f, foot.y - 11f, 14.5f, 3f), dark);
                var tower = new Rect(foot.x - 2.5f, foot.y - 44f, 6f, 34f);
                Line(new Rect(tower.x - 1f, tower.y - 1f, tower.width + 2f, tower.height + 2f), dark);
                Line(tower, yellow);
                for (float ty = tower.y + 4f; ty < tower.yMax - 2f; ty += 6f) Line(new Rect(tower.x, ty, tower.width, 1f), dark); // lattice
                var cab = new Rect(tower.x - 3f, tower.y - 7f, 12f, 8f);
                Line(new Rect(cab.x - 1f, cab.y - 1f, cab.width + 2f, cab.height + 2f), dark);
                Line(cab, yellow);
                Line(new Rect(cab.x + 7f, cab.y + 2f, 4f, 3f), new Color(0.55f, 0.75f, 0.9f));
                // The jib out over the water (up the map), a counterweight behind, and the hook on its cable.
                var jib = new Rect(cab.x + 4f, cab.y - 30f, 3f, 30f);
                Line(new Rect(jib.x - 1f, jib.y - 1f, jib.width + 2f, jib.height + 2f), dark);
                Line(jib, yellow);
                Line(new Rect(cab.x + 2f, cab.yMax, 7f, 6f), dark); // counterweight
                float hookY = jib.y + 14f + Mathf.Sin(Time.unscaledTime * 0.5f + cx * 10f) * 3f;
                Line(new Rect(jib.center.x - 0.4f, jib.y + 2f, 0.8f, hookY - jib.y - 2f), Palette.Ink);
                Line(new Rect(jib.center.x - 2f, hookY, 4f, 2.5f), Palette.Ink);
            }
        }

        const float NorthPromenadeTop = 0.856f;

        /// <summary>The two promenades' paving, for paths to stop at its edge.</summary>
        static Rect[] Promenades(Rect town) => new[]
        {
            Sub(town, -0.4f, NorthPromenadeTop, 1.4f, 0.882f - NorthPromenadeTop),
            Sub(town, -0.4f, 0.978f, 1.8f, 0.028f),
        };

        void Promenade(Rect town, float x0, float x1, float y0, float y1, bool waterBelow, (float a, float b)[] gaps)
        {
            float from = x0;
            for (int g = 0; g <= gaps.Length; g++)
            {
                float to = g < gaps.Length ? gaps[g].a : x1;
                if (to - from > 0.02f) PromenadeStretch(Sub(town, from, y0, to - from, y1 - y0), waterBelow, g, Sub(town, FootbridgeX, y0, FootbridgeW, 0f));
                if (g < gaps.Length) from = gaps[g].b;
            }
        }

        Rect _town; // this frame's town rectangle (for helpers drawn deep inside the districts)

        /// <summary>Does a place's path (the bandstand's, Riverside's, The Local's) come onto this promenade
        /// stretch near x? Then nothing stands there: no lamp, bench or tree in the opening.</summary>
        bool PathMeetsPromenade(float x, Rect r)
        {
            foreach (int place in TownMap.Places())
            {
                var j = TownMap.PathJoin(place);
                float jx = _town.x + j.x * _town.width, jy = _town.y + RY(j.y) * _town.height;
                if (jy >= r.y - 6f && jy <= r.yMax + 6f && Mathf.Abs(x - jx) < 22f) return true;
            }
            return false;
        }

        void PromenadeStretch(Rect r, bool waterBelow, int seed, Rect opening)
        {
            Line(r, FootPaving);
            for (float jx = r.x + 8f; jx < r.xMax; jx += 10f)
                Line(new Rect(jx, r.y, 1f, r.height), FootJoint);
            // The edge over the water: a stone kerb, and (in the same three-quarter view as the buildings) the
            // embankment wall dropping to the water below the north bank. A white railing on little posts.
            float edgeY = waterBelow ? r.yMax - 3f : r.y;
            Line(new Rect(r.x, edgeY, r.width, 3f), FootEdge);
            if (waterBelow)
            {
                var wall = new Rect(r.x, r.yMax, r.width, 8f);
                Line(wall, Color.Lerp(FootEdge, Palette.Ink, 0.25f));
                Line(new Rect(wall.x, wall.y + 3f, wall.width, 1f), Color.Lerp(FootEdge, Palette.Ink, 0.4f));
                Line(new Rect(wall.x, wall.yMax, wall.width, 3f), new Color(0.2f, 0.3f, 0.4f, 0.2f)); // its shadow on the water
            }
            float railY = waterBelow ? r.yMax - 4f : r.y + 2.5f;
            var postColour = Color.Lerp(Palette.Cream, Palette.Ink, 0.4f);
            float gapA = opening.x - 4f, gapB = opening.xMax + 4f; // no railing or kerb where the footbridge joins
            bool Clear(float px) => px < gapA || px > gapB;
            if (opening.xMax > r.x && opening.x < r.xMax)
                Line(new Rect(gapA, edgeY, gapB - gapA, 3f), FootPaving);
            for (float px = r.x + 4f; px < r.xMax - 2f; px += 12f)
                if (Clear(px)) Line(new Rect(px, railY - 4f, 1.5f, 5f), postColour);
            bool opens = gapB > r.x && gapA < r.xMax;
            float railEnd = opens ? Mathf.Max(r.x, gapA) : r.xMax;
            Line(new Rect(r.x, railY - 4f, railEnd - r.x, 1.5f), Palette.Cream);
            if (opens && gapB < r.xMax) Line(new Rect(gapB, railY - 4f, r.xMax - gapB, 1.5f), Palette.Cream);
            // Along the land side: lamp, bench, tree, in turn, each standing up with a shadow.
            float footY = waterBelow ? r.y + r.height * 0.55f : r.y + r.height * 0.8f;
            var shadow = new Color(0.2f, 0.22f, 0.3f, 0.22f);
            int k = seed * 7;
            for (float fx = r.x + 16f; fx < r.xMax - 12f; fx += 34f, k++)
            {
                if (fx > gapA - 10f && fx < gapB + 10f) continue; // keep the way onto the bridge clear
                if (PathMeetsPromenade(fx, r)) continue;            // and where a place's path comes onto it
                switch (k % 3)
                {
                    case 0: // lamp post: a pole with a glowing head
                        Line(new Rect(fx, footY - 1f, 6f, 2f), shadow);
                        Line(new Rect(fx - 0.75f, footY - 14f, 1.5f, 14f), Palette.Ink);
                        Dot(new Rect(fx - 6f, footY - 20f, 12f, 12f), new Color(1f, 0.92f, 0.6f, 0.4f));
                        Dot(new Rect(fx - 2.5f, footY - 16.5f, 5f, 5f), new Color(1f, 0.95f, 0.75f));
                        break;
                    case 1: // bench: seat and backrest
                        Line(new Rect(fx - 5f, footY - 1f, 13f, 3f), shadow);
                        Line(new Rect(fx - 6f, footY - 5f, 12f, 3f), Planks);
                        Line(new Rect(fx - 6f, footY - 8f, 12f, 2f), PlankLine);
                        Line(new Rect(fx - 5f, footY - 2f, 1.5f, 2f), PlankLine);
                        Line(new Rect(fx + 3.5f, footY - 2f, 1.5f, 2f), PlankLine);
                        break;
                    default: // tree: trunk, round crown, shadow
                        if (Near(new Rect(fx - 8f, footY - 24f, 16f, 24f), _treeBlock, 1f)) break; // no tree under the walkway
                        MapTree(new Vector2(fx, footY), 20f, (int)fx);
                        break;
                }
            }
        }

        /// <summary>A tower on each bank of the drawbridge, with a lighter roof and a red light (flashing when it's up).</summary>
        void DrawBridgeTowers(Rect town, float top, float len, float dx, float dw, bool up)
        {
            foreach (float ty in new[] { top, top + len })
            {
                var tower = Sub(town, dx - 0.012f, ty - 0.012f, dw + 0.024f, 0.024f);
                Line(new Rect(tower.x + 2, tower.y + 3, tower.width, tower.height), new Color(0.24f, 0.26f, 0.34f, 0.25f));
                Line(tower, BridgeTower);
                Line(new Rect(tower.x + 3, tower.y + 3, tower.width - 6, tower.height - 6), Color.Lerp(BridgeTower, Palette.Cream, 0.35f));
                bool lit = !up || (Time.unscaledTime % 1f) < 0.6f;
                if (up && lit) Dot(new Rect(tower.center.x - 8, tower.center.y - 8, 16, 16), new Color(1f, 0.3f, 0.25f, 0.35f));
                Dot(new Rect(tower.center.x - 4, tower.center.y - 4, 8, 8), lit ? Palette.AwningRed : Color.Lerp(Palette.AwningRed, Palette.Ink, 0.5f));
            }
        }

        /// <summary>
        /// The drawbridge while it's up, from above: each leaf is tipped up from its tower, so it shows as a short
        /// stub with its raised end catching the light and a shadow on the water; open water and a boat passing
        /// between; and a note of when it comes down. Nobody can cross until then (routes go round).
        /// </summary>
        void DrawRaisedDrawbridge(Rect town, float x, float w, float top, float len, float dx, float dw)
        {
            const float leaf = 0.075f, rail = 0.004f;
            foreach (bool upper in new[] { true, false })
            {
                float y0 = upper ? top : top + len - leaf;
                // Shadow on the water, cast beyond the raised end.
                Line(Sub(town, dx + 0.006f, upper ? top + leaf : top + len - leaf - 0.035f, dw, 0.035f), new Color(0.2f, 0.3f, 0.4f, 0.22f));
                Line(Sub(town, dx, y0, dw, leaf), BridgeDeck);
                Line(Sub(town, dx, y0, rail, leaf), BridgeSteel);
                Line(Sub(town, dx + dw - rail, y0, rail, leaf), BridgeSteel);
                // The raised end: a lighter band, edged with warning stripes.
                float endY = upper ? top + leaf - 0.02f : top + len - leaf;
                Line(Sub(town, dx, endY, dw, 0.02f), Color.Lerp(BridgeDeck, Palette.Cream, 0.35f));
                Line(Sub(town, dx, upper ? top + leaf - 0.005f : top + len - leaf, dw, 0.005f), Palette.Butter);
            }
            // A boat going through the gap.
            float mid = top + len / 2f, drift = Mathf.Sin(Time.unscaledTime * 0.6f) * 0.012f;
            var boat = Sub(town, x + w / 2f - 0.035f + drift, mid - 0.018f, 0.07f, 0.036f);
            MapBoat(new Vector2(boat.center.x, boat.center.y), boat.width, BoatKind.Sail, true);
            DrawBridgeTowers(town, top, len, dx, dw, true);
            int down = TownMap.DrawbridgeDownAt(MinuteShown);
            MapLabel(town, new Vector2(1.12f, 0.9f), $"Bridge up till {GameClock.Format(down % (24 * 60))}");
        }

        static readonly Color BridgeDeck = new Color(0.4f, 0.43f, 0.5f);
        static readonly Color BridgeSteel = new Color(0.86f, 0.89f, 0.93f);
        static readonly Color BridgeSeam = new Color(0.18f, 0.2f, 0.26f);
        static readonly Color BridgeTower = new Color(0.34f, 0.4f, 0.52f);

        /// <summary>The rest of the town around the centre: room for more venues later.</summary>
        void DrawOutskirts(Rect town)
        {
            // The lanes' last few steps, over the grass to the roads (which go on top).
            DrawLanes(town, TownLanes.Paths, false);
            // Ring roads and roads out of town.
            Road(Sub(town, -MapMarginX, -0.2f, 1f + 2f * MapMarginX, 0.04f));
            Road(Sub(town, -0.26f, -MapMarginY, 0.04f, 1.2f + MapMarginY));
            Road(Sub(town, 1.22f, -MapMarginY, 0.04f, 1.2f + MapMarginY));
            Road(Sub(town, -MapMarginX, 1.16f, 1f + 2f * MapMarginX, 0.04f));
            Road(Sub(town, 0.55f, 0.96f, 0.05f, 0.22f));  // the old bridge, on to Southbank

            DrawRoads();

            // Woods to the west.
            Pill(Sub(town, -0.38f, 0.48f, 0.1f, 0.38f), MapPark);
            for (int i = 0; i < 12; i++)
            {
                // Mostly conifers, a broadleaf here and there, in rows from the back so the nearer ones overlap.
                var spot = Sub(town, -0.375f + (i % 2) * 0.045f, 0.5f + (i / 2) * 0.06f, 0.04f, 0.055f);
                for (int k = 0; k < 2; k++)
                {
                    int sd = 500 + i * 7 + k;
                    var foot = new Vector2(spot.x + spot.width * (0.3f + 0.45f * k), spot.y + spot.height * (0.55f + 0.4f * k));
                    if (Rand(sd, 44) < 0.65f) MapTree(foot, 30f + 8f * Rand(sd, 41), TreeKind.Conifer, Color.Lerp(Color.white, new Color(0.8f, 0.9f, 0.85f), Rand(sd, 43)));
                    else MapTree(foot, 34f, sd);
                }
            }

            // Harbour where the river meets the sea in the east.
            Pill(Sub(town, 1.02f, 0.5f, 0.38f, 0.48f), MapRiver);
            DrawQuay(town);
        }

        /// <summary>The boats moored in the harbour, bobbing.</summary>
        void DrawMooredBoats(Rect town)
        {
            // (The cargo ship ties up at the Southbank quay now: see DrawSouthbankQuay.)
            for (int i = 0; i < 3; i++)
            {
                float bx = i < 2 ? 1.06f + i * 0.08f : 1.3f; // moored clear of the harbour bridge
                float by = 0.65f + (i % 2) * 0.12f;
                var spot = Sub(town, bx, by, 0.05f, 0.03f); // clear of the docks wharf
                MapBoat(new Vector2(spot.center.x, spot.center.y), 110f, i == 0 ? BoatKind.Fishing : i == 1 ? BoatKind.Cruiser : BoatKind.Sail, false);
            }
        }

        /// <summary>
        /// The timber quay down the harbour's west side, in the same three-quarter view as the buildings: a planked
        /// deck with its side showing over the water (and its end over the promenade), piles and a shadow on the
        /// water, bollards along the edge, a ladder down, and a few crates and barrels clear of the pin. It runs from
        /// the high street's pavement down to the promenade's end. (The Docks venue and its cargo ship are on the
        /// Southbank quay; this one is the Harbour Docks' own wharf.)
        /// </summary>
        void DrawQuay(Rect town)
        {
            // The deck comes down to the promenade, which carries on under its foot (see QuayLanding).
            var q = QuayRect(town);
            const float side = 5f, drop = 6f;
            var deck = Color.Lerp(Palette.Wood, Palette.Cream, 0.3f);
            var plank = Color.Lerp(Palette.Wood, Palette.Ink, 0.15f);
            var face = Color.Lerp(Palette.Wood, Palette.Ink, 0.35f);
            var ink = Color.Lerp(Palette.Wood, Palette.Ink, 0.6f);
            // Shadow on the water, then the piles standing in it.
            Tile(new Rect(q.xMax + side, q.y + drop + 2f, 7f, q.height), new Color(0.15f, 0.3f, 0.4f, 0.22f));
            for (float py = q.y + 14f; py < q.yMax - 4f; py += 26f)
            {
                Line(new Rect(q.xMax + side - 1f, py + 3f, 4f, 9f), new Color(0.15f, 0.3f, 0.4f, 0.25f));
                Line(new Rect(q.xMax + 1f, py, 4.5f, 10f), ink);
                Line(new Rect(q.xMax + 1.5f, py, 3.5f, 9f), face);
            }
            // The side over the water, outlined, then the deck; its foot meets the promenade at the same level.
            RightWall(q.xMax + 1.5f, q.y - 1.5f, side, q.height + 1.5f, drop, ink);
            RightWall(q.xMax, q.y, side, q.height, drop, face);
            Line(new Rect(q.x - 1.5f, q.y - 1.5f, q.width + 3f, q.height + 1.5f), ink);
            Line(q, deck);
            // Planks across the deck, their joints staggered, and a timber edge along the water side.
            // (Long boards across: a butt joint only every fifth board, at the joists, so it reads as timber.)
            int row = 0;
            for (float py = q.y + 4f; py < q.yMax - 1f; py += 4f, row++)
            {
                Line(new Rect(q.x, py, q.width, 0.75f), plank);
                if (row % 5 == 2) Line(new Rect(q.x + q.width * 0.5f, py - 4f, 0.75f, 4f), plank);
                if (row % 3 == 0) Line(new Rect(q.x + 2f + Rand(row, 71) * (q.width - 8f), py - 2.5f, 3f, 0.75f), Color.Lerp(deck, plank, 0.5f)); // grain
            }
            Line(new Rect(q.xMax - 2.5f, q.y, 2.5f, q.height), face);
            // A ladder down the side, about two-thirds of the way along.
            float ly = q.y + q.height * 0.78f;
            for (int k = 0; k < 2; k++)
                Sheared(new Rect(q.xMax + 1f + k * 2.5f, ly + k * 1f, 1f, 9f), 0f, drop / side, Palette.Ink);
            for (float r = 1.5f; r < 9f; r += 2.5f)
                Line(new Rect(q.xMax + 1f, ly + r + 1f, 3.5f, 0.75f), Color.Lerp(Palette.Cream, Palette.Ink, 0.4f));
            // Bollards along the water edge: dark iron with a pale cap.
            var bollards = new List<float>();
            for (float by = q.y + 22f; by < q.yMax - 10f; by += 46f)
            {
                bollards.Add(by);
                Dot(new Rect(q.xMax - 8.5f, by - 1f, 7f, 5f), new Color(0.2f, 0.22f, 0.3f, 0.3f));
                Dot(new Rect(q.xMax - 9f, by - 4f, 6f, 6f), Palette.Ink);
                Dot(new Rect(q.xMax - 8f, by - 3.5f, 3f, 2.5f), Color.Lerp(Palette.Ink, Palette.Cream, 0.45f));
            }
            // Crates and barrels here and there, leaving the way along the middle clear.
            foreach (float t in new[] { 0.06f, 0.12f, 0.48f, 0.9f })
            {
                float cy = q.y + q.height * t;
                var crate = new Rect(q.x + 3f, cy, 9f, 8f);
                Line(new Rect(crate.x + 2f, crate.y + 2f, crate.width, crate.height), new Color(0.2f, 0.22f, 0.3f, 0.25f));
                Line(new Rect(crate.x - 1f, crate.y - 1f, crate.width + 2f, crate.height + 2f), ink);
                Line(crate, new Color(0.78f, 0.6f, 0.38f));
                Line(new Rect(crate.x, crate.y + 3.5f, crate.width, 1f), plank);
                Dot(new Rect(q.x + 14f, cy + 1f, 7f, 7f), ink);
                Dot(new Rect(q.x + 14.75f, cy + 1.75f, 5.5f, 5.5f), new Color(0.55f, 0.36f, 0.24f));
                Line(new Rect(q.x + 14.75f, cy + 4f, 5.5f, 0.75f), ink);
            }
        }

        /// <summary>
        /// Where the quay meets the north promenade: the promenade's paving, kerb, embankment wall and railing carry
        /// on east under the quay's foot to its far side, a timber sill marks where deck meets stone, and the
        /// embankment turns the corner into the harbour, so the two read as one waterfront.
        /// </summary>
        static Rect QuayRect(Rect town) => Sub(town, 1.0f, 0.452f, 0.02f, NorthPromenadeTop - 0.452f);

        /// <summary>(Drawn with the promenades, after the river: the river is painted over the outskirts, quay
        /// included, so a landing drawn with the quay lost its wall under the water.)</summary>
        void QuayLanding(Rect town)
        {
            var q = QuayRect(town);
            const float side = 5f;
            var ink = Color.Lerp(Palette.Wood, Palette.Ink, 0.6f);
            var r = new Rect(q.x - 2f, q.yMax, q.width + side + 2f, Sub(town, 0f, NorthPromenadeTop, 0f, 0.882f - NorthPromenadeTop).height);
            var wallColour = Color.Lerp(FootEdge, Palette.Ink, 0.25f);
            // The embankment's corner: its east face down to the water, then the wall along the front.
            RightWall(r.xMax, r.y, 4f, r.height + 8f, 4f, Color.Lerp(FootEdge, Palette.Ink, 0.4f));
            var wall = new Rect(r.x, r.yMax, r.width, 8f);
            Line(wall, wallColour);
            Line(new Rect(wall.x, wall.y + 3f, wall.width, 1f), Color.Lerp(FootEdge, Palette.Ink, 0.4f));
            Line(new Rect(wall.x, wall.yMax, wall.width + 4f, 3f), new Color(0.2f, 0.3f, 0.4f, 0.2f));
            // The paving, with its joints, and the kerb along the water.
            Line(r, FootPaving);
            for (float jx = r.x + 8f; jx < r.xMax; jx += 10f) Line(new Rect(jx, r.y, 1f, r.height), FootJoint);
            Line(new Rect(r.x, r.yMax - 3f, r.width, 3f), FootEdge);
            Line(new Rect(r.xMax - 2f, r.y, 2f, r.height), FootEdge); // the kerb turning the corner
            // A timber sill where the deck comes down onto the stone.
            Line(new Rect(q.x - 1.5f, q.yMax - 1f, q.width + 3f, 2.5f), ink);
            Line(new Rect(q.x, q.yMax - 0.5f, q.width, 1.5f), Color.Lerp(Palette.Wood, Palette.Ink, 0.22f));
            // The railing runs on round the corner and ends at a post.
            float railY = r.yMax - 4f;
            var postColour = Color.Lerp(Palette.Cream, Palette.Ink, 0.4f);
            Line(new Rect(r.x, railY - 4f, r.width - 1f, 1.5f), Palette.Cream);
            Line(new Rect(r.xMax - 2f, r.y + 1f, 1.5f, railY - r.y - 2.5f), Palette.Cream);
            for (float px = r.x + 6f; px < r.xMax; px += 12f) Line(new Rect(px, railY - 4f, 1.5f, 5f), postColour);
            Line(new Rect(r.xMax - 2.5f, railY - 4f, 2f, 5f), postColour);
        }

        /// <summary>A boat on the water, centred at `at`, `length` pixels long, bow to the right: its shadow and a
        /// gentle bob, and a wake trailing behind it if it's under way.</summary>
        void MapBoat(Vector2 at, float length, BoatKind kind, bool moving)
        {
            float s = length / BoatArt.Width, bob = Mathf.Sin(Time.unscaledTime * 1.3f + at.x * 0.05f) * 1f;
            var r = new Rect(at.x - length / 2f, at.y - BoatArt.Height * s / 2f + bob, length, BoatArt.Height * s);
            if (moving)
                for (int k = 1; k <= 3; k++)
                    Dot(new Rect(r.x - k * 10f * s * 2f, r.center.y - (3f + k * 2f) * s + 2f, 18f * s * 2f, (6f + k * 4f) * s), new Color(1f, 1f, 1f, 0.35f - k * 0.09f));
            Dot(new Rect(r.x + 6f * s, r.y + 22f * s, r.width * 0.9f, 20f * s), new Color(0.15f, 0.3f, 0.4f, 0.2f)); // shadow on the water
            if (!NothingToDraw) GUI.DrawTexture(r, BoatArt.Get(kind));
        }

        static readonly Color MapPavement = new Color(0.93f, 0.92f, 0.88f);
        static readonly Color MapCarPark = new Color(0.58f, 0.6f, 0.65f);
        static readonly Color MapGarden = new Color(0.72f, 0.86f, 0.62f);

        /// <summary>
        /// The built-up areas, one per space between the roads (in town fractions, kept a little back from the
        /// kerbs), each packed with buildings: a pavement base, then rows of buildings with narrow walkways,
        /// and the odd courtyard or car park. Residential areas are houses with small back gardens.
        /// The park, the woods, the river and the harbour are left as they are.
        /// </summary>
        void DrawDistricts(Rect town)
        {
            Color[] mixed = { Palette.Coral, Palette.Butter, Palette.Teal, Palette.Lavender, Palette.Peach };
            Color[] warm = { Palette.Peach, Palette.Coral, Palette.Butter };
            Color[] uni = { Palette.Lavender, Palette.Lavender, Palette.Teal };
            // Suburbs, above the north ring.
            District(town, 1, mixed);
            District(town, 2, mixed);
            District(town, 3, mixed);
            District(town, 4, mixed);
            District(town, 5, mixed);
            // Between the north ring and the high street.
            _oldTown = true; // the Old Quarter, either side of the west ring
            _oldBlendEast = false;
            District(town, 10, warm, 1);
            _oldBlendEast = true; // its east side meets the town centre
            District(town, 11, warm, 1); // Old Quarter
            _oldTown = false;
            District(town, 12, mixed, 1); // town centre
            District(town, 13, mixed, 1);
            District(town, 14, mixed, 1);
            District(town, 16, uni, 1); // University
            District(town, 15, uni, 1);
            // Between the high street and the river.
            District(town, 20, warm, 1); // beside the park
            District(town, 21, mixed, 1); // above the park
            District(town, 22, mixed, 1);
            District(town, 23, mixed, 1);
            // Southbank, between the river and the south ring, and below it.
            _industrial = true; // Southbank's riverside: warehouses, yards and tanks
            District(town, 30, mixed, 2);
            District(town, 31, mixed, 2);
            District(town, 32, mixed, 2);
            District(town, 33, mixed, 2);
            District(town, 34, mixed, 2);
            _industrial = false;
            District(town, 35, mixed);
            District(town, 36, mixed);
            District(town, 37, mixed);
            // The riverside walk below the river road: paving (with the ground, so people walk on it) and trees.
            // In two halves, either side of the road down to the old bridge.
            if (_districtPass != 2)
            {
                Tile(Sub(town, 0.455f, 0.795f, 0.08f, 0.075f), MapPavement);
                Tile(Sub(town, 0.615f, 0.795f, 0.385f, 0.075f), MapPavement);
            }
            if (_districtPass != 2) DrawLanes(town, TownLanes.Paved, true);
            if (_districtPass == 1) return; // the ground only
            for (float tx = 0.47f; tx < 0.99f; tx += 0.06f)
                if (tx + 0.018f < 0.535f || tx > 0.615f)
                {
                    var spot = Sub(town, tx, 0.82f, 0.018f, 0.032f);
                    MapTree(new Vector2(spot.center.x, spot.yMax), 24f, (int)(tx * 1000f));
                }
            _treeBlock = FootbridgeWalk(town);
            DrawPromenades(town);
            _treeBlock = default;
            DrawFootbridge(town);
        }

        /// <summary>One of TownLanes.Blocks, by its seed. roadSide: where it has roads for car parks to open onto (0 none, 1 above and below, 2 only below).</summary>
        void District(Rect town, int seed, Color[] palette, int roadSide = 0)
        {
            var block = TownLanes.BlockOf(seed);
            bool residential = block.Homes;
            var area = Sub(town, block.X0, block.Y0, block.X1 - block.X0, block.Y1 - block.Y0);
            if (_districtPass != 2)
            {
                Tile(area, MapPavement);
                PaveArea(area, PavingFor(seed, residential));
            }
            if (_districtPass == 1) return;
            _roadGap = 0.015f * town.height;
            _oldArea = area;
            _block = block;
            _reserved = seed == 11 ? ChurchYard(town) : seed == 12 ? MarketArea(town) : default; // the church and its churchyard
            DistrictArea(area, seed, palette, residential, roadSide);
            if (seed == 11) DrawChurch(_reserved);
            if (seed == 12) DrawMarketSquare(_reserved);
            _reserved = default;
        }

        TownLanes.Block _block; // the one being drawn
        Rect _reserved; // a part of the district kept clear for something special
        /// <summary>Which part of the districts to draw: 0 all, 1 only the ground, 2 only what stands on it.</summary>
        int _districtPass;

        /// <summary>
        /// A tree standing on the map at foot (where its trunk meets the ground), size pixels across: a shaded
        /// crown on a short trunk, with its shadow cast down and to the right like the buildings'. tint darkens or
        /// shifts it (yews, woods), white leaves it as drawn.
        /// </summary>
        void MapTree(Vector2 foot, float size, TreeKind kind, Color tint)
        {
            float s = size / TreeArt.Width;
            Dot(new Rect(foot.x - size * 0.22f, foot.y - size * 0.1f, size * 0.75f, size * 0.32f), new Color(0.2f, 0.24f, 0.3f, 0.2f));
            var r = new Rect(foot.x - TreeArt.Foot.x * s, foot.y - TreeArt.Foot.y * s, TreeArt.Width * s, TreeArt.Height * s);
            if (_districtPass == 2) _treesNow.Add((r, foot.y));
            DrawMapPicture(r, TreeArt.Get(kind), WholePicture, tint);
        }

        void MapTree(Vector2 foot, float size, int seed) =>
            MapTree(foot, size * (0.85f + 0.3f * Rand(seed, 41)), Rand(seed, 42) < 0.7f ? TreeKind.Round : TreeKind.Oval,
                Color.Lerp(Color.white, new Color(0.85f, 0.95f, 0.8f), Rand(seed, 43)));

        /// <summary>Each area's ground in its own finish: cobbles in the Old Quarter, brick at the University,
        /// concrete in the industrial Southbank, plaza stone in the town centre, flags in the suburbs, slabs elsewhere.</summary>
        static Paving PavingFor(int seed, bool residential) =>
            seed == 10 || seed == 11 ? Paving.Cobbles
            : seed == 15 || seed == 16 ? Paving.Brick
            : seed >= 30 && seed <= 34 ? Paving.Concrete
            : seed == 12 || seed == 13 ? Paving.Plaza
            : residential ? Paving.Flags
            : Paving.Slabs;

        /// <summary>Lay a paving texture over an area, tiled at one texel to a map pixel, inside its rounded corners.</summary>
        static void PaveArea(Rect area, Paving kind)
        {
            var r = new Rect(area.x + 3f, area.y + 3f, area.width - 6f, area.height - 6f);
            if (r.width <= 0f || r.height <= 0f) return;
            var tex = PavingArt.Get(kind);
            DrawMapPicture(r, tex, new Rect(r.x / tex.width, -r.yMax / tex.height, r.width / tex.width, r.height / tex.height), Color.white);
        }

        /// <summary>The market square in the town centre, open to the road along its south side; Market Square's pin is in the middle.</summary>
        Rect MarketArea(Rect town) => Sub(town, TownLanes.Market.x, TownLanes.Market.y, TownLanes.Market.width, TownLanes.Market.height);

        /// <summary>
        /// The market square: a big paved plaza with a stone border, rows of market stalls (striped awnings over
        /// counters of fruit and veg) along the top and bottom, a fountain in the middle under the pin, and trees
        /// and benches at the corners.
        /// </summary>
        void DrawMarketSquare(Rect sq)
        {
            Tile(new Rect(sq.x - 2f, sq.y - 2f, sq.width + 4f, sq.height + 4f), Color.Lerp(MapPavement, Palette.Ink, 0.2f));
            Tile(sq, MapPavement);
            PaveArea(sq, Paving.Plaza);
            // A ring of darker setts round the fountain.
            var mid = sq.center;
            Dot(new Rect(mid.x - 40f, mid.y - 30f, 80f, 60f), Color.Lerp(MapPavement, Palette.Ink, 0.14f));
            Dot(new Rect(mid.x - 36f, mid.y - 27f, 72f, 54f), Color.Lerp(MapPavement, Palette.Cream, 0.3f));
            Dot(new Rect(mid.x - 16f, mid.y - 11f, 32f, 22f), new Color(0.74f, 0.72f, 0.7f));
            Dot(new Rect(mid.x - 13f, mid.y - 9f, 26f, 17f), MapRiver);
            // Stalls along the top and the bottom rows, leaving the middle open.
            Color[] awnings = { Palette.AwningRed, Palette.Teal, Palette.Butter, Palette.Coral, Palette.Lavender };
            int n = 0;
            foreach (float rowY in new[] { sq.y + 8f, sq.yMax - 30f })
                for (float x = sq.x + 10f; x + 26f < sq.xMax - 8f; x += 34f, n++)
                {
                    if (Mathf.Abs(x + 13f - mid.x) < 30f) continue; // the walkway through the middle
                    MarketStall(new Rect(x, rowY, 26f, 22f), awnings[n % awnings.Length], n);
                }
            // Trees and benches at the corners.
            MapTree(new Vector2(sq.x + 10f, sq.center.y - 14f), 24f, 901);
            MapTree(new Vector2(sq.xMax - 10f, sq.center.y - 14f), 24f, 902);
            foreach (float bx in new[] { sq.x + 24f, sq.xMax - 32f })
            {
                Line(new Rect(bx, sq.center.y + 16f, 10f, 4f), new Color(0.6f, 0.44f, 0.3f));
                Line(new Rect(bx, sq.center.y + 20f, 10f, 1f), new Color(0.36f, 0.26f, 0.2f));
            }
        }

        /// <summary>One market stall in the map's view: a striped awning on top, the front of the counter below
        /// it with produce on show, and its shadow.</summary>
        void MarketStall(Rect r, Color awning, int seed)
        {
            Tile(new Rect(r.x + 4f, r.y + 6f, r.width, r.height - 4f), new Color(0.24f, 0.26f, 0.34f, 0.16f));
            var counter = new Rect(r.x + 1f, r.y + r.height * 0.55f, r.width - 2f, r.height * 0.45f);
            Line(counter, Palette.Wood);
            Line(new Rect(counter.x, counter.yMax - 1.5f, counter.width, 1.5f), Color.Lerp(Palette.Wood, Palette.Ink, 0.4f));
            Color[] produce = { Palette.AwningRed, Palette.Butter, Palette.Leaf, new Color(0.95f, 0.6f, 0.25f) };
            for (int i = 0; i < 4; i++)
                Dot(new Rect(counter.x + 2f + i * (counter.width - 4f) / 4f, counter.y + 1f, 5f, 4f), produce[(seed + i) % produce.Length]);
            var top = new Rect(r.x, r.y, r.width, r.height * 0.58f);
            Tile(new Rect(top.x - 1f, top.y - 1f, top.width + 2f, top.height + 2f), Color.Lerp(awning, Palette.Ink, 0.5f));
            for (int i = 0; i < 5; i++)
                Line(new Rect(top.x + i * top.width / 5f, top.y, top.width / 5f + 0.5f, top.height), i % 2 == 0 ? awning : Palette.Cream);
            Line(new Rect(top.x, top.yMax - 2f, top.width, 2f), Color.Lerp(awning, Palette.Ink, 0.3f));
        }

        /// <summary>The Old Quarter's churchyard, below the supermarket and clear of it.</summary>
        Rect ChurchYard(Rect town) => Sub(town, TownLanes.ChurchYard.x, TownLanes.ChurchYard.y, TownLanes.ChurchYard.width, TownLanes.ChurchYard.height);

        /// <summary>Whether a building plot would stand on the church's yard or on a path or square to a place.</summary>
        bool KeptClear(Rect cell)
        {
            if (Near(cell, _reserved, 4f)) return true;
            foreach (var r in _keepClear) if (Near(cell, r, 2f)) return true;
            return false;
        }

        static bool Near(Rect a, Rect b, float m) =>
            b.width > 0f && a.xMax > b.x - m && a.x < b.xMax + m && a.yMax > b.y - m && a.y < b.yMax + m;

        /// <summary>
        /// The Old Quarter's church in its churchyard: grass inside a low stone wall (a gate on the town side),
        /// rows of gravestones, a spreading tree among them and a yew by the church, and a path to the door; the church of old stone under a slate roof, a nave with a transept
        /// across it, and a square west tower with a slate spire and a cross.
        /// </summary>
        void DrawChurch(Rect yard)
        {
            Line(yard, Color.Lerp(Palette.Leaf, Palette.Cream, 0.45f));
            // A spreading tree in the bottom-left corner of the yard, the graves leaving room round it.
            var treeFoot = new Vector2(yard.x + 17f, yard.yMax - 8f);
            // Gravestones in rows across the front of the yard.
            for (float gy = yard.y + yard.height * 0.68f; gy < yard.yMax - 6f; gy += 9f)
                for (float gx = yard.x + 6f; gx < yard.xMax - 6f; gx += 8f)
                    if (Rand((int)gx, (int)gy) > 0.25f && (gx > treeFoot.x + 14f || gy < treeFoot.y - 22f))
                    {
                        Line(new Rect(gx + 1f, gy + 1.5f, 3f, 4f), new Color(0f, 0f, 0f, 0.15f));
                        Line(new Rect(gx, gy, 3f, 4f), new Color(0.78f, 0.78f, 0.8f));
                    }
            // The path from the gate (on the right, towards the town) to the door.
            float pathY = yard.y + yard.height * 0.52f;
            Line(new Rect(yard.x + yard.width * 0.5f, pathY, yard.width * 0.5f + 4f, 5f), new Color(0.82f, 0.76f, 0.68f));
            ChurchyardWall(yard, pathY - 2f, pathY + 7f);
            // The trees: the spreading one among the graves, and a dark yew beside the church.
            MapTree(treeFoot, 30f, TreeKind.Round, new Color(0.9f, 0.97f, 0.86f));
            MapTree(new Vector2(yard.xMax - 10f, yard.y + yard.height * 0.62f + 4f), 20f, TreeKind.Conifer, new Color(0.62f, 0.72f, 0.66f));

            ChurchBuilding(yard);
        }

        static readonly Color ChurchStone = new Color(0.86f, 0.82f, 0.74f), ChurchSlate = new Color(0.6f, 0.63f, 0.76f);

        /// <summary>
        /// The church, built from the same rounded blocks as the town's other buildings (outlined walls in the 3/4
        /// view, rows of windows, a soft shadow): a long nave with a pitched slate roof and, joined to its west end
        /// on the same front line, a square tower with a clock, a door, a slate spire and a gold cross.
        /// </summary>
        void ChurchBuilding(Rect yard)
        {
            bool wasOld = _oldTown, wasIndustrial = _industrial;
            _oldTown = false; _industrial = false; // the plain building style, not the Old Quarter's
            float ground = yard.y + yard.height * 0.62f; // where the front walls stand
            // Two blocks the same depth on one front line, so they join cleanly: the tall west tower first, then
            // the nave beside it, which hides the tower's side wall where they meet.
            const float depth = 30f, towerH = 36f, naveH = 20f;
            var tower = new Rect(yard.x + 28f, ground - depth, 26f, depth);
            int litBefore = _litWindows.Count;
            Box(tower, towerH, ChurchStone, 9103, false, true);
            _litWindows.RemoveRange(litBefore, _litWindows.Count - litBefore); // its front is repainted plain below
            var nave = new Rect(tower.xMax, ground - depth, Mathf.Min(110f, yard.xMax - 12f - tower.xMax), depth);
            litBefore = _litWindows.Count;
            Box(nave, naveH, ChurchStone, 9101, false, true);
            _litWindows.RemoveRange(litBefore, _litWindows.Count - litBefore);
            var naveTop = new Rect(nave.x - naveH * 0.45f, nave.y - naveH, nave.width, nave.height);
            ChurchRoof(naveTop, true);
            // One row of tall church windows along the nave (its front repainted without the usual two rows).
            FrontWall(naveTop.x, naveTop.yMax, naveTop.width, naveH, naveH * 0.45f, Color.Lerp(ChurchStone, Palette.Ink, 0.28f));
            {
                // Centred along the wall at their height, and slanting with it like the tower's door.
                const float lean = 0.45f; // the wall's lean: across per pixel down
                float nwy = naveTop.yMax + 6f, shift = lean * (nwy - naveTop.yMax);
                var (first, count) = SpreadWindows(0f, naveTop.width, 4f, 11f);
                for (int k = 0; k < count; k++)
                {
                    var pane = new Rect(naveTop.x + shift + first + k * 11f, nwy, 4f, 8f);
                    Sheared(pane, lean, 0f, Color.Lerp(RoofGlass, Color.Lerp(ChurchStone, Palette.Ink, 0.28f), 0.25f));
                    if ((k * 5 & 7) < 5) _litSheared.Add((pane, lean));
                }
            }
            var top = new Rect(tower.x - towerH * 0.45f, tower.y - towerH, tower.width, tower.height);
            var ink = Color.Lerp(ChurchStone, Palette.Ink, 0.55f);
            // The tower's front, plain (no rows of windows), with everything on one centre line that leans with
            // the wall: in the 3/4 view the front wall slopes right as it goes down, and so does the line.
            float side = towerH * 0.45f;
            FrontWall(top.x, top.yMax, top.width, towerH, side, Color.Lerp(ChurchStone, Palette.Ink, 0.28f));
            float Centre(float y) => top.x + side * (y - top.yMax) / towerH + top.width * 0.5f;
            var clock = new Rect(Centre(top.yMax + 9f) - 4.5f, top.yMax + 4.5f, 9f, 9f);
            Dot(new Rect(clock.x - 1f, clock.y - 1f, 11f, 11f), ink);
            Dot(clock, Palette.Cream);
            Line(new Rect(clock.center.x - 0.5f, clock.y + 1.5f, 1f, 3.5f), Palette.Ink);
            Line(new Rect(clock.center.x - 0.5f, clock.center.y - 0.5f, 3f, 1f), Palette.Ink);
            // A narrow arched window between the clock and the door.
            float wy = top.yMax + 17f;
            var slit = new Rect(Centre(wy) - 1.5f, wy, 3f, 7f);
            Dot(new Rect(slit.x, slit.y, 3f, 3f), Color.Lerp(RoofGlass, Palette.Ink, 0.3f));
            Sheared(new Rect(slit.x, slit.y + 1.5f, 3f, 5.5f), side / towerH, 0f, Color.Lerp(RoofGlass, Palette.Ink, 0.3f));
            // The door, slanting with the wall: its sides sheared the same way (its arched top on the line).
            float slope = side / towerH;
            var door = new Rect(Centre(ground - 11f) - 4f, ground - 11f, 8f, 11f);
            var wood = Color.Lerp(Palette.Wood, Palette.Ink, 0.25f);
            Dot(new Rect(door.x - 1f, door.y - 1f, door.width + 2f, door.width + 2f), ink);
            Sheared(new Rect(door.x - 1f, door.y + door.width * 0.5f, door.width + 2f, door.height - door.width * 0.5f), slope, 0f, ink);
            Dot(new Rect(door.x, door.y, door.width, door.width), wood);
            Sheared(new Rect(door.x, door.y + door.width * 0.5f, door.width, door.height - door.width * 0.5f), slope, 0f, wood);
            // A pyramid roof in slate, seen from above like the town's other roofs: lit on its far slope, in shade
            // on its near one, a cap at the point, and a gold cross standing up from it.
            Tile(top, ChurchSlate);
            Tri(new Rect(top.x + 1f, top.y + 1f, top.width - 2f, top.height * 0.5f - 1f), Color.Lerp(ChurchSlate, Palette.Cream, 0.3f), false);
            Tri(new Rect(top.x + 1f, top.center.y, top.width - 2f, top.height * 0.5f - 1f), Color.Lerp(ChurchSlate, Palette.Ink, 0.22f), true);
            Dot(new Rect(top.center.x - 2.5f, top.center.y - 2.5f, 5f, 5f), Color.Lerp(ChurchSlate, Palette.Ink, 0.45f));
            Line(new Rect(top.center.x - 0.75f, top.center.y - 11f, 1.5f, 11f), Palette.Butter);
            Line(new Rect(top.center.x - 3f, top.center.y - 8.5f, 6f, 1.5f), Palette.Butter);
            _oldTown = wasOld; _industrial = wasIndustrial;
        }

        /// <summary>A pitched slate roof over a church block's roof: the far slope in shade, a pale ridge along the
        /// middle (the long way), and a darker edge, inside the outline the block already drew.</summary>
        void ChurchRoof(Rect roof, bool wide)
        {
            Tile(roof, ChurchSlate);
            var shade = wide ? new Rect(roof.x, roof.center.y, roof.width, roof.height / 2f) : new Rect(roof.center.x, roof.y, roof.width / 2f, roof.height);
            Tile(shade, Color.Lerp(ChurchSlate, Palette.Ink, 0.2f));
            var ridge = wide ? new Rect(roof.x + 3f, roof.center.y - 1.5f, roof.width - 6f, 3f) : new Rect(roof.center.x - 1.5f, roof.y + 3f, 3f, roof.height - 6f);
            Line(ridge, Color.Lerp(ChurchSlate, Palette.Cream, 0.55f));
        }


        static readonly Color WallStone = new Color(0.66f, 0.64f, 0.62f), WallTop = new Color(0.86f, 0.84f, 0.8f),
            WallFace = new Color(0.46f, 0.44f, 0.45f), WallJoint = new Color(0.42f, 0.4f, 0.42f);

        /// <summary>A low drystone wall round the churchyard, in the map's 3/4 view: a pale coping on top, its
        /// front face showing below the near side, stone joints along it, and a gap for the gate on the right
        /// (from gateTop to gateBottom) between two square posts.</summary>
        void ChurchyardWall(Rect yard, float gateTop, float gateBottom)
        {
            const float t = 5f, face = 3f;
            var ink = Color.Lerp(WallFace, Palette.Ink, 0.6f);
            void Run(Rect r, bool across)
            {
                Line(new Rect(r.x - 0.75f, r.y - 0.75f, r.width + 1.5f, r.height + 1.5f), ink);
                Line(r, WallStone);
                Line(across ? new Rect(r.x, r.y, r.width, 1.25f) : new Rect(r.x, r.y, 1.25f, r.height), WallTop);
                if (across) for (float jx = r.x + 4f + (r.y % 3f); jx < r.xMax - 1f; jx += 6f) Line(new Rect(jx, r.y + 1.5f, 0.75f, r.height - 1.5f), WallJoint);
                else for (float jy = r.y + 5f; jy < r.yMax - 1f; jy += 6f) Line(new Rect(r.x + 1.5f, jy, r.width - 1.5f, 0.75f), WallJoint);
            }
            float x0 = yard.x - t, x1 = yard.xMax, y0 = yard.y - t, y1 = yard.yMax;
            // Its shadow on the ground, down and right like the buildings': under the near side and beside the east
            // side, so the wall stands out from the paving round it.
            var shadow = new Color(0.2f, 0.24f, 0.3f, 0.25f);
            Tile(new Rect(x0 + 2f, y1 + t + face, x1 + t - x0, 3f), shadow);
            Line(new Rect(x1 + t + 2.5f, y0 + 3f, 3f, gateTop - y0 - 3f), shadow);
            Line(new Rect(x1 + t + 2.5f, gateBottom + 2f, 3f, y1 + t + face - gateBottom - 2f), shadow);
            // The east side's outer face, seen in the 3/4 view (a darker band down its right, like a building's side).
            foreach (var (a, b) in new[] { (y0, gateTop), (gateBottom, y1 + t) })
            {
                RightWall(x1 + t + 0.75f, a - 0.75f, 2.5f, b - a + 1.5f, face, ink);
                RightWall(x1 + t, a, 2f, b - a, face, WallFace);
            }
            Run(new Rect(x0, y0, x1 + t - x0, t), true);                 // the far side
            Run(new Rect(x0, y0 + t, t, y1 - y0 - t), false);             // the left
            Run(new Rect(x1, y0 + t, t, gateTop - y0 - t), false);        // the right, above the gate
            Run(new Rect(x1, gateBottom, t, y1 - gateBottom), false);     // and below it
            Run(new Rect(x0, y1, x1 + t - x0, t), true);                  // the near side
            Line(new Rect(x0 - 0.75f, y1 + t, x1 + t - x0 + 1.5f, face + 0.75f), ink);
            Line(new Rect(x0, y1 + t, x1 + t - x0, face), WallFace);      // its face, seen over the top
            // The gate posts: square, a little taller, with pale caps.
            foreach (float py in new[] { gateTop - 4f, gateBottom - 1f })
            {
                Line(new Rect(x1 - 2.25f, py - 0.75f, t + 4.5f, 6.5f), ink);
                Line(new Rect(x1 - 1.5f, py, t + 3f, 5f), WallStone);
                Line(new Rect(x1 - 1.5f, py, t + 3f, 1.75f), WallTop);
                Line(new Rect(x1 + t + 1.5f, py + 1f, 2f, 5f), WallFace); // its side
            }
        }

        float _roadGap; // grass and kerb between a district's edge and the road beside it, in pixels

        /// <summary>
        /// Pack one paved area with buildings. Wide areas are first split by a footpath running right through
        /// (so the middle buildings can be reached), and the rows have footpaths between them that run out to
        /// the pavement by the road: every building has a walkway to its door.
        /// </summary>
        void DistrictArea(Rect area, int seed, Color[] palette, bool residential, int roadSide)
        {
            // A wide block is split in two by a lane running through from the road above to the road below.
            if (TownLanes.Split(_block, area.width, seed, out float split))
            {
                DistrictArea(new Rect(area.x, area.y, split - LaneWidth / 2f, area.height), seed * 3 + 1, palette, residential, roadSide);
                DistrictArea(new Rect(area.x + split + LaneWidth / 2f, area.y, area.width - split - LaneWidth / 2f, area.height), seed * 3 + 2, palette, residential, roadSide);
                return;
            }
            const float pad = TownLanes.BlockPad, gap = 6f;
            float minW = residential ? 38f : 46f;
            // The rows first, with the lanes across between them (drawn with the ground: see DrawLanes).
            var rows = new List<(float y, float h)>();
            TownLanes.Rows(area, _block, rows, new List<float>());
            for (int row = 0; row < rows.Count; row++)
            {
                float y = rows[row].y, rowH = rows[row].h;
                bool lastRow = row == rows.Count - 1;
                float x = area.x + pad;
                int col = 0;
                while (area.xMax - pad - x >= minW * 0.8f)
                {
                    int k = row * 37 + col;
                    float w = (residential ? 44f : 56f) + (residential ? 22f : 70f) * Rand(seed, 2000 + k);
                    if (area.xMax - pad - (x + w + gap) < minW) w = area.xMax - pad - x; // last one takes the rest
                    var cell = new Rect(x, y, w, rowH);
                    if (KeptClear(cell))
                    {
                        x += w + gap;
                        col++;
                        continue; // kept clear
                    }
                    _crowdBlocked.Add(cell); // somewhere nobody stands about on the map (in pass 2)
                    float pick = Rand(seed, 3000 + k);
                    var colour = Color.Lerp(palette[(int)(Rand(seed, 4000 + k) * palette.Length) % palette.Length], Palette.Cream, 0.35f + 0.15f * Rand(seed, 5000 + k));
                    if (residential)
                    {
                        // A house at the front of its plot, a little garden behind.
                        float houseH = rowH * 0.62f;
                        bool front = row % 2 == 0;
                        Tile(new Rect(cell.x, front ? cell.y + houseH : cell.y, cell.width, rowH - houseH), MapGarden);
                        if (Rand(seed, 6000 + k) > 0.5f)
                            MapTree(new Vector2(cell.center.x, front ? cell.yMax - 2f : cell.y + 11f), 14f, seed * 1000 + k);
                        Building(new Rect(cell.x + 2, front ? cell.y : cell.yMax - houseH, cell.width - 4, houseH), colour, seed * 1000 + k, false);
                    }
                    else if (roadSide != 0 && (row == 0 || lastRow) && CarParkAt(cell))
                    {
                        // (On the first row the road's above it, or on the last one, below.)
                        bool roadAbove = roadSide == 1 && row == 0;
                        float left = rowH - CarPark(cell, area, roadAbove, seed * 1000 + k) - gap;
                        var behind = new Rect(cell.x, roadAbove ? cell.yMax - left : cell.y, cell.width, left);
                        if (left >= 44f) ShapedBuilding(behind, colour, seed * 1000 + k, true);
                        else if (left >= 10f)
                        {
                            Tile(behind, MapGarden);
                            for (float tx = behind.x + 12f; tx < behind.xMax - 8f; tx += 22f)
                                MapTree(new Vector2(tx, behind.yMax - 3f), Mathf.Min(20f, left + 6f), (int)tx + seed);
                        }
                    }
                    else if (row == 1 && !_oldTown && !_industrial && TallAt(cell, out int tallKind))
                        TallBuilding(cell, tallKind, seed * 1000 + k);
                    else if (pick < 0.04f && w > 50f && w < 90f && rowH > 40f)
                    {
                        // A small plaza: a border of darker stone, a tree in a round planter and benches either side.
                        Tile(cell, Color.Lerp(MapPavement, Palette.Ink, 0.12f));
                        PaveArea(new Rect(cell.x + 1f, cell.y + 1f, cell.width - 2f, cell.height - 2f), Paving.Plaza);
                        var mid = cell.center;
                        Dot(new Rect(mid.x - 12, mid.y - 12, 24, 24), Color.Lerp(MapPavement, Palette.Ink, 0.25f));
                        Dot(new Rect(mid.x - 10, mid.y - 10, 20, 20), new Color(0.55f, 0.45f, 0.35f));
                        MapTree(new Vector2(mid.x, mid.y + 4f), 24f, seed * 1000 + k);
                        foreach (float bx in new[] { cell.x + 5f, cell.xMax - 9f })
                        {
                            Line(new Rect(bx, mid.y - 7, 4, 14), new Color(0.6f, 0.44f, 0.3f));
                            Line(new Rect(bx + 4, mid.y - 7, 1, 14), new Color(0.36f, 0.26f, 0.2f));
                        }
                    }
                    else
                    {
                        // In the Old Quarter, the odd newer building, mostly along the edges that meet the newer town.
                        bool wasOld = _oldTown;
                        if (_oldTown && Rand(seed, 8500 + k) < ModernChance(cell)) _oldTown = false;
                        bool flatRoof = Mathf.Min(w, rowH) > 42f && Rand(seed, 8000 + k) > 0.35f;
                        if (_industrial) IndustrialPlot(cell, seed * 1000 + k);
                        else if (_oldTown) Building(cell, colour, seed * 1000 + k, flatRoof);
                        else ShapedBuilding(cell, colour, seed * 1000 + k, flatRoof);
                        _oldTown = wasOld;
                    }
                    x += w + gap;
                    col++;
                }
            }
        }

        /// <summary>
        /// The town centre's two tall buildings (town fractions of a point inside each one's plot): a glass office
        /// tower and a slim stepped tower, each in the second row of its block so its height rises over the row
        /// behind it, not over a road, lane or pin.
        /// </summary>
        static readonly Vector2[] TallSpots = { new Vector2(0.065f, -0.031f) };
        static readonly int[] TallKinds = { 1 }; // (the glass tower, kind 0, is The Sky Tower's own building: see DrawPlaceBuilding)

        bool TallAt(Rect cell, out int kind)
        {
            for (kind = 0; kind < TallSpots.Length; kind++)
            {
                var p = new Vector2(_town.x + TallSpots[kind].x * _town.width, _town.y + RY(TallSpots[kind].y) * _town.height);
                if (cell.Contains(p) && cell.width >= 60f && cell.height >= 50f) { kind = TallKinds[kind]; return true; }
            }
            return false;
        }

        /// <summary>
        /// A tall building, two to three times its neighbours' height, in the same lean, outline and shading:
        /// kind 0 a blue-glass office tower (eight rows of windows, a plant room on its roof) on its own plot;
        /// kind 1 a slim tower with a set-back crown storey, on a low podium with a door.
        /// </summary>
        void TallBuilding(Rect cell, int kind, int seed)
        {
            const float tall = 64f;
            if (kind == 0)
            {
                float side = tall * 0.45f;
                var foot = new Rect(cell.x + side + 4f, cell.y + cell.height * 0.3f, Mathf.Min(cell.width - side - 8f, 70f), cell.height * 0.7f - 2f);
                var glass = new Color(0.56f, 0.72f, 0.84f);
                Box(foot, tall, glass, seed, true);
            }
            else
            {
                var podium = new Rect(cell.x + 8f, cell.y + cell.height * 0.45f, cell.width - 12f, cell.height * 0.55f - 2f);
                var stone = Color.Lerp(Palette.Butter, Palette.Cream, 0.45f);
                Box(podium, 12f, stone, seed, true, true);
                var door = new Rect(podium.x + podium.width * 0.5f - 3.5f, podium.yMax - 9f, 7f, 9f);
                Line(new Rect(door.x - 1f, door.y - 1f, door.width + 2f, door.height + 1f), Color.Lerp(stone, Palette.Ink, 0.55f));
                Line(door, Color.Lerp(Palette.Wood, Palette.Ink, 0.25f));
                // A slim tower on the podium's roof (raised 12 and shifted left 5.4 with it), set back from its
                // front and sides, with a smaller crown storey set back again on top.
                float tw = Mathf.Min(podium.width * 0.45f, 46f), td = podium.height * 0.6f;
                var on = new Rect(podium.x - 5.4f + (podium.width - tw) * 0.5f, podium.y - 12f + (podium.height - td) * 0.5f, tw, td);
                var shaft = Color.Lerp(Palette.Coral, Palette.Cream, 0.4f);
                Box(on, tall - 12f, shaft, seed + 1, true, true);
                float th = tall - 12f, m = 5f;
                var crown = new Rect(on.x - th * 0.45f + m, on.y - th + m, on.width - 2f * m, on.height - 2f * m);
                if (crown.width > 10f && crown.height > 8f) Box(crown, 8f, Color.Lerp(shaft, Palette.Cream, 0.25f), seed + 2, true);
            }
        }

        const float LaneWidth = TownLanes.LaneWidth;

        /// <summary>The lanes people walk along between the buildings (see TownLanes), each LaneWidth wide: every edge first and
        /// then every surface, so they run into each other where they meet.</summary>
        /// <param name="toKerb">Stop the ways in to places at the kerb (the roads are already drawn), not in the middle of the road.</param>
        void DrawLanes(Rect town, List<(Vector2 a, Vector2 b)> lanes, bool toKerb)
        {
            var rects = lanes.ConvertAll(l => (r: LaneRect(town, l.a, l.b, out bool across), across));
            rects.AddRange(PlaceWays(town, toKerb));
            foreach (var (r, _) in rects) Line(r, LaneEdge);
            foreach (var (r, across) in rects) DrawLane(r, across);
        }

        /// <summary>The ways in to places that aren't on a lane or right by a road: straight from the front door, the market square, the park's
        /// north gate or the mouth of the alley to the road, as lanes like the others.</summary>
        List<(Rect r, bool across)> PlaceWays(Rect town, bool toKerb)
        {
            var ways = new List<(Rect, bool)>();
            void Way(Vector2 from, Vector2 to)
            {
                Vector2 a = Sub(town, from.x, from.y, 0f, 0f).position, b = Sub(town, to.x, to.y, 0f, 0f).position;
                if ((a - b).magnitude < 2f) return; // it's on the road
                bool across = Mathf.Abs(a.x - b.x) > Mathf.Abs(a.y - b.y);
                const float kerb = 2.5f;
                var end = b;
                if (toKerb)
                {
                    foreach (var road in _drawnRoads)
                    {
                        if (!road.Contains(end)) continue;
                        if (across) b.x = a.x < b.x ? Mathf.Max(a.x, road.xMin - kerb) : Mathf.Min(a.x, road.xMax + kerb);
                        else b.y = a.y < b.y ? Mathf.Max(a.y, road.yMin - kerb) : Mathf.Min(a.y, road.yMax + kerb);
                    }
                    foreach (var prom in Promenades(town))
                        if (!across && prom.Contains(end)) b.y = a.y < b.y ? Mathf.Max(a.y, prom.yMin) : Mathf.Min(a.y, prom.yMax);
                }
                float half = LaneWidth / 2f;
                ways.Add((across ? new Rect(Mathf.Min(a.x, b.x), a.y - half, Mathf.Abs(a.x - b.x), LaneWidth)
                    : new Rect(a.x - half, Mathf.Min(a.y, b.y), LaneWidth, Mathf.Abs(a.y - b.y)), across));
            }
            Way(TownMap.ParkGate, TownMap.ParkGateRoad);
            foreach (int place in TownMap.Places())
            {
                if (place == BandstandIndex || TownLanes.DoorLane(place, out _)) continue; // (its paths curve; the door's on a lane)
                Vector2 from = TownMap.PathStart(place), to = TownMap.PathJoin(place);
                if (place == 0) from.y = TownLanes.Market.yMax;
                if (TownMap.PathCorner(place, out var corner)) { Way(from, corner); from = corner; }
                Way(from, to);
            }
            return ways;
        }

        /// <summary>The ground a lane from a to b (town fractions) covers.</summary>
        Rect LaneRect(Rect town, Vector2 a, Vector2 b, out bool across)
        {
            var r = Sub(town, a.x, a.y, b.x - a.x, b.y - a.y);
            across = r.width > r.height;
            return across ? new Rect(r.x, r.y - LaneWidth / 2f, r.width, LaneWidth) : new Rect(r.x - LaneWidth / 2f, r.y, LaneWidth, r.height);
        }

        static Color LaneEdge => Color.Lerp(MapPavement, Palette.Ink, 0.14f);

        /// <summary>A paved lane through a block, a little lighter than the block's paving, with an edge either side.</summary>
        void DrawLane(Rect lane, bool across)
        {
            var edge = LaneEdge;
            var fill = Color.Lerp(MapPavement, Palette.Cream, 0.55f);
            var inner = across ? new Rect(lane.x, lane.y + 2f, lane.width, lane.height - 4f) : new Rect(lane.x + 2f, lane.y, lane.width - 4f, lane.height);
            Line(inner, fill);
            // Joints across it every so often.
            if (across) for (float jx = lane.x + 12f; jx < lane.xMax - 2f; jx += 14f) Line(new Rect(jx, inner.y, 1f, inner.height), Color.Lerp(fill, edge, 0.35f));
            else for (float jy = lane.y + 12f; jy < lane.yMax - 2f; jy += 14f) Line(new Rect(inner.x, jy, inner.width, 1f), Color.Lerp(fill, edge, 0.35f));
        }

        const float CarBay = 14f, CarBayDepth = 22f, CarAisle = 12f, CarAisleWide = 20f;

        /// <summary>The town's car parks: a point (town fractions) inside the plot each one takes, all in a row along a road.</summary>
        static readonly Vector2[] CarParkSpots =
        {
            new Vector2(-0.365f, 0.321f),   // Old Quarter, by the supermarket
            new Vector2(0.065f, 0.346f),    // town centre, west of the market
            new Vector2(0.71f, 0.34f),      // along from the Town Hall
            new Vector2(0.911f, 0.349f),
            new Vector2(1.176f, -0.103f),   // University
            new Vector2(1.366f, 0.327f),
            new Vector2(-0.157f, 0.509f),   // for Neon Row
            new Vector2(0.332f, 0.5f),      // above the park
            new Vector2(0.653f, 0.684f),    // for Riverside
            new Vector2(0.948f, 0.648f),    // by the harbour
            new Vector2(-0.357f, 1.138f),   // Southbank
            new Vector2(0.708f, 1.138f),
        };

        bool CarParkAt(Rect cell)
        {
            foreach (var spot in CarParkSpots)
                if (cell.Contains(new Vector2(_town.x + spot.x * _town.width, _town.y + RY(spot.y) * _town.height))) return true;
            return false;
        }

        /// <summary>
        /// A car park on the road side of its plot, with a driveway out to the road and a blue P sign beside it. In a
        /// deep enough plot there are two rows of bays facing a middle aisle, the driveway coming through the bay
        /// nearest the middle on the road side; otherwise one row at the back, with the aisle in front. Every bay is
        /// the same size, and over half have something parked in them. Returns how much of the plot's depth it takes.
        /// </summary>
        float CarPark(Rect cell, Rect area, bool roadAbove, int seed)
        {
            bool twoRows = cell.height >= 2f * CarBayDepth + CarAisle;
            float baysDeep = twoRows ? 2f * CarBayDepth : CarBayDepth;
            float depth = Mathf.Min(cell.height, baysDeep + CarAisleWide);
            if (cell.height - depth < 16f) depth = cell.height; // not worth leaving: a wider aisle
            int bays = Mathf.FloorToInt((cell.width - 4f) / CarBay), entrance = bays / 2;
            var lot = new Rect(cell.x, roadAbove ? cell.y : cell.yMax - depth, cell.width, depth);
            float left = lot.center.x - bays * CarBay / 2f, driveX = left + entrance * CarBay;
            // Driveway: from the lot, across the pavement and verge, onto the road.
            var drive = roadAbove
                ? Rect.MinMaxRect(driveX, area.y - _roadGap - 2f, driveX + CarBay, lot.y + 1f)
                : Rect.MinMaxRect(driveX, lot.yMax - 1f, driveX + CarBay, area.yMax + _roadGap + 2f);
            Tile(new Rect(lot.x - 1.5f, lot.y - 1.5f, lot.width + 3f, lot.height + 3f), Color.Lerp(MapPavement, Palette.Ink, 0.25f)); // its kerb
            Line(drive, MapCarPark);
            Tile(lot, MapCarPark);
            for (int side = 0; side < 2; side++)
            {
                bool roadSideRow = (side == 0) == roadAbove;
                if (roadSideRow && !twoRows) continue;
                float by = side == 0 ? lot.y : lot.yMax - CarBayDepth;
                // White lines between the bays (none across the driveway opening).
                for (int i = 0; i <= bays; i++)
                    if (!(roadSideRow && (i == entrance || i == entrance + 1)))
                        Line(new Rect(left + i * CarBay - 0.75f, side == 0 ? by + 2f : by + 1f, 1.5f, CarBayDepth - 3f), Palette.Cream);
                // What's parked, most of it nose out towards the aisle.
                for (int i = 0; i < bays; i++)
                {
                    int k = side * 50 + i;
                    if (roadSideRow && i == entrance || Rand(seed, 100 + k) > 0.6f) continue;
                    var kind = Parked[(int)(Rand(seed, 200 + k) * Parked.Length) % Parked.Length];
                    DrawParkedCar(new Vector2(left + (i + 0.5f) * CarBay, by + CarBayDepth / 2f), kind,
                        CarArt.Paint(kind, (int)(Rand(seed, 300 + k) * 1000f)), (side == 0) == (Rand(seed, 400 + k) < 0.75f));
                }
            }
            ParkingSign(new Vector2(driveX + CarBay + 7f, roadAbove ? lot.y - 1f : lot.yMax + 15f));
            return depth;
        }

        static readonly CarKind[] Parked =
        {
            CarKind.Saloon, CarKind.Hatchback, CarKind.Estate, CarKind.Hatchback, CarKind.Saloon, CarKind.Sports,
            CarKind.Convertible, CarKind.Pickup, CarKind.Van, CarKind.Estate, CarKind.Taxi,
        };

        /// <summary>A blue sign with a white P, on a short post standing at `foot`.</summary>
        void ParkingSign(Vector2 foot)
        {
            Line(new Rect(foot.x - 0.75f, foot.y - 5f, 1.5f, 5f), Palette.Ink);
            var sign = new Rect(foot.x - 5f, foot.y - 14f, 10f, 10f);
            Tile(new Rect(sign.x - 1f, sign.y - 1f, sign.width + 2f, sign.height + 2f), Palette.Cream);
            Tile(sign, new Color(0.18f, 0.4f, 0.78f));
            Line(new Rect(sign.x + 3f, sign.y + 2f, 1.5f, 6.5f), Color.white);
            Line(new Rect(sign.x + 3f, sign.y + 2f, 4f, 1.25f), Color.white);
            Line(new Rect(sign.x + 3f, sign.y + 4.75f, 4f, 1.25f), Color.white);
            Line(new Rect(sign.x + 6f, sign.y + 2.5f, 1.5f, 3f), Color.white);
        }

        /// <summary>A parked vehicle from above, in its colour; `noseDown` turns it to face down the map.</summary>
        static void DrawParkedCar(Vector2 centre, CarKind kind, Color colour, bool noseDown)
        {
            var size = CarArt.Size(kind);
            var r = new Rect(centre.x - size.x / 2f, centre.y - size.y / 2f, size.x, size.y);
            var uv = noseDown ? new Rect(0f, 1f, 1f, -1f) : WholePicture;
            DrawMapPicture(new Rect(r.x + 1f, r.y + 1.5f, r.width, r.height), CarArt.Get(kind), uv, new Color(0f, 0f, 0f, 0.18f));
            DrawMapPicture(r, CarArt.Get(kind), uv, colour);
        }

        /// <summary>District names, on a pale plate so they read over buildings and roads.</summary>
        void DrawDistrictLabels(Rect town)
        {
            PlateLabel(town, new Vector2(0.6f, -0.28f), "Suburbs");
            PlateLabel(town, new Vector2(0.2f, -0.08f), "Town Centre");
            PlateLabel(town, new Vector2(-0.11f, -0.08f), "Old Quarter");
            PlateLabel(town, new Vector2(1.16f, -0.08f), "University"); // clear of the Sorting Office pin
            PlateLabel(town, new Vector2(-0.33f, 0.44f), "Woods");
            PlateLabel(town, new Vector2(1.2f, 0.46f), "Harbour");
            PlateLabel(town, new Vector2(1.0f, 1.07f), "Southbank");
        }

        void PlateLabel(Rect town, Vector2 at, string text)
        {
            var size = _mapLabel.CalcSize(new GUIContent($"<b>{text}</b>"));
            var c = new Vector2(town.x + at.x * town.width, town.y + RY(at.y) * town.height);
            Tile(new Rect(c.x - size.x / 2f - 8, c.y - 13, size.x + 16, 26), new Color(0.98f, 0.96f, 0.92f, 0.85f));
            MapLabel(town, at, text);
        }

        // ---------- Buildings on the map ----------

        GUIStyle _tile; // like _box, with small corners: buildings

        void Tile(Rect rect, Color color)
        {
            if (rect.width <= 0f || rect.height <= 0f) return;
            if (_painting != null) { _painting.Rounded(rect, color, _tile.border.left); return; }
            if (NothingToDraw) return;
            var old = GUI.backgroundColor;
            GUI.backgroundColor = color;
            GUI.Box(rect, GUIContent.none, _tile);
            GUI.backgroundColor = old;
        }

        /// <summary>A repeatable 0..1 "random" number for a building's details, so they don't change frame to frame.</summary>
        static float Rand(int seed, int k) => TownLanes.Rand(seed, k);

        static readonly Color RoofSolar = new Color(0.27f, 0.35f, 0.55f);
        static readonly Color RoofGlass = new Color(0.74f, 0.88f, 0.95f);
        static readonly Color RoofKit = new Color(0.82f, 0.84f, 0.87f);

        /// <summary>
        /// A block of buildings seen from above, split along its length into `parts` buildings of slightly
        /// different widths and shades. Big ones get flat roofs (with rooftop kit) when `flat` allows.
        /// </summary>
        void Block(Rect r, Color colour, int seed, int parts, bool flat)
        {
            bool wide = r.width >= r.height;
            float gap = 3f, total = (wide ? r.width : r.height) - gap * (parts - 1);
            var weights = new float[parts];
            float sum = 0f;
            for (int i = 0; i < parts; i++) sum += weights[i] = 0.7f + 0.6f * Rand(seed, 50 + i);
            float at = wide ? r.x : r.y;
            for (int i = 0; i < parts; i++)
            {
                float len = total * weights[i] / sum;
                var part = wide ? new Rect(at, r.y, len, r.height) : new Rect(r.x, at, r.width, len);
                at += len + gap;
                var c = Color.Lerp(colour, i % 2 == 0 ? Palette.Cream : Palette.Ink, 0.08f + 0.1f * Rand(seed, 60 + i));
                bool isFlat = flat && Mathf.Min(part.width, part.height) > 42f && Rand(seed, 70 + i) > 0.35f;
                Building(part, c, seed * 7 + i, isFlat);
            }
        }

        /// <summary>
        /// One building in a three-quarter (isometric-style) view, kept inside its plot: the roof sits at the top
        /// left of the plot, raised by the building's height, with its front wall below it and its right-hand
        /// wall to the side (each a little darker, the front with rows of windows), and a shadow on the ground.
        /// The roof is either pitched (two shades either side of the ridge, a chimney, maybe solar panels or a
        /// skylight) or flat (a parapet round a darker roof with air-con units, skylights, a water tank or a
        /// little roof garden). Flat-roofed buildings stand taller.
        /// </summary>
        void Building(Rect plot, Color c, int seed, bool flat, float fixedHeight = -1f, bool plainRoof = false)
        {
            if (_oldTown) { OldBuilding(plot, seed); return; }
            var ink = Color.Lerp(c, Palette.Ink, 0.55f);
            float height = fixedHeight >= 0f ? fixedHeight : Mathf.Min(flat ? 14f + 16f * Rand(seed, 90) : 9f + 7f * Rand(seed, 90), plot.height * 0.45f);
            float side = height * 0.45f; // how far the right-hand wall shows
            var roof = new Rect(plot.x, plot.y, plot.width - side, plot.height - height);
            if (roof.width < 8f || roof.height < 8f) { Tile(plot, c); return; }
            var front = Color.Lerp(c, Palette.Ink, 0.28f);
            var right = Color.Lerp(c, Palette.Ink, 0.42f);
            // Shadow on the ground, down and to the right.
            Tile(new Rect(plot.x + side + 3, plot.y + height + 4, roof.width, roof.height), new Color(0.24f, 0.26f, 0.34f, 0.16f));
            // The walls, outlined: each is a slanted band (a rectangle with a wedge at each end).
            float rw = roof.width, rh = roof.height;
            Walls(roof.x, roof.y, rw, rh, height, side, front, right, ink);
            // Windows along the front wall.
            if (height >= 10f && roof.width > 20f)
            {
                var glass = Color.Lerp(RoofGlass, front, 0.25f);
                int floors = Mathf.Clamp(Mathf.FloorToInt(height / 9f), 1, 8); // (only the tall towers get more than 3)
                for (int f = 0; f < floors; f++)
                {
                    float fy = roof.yMax + height * (f + 0.35f) / (floors + 0.2f);
                    float shift = side * (fy - roof.yMax) / height;
                    var (first, count) = SpreadWindows(Mathf.Min(6f, roof.width * 0.3f), roof.width, 5f, 9f);
                    for (int k = 0; k < count; k++)
                    {
                        var pane = new Rect(plot.x + shift + first + k * 9f, fy, 5f, Mathf.Min(4f, height / floors - 3f));
                        Line(pane, glass);
                        // At night most windows are lit: drawn again over the dark (see DrawMapNight).
                        if (((seed * 7 + f * 13 + k * 5) & 7) < 5) _litWindows.Add(pane);
                    }
                }
            }
            // The roof.
            Tile(new Rect(roof.x - 2, roof.y - 2, roof.width + 4, roof.height + 4), ink);
            Tile(roof, c);
            if (plainRoof)
            {
                // A roof terrace (something stands on it): just a lighter parapet round its edge, nothing to cover.
                Line(new Rect(roof.x + 2f, roof.y + 2f, roof.width - 4f, 1.5f), Color.Lerp(c, Palette.Cream, 0.4f));
                Line(new Rect(roof.x + 2f, roof.y + 2f, 1.5f, roof.height - 4f), Color.Lerp(c, Palette.Cream, 0.4f));
                Line(new Rect(roof.x + 2f, roof.yMax - 3.5f, roof.width - 4f, 1.5f), Color.Lerp(c, ink, 0.25f));
                Line(new Rect(roof.xMax - 3.5f, roof.y + 2f, 1.5f, roof.height - 4f), Color.Lerp(c, ink, 0.25f));
            }
            else if (_industrial) IndustrialRoof(roof, c, ink, seed);
            else if (flat) FlatRoof(roof, c, ink, seed); else PitchedRoof(roof, c, ink, seed);
        }

        bool _industrial; // set while drawing Southbank's industrial area

        static readonly Color[] IndustrialColours =
        {
            new Color(0.64f, 0.68f, 0.74f), new Color(0.74f, 0.54f, 0.44f), new Color(0.62f, 0.7f, 0.64f), new Color(0.82f, 0.76f, 0.64f), new Color(0.7f, 0.72f, 0.76f),
        };
        static readonly Color[] ContainerColours =
        {
            new Color(0.8f, 0.36f, 0.3f), new Color(0.3f, 0.5f, 0.72f), new Color(0.36f, 0.6f, 0.44f), new Color(0.9f, 0.62f, 0.3f), new Color(0.6f, 0.62f, 0.66f),
        };

        /// <summary>A factory roof: corrugated sheeting, or a sawtooth of north-light glazing; the odd vent.</summary>
        void IndustrialRoof(Rect r, Color c, Color ink, int seed)
        {
            bool wide = r.width >= r.height;
            if (Rand(seed, 40) < 0.5f)
            {
                // Sawtooth: bands across the length, each lit then shaded, with a strip of glass.
                float band = 12f;
                for (float t = 0f; t + 4f < (wide ? r.width : r.height); t += band)
                {
                    float len = Mathf.Min(band, (wide ? r.width : r.height) - t);
                    var lit = wide ? new Rect(r.x + t, r.y + 2, len * 0.6f, r.height - 4) : new Rect(r.x + 2, r.y + t, r.width - 4, len * 0.6f);
                    var dark = wide ? new Rect(r.x + t + len * 0.6f, r.y + 2, len * 0.4f - 1f, r.height - 4) : new Rect(r.x + 2, r.y + t + len * 0.6f, r.width - 4, len * 0.4f - 1f);
                    Line(lit, Color.Lerp(c, Palette.Cream, 0.2f));
                    Line(dark, Color.Lerp(c, ink, 0.3f));
                    Line(wide ? new Rect(dark.x, dark.y, 2f, dark.height) : new Rect(dark.x, dark.y, dark.width, 2f), Color.Lerp(RoofGlass, ink, 0.2f));
                }
            }
            else
            {
                // Corrugated sheeting: fine ribs across the roof.
                for (float t = 3f; t < (wide ? r.height : r.width) - 2f; t += 3f)
                    Line(wide ? new Rect(r.x + 2, r.y + t, r.width - 4, 1f) : new Rect(r.x + t, r.y + 2, 1f, r.height - 4), Color.Lerp(c, ink, 0.18f));
                // Roof vents.
                int vents = Mathf.Clamp(Mathf.FloorToInt((wide ? r.width : r.height) / 30f), 1, 4);
                for (int i = 0; i < vents; i++)
                {
                    float t = (i + 0.5f) / vents;
                    var v = wide ? new Rect(r.x + r.width * t - 4f, r.center.y - 4f, 8f, 8f) : new Rect(r.center.x - 4f, r.y + r.height * t - 4f, 8f, 8f);
                    Dot(new Rect(v.x + 1, v.y + 2, v.width, v.height), new Color(0f, 0f, 0f, 0.15f));
                    Dot(v, RoofKit);
                    Dot(new Rect(v.x + 2, v.y + 2, 4f, 4f), Color.Lerp(RoofKit, Palette.Ink, 0.4f));
                }
            }
        }

        /// <summary>Southbank's industry, one plot at a time: a warehouse, a yard of shipping containers,
        /// a row of storage tanks, or a works with a tall chimney.</summary>
        void IndustrialPlot(Rect plot, int seed)
        {
            float pick = Rand(seed, 41);
            var c = IndustrialColours[(int)(Rand(seed, 42) * IndustrialColours.Length) % IndustrialColours.Length];
            if (pick < 0.5f || plot.width < 40f || plot.height < 34f)
            {
                Building(plot, c, seed, true, Mathf.Min(12f + 8f * Rand(seed, 43), plot.height * 0.4f));
            }
            else if (pick < 0.72f)
            {
                // Container yard: concrete, with stacks of containers in rows.
                Tile(plot, new Color(0.8f, 0.8f, 0.78f));
                float cw = 18f, ch = 8f;
                int k = 0;
                for (float y = plot.y + 4f; y + ch + 4f < plot.yMax; y += ch + 7f)
                    for (float x = plot.x + 4f; x + cw < plot.xMax - 3f; x += cw + 3f, k++)
                    {
                        if (Rand(seed, 200 + k) < 0.2f) continue;
                        var col = ContainerColours[(int)(Rand(seed, 300 + k) * ContainerColours.Length) % ContainerColours.Length];
                        bool stacked = Rand(seed, 400 + k) < 0.4f;
                        float lift = stacked ? 4f : 0f;
                        Line(new Rect(x + 2f, y + 2f, cw, ch), new Color(0f, 0f, 0f, 0.15f));
                        Line(new Rect(x, y + ch - 3f - lift, cw, 3f + lift), Color.Lerp(col, Palette.Ink, 0.35f)); // side
                        Line(new Rect(x, y - lift, cw, ch - 3f), col);                                              // top
                        for (float rx = x + 3f; rx < x + cw - 1f; rx += 3f)
                            Line(new Rect(rx, y - lift, 1f, ch - 3f), Color.Lerp(col, Palette.Ink, 0.15f));
                    }
            }
            else if (pick < 0.88f)
            {
                // Storage tanks in a row.
                float d = Mathf.Min(plot.height * 0.55f, 30f);
                int n = Mathf.Max(1, Mathf.FloorToInt((plot.width - 6f) / (d + 5f)));
                float h = Mathf.Min(16f, plot.height - d - 4f);
                for (int i = 0; i < n; i++)
                    RoundTower(new Rect(plot.x + 4f + i * (d + 5f), plot.yMax - d * 0.75f - 4f, d, d * 0.75f), h, new Color(0.82f, 0.84f, 0.86f));
            }
            else
            {
                // A works with a tall brick chimney.
                var ground = new Rect(plot.x, plot.y, plot.width - 14f, plot.height);
                Building(ground, c, seed, true, Mathf.Min(12f, plot.height * 0.35f));
                float stackH = Mathf.Min(34f, plot.height - 12f);
                RoundTower(new Rect(plot.xMax - 12f, plot.yMax - 10f, 10f, 7f), stackH, new Color(0.72f, 0.4f, 0.33f));
            }
        }

        /// <summary>A box of the given footprint (as it sits on the ground) and height, drawn as a Building.</summary>
        void Box(Rect footprint, float height, Color c, int seed, bool flat, bool plainRoof = false)
        {
            float side = height * 0.45f;
            Building(new Rect(footprint.x - side, footprint.y - height, footprint.width + side, footprint.height + height), c, seed, flat, height, plainRoof);
        }

        /// <summary>
        /// A newer building with a more interesting shape than a plain box, chosen per building: an L, a U round
        /// a little courtyard, a block with a taller tower stepped up from it, or a round tower beside a lower
        /// wing. Everything stays inside its plot, and parts are drawn back to front so nearer ones overlap.
        /// </summary>
        void ShapedBuilding(Rect plot, Color c, int seed, bool flat)
        {
            float pick = Rand(seed, 8600);
            float tall = flat ? 14f + 16f * Rand(seed, 90) : 9f + 7f * Rand(seed, 90);
            float H = Mathf.Min(tall, plot.height * 0.4f), side = H * 0.45f;
            // The ground footprint the plot allows for a box of height H.
            var ground = new Rect(plot.x + side, plot.y + H, plot.width - side, plot.height - H);
            var c2 = Color.Lerp(c, Palette.Cream, 0.18f);
            if (pick < 0.45f || ground.width < 40f || ground.height < 26f)
            {
                Building(plot, c, seed, flat);
                return;
            }
            if (pick < 0.62f)
            {
                // L: a long block across the back, and a wing coming forward on one side.
                bool left = Rand(seed, 8601) < 0.5f;
                var back = new Rect(ground.x, ground.y, ground.width, ground.height * 0.5f);
                float wingW = ground.width * (0.38f + 0.12f * Rand(seed, 8602));
                var wing = new Rect(left ? ground.x : ground.xMax - wingW, ground.y + ground.height * 0.5f, wingW, ground.height * 0.5f);
                Box(back, H, c, seed, flat);
                Box(wing, H * 0.8f, c2, seed + 1, flat);
            }
            else if (pick < 0.76f)
            {
                // Stepped: a full-height lower block (windows and a door), its flat roof a terrace with a parapet,
                // and an upper storey set back an even margin inside that roof. Both flat-roofed, same lean; only
                // the upper roof gets the skylights and plant, so nothing sits half under the upper storey.
                float baseH = Mathf.Max(12f, H * 0.7f);
                var baseRoof = new Rect(ground.x - baseH * 0.45f, ground.y - baseH, ground.width, ground.height);
                float m = Mathf.Clamp(Mathf.Min(ground.width, ground.height) * 0.16f, 5f, 10f);
                // The whole upper storey as seen (its roof up and to the left of its footprint) sits inside the
                // lower roof with the margin m all round, so the terrace shows evenly on every side.
                float upperH = Mathf.Min(Mathf.Max(10f, H * 0.75f), baseRoof.height - 2f * m - 14f);
                float us = upperH * 0.45f;
                var on = new Rect(baseRoof.x + m + us, baseRoof.y + m + upperH, baseRoof.width - 2f * m - us, baseRoof.height - 2f * m - upperH);
                if (on.width < 18f || on.height < 16f || upperH < 8f) { Building(plot, c, seed, true); return; }
                Box(ground, baseH, c, seed, true, true);
                // A door in the middle of the lower block's front.
                var door = new Rect(ground.x + ground.width * 0.5f - 3.5f, ground.yMax - 9f, 7f, 9f);
                Line(new Rect(door.x - 1f, door.y - 1f, door.width + 2f, door.height + 1f), Color.Lerp(c, Palette.Ink, 0.55f));
                Line(door, Color.Lerp(Palette.Wood, Palette.Ink, 0.25f));
                Line(new Rect(door.x + 1f, door.y + 1f, door.width - 2f, 2.5f), Color.Lerp(RoofGlass, Palette.Ink, 0.15f));
                Box(on, upperH, c2, seed + 2, true);
            }
            else if (pick < 0.88f && ground.width > 60f && ground.height > 34f)
            {
                // U: two wings forward with a small paved courtyard and a tree between them.
                float wingW = ground.width * 0.3f;
                Box(new Rect(ground.x, ground.y, ground.width, ground.height * 0.45f), H, c, seed, flat);
                var yard = new Rect(ground.x + wingW, ground.y + ground.height * 0.45f, ground.width - 2f * wingW, ground.height * 0.55f);
                MapTree(new Vector2(yard.center.x, yard.yMax - 2f), Mathf.Min(16f, yard.width * 0.8f), seed);
                Box(new Rect(ground.x, ground.y + ground.height * 0.45f, wingW, ground.height * 0.55f), H, c2, seed + 3, flat);
                Box(new Rect(ground.xMax - wingW, ground.y + ground.height * 0.45f, wingW, ground.height * 0.55f), H, c2, seed + 4, flat);
            }
            else
            {
                // A round tower beside a lower wing.
                float d = Mathf.Min(ground.height, ground.width * 0.45f);
                bool towerLeft = true; // (on the right, its lean would hide part of the wing's roof)
                var wing = new Rect(towerLeft ? ground.x + d * 0.6f : ground.x, ground.y + ground.height * 0.25f, ground.width - d * 0.6f, ground.height * 0.75f);
                var foot = new Rect(towerLeft ? ground.x : ground.xMax - d, ground.yMax - d, d, d);
                float towerH = Mathf.Min(H * 1.3f, foot.y - plot.y);
                if (towerLeft) { RoundTower(foot, towerH, c2); Box(wing, H * 0.7f, c, seed, flat); }
                else { Box(wing, H * 0.7f, c, seed, flat); RoundTower(foot, towerH, c2); }
            }
        }

        /// <summary>A round tower: its wall a band below an oval roof, rounded at the foot, with a ring of windows.</summary>
        void RoundTower(Rect foot, float height, Color c)
        {
            // Same lean as every other building: the top sits up and to the left of the base by height * 0.45,
            // so the body is a sloping cylinder drawn as a sweep of ovals from the base to the top.
            var ink = Color.Lerp(c, Palette.Ink, 0.55f);
            float ry = foot.height * 0.55f; // the oval's depth on screen
            float side = height * 0.45f;
            var bottom = new Rect(foot.x, foot.yMax - ry, foot.width, ry);
            var top = new Rect(bottom.x - side, bottom.y - height, bottom.width, ry);
            Dot(new Rect(bottom.x + 4, bottom.y + 3, bottom.width, bottom.height), new Color(0.24f, 0.26f, 0.34f, 0.16f));
            int steps = Mathf.Max(1, Mathf.CeilToInt(height / 2f));
            Rect At(float t) => new Rect(Mathf.Lerp(bottom.x, top.x, t), Mathf.Lerp(bottom.y, top.y, t), bottom.width, ry);
            for (int i = 0; i <= steps; i++)
            {
                var r = At(i / (float)steps);
                Dot(new Rect(r.x - 1.5f, r.y - 1.5f, r.width + 3f, r.height + 3f), ink);
            }
            var dark = Color.Lerp(c, Palette.Ink, 0.4f);
            var lit = Color.Lerp(c, Palette.Ink, 0.24f);
            for (int i = 0; i <= steps; i++)
            {
                var r = At(i / (float)steps);
                Dot(r, dark);
                Dot(new Rect(r.x, r.y, r.width * 0.68f, r.height), lit); // lit from the left, darker on the right
            }
            // Rows of windows following the lean, on the near half of the curve.
            if (height > 10f)
                for (float h = 6f; h < height - 4f; h += 8f)
                {
                    var r = At(h / height);
                    for (float u = 0.18f; u < 0.75f; u += 0.2f)
                        Line(new Rect(r.x + r.width * u, r.center.y + ry * 0.32f, 3f, 3f), Color.Lerp(RoofGlass, c, 0.25f));
                }
            Dot(new Rect(top.x - 1.5f, top.y - 1.5f, top.width + 3, top.height + 3), ink);
            Dot(top, c);
            Dot(new Rect(top.x + top.width * 0.2f, top.y + top.height * 0.2f, top.width * 0.6f, top.height * 0.6f), Color.Lerp(c, Palette.Cream, 0.3f));
        }

        bool _oldTown; // set while drawing the Old Quarter
        Rect _oldArea; bool _oldBlendEast; // the Old Quarter district being drawn, and whether its east side meets the town centre

        /// <summary>How likely a building in the Old Quarter is to be a newer one: none in the heart of it, rising
        /// towards the side that meets the town centre and the high street.</summary>
        float ModernChance(Rect cell)
        {
            float east = (cell.center.x - _oldArea.x) / _oldArea.width, south = (cell.center.y - _oldArea.y) / _oldArea.height;
            float chance = 0.6f * Mathf.Clamp01((south - 0.6f) / 0.4f);
            if (_oldBlendEast) chance += 0.7f * Mathf.Clamp01((east - 0.5f) / 0.5f);
            return chance;
        }

        static readonly Color[] OldRoofs = { new Color(0.78f, 0.47f, 0.37f), new Color(0.5f, 0.53f, 0.6f), new Color(0.66f, 0.5f, 0.4f), new Color(0.74f, 0.4f, 0.33f) };
        static readonly Color OldPlaster = new Color(0.96f, 0.91f, 0.79f), OldBeam = new Color(0.36f, 0.26f, 0.2f),
            OldBrick = new Color(0.74f, 0.43f, 0.35f), OldStone = new Color(0.84f, 0.78f, 0.66f);

        /// <summary>
        /// An old building for the Old Quarter, in the same three-quarter view: lower, always a steep tiled or
        /// slate roof (rows of tiles, a ridge, a brick chimney with pots, the odd patch of moss), and walls of
        /// timber framing (cream plaster and dark beams), red brick or old stone, with small dark leaded windows.
        /// </summary>
        void OldBuilding(Rect plot, int seed, int forceStyle = -1, float forceHeight = -1f, bool church = false)
        {
            var c = church ? new Color(0.5f, 0.53f, 0.6f) : Color.Lerp(OldRoofs[(int)(Rand(seed, 91) * OldRoofs.Length) % OldRoofs.Length], Palette.Cream, 0.12f + 0.1f * Rand(seed, 92));
            var ink = Color.Lerp(c, OldBeam, 0.6f);
            float height = forceHeight >= 0f ? forceHeight : Mathf.Min(8f + 5f * Rand(seed, 90), plot.height * 0.45f);
            float side = height * 0.45f;
            var roof = new Rect(plot.x, plot.y, plot.width - side, plot.height - height);
            if (roof.width < 8f || roof.height < 8f) { Tile(plot, c); return; }
            float pick = Rand(seed, 93);
            int style = forceStyle >= 0 ? forceStyle : pick < 0.45f ? 0 : pick < 0.8f ? 1 : 2; // timber, brick, stone
            var wall = style == 0 ? OldPlaster : style == 1 ? OldBrick : OldStone;
            var front = Color.Lerp(wall, Palette.Ink, 0.1f);
            var right = Color.Lerp(wall, Palette.Ink, 0.32f);
            Tile(new Rect(plot.x + side + 3, plot.y + height + 4, roof.width, roof.height), new Color(0.24f, 0.26f, 0.34f, 0.18f));
            float rw = roof.width, rh = roof.height;
            Walls(roof.x, roof.y, rw, rh, height, side, front, right, ink);
            // Front wall details, following the slant (shift = how far right the wall has moved at that depth).
            // Anything upright on the wall (posts, windows) is drawn under the same shear as the wall, so its edges
            // are smooth and parallel to the wall's ends.
            float Shift(float y) => side * (y - roof.yMax) / height;
            float slant = side / height;
            const float windowStep = 12f, windowW = 4f;
            float wl = Mathf.Min(6f, rw * 0.3f); // where the front wall starts (in from the roof's rounded corner; see Walls)
            var (firstWindow, windows) = SpreadWindows(wl, rw, windowW, windowStep); // evenly, equal margins each end
            if (style == 0)
            {
                // Timber framing: a beam along the top and bottom, and posts between the windows, from beam to beam.
                float top = roof.yMax + 1f, bottom = roof.yMax + height - 2.5f;
                Line(new Rect(roof.x + wl + Shift(top), top, rw - wl, 1.5f), OldBeam);
                Line(new Rect(roof.x + wl + Shift(bottom), bottom, rw - wl, 1.5f), OldBeam);
                // Posts at both ends of the wall and midway between each pair of windows.
                float firstPost = firstWindow + windowW + (windowStep - windowW) / 2f - 0.75f;
                Sheared(new Rect(roof.x + wl + Shift(top + 1.5f), top + 1.5f, 1.5f, bottom - top - 1.5f), slant, 0f, OldBeam);
                for (int k = 0; k < windows - 1; k++)
                    Sheared(new Rect(roof.x + Shift(top + 1.5f) + firstPost + k * windowStep, top + 1.5f, 1.5f, bottom - top - 1.5f), slant, 0f, OldBeam);
                Sheared(new Rect(roof.x + Shift(top + 1.5f) + rw - 1.5f, top + 1.5f, 1.5f, bottom - top - 1.5f), slant, 0f, OldBeam); // and at its right end
            }
            else
            {
                // Courses of brick or stone.
                var course = Color.Lerp(front, Palette.Ink, style == 1 ? 0.22f : 0.15f);
                for (float py = 2.5f; py < height - 1f; py += style == 1 ? 2.5f : 3.5f)
                    Line(new Rect(roof.x + wl + Shift(roof.yMax + py), roof.yMax + py, rw - wl, 0.75f), course);
            }
            // Small leaded windows with pale sills (tall arched ones in the church).
            float wy = roof.yMax + height * (church ? 0.18f : 0.3f);
            if (church)
                for (float wx = 7f; wx + 4f < rw - 4f; wx += 11f)
                {
                    float x0 = roof.x + Shift(wy) + wx, wh = height * 0.6f;
                    Sheared(new Rect(x0 + 2f * slant, wy + 2f, 4f, wh - 2f), slant, 0f, new Color(0.3f, 0.34f, 0.5f));
                    Dot(new Rect(x0, wy, 4f, 4f), new Color(0.3f, 0.34f, 0.5f));
                }
            else
            for (int k = 0; k < windows; k++)
            {
                float wx = firstWindow + k * windowStep;
                // Each window sits in its own bay, between two posts.
                float x0 = roof.x + Shift(wy) + wx, wh = Mathf.Max(3f, height * 0.4f);
                Sheared(new Rect(x0, wy, windowW, wh), slant, 0f, new Color(0.24f, 0.26f, 0.32f));
                Line(new Rect(x0 + wh * slant - 0.5f, wy + wh, windowW + 1f, 1f), Palette.Cream); // the sill
            }
            // The roof: tiles in rows either side of the ridge.
            Tile(new Rect(roof.x - 2, roof.y - 2, roof.width + 4, roof.height + 4), ink);
            Tile(roof, c);
            bool wide = roof.width >= roof.height;
            var shade = wide ? new Rect(roof.x, roof.center.y, roof.width, roof.height / 2f) : new Rect(roof.center.x, roof.y, roof.width / 2f, roof.height);
            Tile(shade, Color.Lerp(c, ink, 0.25f));
            var tileLine = new Color(ink.r, ink.g, ink.b, 0.35f);
            if (wide)
                for (float ty = roof.y + 4f; ty < roof.yMax - 3f; ty += 4f)
                    if (Mathf.Abs(ty - roof.center.y) > 2f) Line(new Rect(roof.x + 3, ty, roof.width - 6, 1f), tileLine);
            if (!wide)
                for (float tx = roof.x + 4f; tx < roof.xMax - 3f; tx += 4f)
                    if (Mathf.Abs(tx - roof.center.x) > 2f) Line(new Rect(tx, roof.y + 3, 1f, roof.height - 6), tileLine);
            Line(wide ? new Rect(roof.x + 2, roof.center.y - 1.5f, roof.width - 4, 3) : new Rect(roof.center.x - 1.5f, roof.y + 2, 3, roof.height - 4), Color.Lerp(c, OldBeam, 0.45f));
            if (church) return;
            // Brick chimney with two pots.
            float along = wide ? roof.width : roof.height, t = 0.15f + 0.7f * Rand(seed, 94);
            var ch = wide ? new Rect(roof.x + t * along - 6, roof.center.y - 5, 12, 8) : new Rect(roof.center.x - 4, roof.y + t * along - 6, 8, 12);
            Line(new Rect(ch.x + 1, ch.y + 2, ch.width, ch.height), new Color(0f, 0f, 0f, 0.18f));
            Line(ch, OldBrick);
            Line(new Rect(ch.x, ch.y, ch.width, 1.5f), Color.Lerp(OldBrick, Palette.Cream, 0.4f));
            Dot(wide ? new Rect(ch.x + 2, ch.y + 2, 4, 4) : new Rect(ch.x + 2, ch.y + 2, 4, 4), OldBeam);
            Dot(wide ? new Rect(ch.x + 6.5f, ch.y + 2, 4, 4) : new Rect(ch.x + 2, ch.y + 6.5f, 4, 4), OldBeam);
            // Moss.
            if (Rand(seed, 95) > 0.5f)
                Dot(new Rect(roof.x + roof.width * (0.1f + 0.6f * Rand(seed, 96)), roof.y + roof.height * (0.15f + 0.6f * Rand(seed, 97)), 7, 5), new Color(0.45f, 0.6f, 0.35f, 0.55f));
        }

        /// <summary>A wall below a roof edge from (x, y) of width w, dropping `height` and slanting right by `side`:
        /// one parallelogram, drawn as a single rectangle under a shear, so there are no seams at its ends.</summary>
        /// <summary>Windows of width w, one every `step`, spread along a wall from `from` to `to` (offsets) with equal
        /// margins at both ends (at least 3 px): the first one's offset and how many fit.</summary>
        static (float first, int count) SpreadWindows(float from, float to, float w, float step)
        {
            float room = to - from - 6f;
            if (room < w) return (0f, 0);
            int count = Mathf.FloorToInt((room - w) / step) + 1;
            float span = (count - 1) * step + w;
            return (from + (to - from - span) / 2f, count);
        }

        /// <summary>
        /// A building's two walls under its roof (at rx, ry, rw x rh), outlined. The roof has rounded corners, so the
        /// side wall starts a corner's radius below the roof's top and the front wall a radius in from its left:
        /// otherwise their square corners poke out past the roof's rounded ones as little dark spikes.
        /// </summary>
        void Walls(float rx, float ry, float rw, float rh, float height, float side, Color front, Color right, Color ink)
        {
            const float corner = 6f; // the roof tile's corner radius
            float inset = Mathf.Min(corner, rh * 0.3f), inX = Mathf.Min(corner, rw * 0.3f);
            WallsOutline(rx + inX, ry + inset, rw - inX, rh - inset, height, side, ink);
            RightWall(rx + rw, ry + inset, side, rh - inset, height, right);
            FrontWall(rx + inX, ry + rh, rw - inX, height, side, front);
        }

        /// <summary>
        /// The outline round a building's two walls (under a roof at rx, ry, rw x rh): the same two slanted shapes,
        /// in ink, nudged 1.5 px each way, so the outline is even all round and never runs past the walls' ends
        /// (stretching the slanted shapes instead made the steep right wall's outline overshoot at the bottom).
        /// </summary>
        void WallsOutline(float rx, float ry, float rw, float rh, float height, float side, Color ink)
        {
            const float t = 1.5f;
            for (int k = 0; k < 4; k++)
            {
                float ox = k == 0 ? -t : k == 1 ? t : 0f, oy = k == 2 ? -t : k == 3 ? t : 0f;
                FrontWall(rx + ox, ry + rh + oy, rw, height, side, ink);
                RightWall(rx + rw + ox, ry + oy, side, rh, height, ink);
            }
        }

        void FrontWall(float x, float y, float w, float height, float side, Color color)
        {
            if (w <= 0f || height <= 0f) return;
            Sheared(new Rect(x, y, w, height), side / height, 0f, color);
        }

        /// <summary>A wall right of a roof edge at x (from y, length h), `side` wide and dropping `height`: one
        /// parallelogram, its top edge sloping down by `height` across its width.</summary>
        void RightWall(float x, float y, float side, float h, float height, Color color)
        {
            if (side <= 0f || h <= 0f) return;
            Sheared(new Rect(x, y, side, h), 0f, height / side, color);
        }

        /// <summary>A filled rectangle sheared about its top-left corner: across by `dxPerY` for each pixel down,
        /// and down by `dyPerX` for each pixel across.</summary>
        static void Sheared(Rect r, float dxPerY, float dyPerX, Color color)
        {
            if (_painting != null) { _painting.Box(r, color, dxPerY, dyPerX); return; }
            if (NothingToDraw) return;
            var old = GUI.matrix;
            var shear = Matrix4x4.identity;
            shear.m01 = dxPerY; shear.m03 = -dxPerY * r.y;
            shear.m10 = dyPerX; shear.m13 = -dyPerX * r.x;
            GUI.matrix = old * shear;
            Line(r, color);
            GUI.matrix = old;
        }

        void PitchedRoof(Rect r, Color c, Color ink, int seed)
        {
            bool wide = r.width >= r.height;
            // The far side of the ridge, in shade.
            var shade = wide ? new Rect(r.x, r.center.y, r.width, r.height / 2f) : new Rect(r.center.x, r.y, r.width / 2f, r.height);
            Tile(shade, Color.Lerp(c, ink, 0.22f));
            var ridge = wide ? new Rect(r.x + 3, r.center.y - 1.5f, r.width - 6, 3) : new Rect(r.center.x - 1.5f, r.y + 3, 3, r.height - 6);
            Line(ridge, Color.Lerp(c, Palette.Cream, 0.55f));
            float along = wide ? r.width : r.height, across = wide ? r.height : r.width;
            // Chimney on the sunny side.
            if (Rand(seed, 1) > 0.3f && across > 22f)
            {
                float t = 0.2f + 0.6f * Rand(seed, 2), sz = Mathf.Clamp(across * 0.2f, 6f, 10f);
                var ch = wide ? new Rect(r.x + t * along - sz / 2, r.y + across * 0.12f, sz, sz) : new Rect(r.x + across * 0.12f, r.y + t * along - sz / 2, sz, sz);
                Line(new Rect(ch.x + 1, ch.y + 2, ch.width, ch.height), new Color(0f, 0f, 0f, 0.15f));
                Line(ch, Color.Lerp(ink, Palette.Coral, 0.35f));
                Line(new Rect(ch.x + 2, ch.y + 2, ch.width - 4, ch.height - 4), Color.Lerp(ink, Palette.Ink, 0.4f));
            }
            // Solar panels on the shaded side, on longer roofs.
            if (Rand(seed, 3) > 0.6f && along > 60f && across > 26f)
            {
                int n = along > 110f ? 3 : 2;
                float pw = Mathf.Min(16f, along * 0.18f), ph = across * 0.26f, start = along * (0.15f + 0.3f * Rand(seed, 4));
                for (int i = 0; i < n && start + (i + 1) * (pw + 2f) < along - 6f; i++)
                {
                    var pn = wide ? new Rect(r.x + start + i * (pw + 2f), r.center.y + across * 0.12f, pw, ph) : new Rect(r.center.x + across * 0.12f, r.y + start + i * (pw + 2f), ph, pw);
                    Line(pn, RoofSolar);
                    Line(wide ? new Rect(pn.x, pn.center.y - 0.5f, pn.width, 1) : new Rect(pn.center.x - 0.5f, pn.y, 1, pn.height), Color.Lerp(RoofSolar, Palette.Cream, 0.4f));
                }
            }
            else if (Rand(seed, 5) > 0.55f && across > 24f)
            {
                // A skylight.
                float t = 0.25f + 0.5f * Rand(seed, 6);
                var sk = wide ? new Rect(r.x + t * along - 5, r.center.y + across * 0.14f, 10, 7) : new Rect(r.center.x + across * 0.14f, r.y + t * along - 5, 7, 10);
                Line(sk, Color.Lerp(ink, Palette.Ink, 0.2f));
                Line(new Rect(sk.x + 1, sk.y + 1, sk.width - 2, sk.height - 2), RoofGlass);
            }
        }

        void FlatRoof(Rect r, Color c, Color ink, int seed)
        {
            // Parapet round the edge, darker roof inside.
            var inner = new Rect(r.x + 5, r.y + 5, r.width - 10, r.height - 10);
            Tile(inner, Color.Lerp(c, ink, 0.16f));
            bool wide = inner.width >= inner.height;
            float along = wide ? inner.width : inner.height;
            int cells = Mathf.Clamp(Mathf.RoundToInt(along / 34f), 1, 6);
            for (int i = 0; i < cells; i++)
            {
                float cellLen = along / cells;
                var cell = wide ? new Rect(inner.x + i * cellLen, inner.y, cellLen, inner.height) : new Rect(inner.x, inner.y + i * cellLen, inner.width, cellLen);
                float pick = Rand(seed, 10 + i);
                var at = new Vector2(cell.x + cell.width * (0.35f + 0.3f * Rand(seed, 20 + i)), cell.y + cell.height * (0.35f + 0.3f * Rand(seed, 30 + i)));
                if (pick < 0.35f)
                {
                    // Air-con unit with a fan.
                    var u = new Rect(at.x - 8, at.y - 6, 16, 12);
                    Line(new Rect(u.x + 1, u.y + 2, u.width, u.height), new Color(0f, 0f, 0f, 0.15f));
                    Line(u, RoofKit);
                    Dot(new Rect(u.x + 4, u.y + 2, 8, 8), Color.Lerp(RoofKit, Palette.Ink, 0.5f));
                }
                else if (pick < 0.6f)
                {
                    // Skylight strip.
                    float skLen = Mathf.Clamp((wide ? cell.height : cell.width) - 8f, 8f, 36f);
                    var sk = wide ? new Rect(at.x - 9, at.y - skLen / 2f, 18, skLen) : new Rect(at.x - skLen / 2f, at.y - 9, skLen, 18);
                    Line(sk, Color.Lerp(ink, Palette.Ink, 0.2f));
                    Line(new Rect(sk.x + 1, sk.y + 1, sk.width - 2, sk.height - 2), RoofGlass);
                    if (wide) Line(new Rect(sk.center.x - 0.5f, sk.y + 1, 1, sk.height - 2), Color.Lerp(RoofGlass, Palette.Ink, 0.25f));
                    else Line(new Rect(sk.x + 1, sk.center.y - 0.5f, sk.width - 2, 1), Color.Lerp(RoofGlass, Palette.Ink, 0.25f));
                }
                else if (pick < 0.78f)
                {
                    // Round water tank.
                    Dot(new Rect(at.x - 7, at.y - 5, 14, 14), new Color(0f, 0f, 0f, 0.15f));
                    Dot(new Rect(at.x - 8, at.y - 8, 16, 16), Color.Lerp(RoofKit, Palette.Ink, 0.15f));
                    Dot(new Rect(at.x - 5, at.y - 5, 10, 10), RoofKit);
                }
                else if (Mathf.Min(cell.width, cell.height) > 24f)
                {
                    // A little roof garden.
                    float gw = Mathf.Min(cell.width - 8f, 44f), gh = Mathf.Min(cell.height - 8f, 40f);
                    var g = new Rect(cell.center.x - gw / 2f, cell.center.y - gh / 2f, gw, gh);
                    Tile(g, Color.Lerp(Palette.Leaf, Palette.Cream, 0.35f));
                    MapTree(new Vector2(g.x + 8, g.y + 14), 12f, (int)g.x);
                    MapTree(new Vector2(g.xMax - 8, g.yMax - 3), 12f, (int)g.y);
                }
            }
        }

        // ---------- The hero on the map ----------

        /// <summary>Where home is on the town map (fractions of the map, like venues).</summary>
        static Vector2 HomeMapPosition => TownMap.HomePosition;

        static Vector2 MapPositionOf(int location) => TownMap.PositionOf(location);

        bool Travelling => _travelArrive != null || _session.Running;
        /// <summary>One journey being shown by itself: how everyone gets about without the trial's orders.</summary>
        bool OneJourney => _travelArrive != null;
        float _travelStart, _travelDuration;
        int _travelMinutes;
        System.Action _travelArrive;

        /// <summary>Walks the little busker across the map to a location, then runs the action on arrival.</summary>
        /// <summary>
        /// Go somewhere on the map. A left click just walks there; a right click (choose) shows how to get there:
        /// walking, or the train when there's one worth taking.
        /// </summary>
        void TravelThen(int location, System.Action arrive, bool choose = false)
        {
            if (Travelling) return;
            if (location == _session.ControlledLocation && !_session.ControlledOnTheRoad)
            {
                // (Just the places with an errand for them: anywhere else is the hero's to go into.)
                if (_session.Controlled == null || location == Career.AtTownHall || location == Career.AtMusicStore) arrive();
                return;
            }
            if (choose)
            {
                _choice = (location, arrive, Rail.BestTrip(_session.ControlledLocation, location));
                return;
            }
            StartTravel(location, arrive, null);
        }

        // ---- Walking and the train ----

        /// <summary>A pending "walk or train?" choice on the map.</summary>
        (int location, System.Action arrive, TrainTrip trip)? _choice;

        // The journey being animated: points on the map, the in-game minute each is reached, and whether that stretch is by train.
        List<Vector2> _legPoints = new List<Vector2>();
        List<float> _legMinutes = new List<float>();
        List<bool> _legTrain = new List<bool>();

        void AddWalk(int from, int to)
        {
            if (from == to) return;
            float start = _legMinutes.Count > 0 ? _legMinutes[_legMinutes.Count - 1] : 0f, walked = 0f;
            int later = Mathf.RoundToInt(start); // after a train ride, the drawbridge may have moved
            var route = TownMap.Route(from, to, later);
            float length = TownMap.RouteLength(route), minutes = TownMap.TravelMinutes(from, to, later);
            for (int i = 0; i < route.Count; i++)
            {
                if (i > 0)
                {
                    // The bandstand's path curves across the grass: follow it, at the same pace.
                    if (OnBandstandPath(route[i - 1], route[i], out bool fromPin, out bool north))
                    {
                        float leg = TownMap.Distance(route[i - 1], route[i]);
                        for (int k = 1; k < 8; k++)
                        {
                            float t = k / 8f;
                            AddPoint(BandstandCurve(fromPin ? t : 1f - t, north), start + (length > 0f ? (walked + leg * t) / length : 1f) * minutes, false);
                        }
                    }
                    walked += TownMap.Distance(route[i - 1], route[i]);
                }
                AddPoint(route[i], start + (length > 0f ? walked / length : 1f) * minutes, false);
            }
        }

        /// <summary>Is this stretch of a route one of the bandstand's paths (which curve)? Which one, and does it start at the
        /// bandstand?</summary>
        static bool OnBandstandPath(Vector2 a, Vector2 b, out bool fromPin, out bool north)
        {
            fromPin = (a - BandstandPin).magnitude < 1e-3f;
            var end = fromPin ? b : a;
            north = (end - TownMap.ParkGate).magnitude < 1e-3f;
            return (fromPin || (b - BandstandPin).magnitude < 1e-3f) && (north || (end - BandstandJoin).magnitude < 1e-3f);
        }

        void AddRide(TrainTrip trip)
        {
            float start = _legMinutes.Count > 0 ? _legMinutes[_legMinutes.Count - 1] : 0f;
            var first = TownMap.PositionOf(trip.Line[0]);
            AddPoint(first, start + Rail.WaitMinutes, true); // waiting on the platform
            float total = 0f;
            for (int i = 1; i < trip.Line.Count; i++) total += TownMap.Distance(TownMap.PositionOf(trip.Line[i - 1]), TownMap.PositionOf(trip.Line[i]));
            float rode = 0f, rideMinutes = trip.RideMinutes - Rail.WaitMinutes;
            for (int i = 1; i < trip.Line.Count; i++)
            {
                rode += TownMap.Distance(TownMap.PositionOf(trip.Line[i - 1]), TownMap.PositionOf(trip.Line[i]));
                AddPoint(TownMap.PositionOf(trip.Line[i]), start + Rail.WaitMinutes + rode / total * rideMinutes, true);
            }
        }

        void AddPoint(Vector2 p, float minute, bool train)
        {
            _legPoints.Add(p);
            _legMinutes.Add(minute);
            _legTrain.Add(train);
        }

        void StartTravel(int location, System.Action arrive, TrainTrip trip)
        {
            _choice = null;
            if (_session.OrdersOn)
            {
                OrderTrip(location, arrive, trip);
                return;
            }
            _legPoints.Clear(); _legMinutes.Clear(); _legTrain.Clear();
            _walker = _session.Controlled;
            int from = _session.ControlledLocation;
            if (trip == null) AddWalk(from, location);
            else
            {
                AddWalk(from, trip.BoardAt);
                if (_legPoints.Count == 0) AddPoint(TownMap.PositionOf(from), 0f, false);
                AddRide(trip);
                AddWalk(trip.LeaveAt, location);
            }
            _travelMinutes = trip != null ? trip.Minutes : _session.WalkTo(location);
            _travelStart = Time.unscaledTime;
            // Slow enough to follow the route: about a second per 10 minutes walked, and train time counts
            // three times over so the ride (and the train pulling in) can be seen. 2-8 seconds in all.
            _travelDuration = Mathf.Clamp(1f + TotalWeight() / 10f, 2f, 8f);
            // Arriving stops you outside the place, on the map: the "Visit" button takes you in.
            _travelArrive = () =>
            {
                if (_walker != null) _session.MemberArrives(_walker, location, trip);
                else
                {
                    _session.PlannedTrain = trip;
                    _session.ArriveAt(location);
                }
                _visitAction = arrive;
                _visitFor = location;
            };
        }

        /// <summary>How much screen time a stretch of the journey gets: train stretches are shown slower.</summary>
        float LegWeight(int i) => (_legMinutes[i] - _legMinutes[i - 1]) * (_legTrain[i] ? 3f : 1f);

        float TotalWeight()
        {
            float total = 0f;
            for (int i = 1; i < _legPoints.Count; i++) total += LegWeight(i);
            return total > 0f ? total : _travelMinutes;
        }

        /// <summary>The journey minute reached at a share (0..1) of the animation.</summary>
        float MinuteAtProgress(float progress)
        {
            float total = TotalWeight(), target = progress * total, done = 0f;
            for (int i = 1; i < _legPoints.Count; i++)
            {
                float w = LegWeight(i);
                if (target <= done + w && w > 0f)
                    return Mathf.Lerp(_legMinutes[i - 1], _legMinutes[i], (target - done) / w);
                done += w;
            }
            return progress * _travelMinutes;
        }

        /// <summary>Where the hero is a given number of minutes into the journey, and whether on a train.</summary>
        Vector2 JourneyAt(float minute, out bool onTrain)
        {
            onTrain = false;
            for (int i = 1; i < _legPoints.Count; i++)
            {
                if (minute <= _legMinutes[i])
                {
                    float span = _legMinutes[i] - _legMinutes[i - 1];
                    onTrain = _legTrain[i];
                    return Vector2.Lerp(_legPoints[i - 1], _legPoints[i], span > 0f ? (minute - _legMinutes[i - 1]) / span : 1f);
                }
            }
            return _legPoints.Count > 0 ? _legPoints[_legPoints.Count - 1] : TownMap.PositionOf(_session.ControlledLocation);
        }

        /// <summary>
        /// The train the hero rides: an engine and carriages strung along the track behind the hero's position
        /// (each car sits on the track, so the train bends round the corners at stations). While waiting on the
        /// platform, the train pulls in along the first stretch of track.
        /// </summary>
        void DrawTrain(Rect town, float minute)
        {
            // The minute the ride starts moving (the end of the wait on the platform).
            int rideStart = -1;
            for (int i = 1; i < _legPoints.Count; i++)
                if (_legTrain[i]) { rideStart = i; break; }
            if (rideStart < 0) return;
            float moveFrom = _legMinutes[rideStart];
            Vector2 ToScreen(Vector2 p) => new Vector2(town.x + p.x * town.width, town.y + RY(p.y) * town.height);

            var cars = new List<Vector2>();
            const float carGap = 46f;
            if (minute < moveFrom)
            {
                // Pulling in: cars come along the track towards the platform, slowing as they arrive.
                var platform = ToScreen(_legPoints[rideStart]);
                var ahead = rideStart + 1 < _legPoints.Count && _legTrain[rideStart + 1] ? ToScreen(_legPoints[rideStart + 1]) : platform + new Vector2(1f, 0f);
                var back = (platform - ahead).normalized;
                float waitStart = _legMinutes[rideStart - 1];
                float k = Mathf.Clamp01((minute - waitStart) / Mathf.Max(0.01f, moveFrom - waitStart));
                float away = (1f - k) * (1f - k) * 320f; // eases in to a stop
                for (int c = 0; c < 4; c++) cars.Add(platform + back * (away + c * carGap));
            }
            else
            {
                // Riding: sample back along the journey for each car, one car-length apart on screen.
                var last = ToScreen(JourneyAt(minute, out _));
                cars.Add(last);
                for (float m = minute; m > moveFrom - 0.01f && cars.Count < 4; m -= 0.05f)
                {
                    var p = ToScreen(JourneyAt(Mathf.Max(m, moveFrom), out _));
                    if ((p - last).magnitude >= carGap) { cars.Add(p); last = p; }
                }
                // Cars still behind the platform when the ride starts trail straight back along the first stretch.
                var platform = ToScreen(_legPoints[rideStart]);
                var first = rideStart + 1 < _legPoints.Count ? ToScreen(_legPoints[rideStart + 1]) : platform + new Vector2(1f, 0f);
                var back = (platform - first).normalized;
                while (cars.Count < 4) { last += back * carGap; cars.Add(last); }
            }

            // Back to front, so the engine is drawn on top. Drawn from flat rectangles and dots (rounded
            // pills distort at this size): body, roof stripe, windows, wheels.
            for (int c = cars.Count - 1; c >= 0; c--)
            {
                var p = cars[c];
                bool engine = c == 0;
                var body = new Rect(p.x - 21, p.y - 13, 42, 22);
                Color fill = engine ? Palette.Coral : Palette.Teal;
                Color dark = Color.Lerp(fill, Palette.UiText, 0.45f);
                Line(new Rect(body.x + 2, body.y + 4, body.width, body.height + 4), new Color(0.24f, 0.26f, 0.34f, 0.25f)); // shadow
                Line(body, fill);
                Line(new Rect(body.x, body.y, body.width, 4), dark);                       // roof
                Line(new Rect(body.x, body.yMax - 4, body.width, 4), dark);                // skirt
                if (engine)
                {
                    Line(new Rect(body.x + 4, body.y + 6, 22, 6), Palette.Cream);          // windscreen
                    Line(new Rect(body.xMax - 11, body.y + 6, 7, 6), Palette.Cream);       // cab window
                    Dot(new Rect(body.xMax - 9, body.y + 13, 5, 5), Palette.Butter);       // headlamp
                }
                else
                    for (int w = 0; w < 3; w++) Line(new Rect(body.x + 4 + w * 12.7f, body.y + 7, 8, 7), Palette.Cream);
                for (int w = 0; w < 3; w++)                                                 // wheels
                    Dot(new Rect(body.x + 5 + w * 13f, body.yMax - 3, 7, 7), Palette.UiText);
                if (c < cars.Count - 1)                                                     // coupling to the next car
                {
                    var q = cars[c + 1];
                    Line(new Rect(Mathf.Min(p.x, q.x) + 21, (p.y + q.y) / 2f, Mathf.Max(0f, Mathf.Abs(q.x - p.x) - 42f), 3), Palette.UiText);
                }
            }
        }

        /// <summary>The walk-or-train card, by the place that was clicked.</summary>
        /// <summary>The map's visible box (inside its scrolling group): popups are kept inside it.</summary>
        Vector2 _mapGroupSize;

        /// <summary>A popup over a point on the map: above it if there's room, else below; never off the map's edges.</summary>
        Rect MapPopup(Vector2 at, float width, float height, float above = 30f, float below = 60f)
        {
            const float margin = 10f;
            // Inside the part of the screen the bars leave free (the map fills the screen; the group starts at 0, 0).
            var free = _mapContent.width > 0f ? _mapContent : new Rect(margin, margin, _mapGroupSize.x - 2f * margin, _mapGroupSize.y - 2f * margin);
            float y = at.y - above - height;
            if (y < free.y) y = at.y + below;
            float x = at.x - width / 2f;
            x = Mathf.Clamp(x, free.x, Mathf.Max(free.x, free.xMax - width));
            y = Mathf.Clamp(y, free.y, Mathf.Max(free.y, free.yMax - height));
            var r = new Rect(x, y, width, height);
            // And clear of the Open now list on the right.
            if (_openListLocal.width > 0f && r.xMax > _openListLocal.x - margin && r.y < _openListLocal.yMax && r.yMax > _openListLocal.y)
                r.x = Mathf.Max(free.x, _openListLocal.x - margin - width);
            return r;
        }

        void DrawTravelChoice(Rect town)
        {
            if (_choice == null) return;
            var (location, arrive, trip) = _choice.Value;
            var p = TownMap.PositionOf(location);
            var at = new Vector2(town.x + p.x * town.width, town.y + RY(p.y) * town.height);
            var card = MapPopup(at, 420, 140, 54, 70);
            Pill(new Rect(card.x + 4, card.y + 8, card.width, card.height), PanelShadow);
            Pill(card, Palette.Cream);
            GUI.Label(new Rect(card.x + 20, card.y + 8, card.width - 40, 34), "<b>Walk or take the train?</b>", _textCentre);

            // Two simple choices: how long, and what it costs.
            float bw = (card.width - 40 - 12) / 2f;
            // Each button: a picture (someone walking, or a train) instead of the word, then the time and cost.
            int walk = _session.WalkTo(location);
            var walkRect = new Rect(card.x + 20, card.y + 50, bw, 72);
            bool walkClicked = Button(walkRect, "", Card, true);
            DrawWalkIcon(new Rect(walkRect.x + 16, walkRect.y + 10, 52, 52), Palette.Ink);
            GUI.Label(new Rect(walkRect.x + 72, walkRect.y, walkRect.width - 80, walkRect.height), $"<b>{walk} min</b>\n<size=16>free</size>", _textCentre);
            if (walkClicked)
            {
                StartTravel(location, arrive, null);
                return;
            }
            // No train worth taking (no station near both ends, or it wouldn't be quicker): greyed out.
            bool afford = trip != null && (_session.Controlled != null ? Career.CanPayForMember(_session.Controlled, trip.Fare) : Career.Cash >= trip.Fare);
            var trainRect = new Rect(card.x + 20 + bw + 12, card.y + 50, bw, 72);
            bool trainClicked = Button(trainRect, "", afford ? Palette.Teal : Disabled, afford);
            DrawTrainIcon(new Rect(trainRect.x + 16, trainRect.y + 10, 52, 52));
            GUI.Label(new Rect(trainRect.x + 72, trainRect.y, trainRect.width - 80, trainRect.height),
                trip == null ? "<size=16>no train\nthis way</size>"
                : $"<b>{trip.Minutes} min</b>\n<size=16>{(afford ? $"£{trip.Fare}" : $"£{trip.Fare}, not enough cash")}</size>", _textCentre);
            if (trainClicked)
            {
                StartTravel(location, arrive, trip);
                return;
            }
            // Click anywhere else on the map to cancel.
            if (Event.current.type == EventType.MouseDown && !card.Contains(Event.current.mousePosition))
                _choice = null;
        }

        static readonly Color OpenGreen = new Color(0.2f, 0.68f, 0.36f);
        static readonly Color BusyGold = new Color(1f, 0.76f, 0.08f);
        static readonly Color OffPeakAmber = new Color(0.96f, 0.68f, 0.2f);
        static readonly Color ClosedRed = new Color(0.86f, 0.24f, 0.2f);

        /// <summary>A little permit ticket: coral with a "P" when it's running now, grey when it's for later.</summary>
        void DrawPermitTicket(Rect r, bool active)
        {
            Pill(new Rect(r.x + 2, r.y + 4, r.width, r.height), PanelShadow);
            Pill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Palette.Cream);
            Pill(r, active ? Palette.Coral : new Color(0.72f, 0.72f, 0.72f));
            if (_ticketText == null)
            {
                _ticketText = new GUIStyle(_textCentre) { fontStyle = FontStyle.Bold };
                Palette.NoHover(_ticketText);
            }
            _ticketText.normal.textColor = active ? Palette.UiText : new Color(0.22f, 0.22f, 0.22f);
            Palette.NoHover(_ticketText);
            GUI.Label(r, "<size=18>P</size>", _ticketText);
        }

        GUIStyle _ticketText;

        /// <summary>The railway runs under the town, so its track between the stations only shows while a train trip is being taken or chosen.</summary>
        void DrawRailway(Rect town)
        {
            if (!(_choice != null && _choice.Value.trip != null) && !(OneJourney && _legTrain.Contains(true)) && !AnyoneOnTrain()) return;
            foreach (var (a, b) in Rail.Tracks)
            {
                var pa = TownMap.PositionOf(a); var pb = TownMap.PositionOf(b);
                var sa = new Vector2(town.x + pa.x * town.width, town.y + RY(pa.y) * town.height);
                var sb = new Vector2(town.x + pb.x * town.width, town.y + RY(pb.y) * town.height);
                float len = (sb - sa).magnitude;
                for (float d = 0f; d <= len; d += 9f)
                {
                    var q = Vector2.Lerp(sa, sb, d / len);
                    if (((int)(d / 9f)) % 3 != 0) Dot(new Rect(q.x - 4f, q.y - 4f, 8, 8), new Color(0.36f, 0.38f, 0.46f, 0.3f));
                }
            }
        }

        int _hoverPlace = int.MinValue;

        /// <summary>Places that are a building of their own on the map: everywhere but the outdoor spots
        /// (Market Square, the underpasses, the bandstand, the riverside, the docks, the footbridge
        /// and Neon Row's alley).</summary>
        static bool IsBuildingPlace(int place) => TownMap.IsBuilding(place);

        /// <summary>
        /// The tower stands in a little plaza, so the ground cleared round it isn't bare: trees in round planters
        /// and benches either side, wherever the ground is free (not on a building, a path or another place).
        /// </summary>
        void SkyTowerPlaza(Rect plot)
        {
            int n = 0;
            foreach (var (dx, dy) in new[] { (-34f, 70f), (-34f, 20f), (-34f, -30f), (118f, 70f), (118f, 20f), (118f, -30f), (150f, 70f), (150f, 20f), (-66f, 70f), (-66f, 20f) })
            {
                var spot = new Rect(plot.x + dx - 14f, plot.y + dy - 14f, 28f, 28f);
                bool free = true;
                foreach (var b in _crowdBlocked) if (!b.Equals(plot) && Near(b, spot, 0f)) { free = false; break; }
                if (free) foreach (var k in _keepClear) if (!k.Equals(plot) && Near(k, spot, 0f)) { free = false; break; }
                if (free) foreach (var r in _drawnRoads) if (Near(r, spot, 8f)) { free = false; break; }
                if (!free) continue;
                var mid = spot.center;
                Dot(new Rect(mid.x - 11f, mid.y - 7f, 22f, 16f), Color.Lerp(MapPavement, Palette.Ink, 0.22f));
                Dot(new Rect(mid.x - 9.5f, mid.y - 6f, 19f, 13f), new Color(0.55f, 0.45f, 0.35f));
                MapTree(new Vector2(mid.x, mid.y + 4f), 22f, 640 + n);
                // A bench beside each planter.
                Line(new Rect(mid.x - 7f, mid.y + 10f, 14f, 3f), new Color(0.6f, 0.44f, 0.3f));
                Line(new Rect(mid.x - 7f, mid.y + 13f, 14f, 1f), new Color(0.36f, 0.26f, 0.2f));
                n++;
            }
        }

        static bool IsSkyTower(int place) => place >= 0 && place < Venue.All.Length && Venue.All[place].Theme == VenueTheme.SkyTower;
        const float SkyTowerHeight = 84f;

        /// <summary>The plot of a place's building: the pin sits on its roof, and its front wall and door show below the pin.</summary>
        Rect PlaceBuildingPlot(Rect town, int place)
        {
            var at = TownMap.PositionOf(place);
            var a = new Vector2(town.x + at.x * town.width, town.y + RY(at.y) * town.height);
            var plot = new Rect(a.x - 50f, a.y - 40f, 104f, 96f);
            // Stand back from any road it would run onto (the kerb, the verge and a strip of pavement clear, the same
            // gap as the ordinary buildings), and off the churchyard. Places are positioned so this rarely moves them.
            const float clear = 17f;
            var yard = ChurchYard(town);
            if (Near(plot, yard, clear))
            {
                if (yard.center.y > a.y) plot.y = Mathf.Min(plot.y, yard.y - clear - plot.height);
                else plot.y = Mathf.Max(plot.y, yard.yMax + clear);
            }
            foreach (var road in _drawnRoads)
            {
                if (!Near(plot, road, clear)) continue;
                bool across = road.width > road.height;
                if (across)
                {
                    if (road.center.y > a.y) plot.y = road.yMin - clear - plot.height;
                    else plot.y = road.yMax + clear;
                }
                else
                {
                    if (road.center.x > a.x) plot.x = road.xMin - clear - plot.width;
                    else plot.x = road.xMax + clear;
                }
            }
            return plot;
        }

        /// <summary>
        /// A place's own building, in the same view as the rest of the town, coloured and shaped for what it is:
        /// pubs are old brick, the docks a warehouse, home a house with a pitched roof, and the rest modern
        /// fronts with a flat roof. A door in the front wall, with a step, where the path arrives.
        /// </summary>
        void DrawPlaceBuilding(Rect town, int place)
        {
            var plot = PlaceBuildingPlot(town, place);
            int seed = 7100 + place * 13;
            const float height = 20f;
            bool wasOld = _oldTown, wasIndustrial = _industrial;
            _oldTown = false; _industrial = false;
            bool pub = place >= 0 && place < Venue.All.Length && Venue.All[place].Theme == VenueTheme.Pub
                || Career.IsWorkplace(place) && JobCentre.All[Career.WorkplaceJob(place)].Workplace.Contains("Inn");
            bool docks = Career.IsWorkplace(place) && JobCentre.All[Career.WorkplaceJob(place)].Workplace.Contains("Dock");
            var at = TownMap.PositionOf(place);
            bool oldQuarter = at.x < -0.012f && at.y > -0.145f && at.y < 0.385f;
            if (pub) OldBuilding(plot, seed, 1, height);
            else if (oldQuarter) OldBuilding(plot, seed, place == Career.AtMusicStore ? 0 : 2, height); // fits in with its neighbours
            else if (docks)
            {
                // The docks stand out over the harbour on a concrete wharf: a pale deck with a dark edge (its side
                // showing above the water), timber fenders and bollards along the front.
                var wharf = new Rect(plot.x - 10f, plot.y - 6f, plot.width + 20f, plot.height + 18f);
                Tile(new Rect(wharf.x + 4f, wharf.y + 8f, wharf.width, wharf.height), new Color(0.15f, 0.3f, 0.4f, 0.2f));
                Tile(new Rect(wharf.x, wharf.y + 5f, wharf.width, wharf.height), new Color(0.5f, 0.52f, 0.55f));
                Tile(wharf, new Color(0.8f, 0.8f, 0.78f));
                for (float fx = wharf.x + 8f; fx < wharf.xMax - 6f; fx += 14f)
                    Line(new Rect(fx, wharf.yMax - 1f, 4f, 6f), Palette.Wood);
                for (float bx = wharf.x + 14f; bx < wharf.xMax - 8f; bx += 28f)
                    Dot(new Rect(bx, wharf.yMax - 8f, 5f, 5f), Palette.Ink);
                _industrial = true;
                Building(new Rect(plot.x, plot.y, plot.width, plot.height - 10f), new Color(0.64f, 0.68f, 0.74f), seed, true, height);
            }
            else if (place == Career.Home) Building(plot, Palette.Peach, seed, false, 14f);
            else if (IsSkyTower(place))
            {
                // The glass office tower, four times its neighbours' height, its front wall (and door) at the plot's
                // front, centred under the pin; the pin sits on its face, below the roof.
                SkyTowerPlaza(plot);
                var foot = new Rect(plot.x + 15f, plot.yMax - 34f, 70f, 34f);
                Box(foot, SkyTowerHeight, new Color(0.56f, 0.72f, 0.84f), seed, true);
            }
            else Building(plot, PlaceBuildingColour(place), seed, true, height);
            _oldTown = wasOld; _industrial = wasIndustrial;
            // The front door, centred under the pin, with a step out to the path.
            float doorH = place == Career.Home ? 9f : 11f;
            var door = new Rect(plot.x + 44f, (docks ? plot.yMax - 10f : plot.yMax) - doorH - 1f, 12f, doorH); // under the pin, where a path from the south arrives
            var doorColour = pub ? new Color(0.45f, 0.29f, 0.2f) : new Color(0.36f, 0.44f, 0.6f);
            Line(new Rect(door.x - 2f, door.yMax, door.width + 4f, 2.5f), MapPavement);                          // the step
            Line(new Rect(door.x - 1.5f, door.y - 1.5f, door.width + 3f, door.height + 1.5f), Color.Lerp(doorColour, Palette.Ink, 0.5f));
            Line(door, doorColour);
            Line(new Rect(door.center.x - 0.5f, door.y + 1f, 1f, door.height - 1f), Color.Lerp(doorColour, Palette.Ink, 0.35f)); // double doors
            Line(new Rect(door.x + 2f, door.y + door.height * 0.55f, 1.5f, 1.5f), Palette.Butter);                // handle
        }

        static Color PlaceBuildingColour(int place)
        {
            if (place == Career.AtTownHall) return new Color(0.84f, 0.8f, 0.9f);
            if (place == Career.AtJobCentre) return Palette.Teal;
            if (place == Career.AtMusicStore) return Palette.Coral;
            if (place >= 0 && place < Venue.All.Length) return Palette.Lavender; // the Student Union
            string w = JobCentre.All[Career.WorkplaceJob(place)].Workplace;
            if (w.Contains("Café")) return Palette.Butter;
            if (w.Contains("Sorting")) return new Color(0.9f, 0.5f, 0.45f);
            if (w.Contains("Library")) return new Color(0.82f, 0.76f, 0.64f);
            return new Color(0.66f, 0.84f, 0.8f); // the supermarket
        }

        // ---- The bandstand's path: a curving gravel track across the park, not a paved strip ----

        static int BandstandIndex => System.Array.FindIndex(Venue.All, v => v.Theme == VenueTheme.ParkBandstand);
        static Vector2 BandstandPin => Venue.All[BandstandIndex].MapPosition;
        static Vector2 BandstandJoin => TownMap.PathJoin(BandstandIndex);

        /// <summary>A point on one of the bandstand's paths (town fractions): t = 0 at the bandstand, 1 at the promenade, or
        /// at the park's north gate.
        /// A gentle curve, so it wanders between the trees rather than running dead straight.</summary>
        static Vector2 BandstandCurve(float t, bool north = false)
        {
            Vector2 a = BandstandPin, d = north ? TownMap.ParkGate : BandstandJoin;
            // It swings out to one side and comes back, arriving straight down onto the promenade (so its last
            // stretch, and the flared entrance, line up).
            var b = a + new Vector2(north ? -0.012f : 0.02f, (d.y - a.y) * 0.4f);
            var c = d + new Vector2(0f, -(d.y - a.y) * 0.45f);
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }

        /// <summary>The park's north gate, where its path meets the way through to the high street.</summary>
        void DrawParkGate(Rect town)
        {
            // The park's north gate: a stone step across the path and a post with a cap either side.
            var at = new Vector2(town.x + TownMap.ParkGate.x * town.width, town.y + RY(TownMap.ParkGate.y) * town.height);
            Line(new Rect(at.x - 8f, at.y - 2f, 16f, 4f), FootEdge);
            foreach (float side in new[] { -1f, 1f })
            {
                var post = new Rect(at.x + side * 11f - 2.5f, at.y - 9f, 5f, 12f);
                Line(new Rect(post.x + 2f, post.yMax - 1f, post.width + 2f, 3f), new Color(0.2f, 0.22f, 0.3f, 0.25f));
                Line(new Rect(post.x - 1f, post.y - 1f, post.width + 2f, post.height + 2f), Color.Lerp(FootEdge, Palette.Ink, 0.5f));
                Line(post, FootPaving);
                Line(new Rect(post.x - 1.5f, post.y - 2f, post.width + 3f, 3f), Color.Lerp(FootEdge, Palette.Ink, 0.25f));
            }
        }

        const float Flare = 18f; // the bandstand path's straight, flaring last stretch onto the promenade

        /// <summary>
        /// The bandstand's paths: gravel in soft earthy colours with grassy, uneven edges and no hard outline, curving
        /// down to the promenade and up to the park's north gate, and opening out into a round gravel patch under the
        /// bandstand.
        /// </summary>
        void DrawBandstandPath(Rect town)
        {
            Vector2 P(Vector2 f) => new Vector2(town.x + f.x * town.width, town.y + RY(f.y) * town.height);
            var edge = new Color(0.55f, 0.72f, 0.48f, 0.45f);   // worn grass at the sides
            var gravel = new Color(0.86f, 0.79f, 0.62f);
            var speck = new Color(0.74f, 0.66f, 0.5f);
            float promenadeTop = town.y + RY(NorthPromenadeTop) * town.height; // the path ends exactly at the paving
            const int steps = 44;
            var end = P(BandstandCurve(1f));
            // The worn edge first, all the way along, then the gravel over it; neither goes onto the stone.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i <= steps; i++)
                {
                    var p = P(BandstandCurve(i / (float)steps));
                    float wobble = (Rand(911, i) - 0.5f) * 2.5f;
                    float r = pass == 0 ? 9f + Rand(912, i) * 2f : 6.5f;
                    if (p.y > promenadeTop - Flare - 2f) break; // the last stretch is the entrance, below
                    Dot(new Rect(p.x - r + wobble, p.y - r * 0.8f, r * 2f, r * 1.6f), pass == 0 ? edge : gravel);
                }
                for (int i = 0; i <= steps; i++)
                {
                    // The other way, up to the gate (stopping at its step).
                    var p = P(BandstandCurve(i / (float)steps, true));
                    float wobble = (Rand(921, i) - 0.5f) * 2.5f * (1f - i / (float)steps);
                    float r = pass == 0 ? 9f + Rand(922, i) * 2f : 6.5f;
                    float top = Mathf.Max(p.y - r * 0.8f, P(TownMap.ParkGate).y);
                    if (p.y + r * 0.8f > top) Dot(Rect.MinMaxRect(p.x - r + wobble, top, p.x + r + wobble, p.y + r * 0.8f), pass == 0 ? edge : gravel);
                }
                // The round patch under the bandstand, a little ragged at its rim.
                var pin = P(BandstandPin);
                // (Wider than the pin, so a ring of it shows round the pin's edge.)
                float pr = pass == 0 ? 50f : 45f;
                Dot(new Rect(pin.x - pr, pin.y - pr * 0.88f, pr * 2f, pr * 1.76f), pass == 0 ? edge : gravel);
                if (pass == 0)
                    for (int k = 0; k < 12; k++)
                    {
                        float ang = k / 12f * Mathf.PI * 2f;
                        Dot(new Rect(pin.x + Mathf.Cos(ang) * 47f - 6f, pin.y + Mathf.Sin(ang) * 41f - 5f, 12f, 10f), edge);
                    }
            }
            // The park entrance: the last stretch runs straight down and flares a little, then a stone threshold
            // the colour of the promenade's kerb, with a square end right on the paving's edge.
            // (Its worn grass edge runs down beside it, widening with it, and stops at the paving.)
            // It starts where the curve leaves off and eases across to finish centred on the step.
            float startY = promenadeTop - Flare - 4f, startX = end.x;
            for (int i = 0; i <= 200; i++)
            {
                var p = P(BandstandCurve(i / 200f));
                if (p.y >= startY) { startX = p.x; break; }
            }
            for (int pass = 0; pass < 2; pass++)
                for (float y = startY; y < promenadeTop; y += 1f)
                {
                    float u = Mathf.Clamp01((y - startY) / (promenadeTop - startY));
                    float cx = Mathf.Lerp(startX, end.x, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, u * 1.6f)));
                    float flare = Mathf.Clamp01((y - (promenadeTop - Flare)) / Flare);
                    float half = 6.5f + 3.5f * flare * flare + (pass == 0 ? 3f : 0f);
                    Line(new Rect(cx - half, y, half * 2f, 1.01f), pass == 0 ? edge : gravel);
                }
            Line(new Rect(end.x - 11f, promenadeTop - 3f, 22f, 3f), FootEdge);
            Line(new Rect(end.x - 11f, promenadeTop - 3f, 22f, 0.75f), Color.Lerp(FootEdge, Palette.Cream, 0.4f));
            // A scatter of darker specks in the gravel.
            for (int i = 0; i < 60; i++)
            {
                var p = P(BandstandCurve(Rand(913, i)));
                if (p.y > promenadeTop - 5f) continue;
                Line(new Rect(p.x + (Rand(914, i) - 0.5f) * 9f, p.y + (Rand(915, i) - 0.5f) * 6f, 1.5f, 1.5f), speck);
            }
        }

        readonly List<Rect> _roads = new List<Rect>();

        /// <summary>Queue a road: DrawRoads paints them all together.</summary>
        void Road(Rect r) => _roads.Add(r);

        /// <summary>Modern roads: pale kerbs, dark tarmac, and a dashed white line down the middle that stops
        /// at junctions. All the kerbs go down before any tarmac, so crossings don't get kerb lines through them.</summary>
        void DrawRoads()
        {
            const float kerb = 2.5f;
            // Roads that reach the edge of the map run on past it (their rounded ends out of sight), so they look
            // like they carry on out of town.
            float left = _town.x - MapMarginX * TownW, right = _town.xMax + MapMarginX * TownW;
            float top = _town.y - MapMarginY * TownH, bottom = _town.yMax + (MapMarginY + RiverExtra) * TownH;
            const float beyond = 80f;
            for (int i = 0; i < _roads.Count; i++)
            {
                var r = _roads[i];
                _roads[i] = Rect.MinMaxRect(r.xMin <= left + 1f ? r.xMin - beyond : r.xMin, r.yMin <= top + 1f ? r.yMin - beyond : r.yMin,
                    r.xMax >= right - 1f ? r.xMax + beyond : r.xMax, r.yMax >= bottom - 1f ? r.yMax + beyond : r.yMax);
            }
            foreach (var r in _roads) Pill(new Rect(r.x - kerb, r.y - kerb, r.width + 2f * kerb, r.height + 2f * kerb), MapKerb);
            foreach (var r in _roads) Pill(r, MapRoad);
            const float dash = 16f, gap = 12f, thick = 3f;
            for (int i = 0; i < _roads.Count; i++)
            {
                var r = _roads[i];
                bool across = r.width > r.height;
                float start = across ? r.xMin : r.yMin, end = across ? r.xMax : r.yMax;
                for (float d = start + 10f; d + dash < end - 10f; d += dash + gap)
                {
                    var m = across ? new Rect(d, r.center.y - thick / 2f, dash, thick) : new Rect(r.center.x - thick / 2f, d, thick, dash);
                    bool inJunction = false;
                    for (int j = 0; j < _roads.Count && !inJunction; j++)
                    {
                        var o = _roads[j];
                        if (j != i && m.xMax > o.xMin - 6f && m.xMin < o.xMax + 6f && m.yMax > o.yMin - 6f && m.yMin < o.yMax + 6f) inJunction = true;
                    }
                    if (!inJunction) Line(m, MapLane);
                }
            }
            _drawnRoads.Clear();
            _drawnRoads.AddRange(_roads);
            _roads.Clear();
        }

        readonly List<Rect> _drawnRoads = new List<Rect>(); // this frame's roads, for paths to meet their edge
        readonly List<Rect> _keepClear = new List<Rect>();   // paths and squares no building may stand on
        readonly List<Rect> _crowdBlocked = new List<Rect>(); // this frame's buildings, gardens and car parks (no crowds there)
        readonly List<(Rect r, float foot)> _treesNow = new List<(Rect, float)>();

        /// <summary>Hovering a place shows the way there along the roads, as a dotted line.</summary>
        void DrawRoutePreview(Rect town)
        {
            DrawOrderedRoutes(town);
            if (Travelling || _session.ControlledOnTheRoad || _choice != null || _hoverPlace == int.MinValue || _hoverPlace == _session.ControlledLocation) return;
            var way = TownMap.Route(_session.ControlledLocation, _hoverPlace);
            // The same way the hero will go, round the curve of the bandstand's path.
            var route = new List<Vector2> { way[0] };
            for (int i = 1; i < way.Count; i++)
            {
                if (OnBandstandPath(way[i - 1], way[i], out bool fromPin, out bool north))
                    for (int k = 1; k < 8; k++) route.Add(BandstandCurve(fromPin ? k / 8f : 1f - k / 8f, north));
                route.Add(way[i]);
            }
            float length = TownMap.RouteLength(route);
            for (float d = 0.03f; d < length - 0.03f; d += 0.025f)
            {
                var p = TownMap.PointAlong(route, d);
                Dot(new Rect(town.x + p.x * town.width - 7, town.y + RY(p.y) * town.height - 7, 14, 14), Palette.Cream);
                Dot(new Rect(town.x + p.x * town.width - 5, town.y + RY(p.y) * town.height - 5, 10, 10), TitleColor);
            }

            // (Just the dotted route: the place's tooltip says how far it is.)
        }

        /// <summary>A small house pin for home (not clickable: use Rest or Sleep).</summary>
        void DrawHomePin(Rect map)
        {
            var centre = new Vector2(map.x + HomeMapPosition.x * map.width, map.y + RY(HomeMapPosition.y) * map.height);
            const float size = 56;
            var body = new Rect(centre.x - size / 2, centre.y - size / 2 + 8, size, size - 8);
            Pill(new Rect(body.x + 3, body.y + 6, body.width, body.height), new Color(0.24f, 0.26f, 0.34f, 0.2f));
            Pill(new Rect(body.x - 5, body.y - 5, body.width + 10, body.height + 10), Palette.Cream);
            Pill(body, Palette.Peach);
            var old = GUI.color;
            GUI.color = Palette.AwningRed;
            // The triangle texture points down, so draw it flipped for a roof.
            GUI.DrawTextureWithTexCoords(new Rect(centre.x - size / 2 - 8, centre.y - size / 2 - 18, size + 16, 30), PlaceholderArt.Triangle.texture, new Rect(0f, 1f, 1f, -1f));
            GUI.color = old;
            Pill(new Rect(centre.x - 9, body.yMax - 24, 18, 24), Palette.Ink); // door

            string status = Capital(WalkText(Career.Home));
            bool hover = _mouseInMap && new Rect(centre.x - 80, centre.y - 50, 160, 160).Contains(Event.current.mousePosition);
            if (hover) _hoverPlace = Career.Home;
            if (hover) PointAtPlace(Career.Home, centre, size, "Home", status);

            if (!Travelling && _choice == null && (_mapClick = MapClick(new Rect(centre.x - 80, centre.y - 50, 160, 160))) != 0)
                TravelThen(Career.Home, _session.GoHome, _mapClick == 2);
        }

        /// <summary>How far the hero's feet are above a place's pin when they're there: below its middle, so their badge sits
        /// right over its icon (standing above it put them in the river at The Docks).</summary>
        const float OverPin = -32f;

        // The hero blinks softly when the map opens, so you can spot where you are.
        const float BlinkSeconds = 3f, BlinkEvery = 1f, BlinkFaintest = 0.15f;
        bool _blinkWaits;          // the map's just opened: the blink's still to come
        int _blinkReadyFrame = -1; // the first frame the map was in plain view
        float _blinkFrom = float.NegativeInfinity;

        /// <summary>
        /// How solid the hero's badge is this frame: it fades out and back three times once the map's in plain view (after
        /// any pause to paint it, and not behind the set summary or a popup), then stays solid. Setting off ends it.
        /// </summary>
        float HeroBlink()
        {
            if (Travelling)
            {
                _blinkWaits = false;
                _blinkFrom = float.NegativeInfinity;
                return 1f;
            }
            if (_blinkWaits)
            {
                if (_mapInert || Passing || _session.ShowLastSetSummary || Event.current.type != EventType.Repaint) return 1f;
                if (_blinkReadyFrame < 0) _blinkReadyFrame = Time.frameCount;
                // (A frame that took long to come was the map being painted: start from one that didn't.)
                if (Time.frameCount == _blinkReadyFrame || Time.unscaledDeltaTime > 0.3f && Time.frameCount < _blinkReadyFrame + 5) return 1f;
                _blinkWaits = false;
                _blinkFrom = Time.unscaledTime;
            }
            float t = Time.unscaledTime - _blinkFrom;
            if (t >= BlinkSeconds) return 1f;
            float faint = 0.5f - 0.5f * Mathf.Cos(t / BlinkEvery * 2f * Mathf.PI);
            return Mathf.Lerp(1f, BlinkFaintest, faint * faint * (3f - 2f * faint));
        }

        /// <summary>The busker as a little figure over the pin where they are, walking when travelling. The venue's icon
        /// peeps out beside them, so you can still see which it is.</summary>
        void DrawHero(Rect map)
        {
            Vector2 at;
            float bob = 0f, lift = OverPin, minute = 0f;
            bool arrived = false, onTrain = false;
            if (HeroTravelling && !OneJourney)
            {
                at = Follow(Career.HeroWalk, null, out minute, out float left, out onTrain);
                bob = onTrain || !_session.Running ? 0f : Mathf.Abs(Mathf.Sin(Time.unscaledTime * 16f)) * 6f;
                lift = Mathf.Lerp(OverPin, 12f, Mathf.Clamp01(Mathf.Min(minute, left) / 4f));
            }
            else if (HeroTravelling)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - _travelStart) / _travelDuration);
                float eased = t * t * (3f - 2f * t);
                minute = MinuteAtProgress(eased);
                at = JourneyAt(minute, out onTrain);
                bob = onTrain ? 0f : Mathf.Abs(Mathf.Sin((Time.unscaledTime - _travelStart) * 16f)) * 6f;
                arrived = t >= 1f;
                // Over the pin at each end; feet on the road in between.
                float fromEnd = Mathf.Min(minute, _travelMinutes - minute);
                lift = Mathf.Lerp(OverPin, 12f, Mathf.Clamp01(fromEnd / 4f));
            }
            else
            {
                at = MapPositionOf(Career.Location);
            }

            if (onTrain) DrawTrain(map, minute);

            var feet = new Vector2(map.x + at.x * map.width, map.y + RY(at.y) * map.height - lift - bob);
            Dot(new Rect(feet.x - 22, feet.y + bob - 6, 44, 12), new Color(0.24f, 0.26f, 0.34f, 0.25f)); // shadow
            _heroBadge = Travelling ? Rect.zero : new Rect(feet.x - 30, feet.y - 62, 60, 62);
            bool hover = OverHero(Event.current.mousePosition) && !Passing;
            _fade = HeroBlink();
            if (hover) Dot(new Rect(feet.x - 34, feet.y - 66, 68, 68), Palette.Coral);                // hover ring: click for profile
            Dot(new Rect(feet.x - 30, feet.y - 62, 60, 60), Palette.Cream);                              // badge
            // The busker with their guitar, from dots and plain rectangles only (a 9-sliced pill gets squashed
            // at this size: that's what made the hair an orange block).
            float fx = feet.x, fy = feet.y + 4f;
            DrawMapMusician(fx, fy, Career.Instrument, Palette.BuskerShirt, Palette.Skin[0], Palette.Hair[0], false);
            _fade = 1f;
            if (!HeroTravelling && Career.Location >= 0 && Career.Location < Venue.All.Length)
            {
                var venue = Venue.All[Career.Location];
                DrawPinBadges(Career.Location, new Vector2(feet.x, feet.y - 32f), 68f);
                var badge = HeroVenueIcon(feet);
                Dot(new Rect(badge.x - 3f, badge.y - 3f, badge.width + 6f, badge.height + 6f), Palette.Cream);
                Dot(badge, VenueColor(venue.Theme));
                DrawVenueIcon(venue, new Rect(badge.x + 4f, badge.y + 4f, badge.width - 8f, badge.height - 8f));
            }
            if (arrived) FinishTravel();
        }

        void FinishTravel()
        {
            var arrive = _travelArrive;
            _travelArrive = null;
            arrive();
        }

        /// <summary>A musician on the map with their instrument, standing with their feet at this point: the hero, or one of the band.</summary>
        void DrawMapMusician(float fx, float fy, Instrument plays, Color shirt, Color skin, Color hair, bool longHair)
        {
            Line(new Rect(fx - 8, fy - 16, 6, 14), Palette.UiText);                // legs
            Line(new Rect(fx + 2, fy - 16, 6, 14), Palette.UiText);
            if (longHair) Dot(new Rect(fx - 13, fy - 59, 26, 30), hair);
            Dot(new Rect(fx - 12, fy - 38, 24, 26), shirt);                        // body
            Dot(new Rect(fx - 12, fy - 60, 24, 22), hair);                         // a mop
            Dot(new Rect(fx - 10, fy - 56, 20, 20), skin);                         // face
            Dot(new Rect(fx - 11, fy - 60, 22, 9), hair);                          // fringe
            if (plays == Instrument.Drums)
            {
                // A drum held at the waist (seen from the front): red shell, cream head, with a stick in each hand.
                Dot(new Rect(fx - 15, fy - 30, 30, 20), new Color(0.6f, 0.17f, 0.15f));   // rim/shadow
                Line(new Rect(fx - 14, fy - 24, 28, 10), new Color(0.78f, 0.24f, 0.22f)); // shell
                Dot(new Rect(fx - 14, fy - 19, 28, 10), new Color(0.78f, 0.24f, 0.22f));  // shell bottom
                Dot(new Rect(fx - 14, fy - 31, 28, 12), Palette.Cream);                  // head
                for (int i = 0; i <= 6; i++)
                {
                    float t = i / 6f;
                    Dot(new Rect(fx - 16 + 9 * t - 1.5f, fy - 38 + 10 * t - 1.5f, 3, 3), Palette.GuitarNeck); // left stick
                    Dot(new Rect(fx + 16 - 9 * t - 1.5f, fy - 38 + 10 * t - 1.5f, 3, 3), Palette.GuitarNeck); // right stick
                }
            }
            else if (plays == Instrument.Bass) DrawMapBass(fx, fy);
            else if (plays == Instrument.Keyboard) DrawMapKeyboard(fx, fy, skin);
            else
            {
                // Guitar held the way a right-handed player holds it, seen from the front: the body on their right
                // hip (our left), the neck pointing up past their left shoulder. The body has a dark rim so it
                // stands out against any shirt, and the neck runs over it into the sound hole so the two join.
                // (The neck is a chain of small dots, not a rotated bar: rotating inside the scaled, scrolled map
                // group put the bar in the wrong place.)
                // Two round bouts laid along the neck's line (so the body lines up with the neck without rotating).
                var lowerBout = new Vector3(fx - 8.2f, fy - 20.3f, 9f);
                var upperBout = new Vector3(fx - 2.5f, fy - 27.2f, 6.5f);
                foreach (var bout in new[] { lowerBout, upperBout })                   // rim
                    Dot(new Rect(bout.x - bout.z - 1.6f, bout.y - bout.z - 1.6f, 2 * (bout.z + 1.6f), 2 * (bout.z + 1.6f)), Palette.GuitarNeck);
                foreach (var bout in new[] { lowerBout, upperBout })
                    Dot(new Rect(bout.x - bout.z, bout.y - bout.z, 2 * bout.z, 2 * bout.z), Palette.Guitar);
                for (int i = 0; i <= 14; i++)
                {
                    float t = i / 14f;
                    Dot(new Rect(fx - 6 + 20 * t - 2, fy - 23 - 24 * t - 2, 4, 4), Palette.GuitarNeck);
                }
                Dot(new Rect(fx + 11.5f, fy - 51, 6, 7), Palette.GuitarNeck);         // headstock
                Dot(new Rect(fx - 8.6f, fy - 25.6f, 5.2f, 5.2f), Palette.UiText);      // sound hole
            }
        }

        /// <summary>The hero's keyboard on the map: on its crossed stand in front of them, with a hand on each half.</summary>
        void DrawMapKeyboard(float fx, float fy, Color skin)
        {
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f;
                Dot(new Rect(fx - 11f + 22f * t - 1.5f, fy - 17f + 15f * t - 1.5f, 3f, 3f), new Color(0.6f, 0.63f, 0.7f));
                Dot(new Rect(fx + 11f - 22f * t - 1.5f, fy - 17f + 15f * t - 1.5f, 3f, 3f), new Color(0.6f, 0.63f, 0.7f));
            }
            Line(new Rect(fx - 21f, fy - 29f, 42f, 13f), Palette.UiText);
            Line(new Rect(fx - 19f, fy - 27.5f, 38f, 6.5f), Palette.Cream);
            Line(new Rect(fx - 19f, fy - 19f, 38f, 1.5f), Palette.Coral);
            for (int i = 1; i < 10; i++)
                if (i != 3 && i != 7) Line(new Rect(fx - 19f + i * 3.8f - 1f, fy - 25f, 2f, 4f), Palette.UiText);
            Dot(new Rect(fx - 13f, fy - 31f, 7f, 6f), skin);
            Dot(new Rect(fx + 6f, fy - 31f, 7f, 6f), skin);
        }

        /// <summary>The hero's bass on the map, from dots like the guitar: a slim solid body with a horn above and below the
        /// neck, and a longer neck with its tuners along the headstock.</summary>
        void DrawMapBass(float fx, float fy)
        {
            // Along the neck from the body's foot (0) to the headstock (1), with d pixels off to its upper side.
            Vector2 At(float t, float d) => new Vector2(fx - 13f + 31f * t - 0.77f * d, fy - 17f - 37f * t - 0.64f * d);
            void Spot(Vector2 at, float r, Color c) => Dot(new Rect(at.x - r, at.y - r, 2f * r, 2f * r), c);
            (float t, float d, float r)[] body = { (0f, 0f, 6.5f), (0.12f, 0f, 6.5f), (0.24f, 3.5f, 3.6f), (0.34f, 4.5f, 2.6f), (0.22f, -3.5f, 3.6f), (0.29f, -4.5f, 2.6f) };
            foreach (var (t, d, r) in body) Spot(At(t, d), r + 1.6f, Color.Lerp(Palette.Bass, Palette.Ink, 0.5f));
            foreach (var (t, d, r) in body) Spot(At(t, d), r, Palette.Bass);
            for (int i = 0; i <= 18; i++) Spot(At(0.12f + 0.88f * i / 18f, 0f), 1.8f, Palette.GuitarNeck);
            for (int i = 0; i < 4; i++) Spot(At(0.9f + 0.055f * i, 3f), 1.2f, Palette.Coin);
            for (int i = 0; i <= 3; i++) Spot(At(0.9f + 0.055f * i, 0.5f), 2.6f, Palette.GuitarNeck);
            Spot(At(0.1f, 0f), 2f, Palette.UiText); // pickup
        }

        /// <summary>"Open till 5pm", or round the clock in test mode.</summary>
        static string OpenTill(int closeHour) => Career.TestMode ? "Open 24h" : $"Open till {GameClock.FormatHour(closeHour)}";

        Rect _heroBadge;
        /// <summary>The small copy of the venue's icon beside the hero, from where their feet are.</summary>
        static Rect HeroVenueIcon(Vector2 feet) => new Rect(feet.x - 42f, feet.y - 22f, 30f, 30f);
        /// <summary>On the hero's round badge, but not the venue's icon beside them (that opens the venue, as the rest of the pin does).</summary>
        bool OverHero(Vector2 at) =>
            _heroBadge.width > 0f && Vector2.Distance(at, new Vector2(_heroBadge.center.x, _heroBadge.y + 30f)) <= 30f &&
            !(Career.Location >= 0 && Career.Location < Venue.All.Length && HeroVenueIcon(new Vector2(_heroBadge.center.x, _heroBadge.yMax)).Contains(at));
        Vector2 _mapOrigin;
        bool _profileOpen;

        /// <summary>The hero's profile: who they are, how they're doing, their attributes and styles.</summary>
        /// <summary>Why the bars are falling faster, when energy, food or sleepiness is past the mark on its bar ("" when none is).</summary>
        static string WearingDownText
        {
            get
            {
                string low = Career.Hungry && Career.LowEnergy ? "low energy and food" : Career.Hungry ? "low food" : Career.LowEnergy ? "low energy" : "";
                if (Career.Sleepy) return (low == "" ? "very sleepy" : "very sleepy, " + low) + ": everything drops faster";
                return low == "" ? "" : low + ": happiness and health drop faster";
            }
        }

        /// <summary>
        /// The needs and inspiration as a row of meters (name above, bar below, no numbers), each with faint ticks where a
        /// penalty starts, and how fast happiness and health are falling. The hero's on the profile, or a band member's.
        /// </summary>
        void DrawNeedMeters(Rect area, BandMember member = null)
        {
            var m = member;
            float energy = m?.Energy ?? Career.Energy, food = m?.Fullness ?? Career.Fullness, sleepiness = m?.Sleepiness ?? Career.Sleepiness,
                happiness = m?.Happiness ?? Career.Happiness, health = m?.Health ?? Career.Health, inspiration = m?.Inspiration ?? Career.Inspiration;
            bool sleepy = m?.Sleepy ?? Career.Sleepy;
            (string name, float fill, Color colour, float[] ticks)[] needs =
            {
                ("Energy", energy / Career.MaxEnergy,
                    energy < Career.TiredThreshold ? Palette.Coral : Palette.Leaf, new[] { Career.TiredThreshold / Career.MaxEnergy }),
                ("Food", food / Career.MaxFullness,
                    food < Career.HungryThreshold ? Palette.Coral : Palette.Butter, new[] { Career.HungryThreshold / Career.MaxFullness }),
                ("Sleepiness", sleepiness / 100f,
                    sleepy ? Palette.Coral : Palette.Lavender, new[] { Career.GrumpyFrom / 100f }),
                ("Happiness", happiness / Career.MaxHappiness,
                    happiness < Career.LowHappiness ? Palette.Coral : happiness >= Career.HighHappiness ? Palette.Heart : Palette.Peach, new[] { Career.LowHappiness / 100f, Career.HighHappiness / 100f }),
                ("Health", health / Career.MaxHealth,
                    health < Career.UnwellHealth ? Palette.Coral : Palette.Teal, new[] { Career.UnwellHealth / 100f, Career.TooIllHealth / 100f }),
                ("Inspiration", inspiration / Career.MaxInspiration, InspirationColourAt(inspiration), new[] { Career.LowInspiration / Career.MaxInspiration, Career.PlainInspiration / Career.MaxInspiration }),
            };
            const float gap = 24f;
            float cw = (area.width - gap * (needs.Length - 1)) / needs.Length;
            for (int i = 0; i < needs.Length; i++)
            {
                var n = needs[i];
                float cx = area.x + i * (cw + gap);
                GUI.Label(new Rect(cx, area.y, cw, 24), $"<b>{n.name}</b>", _small);
                float drop = n.name == "Happiness" ? m?.HappinessDrop() ?? Career.HappinessDrop() : n.name == "Health" ? m?.HealthDrop() ?? Career.HealthDrop() : 0f;
                string falling = drop > 0f ? $"-{drop:0}/hour" : i < 2 && sleepy ? $"drops x{Career.SleepyDrainFactor:0.#}" : "";
                if (falling != "") GUI.Label(new Rect(cx, area.y, cw, 24), $"<color={WorseColour}>{falling}</color>", new GUIStyle(_small) { alignment = TextAnchor.MiddleRight });
                var bar = new Rect(cx, area.y + 26, cw, 16);
                Pill(bar, Card);
                FillBar(bar, Mathf.Clamp01(n.fill), n.colour);
                foreach (float t in n.ticks)
                    Line(new Rect(bar.x + bar.width * t, bar.y - 3, 2, bar.height + 6), Palette.UiTextSoft);
            }
        }

        void DrawProfile()
        {
            var panel = Panel(1300, 970);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 22;
            GUI.Label(new Rect(x, y, w, 56), $"{Career.BuskerName}'s profile", _title);
            if (Button(new Rect(panel.xMax - 44 - 200, y + 2, 200, 52), "Close", ButtonTeal, true))
                _profileOpen = false;
            y += 60;
            string jobs = Career.Jobs.Count == 0 ? "no job" : string.Join(", ", Career.Jobs.Select(id => JobCentre.All[id].Title.ToLowerInvariant()));
            GUI.Label(new Rect(x, y, w, 30), $"Age {Career.BuskerAge}   ·   street musician ({jobs})   ·   plays {Instruments.NameOf(Career.Instrument)}   ·   started out playing {Career.StartingGenre}", _small);
            y += 40;

            // Career numbers.
            (string value, string label)[] stats =
            {
                ($"{Career.Fans}", "fans"),
                ($"{Career.SetsPlayed}", "sets played"),
                ($"{Money.Text(Career.Cash)}", "cash"),
                ($"{Career.Clippings.Count}", "news stories"),
                ($"{Genres.All.Count(Career.Knows)}", "styles known"),
            };
            float gap = 12, cw = (w - gap * (stats.Length - 1)) / stats.Length;
            for (int i = 0; i < stats.Length; i++)
            {
                var r = new Rect(x + i * (cw + gap), y, cw, 74);
                Pill(r, Card);
                GUI.Label(new Rect(r.x, r.y + 6, r.width, 36), stats[i].value, _statNumber);
                GUI.Label(new Rect(r.x, r.y + 42, r.width, 26), stats[i].label, _statLabel);
            }
            y += 86;

            // Condition: a meter for each need, and what they do to the powers right now.
            var effects = new List<string>();
            if (Career.WornOut) effects.Add($"worn out: powers -{Mathf.RoundToInt((1f - Career.WornOutFactor) * 100)}%");
            if (Career.Energy < Career.TiredThreshold) effects.Add($"tired: strumming -{Mathf.RoundToInt((1f - Career.TiredFactor) * 100)}%");
            if (Career.Hungry) effects.Add($"hungry: strumming -{Mathf.RoundToInt((1f - Career.HungerFactor) * 100)}%");
            if (Career.Grumpy) effects.Add($"grumpy: powers -{Mathf.RoundToInt((1f - Career.GrumpyPowerFactor) * 100)}%");
            if (Career.Unwell) effects.Add($"unwell: powers -{Mathf.RoundToInt((1f - Career.UnwellPowerFactor) * 100)}%" + (Career.TooIll ? ", too ill to play" : ""));
            if (Career.FeelingLow) effects.Add($"feeling low: powers -{Mathf.RoundToInt((1f - Career.LowPowerFactor) * 100)}%");
            if (WearingDownText != "") effects.Add(WearingDownText);
            GUI.Label(new Rect(x, y, w, 34), "<b>Condition</b>", _text);
            GUI.Label(new Rect(x + 170, y + 4, w - 170, 30), (Career.InGreatSpirits ? $"great spirits: powers +{Mathf.RoundToInt((Career.HappyPowerFactor - 1f) * 100)}%   ·   " : "") +
                (effects.Count == 0 ? "<b>on top form</b>: no penalties" : $"<color=#B03A2E>{string.Join(", ", effects)}</color>"), _small);
            y += 38;
            DrawNeedMeters(new Rect(x, y, w, 44));
            y += 54;

            y = DrawProfileAttributes(x, y, w);
            y = DrawProfileSkills(x, y, w);

            // Inventory: items in the first slots, then any police fine tickets (these don't use up item slots).
            GUI.Label(new Rect(x, y, w, 34), $"<b>Equipment</b>", _text);
            string finesText = Career.Fines.Count == 0 ? "" : $"   ·   {Career.Fines.Count} fine ticket{(Career.Fines.Count == 1 ? "" : "s")}, £{Career.FinesOwed}: pay at the Town Hall";
            GUI.Label(new Rect(x + 160, y + 2, w - 160, 30), (Career.Inventory.Count == 0 ? "Nothing yet: buy instruments and gear at the music store." :
                $"{Career.Inventory.Count}/{Career.InventorySlots} slots used" + (Career.Owns(Busker.ChairItem) ? $"   ·   Folding chair: press C by it to sit (range -{Mathf.RoundToInt((1f - Busker.SittingRangeFactor) * 100)}%, +{Busker.SittingEnergyPerSet:0} energy a set)" : "")) + finesText, _small);
            y += 40;
            float sg = 10, sw = Mathf.Min(120f, (w - sg * (Career.InventorySlots - 1)) / Career.InventorySlots);
            int slots = Mathf.Max(Career.InventorySlots, Career.Inventory.Count + Career.Fines.Count);
            var ticketStyle = new GUIStyle(Centred(_small)) { fontSize = 15 };
            for (int i = 0; i < slots; i++)
            {
                var slot = new Rect(x + (i % Career.InventorySlots) * (sw + sg), y + (i / Career.InventorySlots) * 80, sw, 70);
                int fine = i - Career.Inventory.Count;
                if (i < Career.Inventory.Count)
                {
                    string item = Career.Inventory[i];
                    if (Instruments.FromItem(item) is Instrument inst)
                    {
                        // An instrument: the one being played is outlined, and a click plays another.
                        bool playing = inst == Career.Instrument;
                        if (playing) Pill(new Rect(slot.x - 4, slot.y - 4, slot.width + 8, slot.height + 8), Palette.Ink);
                        bool can = !playing && _session.CanSwitchInstrument;
                        if (Button(slot, $"<size=17>{item}</size>\n<size=14>{(playing ? "playing" : can ? "play this" : "after the set")}</size>", playing ? Palette.Butter : Card, can))
                            _session.SwitchInstrument(inst);
                        continue;
                    }
                    Pill(slot, Card);
                    GUI.Label(slot, item, Centred(_small));
                }
                else if (fine >= 0 && fine < Career.Fines.Count)
                {
                    // A fine ticket: yellow with a red band, like the one left on the ground by the guitar case.
                    var f = Career.Fines[fine];
                    Pill(slot, new Color(0.98f, 0.86f, 0.36f));
                    Line(new Rect(slot.x + 8, slot.y + 6, slot.width - 16, 6), new Color(0.75f, 0.2f, 0.16f));
                    string due = f.Overdue ? "<color=#B03A2E><b>OVERDUE</b></color>"
                        : $"by {GameClock.ShortDayNames[f.DueDay % 7]}, day {f.DueDay + 1}";
                    GUI.Label(new Rect(slot.x, slot.y + 10, slot.width, slot.height - 10), $"<b>£{f.Amount} fine</b>\n{due}", ticketStyle);
                }
                else
                {
                    Pill(slot, Card);
                    GUI.Label(slot, "<color=#5F6472>empty</color>", Centred(_small));
                }
            }
            DrawStatTip();
        }

        /// <summary>The week ahead: when each venue is open (or busy, for those that never close), with today highlighted.</summary>
        void DrawCalendar(Rect area)
        {
            Pill(area, Card);
            float labelW = 86f; // a column of icons (the place's map pin), named on hover
            float colW = (area.width - labelW - 40f) / 7f;
            float top = area.y + 24f;
            int today = GameClock.Weekday;
            // Which venues get a row: all of them, or (filtered) only those you hold a permit for this week.
            var venueRows = new List<int>();
            for (int i = 0; i < Venue.All.Length; i++)
            {
                bool mine = false;
                foreach (var p in Career.Permits)
                    if (p.VenueIndex == i && p.Day >= GameClock.DayIndex && p.Day < GameClock.DayIndex + 7) mine = true;
                if (!_calendarMineOnly || mine) venueRows.Add(i);
            }
            bool townHallRow = !_calendarMineOnly;
            int rowCount = venueRows.Count + (townHallRow ? 1 : 0) + 1;
            // Venues plus the Town Hall and shifts rows, squeezed to fit as more venues are added.
            float rowH = Mathf.Min(84f, (area.height - 76f - 24f - 70f) / (Venue.All.Length + 2));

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

            for (int r = 0; r < venueRows.Count; r++)
            {
                int i = venueRows[r];
                var v = Venue.All[i];
                float y = top + 76 + r * rowH;
                CalendarRowIcon(new Rect(area.x + 20, y, labelW - 12, rowH - 12), VenueColor(v.Theme), v, null,
                    v.Theme == VenueTheme.StationUnderpass ? v.Name.Substring(0, 1) : null, $"<b>{v.Name}</b>\n<size=16>{(v.AlwaysOpen ? $"open any time, {v.HoursLabel(GameClock.Weekday).ToLower()}" : v.HoursText(GameClock.Weekday))} today</size>");

                for (int d = 0; d < 7; d++)
                {
                    int weekday = (today + d) % 7;
                    bool closed = v.IsClosedAllDay(weekday);
                    var cell = new Rect(area.x + 20 + labelW + d * colW, y, colW - 8, rowH - 12);
                    bool quiet = v.IsOffPeakAllDay(weekday);
                    Pill(cell, closed ? Disabled : Color.Lerp(VenueColor(v.Theme), Palette.Cream, quiet ? 0.85f : 0.6f));

                    // Permits you hold for this venue on this day.
                    var slots = new System.Text.StringBuilder();
                    foreach (var p in Career.Permits)
                        if (p.VenueIndex == i && p.Day == GameClock.DayIndex + d)
                            slots.Append(slots.Length == 0 ? "" : ", ").Append(p.Hours == 1 ? GameClock.FormatHour(p.StartHour) : GameClock.FormatHours(p.StartHour, p.StartHour + p.Hours));
                    if (slots.Length > 0)
                    {
                        GUI.Label(new Rect(cell.x, cell.y + 4, cell.width, 34), v.HoursText(weekday), Centred(_small));
                        var badge = new Rect(cell.x + 8, cell.yMax - 36, cell.width - 16, 30);
                        Pill(badge, Palette.Coral);
                        GUI.Label(badge, $"<size=16><b>Permit {slots}</b></size>", _textCentre);
                    }
                    else
                        GUI.Label(cell, v.HoursText(weekday), Centred(closed || quiet ? _small : _text));
                }
            }

            // The Town Hall's own hours.
            if (townHallRow)
            {
                float y = top + 76 + venueRows.Count * rowH;
                CalendarRowIcon(new Rect(area.x + 20, y, labelW - 12, rowH - 12), Palette.Butter, null, PlaceholderArt.TownHall, null,
                    $"<b>{TownHall.Name}</b>\n<size=16>where you buy permits</size>");
                for (int d = 0; d < 7; d++)
                {
                    int weekday = (today + d) % 7;
                    bool closed = TownHall.Hours[weekday].open == TownHall.Hours[weekday].close;
                    var cell = new Rect(area.x + 20 + labelW + d * colW, y, colW - 8, rowH - 12);
                    Pill(cell, closed ? Disabled : Color.Lerp(Palette.Butter, Palette.Cream, 0.6f));
                    GUI.Label(cell, TownHall.HoursText(weekday), Centred(closed ? _small : _text));
                }
            }

            // Your work shifts, from the jobs you hold.
            {
                float y = top + 76 + (rowCount - 1) * rowH;
                CalendarRowIcon(new Rect(area.x + 20, y, labelW - 12, rowH - 12), Palette.Teal, null, PlaceholderArt.Briefcase, null,
                    $"<b>Your shifts</b>\n<size=16>{(Career.Jobs.Count == 0 ? "no job yet" : "your work")}</size>");
                for (int d = 0; d < 7; d++)
                {
                    int weekday = (today + d) % 7;
                    var shifts = new System.Text.StringBuilder();
                    foreach (int id in Career.Jobs)
                    {
                        var job = JobCentre.All[id];
                        if (job.WorksOn(weekday))
                            shifts.Append(shifts.Length == 0 ? "" : "\n").Append(job.Title).Append(' ').Append(job.HoursText);
                    }
                    var cell = new Rect(area.x + 20 + labelW + d * colW, y, colW - 8, rowH - 12);
                    Pill(cell, shifts.Length > 0 ? Color.Lerp(Palette.Leaf, Palette.Cream, 0.55f) : Palette.Cream);
                    if (shifts.Length > 0) GUI.Label(cell, $"<size=15>{shifts}</size>", _textCentre);
                }
            }

            if (_calendarMineOnly && venueRows.Count == 0)
                GUI.Label(new Rect(area.x + 20, top + 76 + rowH * 0.5f, area.width - 40, 34), "No permits this week.", Centred(_small));

            float footY = top + 76 + (Venue.All.Length + 2) * rowH + 4;
            GUI.Label(new Rect(area.x + 24, footY, area.width - 48 - 330, 60),
                "The week ahead, with permits in coral and work shifts in green. Outdoor places never close: these are their peak hours. Busiest: the underpasses at rush hour (7-10, 4-6pm), " +
                "the Market 11am-3pm, the Park in the afternoon, the Riverside in the evening, and the Docks while a ship is in (9:20am-12pm, 3:20-6pm).", _small);
            if (Button(new Rect(area.xMax - 24 - 310, footY + 4, 310, 50), _calendarMineOnly ? "Show everything" : "Only permits and jobs",
                    _calendarMineOnly ? Palette.Coral : Palette.Butter, true))
                _calendarMineOnly = !_calendarMineOnly;

            // The hovered row's name, beside its icon.
            if (_calendarTip != null)
            {
                float tw = Mathf.Max(_text.CalcSize(new GUIContent(_calendarTip.Split('\n')[0])).x, 200f) + 36f;
                var tip = new Rect(_calendarTipAt.x + 10f, _calendarTipAt.y - 4f, tw, 64f);
                Pill(new Rect(tip.x + 3f, tip.y + 5f, tip.width, tip.height), new Color(0.24f, 0.26f, 0.34f, 0.16f));
                Pill(tip, Palette.Cream);
                GUI.Label(new Rect(tip.x + 18f, tip.y + 4f, tip.width - 24f, tip.height - 8f), _calendarTip, _text);
                _calendarTip = null;
            }
        }

        string _calendarTip;
        Vector2 _calendarTipAt;

        /// <summary>
        /// A calendar row's label: a small copy of the place's map pin (a venue's icon on its colour, or a picture
        /// for the Town Hall and your shifts), with a letter in the corner to tell the look-alike underpasses apart.
        /// Hovering shows the full name and a second line.
        /// </summary>
        void CalendarRowIcon(Rect cell, Color colour, Venue venue, Texture2D picture, string letter, string tip)
        {
            float size = Mathf.Min(cell.width, cell.height);
            var badge = new Rect(cell.x + (cell.width - size) / 2f, cell.y + (cell.height - size) / 2f, size, size);
            bool hover = cell.Contains(Event.current.mousePosition);
            if (hover) { _calendarTip = tip; _calendarTipAt = new Vector2(badge.xMax, badge.y); }
            Dot(new Rect(badge.x + 2f, badge.y + 4f, size, size), new Color(0.24f, 0.26f, 0.34f, 0.18f));
            Dot(new Rect(badge.x - 3f, badge.y - 3f, size + 6f, size + 6f), Palette.Cream);
            Dot(badge, hover ? Color.Lerp(colour, Color.white, 0.25f) : colour);
            var inner = new Rect(badge.x + size * 0.16f, badge.y + size * 0.16f, size * 0.68f, size * 0.68f);
            if (venue != null) DrawVenueIcon(venue, inner);
            else if (picture != null) GUI.DrawTexture(inner, picture);
            if (letter != null)
            {
                var tag = new Rect(badge.xMax - 20f, badge.yMax - 20f, 24f, 24f);
                Dot(tag, Palette.Ink);
                GUI.Label(tag, $"<size=15><color=#FFF8EC><b>{letter}</b></color></size>", Centred(_small));
            }
        }

        static Rect Sub(Rect r, float x, float y, float w, float h)
        {
            // On the town map, heights go through the river's stretch (RY), so the river is wider than the
            // fractions say and everything south of it moves down to make room.
            if (r.Equals(_townStatic))
            {
                float y0 = RY(y), y1 = RY(y + h);
                return new Rect(r.x + x * r.width, r.y + y0 * r.height, w * r.width, (y1 - y0) * r.height);
            }
            return new Rect(r.x + x * r.width, r.y + y * r.height, w * r.width, h * r.height);
        }

        const float RiverExtra = TownLanes.RiverExtra;
        /// <summary>A height on the map as drawn (the river is wider than the fractions say).</summary>
        public static float RY(float y) => TownLanes.DrawnY(y);
        static Rect _townStatic; // this frame's town rectangle, for Sub

        void Dot(Rect rect, Color color)
        {
            if (_painting != null) { _painting.Disc(rect, color); return; }
            if (NothingToDraw) return;
            var old = GUI.color;
            color.a *= _fade;
            GUI.color = color;
            GUI.DrawTexture(rect, _circle);
            GUI.color = old;
        }

        void DrawTownHallPin(Rect map)
        {
            bool canGo = _session.CanVisitTownHall();
            var centre = new Vector2(map.x + TownHall.MapPosition.x * map.width, map.y + RY(TownHall.MapPosition.y) * map.height);
            var hit = new Rect(centre.x - 90, centre.y - 50, 180, 130);
            bool hover = _mouseInMap && hit.Contains(Event.current.mousePosition);
            if (hover) _hoverPlace = Career.AtTownHall;
            float size = hover && canGo ? 80 : 68;

            // A columned town hall with a clock tower and a flag, on a lavender square.
            var body = new Rect(centre.x - size / 2, centre.y - size / 2, size, size);
            Pill(new Rect(body.x + 3, body.y + 6, size, size), new Color(0.24f, 0.26f, 0.34f, 0.2f));
            Pill(new Rect(body.x - 5, body.y - 5, size + 10, size + 10), Palette.Cream);
            Pill(body, canGo ? Color.Lerp(Palette.Lavender, Palette.Cream, 0.2f) : Disabled);
            float inset = size * 0.08f;
            var old = GUI.color;
            GUI.color = canGo ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.7f);
            GUI.DrawTexture(new Rect(body.x + inset, body.y + inset, size - 2f * inset, size - 2f * inset), PlaceholderArt.TownHall);
            GUI.color = old;

            int weekday = GameClock.Weekday;
            string status = canGo
                ? OpenTill(TownHall.Hours[weekday].close)
                : TownHall.Hours[weekday].open == TownHall.Hours[weekday].close ? "Closed today" : $"Closed now, open {TownHall.HoursText(weekday)} today";
            if (hover) PointAtPlace(Career.AtTownHall, centre, size, TownHall.Name, $"{status} · {WalkText(Career.AtTownHall)}");

            if (canGo && !Travelling && _choice == null && (_mapClick = MapClick(hit)) != 0)
                TravelThen(Career.AtTownHall, _session.VisitTownHall, _mapClick == 2);
        }

        void DrawJobCentrePin(Rect map)
        {
            bool canGo = _session.CanVisitJobCentre();
            var centre = new Vector2(map.x + JobCentre.MapPosition.x * map.width, map.y + RY(JobCentre.MapPosition.y) * map.height);
            var hit = new Rect(centre.x - 90, centre.y - 50, 180, 130);
            bool hover = _mouseInMap && hit.Contains(Event.current.mousePosition);
            if (hover) _hoverPlace = Career.AtJobCentre;
            float size = hover && canGo ? 80 : 68;

            // A leather briefcase on a teal square: jobs.
            var body = new Rect(centre.x - size / 2, centre.y - size / 2, size, size);
            Pill(new Rect(body.x + 3, body.y + 6, size, size), new Color(0.24f, 0.26f, 0.34f, 0.2f));
            Pill(new Rect(body.x - 5, body.y - 5, size + 10, size + 10), Palette.Cream);
            var bg = canGo ? Palette.Teal : Disabled;
            Pill(body, bg);
            float inset = size * 0.12f;
            var old = GUI.color;
            GUI.color = canGo ? Color.white : new Color(0.75f, 0.75f, 0.75f, 0.7f);
            GUI.DrawTexture(new Rect(body.x + inset, body.y + inset, size - 2f * inset, size - 2f * inset), PlaceholderArt.Briefcase);
            GUI.color = old;

            int weekday = GameClock.Weekday;
            var (open, close) = JobCentre.Hours[weekday];
            string status = canGo
                ? OpenTill(close)
                : open == close ? "Closed today" : $"Closed now, open {JobCentre.HoursText(weekday)} today";
            if (hover) PointAtPlace(Career.AtJobCentre, centre, size, JobCentre.Name, $"{status} · {WalkText(Career.AtJobCentre)}");

            if (canGo && !Travelling && _choice == null && (_mapClick = MapClick(hit)) != 0)
                TravelThen(Career.AtJobCentre, _session.VisitJobCentre, _mapClick == 2);
        }

        void DrawMusicStorePin(Rect map)
        {
            bool canGo = _session.CanVisitMusicStore();
            var centre = new Vector2(map.x + MusicStore.MapPosition.x * map.width, map.y + RY(MusicStore.MapPosition.y) * map.height);
            var hit = new Rect(centre.x - 90, centre.y - 50, 180, 130);
            bool hover = _mouseInMap && hit.Contains(Event.current.mousePosition);
            if (hover) _hoverPlace = Career.AtMusicStore;
            float size = hover && canGo ? 80 : 68;

            // A shopfront: a striped awning over a window with a big music note in it. Drawn with plain
            // rectangles and dots (a 9-sliced pill gets distorted at these small sizes).
            var body = new Rect(centre.x - size / 2, centre.y - size / 2, size, size);
            Pill(new Rect(body.x + 3, body.y + 6, size, size), new Color(0.24f, 0.26f, 0.34f, 0.2f));
            Pill(new Rect(body.x - 5, body.y - 5, size + 10, size + 10), Palette.Cream);
            Pill(body, canGo ? Palette.Lavender : Disabled);
            Color stripe = canGo ? Palette.Coral : Color.Lerp(Disabled, Palette.Ink, 0.25f);
            Color light = canGo ? Palette.Cream : Color.Lerp(Disabled, Palette.Cream, 0.6f);
            Color ink = canGo ? Palette.UiText : Color.Lerp(Disabled, Palette.Ink, 0.45f);
            // Awning: four stripes, with a scalloped edge.
            float awX = body.x + size * 0.1f, awW = size * 0.8f, awY = body.y + size * 0.12f, awH = size * 0.18f;
            for (int i = 0; i < 4; i++)
                Line(new Rect(awX + i * awW / 4f, awY, awW / 4f, awH), i % 2 == 0 ? stripe : light);
            for (int i = 0; i < 4; i++)
                Dot(new Rect(awX + i * awW / 4f, awY + awH - awW / 16f, awW / 4f, awW / 8f), i % 2 == 0 ? stripe : light);
            // Window with a music note.
            var window = new Rect(body.x + size * 0.18f, body.y + size * 0.44f, size * 0.64f, size * 0.42f);
            Line(window, light);
            float nx = window.center.x, ny = window.yMax - window.height * 0.22f;
            Dot(new Rect(nx - size * 0.13f, ny - size * 0.07f, size * 0.15f, size * 0.12f), ink);    // note head
            Line(new Rect(nx - size * 0.005f, window.y + window.height * 0.12f, size * 0.04f, ny - window.y - window.height * 0.12f), ink); // stem
            Line(new Rect(nx + size * 0.03f, window.y + window.height * 0.12f, size * 0.1f, size * 0.04f), ink); // flag

            int weekday = GameClock.Weekday;
            var (open, close) = MusicStore.Hours[weekday];
            string status = canGo
                ? OpenTill(close)
                : open == close ? "Closed today" : $"Closed now, open {MusicStore.HoursText(weekday)} today";
            if (hover) PointAtPlace(Career.AtMusicStore, centre, size, "Music store", $"{status} · {WalkText(Career.AtMusicStore)}");

            if (canGo && !Travelling && _choice == null && (_mapClick = MapClick(hit)) != 0)
                TravelThen(Career.AtMusicStore, _session.VisitMusicStore, _mapClick == 2);
        }

        /// <summary>The music store: what's on the shelves (for sale once items are added).</summary>
        /// <summary>At the music store: which style's powers are open (null: the shop itself).</summary>
        Genre? _storeGenre;

        void DrawMusicStore()
        {
            if (_storeGenre.HasValue && (Career.PowersRemoved || !Career.Knows(_storeGenre.Value))) _storeGenre = null;
            if (_storeGenre.HasValue)
            {
                var tp = Panel(1100, 960);
                float tx = tp.x + 44, tw = tp.width - 88, ty = tp.y + 30;
                var g = _storeGenre.Value;
                GUI.Label(new Rect(tx, ty, tw - 200, 56), $"{g} powers", _title);
                if (Button(new Rect(tp.xMax - 44 - 180, ty + 4, 180, 52), "Back", Card, true))
                    _storeGenre = null;
                ty += 64;
                GUI.Label(new Rect(tx, ty, tw, 30), $"Take a lesson to add a power or level one up: an hour with a teacher, paid, plus a skill point (one per level the style gains).   ·   {g} Lv {Career.GenreLevel(g)}   ·   cash {Money.Text(Career.Cash)}", _small);
                ty += 40;
                DrawPowerTree(g, tx, ty, tw, tp.yMax - 28, true);
                return;
            }
            var panel = Panel(1100, 960);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 30;
            GUI.Label(new Rect(x, y, w, 56), $"{MusicStore.Name}: music store", _title);
            DrawAdBoardButton(new Rect(x + w - 220, y - 8, 220, 52));
            y += 60;
            var week = new System.Text.StringBuilder();
            for (int d = 0; d < 7; d++)
                week.Append(d == 0 ? "" : "   ").Append(GameClock.ShortDayNames[d]).Append(' ').Append(MusicStore.HoursText(d));
            GUI.Label(new Rect(x, y, w, 30), $"Opening hours: {week}", _small);
            y += 34;
            GUI.Label(new Rect(x, y, w, 30), $"Gear for your busking: what you buy goes in your equipment (see your profile). More stock arriving soon.   ·   Cash {Money.Text(Career.Cash)}", _small);
            y += 40;

            // Powers: skill points are spent here (one per style level), on each style's skill tree. (Off for now.)
            if (!Career.PowersRemoved)
            {
            GUI.Label(new Rect(x, y, 150, 48), "<b>Powers</b>", _text);
            {
                int n = GenreLesson.All.Length;
                float pw = (w - 150 - 10 * (n - 1)) / n;
                for (int i = 0; i < n; i++)
                {
                    var g = GenreLesson.All[i].Genre;
                    bool known = Career.Knows(g);
                    int pts = known ? Career.SkillPoints(g) : 0;
                    string lbl = !known ? $"{g}\n<size=15>not learned</size>" : $"{g}\n<size=15>{(pts > 0 ? $"{pts} point{(pts == 1 ? "" : "s")} to spend" : "powers")}</size>";
                    if (Button(new Rect(x + 150 + i * (pw + 10), y, pw, 52), lbl, !known ? Disabled : pts > 0 ? Genres.ColorOf(g) : Color.Lerp(Genres.ColorOf(g), Palette.Cream, 0.6f), known))
                        _storeGenre = g;
                }
            }
            y += 64;
            }

            float gap = 10, cw = (w - gap) / 2f, ch = 76;
            y = DrawStoreGear(x, y, w) + 16;

            // Lessons with a teacher: an hour, paid. A style you know: a big chunk of experience (no energy needed).
            // One you don't: learn it, as at home.
            GUI.Label(new Rect(x, y, w, 36), "<b>Style lessons</b>   <size=17>an hour with a teacher: twice the experience of practising at home, and no energy needed</size>", _text);
            y += 42;
            for (int i = 0; i < GenreLesson.All.Length; i++)
            {
                var g = GenreLesson.All[i].Genre;
                var card = new Rect(x + (i % 2) * (cw + gap), y + (i / 2) * (ch + gap), cw, ch);
                Pill(card, Color.Lerp(Genres.ColorOf(g), Palette.Cream, 0.7f));
                bool known = Career.Knows(g);
                int level = Career.GenreLevel(g);
                string what, label;
                bool ok;
                if (known)
                {
                    int price = Career.LessonPrice(g);
                    what = level >= Career.MaxGenreLevel ? $"Mastered   ·   hero +{Career.HeroLessonXp:0} xp"
                        : $"Level {level}   ·   +{Career.LessonXp(g):0} xp, hero +{Career.HeroLessonXp:0}";
                    ok = Career.Cash >= price;
                    label = ok ? $"Lesson £{price}" : $"£{price}\n<size=16>not enough cash</size>";
                }
                else
                {
                    var next = Career.NextLessonPrice();
                    bool enoughFans = next != null && Career.Fans >= next.Value.fans;
                    what = "Not learned yet: a lesson teaches it";
                    ok = next != null && enoughFans && Career.Cash >= next.Value.cost;
                    label = next == null ? "Can't learn" : !enoughFans ? $"Need {next.Value.fans} fans" : $"Learn £{next.Value.cost}";
                }
                if (_session.Controlled != null) // (a member's here on an errand: they can't take the hero's lesson)
                {
                    ok = false;
                    label = $"<size=17>{Career.BuskerName} has to come</size>";
                }
                GUI.Label(new Rect(card.x + 22, card.y + 8, card.width - 200, 36), $"<b>{g}</b>", _text);
                GUI.Label(new Rect(card.x + 22, card.y + 42, card.width - 200, 34), what, _small);
                var genre = g;
                if (Button(new Rect(card.xMax - 170, card.y + (ch - 56) / 2f, 150, 56), label, ok ? Genres.ColorOf(g) : Disabled, ok))
                    PassTime(60, "In a lesson", () => _session.TakeStoreLesson(genre));
            }

            if (Button(new Rect(panel.x + 44, panel.yMax - 96, 260, 66), "Back to map", Card, true))
                _session.ShowMap();
        }

        /// <summary>A pin for each job you hold: a little workplace building, with when your next shift is.</summary>
        void DrawWorkplacePins(Rect map)
        {
            foreach (int id in Career.Jobs)
            {
                var job = JobCentre.All[id];
                var centre = new Vector2(map.x + job.MapPosition.x * map.width, map.y + RY(job.MapPosition.y) * map.height);
                var hit = new Rect(centre.x - 90, centre.y - 50, 180, 130);
                bool hover = _mouseInMap && hit.Contains(Event.current.mousePosition);
                if (hover) _hoverPlace = job.Location;
                float size = hover ? 72 : 60;
                bool shiftToday = BuskingSession.ShiftLeftToday(job);

                // A butter-yellow workplace with a door and a flat roof.
                var body = new Rect(centre.x - size / 2, centre.y - size / 2, size, size);
                Pill(new Rect(body.x + 3, body.y + 6, size, size), new Color(0.24f, 0.26f, 0.34f, 0.2f));
                Pill(new Rect(body.x - 5, body.y - 5, size + 10, size + 10), Palette.Cream);
                Pill(body, Palette.Butter);
                Pill(new Rect(body.x, body.y, size, size * 0.24f), Palette.Wood);
                Pill(new Rect(centre.x - size * 0.12f, body.yMax - size * 0.4f, size * 0.24f, size * 0.4f), Palette.Ink);

                // Shift today: a green dot, like an open venue.
                if (shiftToday)
                {
                    var dot = new Rect(body.xMax - 16, body.y - 10, 24, 24);
                    Dot(dot, Palette.Cream);
                    Dot(new Rect(dot.x + 4, dot.y + 4, 16, 16), OpenGreen);
                }

                int next = job.NextShiftStart(GameClock.Minutes);
                string when = shiftToday
                    ? (GameClock.MinuteOfDay >= job.StartHour * 60 ? $"Shift now, till {GameClock.FormatHour(job.EndHour)}" : $"Shift today {job.HoursText}")
                    : next == int.MaxValue ? job.ScheduleText
                    : $"Next shift {GameClock.ShortDayNames[(next / GameClock.MinutesPerDay) % 7]} {GameClock.FormatHour(job.StartHour)}";
                if (hover) PointAtPlace(job.Location, centre, size, job.Workplace, $"{when} · {WalkText(job.Location)}");

                if (!Travelling && _choice == null && (_mapClick = MapClick(hit)) != 0)
                {
                    var go = job;
                    TravelThen(job.Location, () => _session.GoToWork(go), _mapClick == 2);
                }
            }
        }

        /// <summary>The Job Centre: the jobs going in town. Take one, and its shifts are yours to work at its workplace.</summary>
        void DrawJobCentre()
        {
            var panel = Panel(1300, 1000);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 30;

            GUI.Label(new Rect(x, y, w, 56), "Job Centre: jobs going", _title);
            y += 60;
            var week = new System.Text.StringBuilder();
            for (int d = 0; d < 7; d++)
                week.Append(d == 0 ? "" : "   ").Append(GameClock.ShortDayNames[d]).Append(' ').Append(JobCentre.HoursText(d));
            GUI.Label(new Rect(x, y, w, 30), "Steady money when tips are thin. Take a job, then go to its workplace for each shift (it shows on the map). Late? You're paid for the time you work.", _small);
            y += 30;
            GUI.Label(new Rect(x, y, w, 30), $"Open {week}", _small);
            y += 40;

            float cardH = 104;
            foreach (var job in JobCentre.All)
            {
                var card = new Rect(x, y, w, cardH);
                bool hired = Career.HasJob(job.Id);
                string why = _session.WhyCantTakeJob(job);
                Pill(card, hired ? Color.Lerp(Palette.Leaf, Palette.Cream, 0.7f) : why != null ? Color.Lerp(Card, Disabled, 0.5f) : Card);
                GUI.Label(new Rect(card.x + 24, card.y + 8, card.width - 360, 36),
                    $"<b>{job.Title}</b>  ·  {job.Workplace}   <size=20>£{job.Pay} a shift</size>", _text);
                GUI.Label(new Rect(card.x + 24, card.y + 40, card.width - 360, 30), job.Description, _small);
                GUI.Label(new Rect(card.x + 24, card.y + 68, card.width - 360, 30),
                    $"<b>{job.ScheduleText}</b>   ·   uses {job.Energy:0} energy a shift   ·   {_session.TravelTo(job.Location)} min away", _small);
                var btn = new Rect(card.xMax - 300, card.y + (cardH - 62) / 2, 276, 62);
                if (hired)
                {
                    if (Button(btn, "Quit this job", Card, true)) _session.QuitJob(job);
                }
                else if (Button(btn, why ?? "Take the job", why == null ? Palette.Leaf : Disabled, why == null))
                    _session.TakeJob(job);
                y += cardH + 10;
            }

            if (Button(new Rect(panel.x + 44, panel.yMax - 96, 260, 66), "Back to map", Card, true))
                _session.ShowMap();
        }

        /// <summary>"today", "tomorrow" or the day's name, for an absolute minute.</summary>
        static string DayWord(int absoluteMinutes)
        {
            int day = absoluteMinutes / GameClock.MinutesPerDay;
            return day == GameClock.DayIndex ? "today" : day == GameClock.DayIndex + 1 ? "tomorrow" : GameClock.DayNames[day % 7];
        }

        /// <summary>At a workplace: work today's shift (waiting for it to start if early).</summary>
        void DrawWorkplace()
        {
            var job = _session.JobHere;
            if (job == null) { _session.ShowMap(); return; }
            var panel = Panel(1100, 700);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 30;

            GUI.Label(new Rect(x, y, w, 56), $"{job.Workplace}: {job.Title.ToLowerInvariant()}", _title);
            y += 64;
            GUI.Label(new Rect(x, y, w, 30), job.Description, _small);
            y += 40;
            GUI.Label(new Rect(x, y, w, 34), $"Shifts: <b>{job.ScheduleText}</b>   ·   £{job.Pay} a shift   ·   uses {job.Energy * Career.SleepyDrain:0} energy", _text);
            y += 46;
            GUI.Label(new Rect(x, y, w, 34), $"It's {GameClock.DateText}, {GameClock.TimeText}   ·   Energy {Career.EnergyShown}/{Career.MaxEnergy:0}   ·   Food {Career.FullnessShown}/{Career.MaxFullness:0}   ·   Cash {Money.Text(Career.Cash)}", _text);
            y += 60;

            string why = _session.WhyCantWorkShift(job);
            string info;
            if (why == null)
            {
                int start = job.StartHour * 60;
                int pay = BuskingSession.ShiftPayFromNow(job);
                info = GameClock.MinuteOfDay < start
                    ? $"You're early. Your shift starts at {GameClock.FormatHour(job.StartHour)}: wait, then work till {GameClock.FormatHour(job.EndHour)} for £{pay}."
                    : GameClock.MinuteOfDay == start
                        ? $"Right on time. Work till {GameClock.FormatHour(job.EndHour)} for £{pay}."
                        : $"You're late! The shift started at {GameClock.FormatHour(job.StartHour)}, so you'll only be paid for the time you work: £{pay}.";
            }
            else
            {
                int next = job.NextShiftStart(GameClock.Minutes + (why == "Done today" ? GameClock.MinutesPerDay - GameClock.MinuteOfDay : 0));
                string nextText = next == int.MaxValue ? "" : $" Next shift: {DayWord(next)} {GameClock.FormatHours(job.StartHour, job.EndHour)}.";
                info = why == "Done today" ? "You've worked today's shift." + nextText
                    : why == "No shift today" ? "You're not on the rota today." + nextText
                    : why == "Shift's over" ? "Today's shift is over." + nextText
                    : why == "Too hungry" ? "You're too hungry to work. Go and eat first."
                    : why == "Too tired" ? "You're too tired for this shift. Rest here for an hour, or go home where resting does more."
                    : why;
            }
            GUI.Label(new Rect(x, y, w, 70), info, _text);
            y += 84;

            string label = why == null
                ? (GameClock.MinuteOfDay < job.StartHour * 60 ? $"Wait and work {job.HoursText}" : $"Work until {GameClock.FormatHour(job.EndHour)}")
                : why;
            if (Button(new Rect(x, y, 420, 70), label, why == null ? Palette.Leaf : Disabled, why == null))
            {
                int workMinutes = Mathf.Max(0, job.StartHour * 60 - GameClock.MinuteOfDay) + BuskingSession.ShiftMinutesLeft(job);
                PassTime(workMinutes, "Working", () => _session.TryWorkShift(job));
            }
            if (Button(new Rect(x + 440, y, 260, 70), RestHereLabel, ButtonTeal, true))
                PassTime(60, "Resting", _session.RestHere);
            y += 90;

            if (_session.LastJobResult != null)
            {
                var result = new Rect(x, y, w, 56);
                Pill(result, Color.Lerp(Palette.Leaf, Palette.Cream, 0.65f));
                GUI.Label(new Rect(result.x + 24, result.y, result.width - 48, result.height), _session.LastJobResult, _text);
            }

            if (Button(new Rect(panel.x + 44, panel.yMax - 96, 260, 66), "Back to map", Card, true))
                _session.ShowMap();
        }

        void DrawSetSummary(Rect map)
        {
            bool fined = _session.SetFine > 0 || (_session.SetOfficerChecked && _session.PlayingWithoutPermit);
            var card = new Rect(_mapContent.x, _mapContent.y, 500, 272 + SummarySongsHeight + SummaryHeroHeight + SummarySkillsHeight + SummaryBandHeight + SummaryInspirationHeight + (_session.SetReporterVisited ? 34 : 0) + (fined ? 34 : 0) + (_session.SetFellAsleep ? 60 : 0) + (_session.SetStoppedByPolice ? 60 : 0));
            Pill(new Rect(card.x + 4, card.y + 8, card.width, card.height), PanelShadow);
            Pill(card, Palette.Cream);
            GUI.Label(new Rect(card.x + 22, card.y + 10, card.width - 44, 40), "<b>Last set</b>", _text);
            (string value, string label)[] stats =
            {
                ($"{Money.Text(_session.SetTips)}", _session.SetEntryFee > 0 ? $"tips (£{_session.SetEntryFee} entry)" : "tips"),
                ($"{_session.SetListeners}", "listened"),
                ($"{_session.SetNewFans}", _session.SetReturningFans > 0 ? $"new fans, {_session.SetReturningFans} back" : "new fans"),
                ($"{_session.SetLikedIt}", "loved style"),
                ($"{_session.SetWalkedAway}", "wandered off"),
                ($"{_session.SetPassedBy}", "walked past"),
            };
            const float gap = 8;
            float cw = (card.width - 44 - gap * 2) / 3;
            for (int i = 0; i < stats.Length; i++)
            {
                var r = new Rect(card.x + 22 + (i % 3) * (cw + gap), card.y + 54 + (i / 3) * 74, cw, 66);
                Pill(r, Card);
                GUI.Label(new Rect(r.x, r.y + 4, r.width, 34), stats[i].value, _statNumber);
                GUI.Label(new Rect(r.x, r.y + 38, r.width, 26), stats[i].label, _statLabel);
            }
            // Experience earned per style.
            var xp = new System.Text.StringBuilder();
            foreach (var kv in _session.SetXp)
                xp.Append(xp.Length == 0 ? "" : "   ·   ").Append($"{kv.Key} +{kv.Value:0} xp (Lv {Career.GenreLevel(kv.Key)})");
            float dh = _session.SetHappinessChange;
            xp.Append(xp.Length == 0 ? "No experience this set" : "").Append($"   ·   Happiness {(dh >= 0f ? "+" : "")}{Mathf.RoundToInt(dh)} (now {Career.HappinessShown})");
            GUI.Label(new Rect(card.x + 22, card.y + 204, card.width - 44, 56), xp.ToString(), _small);
            float noteY = card.y + 262;
            DrawSummaryHero(card.x + 22, noteY, card.width - 44);
            noteY += SummaryHeroHeight;
            DrawSummarySkills(card.x + 22, noteY, card.width - 44);
            noteY += SummarySkillsHeight;
            DrawSummaryBand(card.x + 22, noteY, card.width - 44);
            noteY += SummaryBandHeight;
            DrawSummaryInspiration(card.x + 22, noteY, card.width - 44);
            noteY += SummaryInspirationHeight;
            DrawSummarySongs(card.x + 22, noteY, card.width - 44);
            noteY += SummarySongsHeight;
            if (_session.SetReporterVisited)
                GUI.Label(new Rect(card.x + 22, noteY, card.width - 44, 34), _session.SetReporterWon
                    ? "<b>A news reporter</b> loved your set! Look out for tomorrow's paper."
                    : "<b>A news reporter</b> wasn't won over and left disappointed.", _small);
            if (_session.SetReporterVisited) noteY += 34;
            if (fined)
            {
                GUI.Label(new Rect(card.x + 22, noteY, card.width - 44, 34),
                    $"<color=#B03A2E><b>£{_session.SetFine} fine ticket</b></color> for busking without a permit: pay at the Town Hall within {Career.FineDays} days.", _small);
                noteY += 34;
            }
            if (_session.SetFellAsleep)
            {
                GUI.Label(new Rect(card.x + 22, noteY, card.width - 44, 60),
                    "<color=#B03A2E><b>You ran out of energy</b></color> and fell asleep, so the set ended early. Rest or sleep before the next one.", _small);
                noteY += 60;
            }
            if (_session.SetStoppedByPolice)
                GUI.Label(new Rect(card.x + 22, noteY, card.width - 44, 60),
                    $"<color=#B03A2E><b>The police stopped your set</b></color>: overdue fine, £{Career.FinesOwed} now (+£{Career.LateFeePerDay} a day). Pay at the Town Hall.", _small);
            _summaryCard = card;
            // (The click itself is handled at the top of OnGUI, before the map pins can take it.)
            Button(SummaryOkRect(card), "OK", ButtonTeal, true);
        }

        Rect _summaryCard;
        static Rect SummaryOkRect(Rect card) => new Rect(card.xMax - 22 - 120, card.y + 8, 120, 40);

        int _deskVenue;
        int _deskDay; // days from today
        int _deskLength; // index into TownHall.Lengths

        /// <summary>The Town Hall's permit desk: pick a venue and a day, then buy hour-long slots.</summary>
        void DrawTownHall()
        {
            if (_finesDesk && Career.Fines.Count > 0) { DrawFinesDesk(); return; }
            _finesDesk = false; // (all paid: back to the permits)
            var panel = Panel(1300, 960);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 30;

            GUI.Label(new Rect(x, y, w, 56), "Town Hall: permit desk", _title);
            y += 60;
            var week = new System.Text.StringBuilder();
            for (int d = 0; d < 7; d++)
                week.Append(d == 0 ? "" : "   ").Append(GameClock.ShortDayNames[d]).Append(' ').Append(TownHall.HoursText(d));
            GUI.Label(new Rect(x, y, w, 30), $"Opening hours: {week}", _small);
            y += 30;
            if (Career.HasOverdueFine)
            {
                GUI.Label(new Rect(x, y, w, 30), $"<color=#B03A2E><b>You have an overdue fine.</b> No new permits until it's paid (Pay fines, at the bottom).</color>", _small);
                y += 30;
            }
            GUI.Label(new Rect(x, y, w, 30), $"Permits are for one venue: by the hour, or all its peak hours (longer is cheaper per hour). A set takes an hour. Buy up to {TownHall.DaysAhead - 1} days ahead.", _small);
            y += 44;

            // Venue tabs, up to 4 per row.
            const float tabGap = 12, tabH = 64;
            // (Only venues that need a permit: the pub doesn't, you pay there.)
            int permitVenues = 0;
            foreach (var pv in Venue.All) if (pv.NeedsPermit) permitVenues++;
            if (!Venue.All[_deskVenue].NeedsPermit) _deskVenue = 0;
            int tabsPerRow = Mathf.Min(4, permitVenues);
            float tabW = (w - tabGap * (tabsPerRow - 1)) / tabsPerRow;
            for (int i = 0, n = 0; i < Venue.All.Length; i++)
            {
                var v = Venue.All[i];
                if (!v.NeedsPermit) continue;
                bool unlocked = v.IsOpen(Career.Fans);
                Color c = !unlocked ? Disabled : i == _deskVenue ? VenueColor(v.Theme) : Color.Lerp(VenueColor(v.Theme), Palette.Cream, 0.6f);
                var tab = new Rect(x + (n % tabsPerRow) * (tabW + tabGap), y + (n / tabsPerRow) * (tabH + 10), tabW, tabH);
                n++;
                if (Button(tab, $"<size=19>{v.Name}</size>\n<size=16>from £{v.PermitPrice}</size>", c, unlocked))
                    _deskVenue = i;
            }
            y += ((permitVenues + tabsPerRow - 1) / tabsPerRow) * (tabH + 10) + 6;

            // Day tabs.
            float dayW = (w - 8 * 6) / 7;
            for (int d = 0; d < TownHall.DaysAhead; d++)
            {
                int day = GameClock.DayIndex + d;
                string name = d == 0 ? "Today" : d == 1 ? "Tomorrow" : GameClock.ShortDayNames[day % 7];
                Color c = d == _deskDay ? Palette.Butter : Card;
                if (Button(new Rect(x + d * (dayW + 8), y, dayW, 52), name, c, true))
                    _deskDay = d;
            }
            y += 70;

            // Permit length tabs.
            var venue = Venue.All[_deskVenue];
            int chosenDay = GameClock.DayIndex + _deskDay;
            bool hasAllDay = TownHall.AllDayWindow(_deskVenue, chosenDay, out int allDayStart, out int allDayHours);
            float lenW = (w - 8 * 3) / 4;
            for (int k = 0; k < TownHall.Lengths.Length; k++)
            {
                int len = TownHall.Lengths[k];
                bool allDayTab = len == 0;
                int price = allDayTab ? (hasAllDay ? TownHall.PriceFor(venue, allDayHours, true) : 0) : TownHall.PriceFor(venue, len, false);
                string name = allDayTab ? (hasAllDay ? $"Peak hours  £{price}" : "Peak hours  (n/a)") : $"{len} hour{(len == 1 ? "" : "s")}  £{price}";
                Color c = k == _deskLength ? Palette.Butter : Card;
                if (Button(new Rect(x + k * (lenW + 8), y, lenW, 52), name, c, true))
                    _deskLength = k;
            }
            y += 66;

            int length = TownHall.Lengths[_deskLength];
            bool allDay = length == 0;
            var hours = allDay ? new System.Collections.Generic.List<int>() : TownHall.AvailableHours(_deskVenue, chosenDay, length);
            GUI.Label(new Rect(x, y, w, 34),
                $"<b>{venue.Name}</b>, {GameClock.DayNames[chosenDay % 7]}: {venue.HoursLabel(chosenDay % 7).ToLower()}   ·   you have {CashText}", _text);
            y += 44;
            if (allDay)
            {
                if (!hasAllDay)
                {
                    GUI.Label(new Rect(x, y, w, 40), venue.IsOffPeakAllDay(chosenDay % 7) ? "It's off peak all day: pick a length in hours instead." : "Not enough of the peak hours left: pick a length in hours instead.", _text);
                    y += 40;
                }
                else
                {
                    int price = TownHall.PriceFor(venue, allDayHours, true);
                    bool taken = BuskingSession.Overlaps(_deskVenue, chosenDay, allDayStart, allDayHours);
                    bool affordable = !taken && Career.CashForGigs >= price && !Career.HasOverdueFine;
                    string label = taken ? "You already have a permit in that window" :
                        $"Buy the peak hours: {GameClock.FormatHours(allDayStart, allDayStart + allDayHours)} ({allDayHours} hours)  £{price}";
                    if (Button(new Rect(x, y, Mathf.Min(w, 760), 56), label, affordable ? ButtonTeal : Disabled, affordable))
                        _session.TryBuyPermit(_deskVenue, chosenDay, allDayStart, allDayHours, true);
                    y += 62;
                }
            }
            else if (hours.Count == 0)
            {
                GUI.Label(new Rect(x, y, w, 40), "No slots of that length left.", _text);
                y += 40;
            }
            else
            {
                // Up to 24 of them (a place that never closes): three rows of eight.
                const float sh = 46, sg = 8;
                const int perRow = 8;
                float sw = (w - sg * (perRow - 1)) / perRow;
                for (int k = 0; k < hours.Count; k++)
                {
                    int h = hours[k];
                    var r = new Rect(x + (k % perRow) * (sw + sg), y + (k / perRow) * (sh + sg), sw, sh);
                    bool owned = BuskingSession.Overlaps(_deskVenue, chosenDay, h, length);
                    bool affordable = !owned && Career.CashForGigs >= TownHall.PriceFor(venue, length, false) && !Career.HasOverdueFine;
                    bool peak = venue.IsPeakAt(chosenDay * GameClock.MinutesPerDay + h * 60);
                    Color c = owned ? Palette.Coral : !affordable ? Disabled : peak ? ButtonTeal : Color.Lerp(ButtonTeal, Palette.Cream, 0.65f); // (off peak: paler)
                    string slotLabel = length == 1 ? GameClock.FormatHour(h) : GameClock.FormatHours(h, h + length);
                    if (Button(r, $"<size=19>{(owned && length == 1 ? $"{slotLabel} yours" : slotLabel)}</size>", c, affordable))
                        _session.TryBuyPermit(_deskVenue, chosenDay, h, length);
                }
                y += Mathf.Ceil(hours.Count / (float)perRow) * (sh + sg);
            }
            y += 20;

            // Permits held.
            GUI.Label(new Rect(x, y, w, 36), $"<b>Your permits ({Career.Permits.Count})</b>", _text);
            y += 40;
            var sorted = new System.Collections.Generic.List<Permit>(Career.Permits);
            sorted.Sort((a, b) => a.StartMinutes.CompareTo(b.StartMinutes));
            if (sorted.Count == 0)
                GUI.Label(new Rect(x, y, w, 30), "None yet. Pick a slot above (coral = already yours, pale = off peak).", _small);
            float listBottom = panel.yMax - 120;
            int room = Mathf.Max(1, Mathf.FloorToInt((listBottom - y + 6) / 46)) * 3;
            for (int k = 0; k < sorted.Count && k < room; k++)
            {
                var p = sorted[k];
                var r = new Rect(x + (k % 3) * (w / 3), y + (k / 3) * 46, w / 3 - 10, 40);
                if (k == room - 1 && sorted.Count > room)
                {
                    GUI.Label(new Rect(r.x + 16, r.y, r.width - 20, r.height), $"+{sorted.Count - k} more (see the map's calendar)", _small);
                    break;
                }
                Pill(r, Color.Lerp(VenueColor(p.Venue.Theme), Palette.Cream, 0.55f));
                GUI.Label(new Rect(r.x + 16, r.y, r.width - 20, r.height), $"<b>{p.DayText}</b> {p.SlotText} · {p.Venue.Name}", _small);
            }

            // Fines are paid at their own desk.
            float bw = panel.width - 88;
            if (Career.Fines.Count > 0)
            {
                bw = (panel.width - 88 - 16) / 2f;
                int left = Career.Fines.Min(f => f.DaysLeft);
                string due = Career.HasOverdueFine ? "overdue!" : left == 0 ? "due today" : left == 1 ? "due tomorrow" : $"due in {left} days";
                if (Button(new Rect(panel.x + 44 + bw + 16, panel.yMax - 100, bw, 66),
                        $"Pay fines £{Career.FinesOwed}  <size=18>({Career.Fines.Count}, {due})</size>", Palette.Butter, true))
                    _finesDesk = true;
            }
            if (Button(new Rect(panel.x + 44, panel.yMax - 100, bw, 66), "Back to map", Palette.Coral, true))
                _session.ShowMap();
        }

        /// <summary>Home: rest for an hour, sleep until morning, and learn skills.</summary>
        void DrawHome()
        {
            if (_songsOpen) { DrawSongs(); return; }
            var panel = Panel(1120, 970);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 24;

            GUI.Label(new Rect(x, y, w, 56), "Home", _title);
            if (Button(new Rect(panel.xMax - 44 - 200 * 3 - 12 * 2, y + 2, 200, 52), "Songs", Palette.Butter, true))
                OpenSongs();
            if (Button(new Rect(panel.xMax - 44 - 200, y + 2, 200, 52), "Profile", Palette.Lavender, true))
                _profileOpen = true;
            // There's no bedtime: sleeping is always the player's choice, and you can head out at any hour.
            if (Button(new Rect(panel.xMax - 44 - 200 - 12 - 200, y + 2, 200, 52), "Map", Palette.Coral, true))
            {
                _homeGenre = null;
                _session.ShowMap();
            }
            y += 62;
            GUI.Label(new Rect(x, y, w, 30), $"<b>{GameClock.DateText}, {GameClock.TimeText}</b>" +
                (Career.NearRetiring ? $"   ·   <color=#B03A2E>careful: below {Career.RetireBelow:0} health or happiness and you'll retire</color>" : Career.Starving ? "   ·   starving: eat before you play" : Career.TooIll ? "   ·   too ill to play: eat, rest and sleep" : !Career.CanGig ? "   ·   too tired to play" : Career.WornOut ? $"   ·   worn out: you'll play weaker (below {Career.WornOutBelow:0} energy)" : ""), _text);
            y += 38;
            // Three labelled bars: name on the left, value on the right.
            const float labelW = 130f, valueW = 90f;
            float barX = x + labelW, barW = w - labelW - valueW;
            void BarLabels(float by, string name, string value)
            {
                GUI.Label(new Rect(x, by - 4, labelW - 10, 26), $"<b>{name}</b>", _small);
                GUI.Label(new Rect(barX + barW + 10, by - 4, valueW - 10, 26), value, new GUIStyle(_small) { alignment = TextAnchor.MiddleRight });
            }
            // Energy bar.
            var bar = new Rect(barX, y, barW, 18);
            BarLabels(y, "Energy", $"{Career.EnergyShown}/{Career.MaxEnergy:0}");
            Pill(bar, Card);
            FillBar(bar, Career.Energy / Career.MaxEnergy, Career.Energy < Career.TiredThreshold ? Palette.Coral : Palette.Leaf);
            Line(new Rect(bar.x + bar.width * Career.TiredThreshold / Career.MaxEnergy, bar.y - 3, 2, bar.height + 6), Palette.UiTextSoft);
            y += 28;
            // Food bar.
            var foodBar = new Rect(barX, y, barW, 18);
            BarLabels(y, "Food", $"{Career.FullnessShown}/{Career.MaxFullness:0}");
            Pill(foodBar, Card);
            FillBar(foodBar, Career.Fullness / Career.MaxFullness, Career.Hungry ? Palette.Coral : Palette.Butter);
            Line(new Rect(foodBar.x + foodBar.width * Career.HungryThreshold / Career.MaxFullness, foodBar.y - 3, 2, foodBar.height + 6), Palette.UiTextSoft);
            y += 28;
            // Sleepiness bar: the body clock. A faint line across it marks where grumpiness starts to be a risk.
            var sleepBar = new Rect(barX, y, barW, 18);
            BarLabels(y, "Sleepiness", $"{Career.SleepinessShown}/100");
            Pill(sleepBar, Card);
            FillBar(sleepBar, Career.Sleepiness / 100f, Career.Sleepy ? Palette.Coral : Palette.Lavender);
            Line(new Rect(sleepBar.x + sleepBar.width * Career.GrumpyFrom / 100f, sleepBar.y - 3, 2, sleepBar.height + 6), Palette.UiTextSoft);
            y += 28;
            // Happiness bar: low (coral) below 30, great spirits (pink) from 75; ticks mark both.
            var happyBar = new Rect(barX, y, barW, 18);
            BarLabels(y, "Happiness", $"{Career.HappinessShown}/100");
            Pill(happyBar, Card);
            FillBar(happyBar, Career.Happiness / Career.MaxHappiness, Career.FeelingLow ? Palette.Coral : Career.InGreatSpirits ? Palette.Heart : Palette.Peach);
            Line(new Rect(happyBar.x + happyBar.width * Career.LowHappiness / 100f, happyBar.y - 3, 2, happyBar.height + 6), Palette.UiTextSoft);
            Line(new Rect(happyBar.x + happyBar.width * Career.HighHappiness / 100f, happyBar.y - 3, 2, happyBar.height + 6), Palette.UiTextSoft);
            y += 28;
            // Health bar: unwell (coral) below 50, with ticks at 50 and at 20 (too ill to play).
            var healthBar = new Rect(barX, y, barW, 18);
            BarLabels(y, "Health", $"{Career.HealthShown}/100");
            Pill(healthBar, Card);
            FillBar(healthBar, Career.Health / Career.MaxHealth, Career.Unwell ? Palette.Coral : Palette.Teal);
            Line(new Rect(healthBar.x + healthBar.width * Career.UnwellHealth / 100f, healthBar.y - 3, 2, healthBar.height + 6), Palette.UiTextSoft);
            Line(new Rect(healthBar.x + healthBar.width * Career.TooIllHealth / 100f, healthBar.y - 3, 2, healthBar.height + 6), Palette.UiTextSoft);
            y += 30;

            // Food: a sandwich takes half an hour, a hot meal an hour.
            float fw = (w - 12) / 2;
            foreach (var (food, fx) in new[] { (Career.Sandwich, x), (Career.HotMeal, x + fw + 12) })
            {
                bool canEat = Career.CanBuy(food);
                string what = $"{food.Name}  {(food.Price == 0 ? "free" : "£" + food.Price)}  +{food.Fills:0}" + (food.Minutes == 60 ? "  (1 hour)" : food.Minutes > 0 ? $"  ({food.Minutes} min)" : "");
                if (Button(new Rect(fx, y, fw, 52), what, canEat ? Palette.Butter : Disabled, canEat))
                {
                    var eat = food;
                    PassTime(eat.Minutes, "Eating", () => _session.EatAtHome(eat));
                }
            }
            y += 64;

            bool canRest = _session.CanRest;
            float bw = (w - 12) / 2;
            bool fullEnergy = Career.Energy >= Career.MaxEnergy;
            if (Button(new Rect(x, y, bw, 58), fullEnergy ? "Rest 1 hour" : $"Rest 1 hour  +{Career.NapEnergy:0}", canRest ? Palette.Peach : Disabled, canRest))
                PassTime(_session.TravelTo(Career.Home) + 60, "Resting", _session.RestAtHome);
            // Sleep until rested (energy back quickly, sleepiness more slowly, up to 8 hours), from whenever you choose.
            int sleepMinutes = Career.SleepMinutesToRested;
            bool rested = sleepMinutes <= 0;
            string sleepLabel = rested ? "Fully rested"
                : $"Sleep till rested\n<size=16>{(sleepMinutes >= 60 ? $"{sleepMinutes / 60}h{(sleepMinutes % 60 > 0 ? $" {sleepMinutes % 60}m" : "")}" : $"{sleepMinutes}m")}, wake {GameClock.Format((GameClock.MinuteOfDay + sleepMinutes) % GameClock.MinutesPerDay)}</size>";
            if (Button(new Rect(x + bw + 12, y, bw, 58), sleepLabel, rested ? Disabled : Palette.Lavender, !rested))
                PassTime(sleepMinutes, "Sleeping", _session.SleepUntilRested, "Wake up", _session.SleepFor);
            y += 68;
            string sleepNote = Career.Grumpy ? $"<color={WorseColour}><b>Grumpy</b> from lack of sleep: powers down until you sleep an hour or more.{(Career.Sleepy ? " Everything drops faster too." : "")}</color>"
                : Career.Sleepy ? $"<color={WorseColour}>V{WearingDownText.Substring(1)}. {(Career.Starving ? "Eat, then sleep." : "Get some sleep.")}</color>"
                : WearingDownText != "" ? $"<color={WorseColour}>L{WearingDownText.Substring(1)}. {(Career.Hungry && Career.LowEnergy ? "Eat, then rest or sleep." : Career.Hungry ? "Have something to eat." : "Rest or sleep.")}</color>"
                : "Sleepiness: builds while awake, drains in sleep, and follows your body clock (sleepiest 2-6am, most alert early evening).";
            GUI.Label(new Rect(x, y, w, 30), sleepNote != "" ? sleepNote : $"Rest passes an hour (handy while waiting for things to open). Town Hall today: {TownHall.HoursText(GameClock.Weekday)}. Sleeping lasts until your energy is full.", _small);
            y += 38;

            if (_homeGenre.HasValue) DrawGenreDetails(_homeGenre.Value, x, y, w, panel.yMax - 28);
            else DrawSkills(x, DrawAttributeCards(x, DrawHeroLevel(x, y, w), w), w);
        }

        Genre? _homeGenre;

        /// <summary>
        /// A bar's fill, from its left end. Nothing at 0. A rounded pill can't be drawn narrower than it is tall
        /// (it spills out to the left), so a small fill is a plain strip inside the track instead.
        /// </summary>
        void FillBar(Rect track, float fill, Color color)
        {
            fill = Mathf.Clamp01(fill);
            if (fill <= 0.001f) return;
            float w = track.width * fill;
            if (w >= track.height) Pill(new Rect(track.x, track.y, w, track.height), color);
            else Line(new Rect(track.x + 2, track.y + 3, Mathf.Max(3f, w - 2), track.height - 6), color);
        }

        /// <summary>A learned style's page at home: level, experience and which powers work with it.</summary>
        void DrawGenreDetails(Genre g, float x, float y, float w, float bottom)
        {
            int level = Career.GenreLevel(g);
            var (have, need) = Career.GenreProgress(g);
            var head = new Rect(x, y, w, 120);
            Pill(head, Color.Lerp(Genres.ColorOf(g), Palette.Cream, 0.45f));
            bool known = Career.Knows(g);
            GUI.Label(new Rect(head.x + 24, head.y + 10, w - 560, 44), known ? $"<size=30><b>{g}</b></size>   Lv {level}/{Career.MaxGenreLevel}" : $"<size=30><b>{g}</b></size>   not learned", _text);
            if (Button(new Rect(head.xMax - 24 - 160, head.y + 12, 160, 44), "Back", Card, true))
                _homeGenre = null;

            // The style's action: practise it if known, or take the lesson that teaches it.
            var act = new Rect(head.xMax - 24 - 160 - 12 - 300, head.y + 12, 300, 44);
            bool atHome = _session.CanTakeLesson;
            var lesson = GenreLesson.For(g);
            if (known)
            {
                bool rested = !Career.TooTiredToPractise;
                bool ok = atHome && rested;
                string label = rested ? $"Practise {g}" : "Too tired, rest first";
                if (Button(act, label, ok ? Genres.ColorOf(g) : Disabled, ok))
                    PassTime(60, $"Practising {g}", () => _session.TakeLesson(lesson));
            }
            else
            {
                // New styles are learned in a lesson at the music store, not at home.
                Button(act, "Learn at the music store", Disabled, false);
            }

            string sub = !known ? $"{(lesson != null ? lesson.Description : "")}   ·   take a lesson at {MusicStore.Name}, the music store, to learn it"
                : (level >= Career.MaxGenreLevel ? "Mastered" : $"{have:0}/{need:0} xp to Lv {level + 1}") +
                  $"   ·   new songs: quality {Career.SongQualityRange(g).low}-{Career.SongQualityRange(g).high}" +
                  (Career.StyleBonuses ? $"   ·   +{(Career.GenreDamageMultiplier(g) - 1f) * 100f:0}% damage, +{(Career.GenreSpeedMultiplier(g) - 1f) * 100f:0}% speed" : "") +
                  $"   ·   practice: 1 hour, -{Career.PracticeEnergy:0} energy, " +
                  (level >= Career.MaxGenreLevel ? "" : $"{g} +{Career.PracticeXp(g):0} xp, ") + $"hero +{Career.HeroPracticeXp:0} xp";
            GUI.Label(new Rect(head.x + 24, head.y + 56, w - 48, 26), sub, _small);
            var bar = new Rect(head.x + 24, head.y + 90, w - 48, 14);
            Pill(bar, Palette.Cream);
            if (known && need > 0) Pill(new Rect(bar.x, bar.y, bar.width * have / need, bar.height), Genres.ColorOf(g));
            y += 136;

            if (!Career.PowersRemoved) DrawPowerTree(g, x, y, w, bottom, false);
        }

        /// <summary>
        /// A style's powers as a grid of tiles. Skill points are spent at the music store (canSpend: a paid
        /// one-hour lesson) or at home (free, but practising takes 3+ hours); elsewhere the tree is just shown.
        /// </summary>
        void DrawPowerTree(Genre g, float x, float y, float w, float bottom, bool canSpend)
        {
            int points = Career.SkillPoints(g);
            bool atHome = !canSpend && _session.CurrentPhase == BuskingSession.Phase.Home;
            GUI.Label(new Rect(x, y, w, 36), $"<b>{g} skill tree</b>   ·   <b>{points}</b> skill point{(points == 1 ? "" : "s")} to spend" +
                (canSpend ? "" : atHome ? "   ·   <size=17>practise a power here for free (it takes a few hours), or take a quicker paid lesson at the music store</size>"
                    : $"   ·   <size=17>add and level up powers at home or at {MusicStore.Name}, the music store</size>"), _text);
            y += 42;

            // The powers as a grid of tiles, two across, in a box that scrolls up and down (mouse wheel or the bar)
            // when there are more than fit.
            const int columns = 2;
            const float gap = 16f, tileH = 186f;
            float tileW = (w - 24 - gap * (columns - 1)) / columns; // leave room for the scroll bar
            var defs = UpgradeDef.Available;
            int rows = Mathf.CeilToInt(defs.Length / (float)columns);
            var view = new Rect(x, y, w, Mathf.Max(tileH, bottom - y));
            var content = new Rect(0, 0, w - 24, rows * (tileH + gap) - gap);
            // Clicks only count inside the visible box, not on tiles scrolled out of sight.
            bool mouseInView = view.Contains(Event.current.mousePosition);
            _treeScroll = GUI.BeginScrollView(view, _treeScroll, content, false, false);
            for (int i = 0; i < defs.Length; i++)
            {
                var def = defs[i];
                int owned = Career.Level(def.Id, g);
                bool maxed = owned >= def.MaxLevel;
                int needLvNext = def.SkillNeededFor(owned);
                bool unlocked = Career.CanUnlock(def, g);
                bool affordable = unlocked && points >= 1;
                var tile = new Rect((i % columns) * (tileW + gap), (i / columns) * (tileH + gap), tileW, tileH);
                Pill(tile, owned > 0 ? Color.Lerp(Genres.ColorOf(g), Palette.Cream, 0.78f) : Card);
                float tx = tile.x + 20, tw = tile.width - 40, ty = tile.y + 12;
                GUI.Label(new Rect(tx, ty, tw, 32), $"<b>{def.DisplayName}</b>", _text);
                ty += 34;

                // A pip for each level: filled once owned.
                float pip = Mathf.Min(20f, (tw - 120) / def.MaxLevel - 6);
                for (int k = 0; k < def.MaxLevel; k++)
                {
                    var pr = new Rect(tx + k * (pip + 6), ty + 4, pip, pip);
                    Dot(pr, k < owned ? Genres.ColorOf(g) : new Color(0.24f, 0.26f, 0.34f, 0.2f));
                }
                GUI.Label(new Rect(tx + def.MaxLevel * (pip + 6) + 6, ty, 120, 28), $"Lv {owned}/{def.MaxLevel}", _small);
                ty += 32;

                GUI.Label(new Rect(tx, ty, tw, 48), def.DisplayDescription, _small);
                ty += 50;

                int price = Career.PowerLessonPrice(def, g);
                int practice = BuskingSession.PowerPracticeMinutes(def, g);
                string label = maxed ? "Maxed" : !unlocked ? $"Needs Lv {needLvNext}" : points < 1 ? "No points"
                    : atHome && Career.TooTiredToPractise ? "Too tired\n<size=15>rest first</size>"
                    : atHome ? $"Practise (free)\n<size=15>1 pt · {practice / 60} hours</size>"
                    : !canSpend ? "At home or the store"
                    : Career.Cash < price ? $"Lesson £{price}\n<size=15>not enough cash</size>" : $"Lesson £{price}\n<size=15>1 pt · 1 hour</size>";
                if (!(canSpend || atHome) || (atHome && Career.TooTiredToPractise) || (canSpend && Career.Cash < price)) affordable = false;
                var btn = new Rect(tile.xMax - 20 - 200, tile.yMax - 58, 200, 46);
                bool canClick = affordable && mouseInView;
                var lessonDef = def;
                if (Button(btn, label, affordable ? Genres.ColorOf(g) : Disabled, canClick))
                {
                    if (atHome) PassTime(practice, "Practising", () => _session.PractisePowerAtHome(lessonDef, g));
                    else PassTime(60, "In a lesson", () => _session.TakePowerLesson(lessonDef, g));
                }
            }
            GUI.EndScrollView();
        }

        Vector2 _treeScroll;

        bool _showVenueFans;

        /// <summary>The fans who belong to this venue: who they are, what they like and when they tend to come by.</summary>
        void DrawVenueFans()
        {
            int vi = Career.VenueIndex;
            var fans = Career.FanBook.FindAll(f => f.Venue == vi);
            fans.Sort((a, b) => a.Hour != b.Hour ? a.Hour.CompareTo(b.Hour) : string.CompareOrdinal(a.Name, b.Name));
            const float rowH = 34f;
            int rows = Mathf.Max(1, (fans.Count + 1) / 2);
            var panel = Panel(1300, 250 + rows * rowH);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 34;
            GUI.Label(new Rect(x, y, w, 56), $"Fans at {_session.CurrentVenue.Name}", _title);
            y += 62;
            GUI.Label(new Rect(x, y, w, 30), fans.Count == 0
                ? "No fans here yet. Win someone over with a critical hit and they'll belong to this spot."
                : "They tend to come back around the hour you won them over (not the same day). <b>Likely now</b> means about now.", _small);
            y += 40;
            float colW = (w - 24) / 2;
            for (int i = 0; i < fans.Count; i++)
            {
                var f = fans[i];
                float cx = x + (i % 2) * (colW + 24), cy = y + (i / 2) * rowH;
                bool now = f.Day < GameClock.DayIndex && Career.FanHourWeight(f, GameClock.Hour) >= 0.5f;
                string when = GameClock.FormatHours(f.Hour - 1, f.Hour + 2);
                GUI.Label(new Rect(cx, cy, colW, rowH),
                    $"<b>{f.Name}</b>, {f.Age}{(f.Level > 0 ? $"  ·  Lv {f.Level}" : "")}  ·  {LikesText(f)}  ·  {when}" + (now ? "  <color=#2E7D4F><b>Likely now</b></color>" : ""), _small);
            }
            if (Button(new Rect(panel.x + 44, panel.yMax - 100, 260, 66), "Back", Card, true))
                _showVenueFans = false;
        }

        /// <summary>"likes Folk, Blues", for the list of a venue's fans.</summary>
        static string LikesText(FanRecord fan)
        {
            var liked = Taste.Of(fan).Liked;
            return liked.Count == 0 ? "easy-going" : "likes " + string.Join(", ", liked);
        }

        /// <summary>What's stopping the hero playing, or will make them play worse, before a set ("" when they're fine).</summary>
        static string PlayingShapeNote()
        {
            if (Career.Starving) return "<color=#B03A2E><b>Too hungry to play.</b></color> Grab a snack here, or go home and eat.";
            if (Career.TooIll) return $"<color=#B03A2E><b>Too ill to play.</b></color> Health {Career.HealthShown}: go home to eat, rest and sleep it off.";
            if (!Career.CanGig) return $"<color=#B03A2E><b>Too tired to play.</b></color> Rest here (+{Career.RestEnergyHere:0}), or go home where resting does more.";
            string runsOut = Career.Energy < Career.GigEnergyCost ? " You'll run out before the set ends." : "";
            if (Career.WornOut)
                return $"<color=#B03A2E><b>Worn out:</b></color> your powers are down {Mathf.RoundToInt((1f - Career.WornOutFactor) * 100)}% and get weaker as you tire.{(runsOut != "" ? runsOut : " Resting first helps.")}";
            string slower = Career.LowEnergy && Career.Hungry ? "<b>Tired and hungry:</b> both slow your playing down."
                : Career.LowEnergy ? "<b>Tired:</b> you'll strum more slowly." : Career.Hungry ? "<b>Hungry:</b> it slows your playing down." : "";
            return slower + (slower == "" ? runsOut.TrimStart() : runsOut);
        }

        /// <summary>A need before a set: its name and numbers over a bar like the profile's, with a tick where a penalty
        /// starts. The lighter end of the fill is what the set (or whatever `right` says) will use.</summary>
        void SetNeedMeter(Rect area, string name, float have, int shown, float most, float uses, float tick, Color colour, string right = null)
        {
            var row = new Rect(area.x, area.y - 2f, area.width, 24f);
            GUI.Label(row, $"<b>{name} {shown}</b>", _small);
            right ??= $"this set uses about {uses:0}";
            GUI.Label(row, right, new GUIStyle(_small) { alignment = TextAnchor.MiddleRight });
            var bar = new Rect(area.x, area.y + 25f, area.width, 16f);
            Pill(bar, Card);
            FillBar(bar, have / most, Color.Lerp(colour, Color.white, 0.4f));
            FillBar(bar, (have - uses) / most, colour);
            Line(new Rect(bar.x + bar.width * tick / most, bar.y - 3f, 2f, bar.height + 6f), Palette.UiTextSoft);
        }

        void DrawBriefing()
        {
            if (_showVenueFans) { DrawVenueFans(); return; }
            // A long blurb (The Local's) wraps onto a second line: the panel grows to make room.
            float blurbH = Mathf.Max(30f, _small.CalcHeight(new GUIContent(_session.CurrentVenue.Blurb), 1120 - 88));
            bool market = _session.CurrentVenue.Theme == VenueTheme.MarketSquare;
            bool offPeak = !_session.CurrentVenue.IsPeakAt(GameClock.Minutes) && _session.CurrentVenue.AlwaysOpen;
            string shape = PlayingShapeNote();
            var panel = Panel(1120, 672 + blurbH - 30f + (shape != "" ? 34f : 0f) + (market ? 54f : 0f) + (offPeak ? 34f : 0f) + (_session.MinutesTillBandHere() > 0 ? 54f : 0f));
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 34;

            var permit = _session.ActivePermit;
            var venueHere = _session.CurrentVenue;
            bool pub = !venueHere.NeedsPermit;
            if (pub) permit = null;
            GUI.Label(new Rect(x, y, w, 56), pub ? "Open mic night" : permit != null ? "Busking permit" : "No permit here", _title);
            DrawAdBoardButton(new Rect(x + w - 220, y + 2, 220, 52));
            y += 62;
            GUI.Label(new Rect(x, y, w, blurbH), _session.CurrentVenue.Blurb, _small);
            y += blurbH + 2;
            string slot = $"{_session.LocationName}, {GameClock.DateText}, {_session.PermitSlot}";
            GUI.Label(new Rect(x, y, w, 40), slot, _statNumber);
            y += 44;
            bool tooTired = !Career.CanGig;
            if (shape != "")
            {
                GUI.Label(new Rect(x, y, w, 30), shape, _small);
                y += 34;
            }
            // Energy and food, with what this set will use, and beside each the way to get some back.
            const float topUpW = 260f;
            float setFood = (Career.GigHunger + Career.HungerPerHour) * Career.SleepyDrain;
            SetNeedMeter(new Rect(x, y, w - topUpW - 24f, 44), "Energy", Career.Energy, Career.EnergyShown, Career.MaxEnergy, Career.GigEnergyCost,
                Career.TiredThreshold, Career.LowEnergy ? Palette.Coral : Palette.Leaf);
            if (Button(new Rect(x + w - topUpW, y, topUpW, 44), RestHereLabel, ButtonTeal, true))
                PassTime(60, "Resting", _session.RestHere);
            y += 52;
            SetNeedMeter(new Rect(x, y, w - topUpW - 24f, 44), "Food", Career.Fullness, Career.FullnessShown, Career.MaxFullness, setFood,
                Career.HungryThreshold, Career.Hungry ? Palette.Coral : Palette.Butter);
            // A kiosk by the pitch sells snacks; the Market Square has its food stalls instead (cheaper, more choice).
            bool canSnack = Career.CanBuy(Career.Snack);
            if (!market && Button(new Rect(x + w - topUpW, y, topUpW, 44), $"Snack £{Career.Snack.Price}  +{Career.Snack.Fills:0}", canSnack ? Palette.Butter : Disabled, canSnack))
                Career.TryEat(Career.Snack);
            y += 54;
            if (market)
            {
                GUI.Label(new Rect(x, y, 170, 44), "<b>Market stalls</b>", _small);
                var foods = Career.MarketFoods;
                float fw = (w - 170 - 12 * (foods.Length - 1)) / foods.Length;
                for (int i = 0; i < foods.Length; i++)
                {
                    var food = foods[i];
                    bool can = Career.CanBuy(food);
                    string label = $"<size=17>{food.Name} £{food.Price}  +{food.Fills:0}{(food.Minutes > 0 ? $" ({food.Minutes}m)" : "")}</size>";
                    if (Button(new Rect(x + 170 + i * (fw + 12), y, fw, 44), label, can ? Palette.Butter : Disabled, can))
                    {
                        if (food.Minutes > 0) PassTime(food.Minutes, "Eating", () => Career.TryEat(food));
                        else Career.TryEat(food);
                    }
                }
                y += 54;
            }
            int bandAway = _session.MinutesTillBandHere();
            if (bandAway > 0)
            {
                var away = Career.Band.FindAll(m => m.Away).ConvertAll(m => $"{m.FirstName} ({BuskingSession.NameOf(m.AwayAt)})");
                GUI.Label(new Rect(x, y, w - topUpW - 24f, 44), $"<b>Not here:</b> {string.Join(", ", away)}. They'll miss the set.", _small);
                if (Button(new Rect(x + w - topUpW, y, topUpW, 44), $"Call over  {bandAway} min", Palette.Lavender, true))
                    PassTime(bandAway, "Waiting for the band", _session.CallBand);
                y += 54;
            }
            bool early = permit != null && GameClock.Minutes < permit.StartMinutes;
            bool cantPay = pub && Career.CashForGigs < venueHere.EntryFee;
            bool pubClosed = pub && !venueHere.IsOpenAt(GameClock.Minutes);
            if (pub)
            {
                GUI.Label(new Rect(x, y, w, 30), pubClosed
                    ? $"<color=#B03A2E><b>{venueHere.Name} is closed.</b></color> Today it's open {venueHere.HoursText(GameClock.Weekday)}: come back then."
                    : cantPay
                    ? $"<color=#B03A2E><b>It's £{venueHere.EntryFee} to play</b></color> and you have {CashText}. Earn some busking outside first."
                    : $"Pay <b>£{venueHere.EntryFee}</b> at the bar to play a set. No permit needed indoors, and no police. The regulars are in already.", _small);
                y += 34;
            }
            else if (permit == null)
            {
                var next = BuskingSession.NextPermit(Career.VenueIndex);
                GUI.Label(new Rect(x, y, w, 30), $"<color={Palette.WarningHex}><b>No permit for now.</b></color> You can still busk, but if a police officer checks, you get a £{BuskingSession.NoPermitFine} fine ticket." +
                    (next != null ? $" Your permit here is for {next.DayText} {next.SlotText}." : ""), _small);
                y += 34;
            }
            else if (early)
            {
                GUI.Label(new Rect(x, y, w, 30), $"It's {GameClock.TimeText}. You're early: wait until {GameClock.Format(permit.StartHour * 60)} for your permit, or set up now without it (£{BuskingSession.NoPermitFine} fine if the police check).", _small);
                y += 34;
            }
            else if (permit != null && permit.Hours > 1)
            {
                GUI.Label(new Rect(x, y, w, 30), $"Permit until {GameClock.Format(permit.StartHour * 60 + permit.Hours * 60)}: {permit.EndMinutes - GameClock.Minutes} minutes left, including setting up. Leave and come back any time before then.", _small);
                y += 34;
            }
            if (offPeak)
            {
                GUI.Label(new Rect(x, y, w, 30), $"<b>It's off peak</b>, so not many people will come by. " +
                    (venueHere.IsOffPeakAllDay(GameClock.Weekday) ? "It's quiet here all day today." : $"Peak hours today are {venueHere.HoursText(GameClock.Weekday)}."), _small);
                y += 34;
            }
            if (_session.IsEvening && !pub)
            {
                GUI.Label(new Rect(x, y, w, 30), "Evening slot: the lamps are on and the street glows at dusk.", _small);
                y += 34;
            }
            // A story in the paper brings out people who like that style.
            var (story, buzz) = Career.NewsBuzz;
            if (story != null)
            {
                bool here = story.VenueName == _session.CurrentVenue.Name;
                GUI.Label(new Rect(x, y, w, 30), $"<b>In the paper:</b> your {story.Genre} story is drawing {story.Genre} fans out" +
                    (here ? ", especially here where it happened" : "") + $" (about {Mathf.RoundToInt(BuskingSession.NewsFanChance(_session.CurrentVenue) * 100)}% of groups, +{Mathf.RoundToInt((BuskingSession.NewsCrowdFactor(_session.CurrentVenue) - 1f) * 100)}% people).", _small);
                y += 34;
            }
            y += 6;

            const string howTo =
                "Your music does the work (walk with WASD or the arrows, but your powers dip while moving). Notes fly at passers-by and wear down their " +
                "resistance. At zero they stop, listen and tip. Win someone over with a critical hit and they become a fan.\n" +
                "Everyone has styles they like and styles they can't stand. The right one hits harder and keeps listeners around; " +
                "the wrong one makes them wander off. Learn more styles at the music store.";
            float hh = _text.CalcHeight(new GUIContent(howTo), w);
            GUI.Label(new Rect(x, y, w, hh), howTo, _text);
            y += hh + 18;

            GUI.Label(new Rect(x, y, w - 300, 30), SetListNote(), _small);
            int fansHere = Career.FansAt(Career.VenueIndex);
            if (Button(new Rect(x + w - 280, y - 8, 280, 44), $"Fans here ({fansHere})", Palette.Butter, true))
                _showVenueFans = true;

            if (Button(new Rect(panel.x + 44, panel.yMax - 100, 260, 66), "Back to map", Card, true))
                _session.ShowMap();
            // With a permit running: start. Without one: busk anyway (risking a fine). Early for a permit: either.
            float sx = panel.x + 44 + 280, sw = panel.width - 88 - 280;
            bool blocked = tooTired || cantPay || pubClosed; // (too tired also covers starving)
            string blockedLabel = pubClosed ? "Closed" : Career.Starving ? "Too hungry" : Career.TooIll ? "Too ill" : tooTired ? "Too tired" : $"Need £{venueHere.EntryFee}";
            if (early)
            {
                float half = (sw - 12) / 2;
                if (Button(new Rect(sx, panel.yMax - 100, half, 66), blocked ? blockedLabel : "Set up now, no permit", blocked ? Disabled : Palette.Butter, !blocked))
                    _session.BeginPrep(false);
                // Waiting rests you (energy back at the resting rate), so it can get you past "too tired".
                int waitMins = permit.StartMinutes - GameClock.Minutes;
                float waitGain = Mathf.Min(Career.MaxEnergy - Career.Energy, BuskingSession.WaitRestEnergy(waitMins));
                bool waitBlocked = Career.Starving || Career.TooIll || Career.Energy + waitGain < Career.MinGigEnergy;
                string waitLabel = waitBlocked ? blockedLabel
                    : $"Set up for {GameClock.Format(permit.StartHour * 60)}" + (waitGain >= 1f ? $"\n<size=16>then rest till it starts</size>" : "");
                if (Button(new Rect(sx + half + 12, panel.yMax - 100, half, 66), waitLabel, waitBlocked ? Disabled : Palette.Coral, !waitBlocked))
                    _session.BeginPrep(true);
            }
            else if (Button(new Rect(sx, panel.yMax - 100, sw, 66),
                    blocked ? blockedLabel : pub ? $"Set up to play (£{venueHere.EntryFee})" : permit == null ? "Set up without a permit" : "Set up",
                    blocked ? Disabled : permit == null ? Palette.Butter : Palette.Coral, !blocked))
                _session.BeginPrep(permit != null);
        }

        /// <summary>
        /// Home's Styles section: a card per style with its level and an xp bar. Click a card to open that style's
        /// page (practise or learn it there, and its skill tree).
        /// </summary>
        float DrawSkills(float x, float y, float w)
        {
            GUI.Label(new Rect(x, y, w, 40), "Styles", _statNumberLeft);
            y += 46;

            const int columns = 4;
            const float gap = 14f, cardH = 124f;
            float cardW = (w - gap * (columns - 1)) / columns;
            bool canClick = _session.CurrentPhase == BuskingSession.Phase.Home && !Travelling && !Passing;
            for (int i = 0; i < GenreLesson.All.Length; i++)
            {
                var g = GenreLesson.All[i].Genre;
                bool known = Career.Knows(g);
                int level = Career.GenreLevel(g);
                var (have, need) = Career.GenreProgress(g);
                int pts = known ? Career.SkillPoints(g) : 0;
                var card = new Rect(x + (i % columns) * (cardW + gap), y + (i / columns) * (cardH + gap), cardW, cardH);
                bool hover = canClick && card.Contains(Event.current.mousePosition);
                Color fill = known ? Color.Lerp(Genres.ColorOf(g), Palette.Cream, 0.62f) : Card;
                if (hover) fill = Color.Lerp(fill, Color.white, 0.25f);
                Pill(new Rect(card.x, card.y + 4, card.width, card.height), new Color(0.24f, 0.26f, 0.34f, 0.18f));
                Pill(card, fill);

                float cx = card.x + 18, cw = card.width - 36;
                GUI.Label(new Rect(cx, card.y + 10, cw, 34), $"<size=26><b>{g}</b></size>", _text);
                string status = !known ? "Not learned" : level >= Career.MaxGenreLevel ? $"Lv {level}  ·  mastered" : $"Lv {level}/{Career.MaxGenreLevel}";
                GUI.Label(new Rect(cx, card.y + 44, cw, 26), status, _small);
                if (pts > 0)
                    GUI.Label(new Rect(cx, card.y + 44, cw, 26), $"<b>{pts} pt{(pts == 1 ? "" : "s")}!</b>", new GUIStyle(_small) { alignment = TextAnchor.MiddleRight });

                // Experience towards the next level.
                var bar = new Rect(cx, card.y + 78, cw, 14);
                Pill(bar, Palette.Cream);
                float frac = !known ? 0f : need > 0 ? Mathf.Clamp01(have / need) : 1f;
                if (frac > 0f) Pill(new Rect(bar.x, bar.y, Mathf.Max(bar.height, bar.width * frac), bar.height), Genres.ColorOf(g));
                GUI.Label(new Rect(cx, card.y + 94, cw, 24), !known ? "Learn at the music store" : need > 0 ? $"{have:0}/{need:0} xp" : "Max level", _small);

                if (canClick && GUI.Button(card, GUIContent.none, GUIStyle.none))
                    _homeGenre = g;
            }
            int rows = Mathf.CeilToInt(GenreLesson.All.Length / (float)columns);
            y += rows * (cardH + gap) + 2;
            GUI.Label(new Rect(x, y, w, 30), "Click a style to practise it: it earns experience for the style (better songs) and for you. New ones are learned at the music store.", _small);
            y += 34;
            return y;
        }

        // ---------- Newspaper ----------

        static readonly Color Newsprint = new Color(0.96f, 0.94f, 0.89f);
        static readonly Color NewsInk = new Color(0.16f, 0.17f, 0.2f);
        GUIStyle _masthead, _headline, _standfirst, _column, _caption;
        bool _newspaperOpen;

        // Under the corner clock (a little lower mid-set, below the set's time bar).
        Rect NewspaperIconRect => new Rect(8, _session != null && _session.IsPlaying ? 172 : 140, 150, 170);

        /// <summary>Reading the paper mid-set pauses the set, like the options.</summary>
        void SetNewspaperOpen(bool open)
        {
            _newspaperOpen = open;
            if (_session != null && _session.IsPlaying) Time.timeScale = open ? 0f : 1f;
            else if (!open && !_optionsOpen) Time.timeScale = 1f;
        }

        /// <summary>A folded paper with a "NEW" badge, bobbing gently until it's clicked.</summary>
        /// <summary>Under the newspaper when that's showing too.</summary>
        Rect LevelUpIconRect(bool belowPaper)
        {
            var paper = NewspaperIconRect;
            return new Rect(8, belowPaper ? paper.yMax + 16 : paper.y, 150, 150);
        }

        /// <summary>"Level up!": a gold badge with an up arrow and the points to spend, bobbing on the left.</summary>
        void DrawLevelUpIcon(bool belowPaper)
        {
            var area = LevelUpIconRect(belowPaper);
            bool hover = area.Contains(Event.current.mousePosition);
            float bob = Mathf.Sin(Time.unscaledTime * 3f + 1.3f) * 4f;
            var badge = new Rect(area.x + 25, area.y + 12 + bob, 100, 100);
            Dot(new Rect(badge.x + 4, badge.y + 7, badge.width, badge.height), PanelShadow);
            Dot(badge, hover ? Color.Lerp(Palette.Butter, Color.white, 0.4f) : Palette.Butter);
            Dot(new Rect(badge.x + 8, badge.y + 8, badge.width - 16, badge.height - 16), Palette.Leaf);
            Tri(new Rect(badge.x + 24, badge.y + 18, 52, 32), Palette.Cream, true);
            Line(new Rect(badge.x + 39, badge.y + 49, 22, 32), Palette.Cream);
            var count = new Rect(badge.xMax - 34, badge.y - 10, 48, 32);
            Pill(count, Palette.Coral);
            GUI.Label(count, $"<size=17>+{Career.AttributePoints}</size>", _buttonText);
            GUI.Label(new Rect(area.x - 10, badge.yMax + 10, area.width + 20, 28), hover ? "Spend points" : "Level up!", Centred(_small));
        }

        void DrawNewspaperIcon()
        {
            var area = NewspaperIconRect;
            bool hover = area.Contains(Event.current.mousePosition);
            float bob = Mathf.Sin(Time.unscaledTime * 3f) * 4f;
            var paper = new Rect(area.x + 14, area.y + 16 + bob, 122, 104);
            Pill(new Rect(paper.x + 4, paper.y + 7, paper.width, paper.height), PanelShadow);
            Pill(paper, hover ? Color.Lerp(Newsprint, Color.white, 0.5f) : Newsprint);
            // Masthead, a photo and lines of text.
            Pill(new Rect(paper.x + 12, paper.y + 12, paper.width - 24, 14), NewsInk);
            Pill(new Rect(paper.x + 12, paper.y + 34, 40, 40), new Color(0.66f, 0.66f, 0.64f));
            for (int i = 0; i < 4; i++)
                Pill(new Rect(paper.x + 60, paper.y + 36 + i * 11, paper.width - 72 - (i == 3 ? 18 : 0), 5), new Color(0.55f, 0.56f, 0.6f));
            Pill(new Rect(paper.x + 12, paper.y + 84, paper.width - 24, 5), new Color(0.55f, 0.56f, 0.6f));
            // "NEW" badge.
            var badge = new Rect(paper.xMax - 46, paper.y - 14, 60, 32);
            Pill(badge, Palette.Coral);
            GUI.Label(badge, "<size=17>NEW</size>", _buttonText);
            GUI.Label(new Rect(area.x - 10, paper.yMax + 10, area.width + 20, 28), hover ? "Read the paper" : "Morning paper", Centred(_small));
        }

        /// <summary>The morning after a reporter was won over: the busker's story in the local paper.</summary>
        void DrawNewspaper()
        {
            var article = Career.PendingArticle;
            if (_masthead == null)
            {
                _masthead = new GUIStyle(_text) { fontSize = 66, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
                _masthead.normal.textColor = NewsInk;
                _headline = new GUIStyle(_text) { fontSize = 46, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
                _headline.normal.textColor = NewsInk;
                _standfirst = new GUIStyle(_text) { fontSize = 24, fontStyle = FontStyle.Italic, alignment = TextAnchor.UpperLeft };
                _standfirst.normal.textColor = new Color(0.3f, 0.31f, 0.36f);
                _column = new GUIStyle(_text) { fontSize = 21, alignment = TextAnchor.UpperLeft };
                _column.normal.textColor = NewsInk;
                _caption = new GUIStyle(_small) { fontStyle = FontStyle.Italic, alignment = TextAnchor.UpperLeft };
                foreach (var st in new[] { _masthead, _headline, _standfirst, _column, _caption }) Palette.NoHover(st);
            }

            float width = Mathf.Min(1180, _w - 60), height = Mathf.Min(900, _h - 120);
            var paper = new Rect((_w - width) / 2f, 92 + (_h - 92 - height) / 2f, width, height);
            Pill(new Rect(paper.x + 8, paper.y + 12, paper.width, paper.height), PanelShadow);
            Pill(paper, Newsprint);
            float x = paper.x + 50, w = paper.width - 100, y = paper.y + 24;

            GUI.Label(new Rect(x, y, w, 30), "You're in the paper!", Centred(_small));
            y += 30;
            GUI.Label(new Rect(x, y, w, 78), NewspaperArticle.PaperName, _masthead);
            y += 80;
            Pill(new Rect(x, y, w, 4), NewsInk);
            GUI.Label(new Rect(x, y + 6, w, 30), article.DateLine, Centred(_small));
            Pill(new Rect(x, y + 38, w, 2), NewsInk);
            y += 54;

            float hh = _headline.CalcHeight(new GUIContent(article.Headline), w);
            GUI.Label(new Rect(x, y, w, hh), article.Headline, _headline);
            y += hh + 6;
            float sh = _standfirst.CalcHeight(new GUIContent(article.Standfirst), w);
            GUI.Label(new Rect(x, y, w, sh), article.Standfirst, _standfirst);
            y += sh + 14;

            // Left: a photo of the busker at work. Right: the story.
            float picW = Mathf.Min(420, w * 0.4f), picH = picW * 0.72f;
            var pic = new Rect(x, y, picW, picH);
            DrawNewspaperPhoto(pic);
            float ch = _caption.CalcHeight(new GUIContent(article.Caption), picW);
            GUI.Label(new Rect(x, pic.yMax + 8, picW, ch), article.Caption, _caption);

            float colX = x + picW + 34, colW = w - picW - 34;
            GUI.Label(new Rect(colX, y, colW, 28), $"<b>{article.Byline}</b>", _small);
            float bh = _column.CalcHeight(new GUIContent(article.Body), colW);
            GUI.Label(new Rect(colX, y + 36, colW, bh), article.Body, _column);

            if (Button(new Rect(paper.xMax - 50 - 320, paper.yMax - 92, 320, 64), "Put the paper down", ButtonTeal, true))
            {
                Career.ReadNewspaper();
                SetNewspaperOpen(false);
            }
        }

        /// <summary>A little black-and-white "photo": the busker with a guitar and a couple of onlookers.</summary>
        void DrawNewspaperPhoto(Rect r)
        {
            Pill(r, new Color(0.72f, 0.72f, 0.7f));
            Pill(new Rect(r.x, r.y + r.height * 0.62f, r.width, r.height * 0.38f), new Color(0.62f, 0.62f, 0.6f)); // pavement
            float u = r.width / 420f;
            void Person(float cx, float feetY, float s, Color shirt)
            {
                Pill(new Rect(cx - 26 * u * s, feetY - 60 * u * s, 18 * u * s, 60 * u * s), new Color(0.25f, 0.25f, 0.27f));
                Pill(new Rect(cx + 8 * u * s, feetY - 60 * u * s, 18 * u * s, 60 * u * s), new Color(0.25f, 0.25f, 0.27f));
                Pill(new Rect(cx - 36 * u * s, feetY - 140 * u * s, 72 * u * s, 86 * u * s), shirt);
                Pill(new Rect(cx - 30 * u * s, feetY - 200 * u * s, 60 * u * s, 60 * u * s), new Color(0.84f, 0.83f, 0.8f));
            }
            float feet = r.y + r.height * 0.88f;
            Person(r.x + r.width * 0.16f, feet - 30 * u, 0.8f, new Color(0.5f, 0.5f, 0.5f));
            Person(r.x + r.width * 0.84f, feet - 24 * u, 0.85f, new Color(0.42f, 0.42f, 0.44f));
            float bx = r.x + r.width * 0.5f;
            Person(bx, feet, 1f, new Color(0.88f, 0.88f, 0.86f));
            // Guitar across the body, and the open case at their feet.
            Pill(new Rect(bx - 6 * u, feet - 108 * u, 70 * u, 52 * u), new Color(0.35f, 0.35f, 0.36f));
            Pill(new Rect(bx - 62 * u, feet - 96 * u, 66 * u, 14 * u), new Color(0.3f, 0.3f, 0.3f));
            Pill(new Rect(bx + 50 * u, feet - 26 * u, 110 * u, 36 * u), new Color(0.3f, 0.3f, 0.31f));
            // Halftone-ish frame.
            Pill(new Rect(r.x, r.y, r.width, 3), NewsInk);
            Pill(new Rect(r.x, r.yMax - 3, r.width, 3), NewsInk);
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
            if (_painting != null) { _painting.Rounded(rect, color, _box.border.left); return; }
            if (NothingToDraw) return;
            var old = GUI.backgroundColor;
            GUI.backgroundColor = color;
            GUI.Box(rect, GUIContent.none, _box);
            GUI.backgroundColor = old;
        }

        bool Button(Rect rect, string label, Color color, bool enabled)
        {
            bool hover = enabled && rect.Contains(Event.current.mousePosition);
            // Buttons are the only things that change on hover: the fill lightens. The label stays dark,
            // and the fill is kept light enough for it to read at 4.5:1 or better.
            color = Palette.ReadableFill(color, Palette.UiText);
            Color fill = hover ? Color.Lerp(color, Color.white, 0.18f) : color;
            Pill(new Rect(rect.x, rect.y + 4, rect.width, rect.height), new Color(0.24f, 0.26f, 0.34f, 0.18f));
            Pill(rect, fill);
            GUI.Label(rect, label, _buttonText);
            if (!enabled || Travelling || Passing) return false;
            // Invisible button on top does the clicking.
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        static GUIStyle Centred(GUIStyle s) => new GUIStyle(s) { alignment = TextAnchor.MiddleCenter };

        GUIStyle _statNumberLeft;
        GUIStyle _mapLabel;
        GUIStyle _field;

        void EnsureStyles()
        {
            if (_text != null) return;

            _text = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22, wordWrap = true, richText = true, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(0, 0, 0, 0)
            };
            _text.normal.textColor = Palette.UiText;
            Palette.NoHover(_text); // the styles below copy this, so none of them change on hover
            _textCentre = new GUIStyle(_text) { alignment = TextAnchor.MiddleCenter };
            _textRight = new GUIStyle(_text) { alignment = TextAnchor.MiddleRight };
            _small = new GUIStyle(_text) { fontSize = 18 };
            _small.normal.textColor = Palette.UiTextSoft;
            _bigCentre = new GUIStyle(_text) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _title = new GUIStyle(_text) { fontSize = 44, fontStyle = FontStyle.Bold };
            _title.normal.textColor = TitleColor;
            _statNumber = new GUIStyle(_text) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _statNumberLeft = new GUIStyle(_statNumber) { alignment = TextAnchor.MiddleLeft, fontSize = 26 };
            _statLabel = new GUIStyle(_small) { alignment = TextAnchor.UpperCenter };
            _buttonText = new GUIStyle(_text) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            _buttonText.normal.textColor = Palette.UiText;

            _mapLabel = new GUIStyle(_text) { fontSize = 18, wordWrap = false };
            _mapLabel.normal.textColor = new Color(0.30f, 0.32f, 0.40f); // solid: readable on grass, water and roads
            _field = new GUIStyle(_text) { fontSize = 26, alignment = TextAnchor.MiddleLeft, wordWrap = false };
            _box = new GUIStyle { border = new RectOffset(18, 18, 18, 18) };
            _box.normal.background = PlaceholderArt.RoundedTexture(48, 18);
            _tile = new GUIStyle { border = new RectOffset(6, 6, 6, 6) };
            _tile.normal.background = PlaceholderArt.RoundedTexture(16, 6);
            Palette.NoHover(_tile);
            // Re-apply after changing colours, so hover/pressed always match the normal look.
            foreach (var st in new[] { _text, _textCentre, _textRight, _small, _bigCentre, _title, _statNumber, _statNumberLeft, _statLabel, _buttonText, _mapLabel, _field, _box })
                Palette.NoHover(st);

            _heart = PlaceholderArt.Heart.texture;
            _circle = PlaceholderArt.Circle.texture;
        }
    }
}
