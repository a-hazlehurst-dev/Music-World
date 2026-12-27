using System.Collections.Generic;
using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The band popup: who's in the band, a page to look after each of them, and a notice board for each place that
    /// takes "musician wanted" ads.</summary>
    public partial class BuskingHUD
    {
        bool _bandOpen;
        BandMember _bandShown; // whose page is open (null: the hero's, or the notice boards)
        bool _heroShown;
        BandMember _leaving; // asked to let them go once: the next click does it

        /// <summary>The board the hero is standing at (at the store, or a venue that's open), or null.</summary>
        AdPlace? BoardHere()
        {
            switch (_session.CurrentPhase)
            {
                case BuskingSession.Phase.MusicStore: return AdPlace.MusicStore;
                case BuskingSession.Phase.Briefing:
                    return _session.CurrentVenue.IsOpenAt(GameClock.Minutes) ? Career.AdPlaceAt(Career.VenueIndex) : null;
                default: return null;
            }
        }

        /// <summary>A way in from the music store, or a venue with a board. Nothing anywhere else.</summary>
        void DrawAdBoardButton(Rect r)
        {
            if (BoardHere() != null && Button(r, "Find a band", Palette.Lavender, true)) OpenBand();
        }

        void OpenBand()
        {
            _bandOpen = true;
            _leaving = null;
            _heroShown = false;
            // Straight to the boards from a place with one or when there are answers, otherwise to whoever needs something.
            _bandShown = BoardHere() != null || Career.NewAnswers > 0 || Career.Band.Count == 0 ? null
                : Career.Band.Find(m => BandTrouble(m) != null) ?? Career.Band.Find(m => m.Points > 0) ?? Career.Band[0];
        }

        /// <summary>What's wrong with a member, worst first, or null: something the player can put right.</summary>
        static string BandTrouble(BandMember m) => m.TooIll ? "too ill to play" : m.Starving ? "starving" : m.LowSince >= 0 ? "may leave soon"
            : m.Energy < Career.MinGigEnergy ? "too tired to play" : m.Hungry ? "hungry" : m.LowEnergy ? "low energy" : null;

        /// <summary>The map tray's band button, with how many new answers there are, or a mark if a member needs something.</summary>
        void DrawBandTile(Rect r)
        {
            int answers = Career.NewAnswers;
            var member = Career.Band.Find(m => BandTrouble(m) != null);
            var learner = Career.Band.Find(m => m.Points > 0);
            string tip = answers > 0 ? $"{answers} new answer{(answers == 1 ? "" : "s")} to your ad"
                : member != null ? $"{BandTitle}: {member.FirstName} is {BandTrouble(member).Replace("may leave", "unhappy and may leave")}"
                : learner != null ? $"{BandTitle}: {learner.FirstName} has points to spend" : BandTitle;
            if (MapIconButton(r, PlaceholderArt.BandIcon, Palette.Butter, tip)) OpenBand();
            string mark = answers > 0 ? $"{answers}" : member != null ? "!" : learner != null ? "+" : null;
            if (mark == null) return;
            var badge = new Rect(r.xMax - 20f, r.y - 8f, 30f, 28f);
            Pill(badge, answers == 0 && member == null ? Palette.Butter : Palette.Coral);
            GUI.Label(badge, $"<size=17>{mark}</size>", _buttonText);
        }

        float _bandNoticeUntil;
        string _bandNotice;

        /// <summary>News from the band (someone's unhappy, or has left), one at a time for a few seconds.</summary>
        void DrawBandNotice()
        {
            if (_bandNotice == null || Time.unscaledTime > _bandNoticeUntil)
            {
                _bandNotice = null;
                if (Career.BandNews.Count == 0) return;
                _bandNotice = Career.BandNews[0];
                Career.BandNews.RemoveAt(0);
                _bandNoticeUntil = Time.unscaledTime + 6f;
            }
            var card = new Rect(_w / 2f - 360, 376, 720, 60);
            Pill(new Rect(card.x + 4, card.y + 8, card.width, card.height), PanelShadow);
            Pill(card, Palette.ReadableFill(Palette.Peach, Palette.UiText));
            GUI.Label(card, _bandNotice, Centred(_small));
        }

        void DrawBand()
        {
            var panel = Panel(1300, 940);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 28;
            GUI.Label(new Rect(x, y, w, 56), "Your band", _title);
            // Its name, typed straight in. (No angle brackets: they'd be taken for text styles.)
            var field = new Rect(x + 262, y + 2, w - 262 - 224, 52);
            Pill(field, Card);
            var typing = new Rect(field.x + 20, field.y, field.width - 40, field.height);
            Career.BandName = GUI.TextField(typing, Career.BandName, Career.MaxBandNameLength, _field).Replace("<", "").Replace(">", "");
            if (Career.BandName.Length == 0) GUI.Label(typing, "<color=#5F6472>Type a name for the band</color>", _small);
            if (Button(new Rect(panel.xMax - 44 - 200, y + 2, 200, 52), "Close", ButtonTeal, true)) _bandOpen = false;
            y += 62;
            int cuts = 0;
            foreach (var m in Career.Band) if (m.PlaysNext) cuts += m.CutPercent;
            int share = Career.BandShareAfter(cuts);
            GUI.Label(new Rect(x, y, w, 30), cuts == 0 ? $"Members play beside {Career.BuskerName} in sets, for a cut of the tips."
                : $"Of the next set's tips, {Career.BuskerName} keeps {100 - cuts - share}%, {cuts}% goes to the members and {share}% to the band's cash.", _small);
            y += 40;
            if (HasBandCash) DrawBandCash(new Rect(x, y, w, 52));
            y += 66;

            if (_bandShown != null && !Career.Band.Contains(_bandShown)) _bandShown = null;
            const float gap = 14f, tileH = 132f;
            int slots = Career.MaxBandMembers + 2; // the hero first, and the notice boards last
            float mw = (w - gap * (slots - 1)) / slots;
            for (int i = 0; i < slots; i++)
            {
                var r = new Rect(x + i * (mw + gap), y, mw, tileH);
                if (i == 0) DrawHeroTile(r);
                else if (i <= Career.Band.Count) DrawMemberTile(r, Career.Band[i - 1]);
                else if (i == slots - 1) DrawBoardsTile(r);
                else
                {
                    Pill(r, Card);
                    GUI.Label(r, "<color=#5F6472>empty place</color>", Centred(_small));
                }
            }
            y += tileH + 20;
            if (_heroShown) DrawHeroInBand(x, y, w);
            else if (_bandShown != null) DrawMember(_bandShown, x, y, w, panel.yMax - 34);
            else DrawBoards(x, y, w, panel.yMax - 34);
        }

        /// <summary>The band's cash is worth showing: there's a band, or something left from one.</summary>
        static bool HasBandCash => Career.Band.Count > 0 || Career.BandCash > 0m;
        /// <summary>What there is for a permit or to play indoors: "£12.00, and £8.50 in the band's cash".</summary>
        static string CashText => Money.Text(Career.Cash) + (Career.BandCash > 0m ? $", and {Money.Text(Career.BandCash)} in the band's cash" : "");

        /// <summary>The shared cash: how much there is, what goes in from each set, and moving some by hand.</summary>
        void DrawBandCash(Rect r)
        {
            Pill(r, Card);
            GUI.Label(new Rect(r.x + 18, r.y, 250, r.height), $"<b>Band cash {Money.Text(Career.BandCash)}</b>", _text);
            GUI.Label(new Rect(r.x + 262, r.y, 330, r.height), "pays for permits and entry fees first", _small);
            float x = r.xMax - 6 - 126, y = r.y + 6, h = r.height - 12;
            if (Button(new Rect(x, y, 126, h), $"<size=18>Take £{Career.BandCashStep}</size>", Palette.Butter, Career.BandCash > 0m)) Career.MoveBandCash(-1);
            x -= 134;
            if (Button(new Rect(x, y, 126, h), $"<size=18>Put in £{Career.BandCashStep}</size>", Palette.Butter, Career.Cash > 0m)) Career.MoveBandCash(1);
            x -= 62;
            if (Button(new Rect(x, y, 46, h), "+", Palette.Butter, Career.BandShare < Career.HighestBandShare)) Career.ChangeBandShare(1);
            x -= 146;
            GUI.Label(new Rect(x, y, 146, h), $"<b>{Career.BandShare}%</b> of tips", Centred(_small));
            x -= 46;
            if (Button(new Rect(x, y, 46, h), "-", Palette.Butter, Career.BandShare > 0)) Career.ChangeBandShare(-1);
        }

        /// <summary>What the band's called, for a title or the start of a sentence.</summary>
        static string BandTitle => string.IsNullOrWhiteSpace(Career.BandName) ? "Your band" : Career.BandName.Trim();

        /// <summary>Someone in the band, in a tile that opens their page.</summary>
        void DrawMemberTile(Rect r, BandMember m)
        {
            string trouble = BandTrouble(m);
            string state = trouble != null ? $"<color={WorseColour}><b>{Capital(trouble)}</b></color>" : m.SitsOut ? "Sitting out" : m.Away ? $"At {BuskingSession.NameOf(m.AwayAt)}" : "In the next set";
            if (!DrawPersonTile(r, _bandShown == m && !_heroShown, m.FirstName, m.Instrument, m.Level, m.Cash, state, m.Points)) DrawBandFace(TileFace(r), m);
            else
            {
                _bandShown = m;
                _heroShown = false;
                _leaving = null;
            }
        }

        /// <summary>The hero comes first, in a tile like everyone else's.</summary>
        void DrawHeroTile(Rect r)
        {
            string trouble = Career.TooIll ? "too ill to play" : Career.Starving ? "starving" : Career.Energy < Career.MinGigEnergy ? "too tired to play"
                : Career.Hungry ? "hungry" : Career.LowEnergy ? "low energy" : null;
            string state = trouble != null ? $"<color={WorseColour}><b>{Capital(trouble)}</b></color>" : "Leads the band";
            if (DrawPersonTile(r, _heroShown, Career.BuskerName, Career.Instrument, Career.HeroLevel, Career.Cash, state, Career.AttributePoints)) _heroShown = true;
            DrawFace(TileFace(r), (Palette.BuskerShirt, Palette.Skin[0], Palette.Hair[0]), false);
        }

        static Rect TileFace(Rect tile) => new Rect(tile.x + 12, tile.y + 10, 50, 50);

        /// <summary>The tile itself, all but the face. True when it's clicked.</summary>
        bool DrawPersonTile(Rect r, bool shown, string name, Instrument plays, int level, decimal cash, string state, int points)
        {
            if (shown) Pill(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), Palette.Ink);
            bool hover = r.Contains(Event.current.mousePosition);
            Pill(r, Color.Lerp(AttributeDef.For(plays).Color, Palette.Cream, hover ? 0.74f : 0.62f));
            float textW = r.width - 78;
            GUI.Label(new Rect(r.x + 72, r.y + 8, textW, 30), $"<size={(name.Length > 12 ? 16 : 21)}><b>{name}</b></size>", _text);
            GUI.Label(new Rect(r.x + 72, r.y + 36, textW, 26), AttributeDef.For(plays).Name, _small);
            GUI.Label(new Rect(r.x + 14, r.y + 68, r.width - 28, 26), $"Level {level}   ·   {Money.Text(cash)}", _small);
            GUI.Label(new Rect(r.x + 14, r.y + 96, r.width - 28, 28), $"<size=17>{state}</size>", _small);
            if (points > 0)
            {
                // On the corner, clear of the text.
                var badge = new Rect(r.xMax - 78, r.y - 16, 84, 26);
                Pill(badge, Palette.Butter);
                GUI.Label(badge, $"<size=15>{points} point{(points == 1 ? "" : "s")}</size>", Centred(_small));
            }
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        /// <summary>The hero's page: how they're doing, their attributes and skills. The rest is on their profile.</summary>
        void DrawHeroInBand(float x, float y, float w)
        {
            GUI.Label(new Rect(x, y, w - 224, 44), $"<b>{Career.BuskerName}</b>, {Career.BuskerAge}   ·   {Career.Fans} fan{(Career.Fans == 1 ? "" : "s")}   ·   {Career.SetsPlayed} set{(Career.SetsPlayed == 1 ? "" : "s")} played", _text);
            if (Button(new Rect(x + w - 200, y, 200, 44), "<size=19>Full profile</size>", Palette.Butter, true))
            {
                _bandOpen = false;
                _profileOpen = true;
            }
            y += 58;
            DrawNeedMeters(new Rect(x, y, w, 44));
            y += 62;
            y = DrawHeroLevel(x, y, w);
            y = DrawAttributeCards(x, y, w) + 16;
            DrawProfileSkills(x, y, w);
        }

        void DrawBoardsTile(Rect r)
        {
            if (_bandShown == null && !_heroShown) Pill(new Rect(r.x - 4, r.y - 4, r.width + 8, r.height + 8), Palette.Ink);
            int answers = Career.NewAnswers;
            Pill(r, r.Contains(Event.current.mousePosition) ? Palette.Cream : Card);
            GUI.Label(new Rect(r.x + 16, r.y + 8, r.width - 32, 34), "<b>Notice boards</b>", _text);
            GUI.Label(new Rect(r.x + 16, r.y + 40, r.width - 32, 56), Career.BandFull ? "The band is full" :
                answers > 0 ? $"<b>{answers} new answer{(answers == 1 ? "" : "s")}</b>" : Career.Ads.Count > 0 ? $"{Career.Ads.Count} ad{(Career.Ads.Count == 1 ? "" : "s")} up" : "Look for players", _small);
            if (!GUI.Button(r, GUIContent.none, GUIStyle.none)) return;
            _bandShown = null;
            _heroShown = false;
        }

        /// <summary>One member's page: level, meters, attributes and skills, and what the player can do for (or about) them.</summary>
        void DrawMember(BandMember m, float x, float y, float w, float bottom)
        {
            var right = new GUIStyle(_small) { alignment = TextAnchor.MiddleRight };
            bool top = m.Level >= Career.MaxMemberLevel;
            float need = Career.HeroXpToNext(m.Level);
            GUI.Label(new Rect(x, y, 150, 40), $"Level {m.Level}", _statNumberLeft);
            var bar = new Rect(x + 150, y + 13, w - 150 - 470, 14);
            Pill(bar, Card);
            FillBar(bar, top ? 1f : m.Xp / need, Palette.Butter);
            GUI.Label(new Rect(bar.xMax + 16, y, 150, 40), top ? "top level" : $"{Mathf.FloorToInt(m.Xp)}/{need:0} xp", _small);
            GUI.Label(new Rect(x + w - 300, y, 300, 40), $"{m.Name}, {m.Age}{(m.Points > 0 ? $"   ·   <b>{m.Points} to spend</b>" : "")}", right);
            y += 58;

            DrawNeedMeters(new Rect(x, y, w, 44), m);
            y += 58;
            GUI.Label(new Rect(x, y, w, 28), MemberText(m), _small);
            y += 42;

            y = DrawMemberAttributes(m, x, y, w) + 20;

            foreach (var def in HeroSkillDef.All)
            {
                if (def.Instrument != m.Instrument) continue;
                bool has = m.HasSkill(def);
                float value = m.SkillValue(def.Id);
                GUI.Label(new Rect(x, y, 170, 30), $"<b>{def.Name}</b>", _text);
                if (has)
                {
                    var track = new Rect(x + 170, y + 9, 220, 14);
                    Pill(track, Card);
                    FillBar(track, value / Career.MaxSkill, AttributeDef.For(m.Instrument).Color);
                    GUI.Label(new Rect(track.xMax + 14, y, w - 410, 30), $"<b>{Mathf.FloorToInt(value)}</b>   {def.Effect(value)}   ·   improves with use", _small);
                }
                else GUI.Label(new Rect(x + 170, y, w - 170, 30), $"Learned at level {def.Level}: {def.Description}", _small);
                y += 44;
            }

            // What the player decides.
            const float gap = 14f, h = 96f;
            int cards = _session.OrdersOn ? 5 : 4;
            float cw = (w - gap * (cards - 1)) / cards;
            y = bottom - h; // (always in the same place, whoever it is)
            var cut = new Rect(x, y, cw, h);
            Pill(cut, Card);
            GUI.Label(new Rect(cut.x, cut.y + 8, cw, 28), "Cut of the tips", Centred(_small));
            GUI.Label(new Rect(cut.x, cut.y + 38, cw, 44), $"{m.CutPercent}%", _statNumber);
            if (Button(new Rect(cut.x + 16, cut.y + 38, 54, 42), "-", Palette.Butter, m.CutPercent > Career.LowestCut)) Career.ChangeCut(m, -1);
            if (Button(new Rect(cut.xMax - 70, cut.y + 38, 54, 42), "+", Palette.Butter, m.CutPercent < Career.HighestCut)) Career.ChangeCut(m, 1);

            var play = new Rect(x + (cw + gap), y, cw, h);
            Pill(play, Card);
            GUI.Label(new Rect(play.x, play.y + 8, cw, 28), "Next set", Centred(_small));
            string cannot = m.SitsOut ? null : m.WhyCantPlay;
            if (Button(new Rect(play.x + 16, play.y + 38, cw - 32, 42), $"<size=20>{(m.SitsOut ? "Sitting out" : cannot != null ? Capital(cannot) : "Playing")}</size>",
                    m.SitsOut ? Palette.Lavender : cannot != null ? Palette.Coral : Palette.Leaf, true)) m.SitsOut = !m.SitsOut;

            var lunch = new Rect(x + (cw + gap) * 2f, y, cw, h);
            Pill(lunch, Card);
            GUI.Label(new Rect(lunch.x, lunch.y + 8, cw, 28), _session.OrdersOn ? $"Food +{Career.BandLunch.Fills:0}, their cash" : $"Food +{Career.BandLunch.Fills:0}, from their cash", Centred(_small));
            bool canFeed = Career.CanBuyLunch(m);
            if (Button(new Rect(lunch.x + 16, lunch.y + 38, cw - 32, 42), $"<size=20>{(canFeed || m.Fullness >= Career.MaxFullness - 0.5f ? $"Buy lunch  £{Career.BandLunch.Price}" : "Can't afford lunch")}</size>",
                    canFeed ? Palette.Butter : Disabled, canFeed)) Career.BuyLunch(m);

            if (_session.OrdersOn)
            {
                var habit = new Rect(x + (cw + gap) * 3f, y, cw, h);
                Pill(habit, Card);
                GUI.Label(new Rect(habit.x, habit.y + 8, cw, 28), "Habit, with no orders", Centred(_small));
                if (Button(new Rect(habit.x + 10, habit.y + 38, cw - 20, 42), $"<size=17>{RoutineText(m.Routine)}</size>", Palette.Lavender, true)) NextRoutine(m);
            }

            var leave = new Rect(x + (cw + gap) * (cards - 1), y, cw, h);
            Pill(leave, Card);
            GUI.Label(new Rect(leave.x, leave.y + 8, cw, 28), "Leave the band", Centred(_small));
            bool sure = _leaving == m;
            if (Button(new Rect(leave.x + 16, leave.y + 38, cw - 32, 42), $"<size=20>{(sure ? "Sure?" : "Let go")}</size>", sure ? Palette.Coral : Palette.Peach, true))
            {
                if (sure) Career.LeaveBand(m);
                _leaving = sure ? null : m;
            }
        }

        /// <summary>One line on how they are: the most pressing thing first.</summary>
        string MemberText(BandMember m)
        {
            var parts = new List<string>();
            if (m.TooIll) parts.Add("too ill to play");
            else if (m.Unwell) parts.Add("unwell");
            if (m.Hungry) parts.Add(m.Starving ? "starving" : "hungry");
            if (m.LowEnergy) parts.Add("tired");
            if (m.Sleepy) parts.Add("very sleepy");
            if (m.Grumpy) parts.Add("grumpy");
            if (m.LowSince >= 0)
            {
                if (m.CutPercent < Career.FairCut) parts.Add($"on a {m.CutPercent}% cut");
                int hours = Mathf.Max(1, Mathf.CeilToInt((m.LowSince + Career.DaysTillLeaving * GameClock.MinutesPerDay - GameClock.Minutes) / 60f));
                return $"<color={WorseColour}><b>Unhappy.</b> {m.FirstName} will leave in {(hours > 24 ? $"{Mathf.CeilToInt(hours / 24f)} days" : hours == 1 ? "an hour" : $"{hours} hours")} unless happiness gets to {Career.StaysAt:0}.{(parts.Count > 0 ? $" Right now: {string.Join(", ", parts)}." : "")}</color>";
            }
            string how = parts.Count > 0 ? $"<b>{m.FirstName} is {string.Join(", ", parts)}</b> and plays worse for it. " : "";
            if (_session.OrdersOn)
                return how + (m.Order.Given ? $"<b>Orders:</b> {OrdersText(m)}." : m.Routine == BandRoutine.WithHero
                    ? $"With no orders, {m.FirstName} goes where {Career.BuskerName} goes, and eats and rests when {Career.BuskerName} does."
                    : $"With no orders, {m.FirstName} goes home, and sees to food and rest there. They'll need calling over for a set.") +
                    (m.CutPercent < Career.FairCut ? $" <color={WorseColour}>{m.FirstName} expects {Career.FairCut}% and won't be happy on {m.CutPercent}%.</color>" : "");
            return how + $"The band eats when {Career.BuskerName} eats at home, and rests and sleeps when {Career.BuskerName} does." +
                (m.CutPercent < Career.FairCut ? $" <color={WorseColour}>{m.FirstName} expects {Career.FairCut}% and won't be happy on {m.CutPercent}%.</color>" : "");
        }

        /// <summary>Their attributes, a card each, with a Practise button while they have points. They practise in their own time.</summary>
        float DrawMemberAttributes(BandMember m, float x, float y, float w)
        {
            bool spending = m.Points > 0;
            const float gap = 8f;
            int n = AttributeDef.General.Length + 1;
            float cardW = (w - gap * (n - 1)) / n, cardH = spending ? AttributeCardButtonH : AttributeCardH;
            for (int i = 0; i < n; i++)
            {
                var def = i == 0 ? AttributeDef.For(m.Instrument) : AttributeDef.General[i - 1];
                int value = m.Attribute(def.Id);
                var card = new Rect(x + i * (cardW + gap), y, cardW, cardH);
                DrawAttributeCard(card, def, value, m.Instrument);
                if (!spending) continue;
                var button = new Rect(card.x + 10, card.y + 118, card.width - 20, 54);
                if (value >= Career.MaxAttribute) Button(button, "<size=18>Mastered</size>", Disabled, false);
                else if (m.TooTiredToPractise) Button(button, "<size=18>Too tired</size>\n<size=15>rest first</size>", Disabled, false);
                else if (_session.OrdersOn)
                {
                    // It takes them time now, so it's an order like any other: each press adds a point to it.
                    int told = m.Order.Given && m.Order.Task == BandTask.Practise && m.Order.Attribute == def.Id ? m.Order.Points : 0;
                    if (Button(button, $"<size=18>Practise{(told > 0 ? $" x{told}" : "")}</size>\n<size=14>{Mathf.Max(1, told) * Career.MinutesPerAttributePoint} min, -{m.PractiseEnergy * Mathf.Max(1, told):0.#} energy</size>", def.Color, true))
                        _session.OrderDo(m, BandTask.Practise, def.Id);
                }
                else if (Button(button, $"<size=18>Practise</size>\n<size=14>-{m.PractiseEnergy:0.#} energy</size>", def.Color, true)) m.Practise(def.Id);
            }
            return y + cardH;
        }

        void DrawBoards(float x, float y, float w, float bottom)
        {
            GUI.Label(new Rect(x, y, w, 36), "<b>Musician wanted</b>", _text);
            GUI.Label(new Rect(x + 230, y + 4, w - 230, 30), Career.BandFull ? "Your band is full. Let someone go to look for another player."
                : $"Place an ad for the instrument you need. Answers come over the next few days, and an ad stays up for {Career.AdDays}.", _small);
            y += 46;
            const float gap = 14f;
            var places = (AdPlace[])System.Enum.GetValues(typeof(AdPlace));
            float cw = (w - gap * (places.Length - 1)) / places.Length;
            var here = BoardHere();
            for (int i = 0; i < places.Length; i++)
                DrawBoard(places[i], new Rect(x + i * (cw + gap), y, cw, bottom - y), here == places[i]);
        }

        static string Capital(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);

        /// <summary>One place's board: the ad that's up with its answers, or buttons to put one up if the hero is there.</summary>
        void DrawBoard(AdPlace place, Rect r, bool here)
        {
            var info = Career.AdPlaceInfo(place);
            if (here) Pill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), Palette.Ink);
            Pill(r, Card);
            float x = r.x + 18, w = r.width - 36, y = r.y + 12;
            GUI.Label(new Rect(x, y, w, 34), $"<b>{info.name}</b>", _text);
            y += 34;
            GUI.Label(new Rect(x, y, w, 28), info.blurb, _small);
            y += 40;

            var ad = Career.AdAt(place);
            if (ad == null)
            {
                if (Career.BandFull) return;
                if (!here)
                {
                    GUI.Label(new Rect(x, y, w, 60), "Go there to place an ad.", _small);
                    return;
                }
                foreach (var instrument in Instruments.All)
                {
                    bool have = Career.BandHas(instrument);
                    if (Button(new Rect(x, y, w, 54), have ? $"<size=19>You have a {Instruments.PlayerOf(instrument)}</size>" : $"<size=21>{Capital(Instruments.PlayerOf(instrument))} wanted</size>",
                            have ? Disabled : AttributeDef.For(instrument).Color, !have))
                        Career.PostAd(place, instrument);
                    y += 64;
                }
                return;
            }

            // The ad itself, on a slip of paper.
            int days = Mathf.CeilToInt((ad.EndsAt - GameClock.Minutes) / (float)GameClock.MinutesPerDay);
            var slip = new Rect(x, y, w, 64);
            Pill(slip, Palette.Cream);
            GUI.Label(new Rect(slip.x + 14, slip.y + 4, w - 130, 30), $"<b>{Capital(Instruments.PlayerOf(ad.Instrument))}</b>", _small);
            GUI.Label(new Rect(slip.x + 14, slip.y + 32, w - 130, 28), days == 1 ? "last day" : $"up for {days} more days", _small);
            if (Button(new Rect(slip.xMax - 116, slip.y + 11, 104, 38), "<size=16>Take down</size>", Card, true))
            {
                Career.TakeDownAd(ad);
                return;
            }
            y += 74;

            List<BandMember> answers = ad.Answers;
            if (answers.Count == 0)
                GUI.Label(new Rect(x, y, w, 60), "No answers yet.", _small);
            foreach (var who in answers)
            {
                who.Seen = true;
                var card = new Rect(x, y, w, 82);
                Pill(card, Color.Lerp(AttributeDef.For(who.Instrument).Color, Palette.Cream, 0.62f));
                GUI.Label(new Rect(card.x + 14, card.y + 5, w - 130, 28), $"<b>{who.Name}</b>, {who.Age}", _small);
                GUI.Label(new Rect(card.x + 14, card.y + 30, w - 130, 26), $"<size=17>Level {who.Level}, {Instruments.NameOf(who.Instrument)} <b>{who.InstrumentAttribute}</b></size>", _small);
                GUI.Label(new Rect(card.x + 14, card.y + 53, w - 130, 26), $"<size=17>{BestText(who)}</size>", _small);
                if (Button(new Rect(card.xMax - 112, card.y + 6, 100, 34), "<size=16>Join</size>", Palette.Leaf, true))
                {
                    if (Career.JoinBand(ad, who)) _bandShown = who;
                    return;
                }
                if (Button(new Rect(card.xMax - 112, card.y + 45, 100, 28), "<size=14>No thanks</size>", Card, true))
                {
                    Career.TurnDown(ad, who);
                    return;
                }
                y += 90;
            }
        }

        /// <summary>"Best at charisma 12, power 9": the two general attributes they've worked on most.</summary>
        static string BestText(BandMember who)
        {
            AttributeDef first = null, second = null;
            foreach (var def in AttributeDef.General)
            {
                int v = who.Attribute(def.Id);
                if (first == null || v > who.Attribute(first.Id)) { second = first; first = def; }
                else if (second == null || v > who.Attribute(second.Id)) second = def;
            }
            return who.Attribute(first.Id) <= Career.StartingAttribute ? "just starting out"
                : $"{Capital(first.Name.ToLowerInvariant())} {who.Attribute(first.Id)}, {second.Name.ToLowerInvariant()} {who.Attribute(second.Id)}";
        }

        // ---- The set summary ----

        float SummaryBandHeight => (_session.SetBandSize > 0 ? 34f : 0f) + (_session.SetBandCash > 0m ? 34f : 0f) + (_session.SetBandLevels.Count > 0 ? 34f : 0f);

        void DrawSummaryBand(float x, float y, float w)
        {
            if (_session.SetBandSize == 0) return;
            GUI.Label(new Rect(x, y, w, 34), $"<b>{(string.IsNullOrWhiteSpace(Career.BandName) ? "The band" : BandTitle)}</b> got {Money.Text(_session.SetBandPay)}   ·   {Career.BuskerName} keeps {Money.Text(_session.SetTips - _session.SetBandPay - _session.SetBandCash)}", _small);
            if (_session.SetBandCash > 0m) GUI.Label(new Rect(x, y + 34f, w, 34), $"<b>Band cash</b> gets {Money.Text(_session.SetBandCash)}   ·   {Money.Text(Career.BandCash)} now", _small);
            if (_session.SetBandLevels.Count > 0)
                GUI.Label(new Rect(x, y + (_session.SetBandCash > 0m ? 68f : 34f), w, 34), string.Join("   ·   ", _session.SetBandLevels.ConvertAll(m => $"<b>{m.FirstName}</b> reached level {m.Level}")), _small);
        }
    }
}
