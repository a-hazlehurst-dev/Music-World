using System.Collections.Generic;
using System.Linq;
using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.Player;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The hero's level and attributes on the home and profile screens, and in the set summary.</summary>
    public partial class BuskingHUD
    {
        const float AttributeCardH = 118f, AttributeCardButtonH = 182f, InstrumentCardH = 54f;

        /// <summary>The hero's level, the way to the next one, and any points to spend. Returns the y below.</summary>
        float DrawHeroLevel(float x, float y, float w)
        {
            bool top = Career.HeroLevel >= Career.MaxHeroLevel;
            float need = Career.HeroXpToNext(Career.HeroLevel);
            GUI.Label(new Rect(x, y, 150, 40), $"Level {Career.HeroLevel}", _statNumberLeft);
            var bar = new Rect(x + 150, y + 13, w - 150 - 420, 14);
            Pill(bar, Card);
            FillBar(bar, top ? 1f : Career.HeroXp / need, Palette.Butter);
            GUI.Label(new Rect(bar.xMax + 16, y, 150, 40), top ? "top level" : $"{Mathf.FloorToInt(Career.HeroXp)}/{need:0} xp", _small);
            int points = Career.AttributePoints;
            var note = new Rect(x + w - 250, y + 2, 250, 36);
            if (points > 0)
            {
                Pill(note, Palette.ReadableFill(Palette.Butter, Palette.UiText));
                GUI.Label(note, $"<b>{points} point{(points == 1 ? "" : "s")} to spend</b>", Centred(_small));
            }
            else GUI.Label(note, $"+{Career.PointsPerLevel} points each level", new GUIStyle(_small) { alignment = TextAnchor.MiddleRight });
            return y + 46;
        }

        /// <summary>
        /// A card per attribute, side by side: value out of 100 and what it gives, with a Practise button to spend
        /// a point (and the time and energy it takes) while there are any. Below them, a slimmer card per instrument. Returns the y below.
        /// </summary>
        float DrawAttributeCards(float x, float y, float w)
        {
            bool spending = Career.AttributePoints > 0;
            const float gap = 8f;
            int n = AttributeDef.General.Length;
            float cardW = (w - gap * (n - 1)) / n, cardH = spending ? AttributeCardButtonH : AttributeCardH;
            for (int i = 0; i < n; i++)
            {
                var def = AttributeDef.General[i];
                int value = Career.Attribute(def.Id);
                var card = new Rect(x + i * (cardW + gap), y, cardW, cardH);
                DrawAttributeCard(card, def, value, Career.Instrument);
                float cx = card.x + 10, cw = card.width - 20;
                if (!spending) continue;
                if (Career.AttributeMaxed(def.Id))
                {
                    Button(new Rect(cx, card.y + 118, cw, 54), "<size=18>Mastered</size>", Disabled, false);
                    continue;
                }
                var button = new Rect(cx, card.y + 118, cw, 54);
                if (Career.TooTiredToPractise)
                {
                    // The points keep until they've rested.
                    Button(button, "<size=18>Too tired</size>\n<size=15>rest first</size>", Disabled, false);
                    continue;
                }
                if (Button(button, $"<size=18>Practise</size>\n<size={(cw > 140f ? 15 : 13)}>{Career.MinutesPerAttributePoint} min, -{Career.AttributePracticeEnergy:0.#} energy</size>", def.Color, true)) PractiseAttribute(def);
            }
            y += cardH + gap;

            // What each instrument's attribute gives only counts while it's played: the one being played is outlined.
            n = AttributeDef.ForInstruments.Length;
            cardW = (w - gap * (n - 1)) / n;
            for (int i = 0; i < n; i++)
                DrawInstrumentCard(new Rect(x + i * (cardW + gap), y, cardW, InstrumentCardH), AttributeDef.ForInstruments[i], spending);
            return y + InstrumentCardH + 12;
        }

        /// <summary>One attribute: its name, value out of 100 and what it gives someone playing this instrument.</summary>
        void DrawAttributeCard(Rect card, AttributeDef def, int value, Instrument playing)
        {
            Pill(card, Color.Lerp(def.Color, Palette.Cream, 0.62f));
            float cx = card.x + 10, cw = card.width - 20;
            GUI.Label(new Rect(cx, card.y + 6, cw, 36), $"<size={(cw > 140f ? 22 : 18)}><b>{def.Name}</b></size>", _text);

            // The bar is the attribute itself, 0 to 100.
            const float valueW = 44f;
            GUI.Label(new Rect(cx, card.y + 35, cw, 36), $"<b>{value}</b>", _textRight);
            var bar = new Rect(cx, card.y + 46, cw - valueW, 14);
            Pill(bar, Palette.Cream);
            FillBar(bar, value / (float)Career.MaxAttribute, def.Color);
            GUI.Label(new Rect(cx, card.y + 68, cw, 48), def.Effect(value, playing), _small);
        }

        void DrawInstrumentCard(Rect card, AttributeDef def, bool spending)
        {
            int value = Career.Attribute(def.Id);
            if (def.Plays == Career.Instrument) Pill(new Rect(card.x - 3, card.y - 3, card.width + 6, card.height + 6), Palette.Ink);
            Pill(card, Color.Lerp(def.Color, Palette.Cream, 0.62f));
            const float buttonW = 78f, nameW = 94f, valueW = 40f;
            float cx = card.x + 10, right = card.xMax - (spending ? buttonW + 14 : 10);
            GUI.Label(new Rect(cx, card.y + 2, nameW, 30), $"<size=18><b>{def.Name}</b></size>", _text);
            GUI.Label(new Rect(right - valueW, card.y + 1, valueW, 30), $"<size=20><b>{value}</b></size>", _textRight);
            var bar = new Rect(cx + nameW, card.y + 11, right - valueW - cx - nameW, 12);
            // (At home, a Practise button leaves no room for a bar worth reading.)
            if (bar.width >= 40f)
            {
                Pill(bar, Palette.Cream);
                FillBar(bar, value / (float)Career.MaxAttribute, def.Color);
            }
            GUI.Label(new Rect(cx, card.y + 27, right - cx + 6, 24), $"<size=15>{def.Effect(value, Career.Instrument)}</size>", _small);

            if (!spending) return;
            var button = new Rect(card.xMax - buttonW - 6, card.y + 6, buttonW, card.height - 14);
            string cannot = Career.AttributeMaxed(def.Id) ? "Mastered" : !Career.CanPractise(def) ? "Not owned" : Career.TooTiredToPractise ? "Too tired" : null;
            if (cannot != null) Button(button, $"<size=13>{cannot}</size>", Disabled, false);
            else if (Button(button, "<size=16>Practise</size>", def.Color, true)) PractiseAttribute(def);
        }

        /// <summary>One point: the time goes by, then it's in.</summary>
        void PractiseAttribute(AttributeDef def)
        {
            int minutes = Career.MinutesPerAttributePoint;
            PassTime(minutes, $"Practising {def.Name.ToLowerInvariant()}", () => _session.TrainAttribute(def.Id, minutes));
        }

        /// <summary>Profile: the attributes, what they add up to in a set right now, and the styles.</summary>
        float DrawProfileAttributes(float x, float y, float w)
        {
            bool drums = Career.Instrument == Instrument.Drums;
            y = DrawHeroLevel(x, y, w);
            y = DrawAttributeCards(x, y, w) + 4;

            var genre = _busker.CurrentGenre;
            GUI.Label(new Rect(x, y, 200, 34), "<b>In a set</b>", _text);
            GUI.Label(new Rect(x + 170, y + 4, w - 170, 30), (Career.StyleBonuses ? $"playing {genre}   ·   " : "") +
                $"range {_busker.range * Busker.InstrumentRangeFactor:0.0}" + (drums ? $" (bombs -{Mathf.RoundToInt((1f - Busker.DrumFarDamage) * 100)}% at the edge)" : "") +
                $"   ·   crits hit x{_busker.critMultiplier:0.0} and make fans" + (!Instruments.CanWalk ? "" : $"   ·   walking: powers -{Mathf.RoundToInt((1f - _busker.movingPowerFactor) * 100)}%"), _small);
            y += 40;
            var best = _busker.StatsFor(genre, false);
            var now = _busker.StatsFor(genre, true);
            // The big number is what the hero would play with now, with how far that is from their normal beside its name.
            (Busker.SetStat stat, string name, string now, float change)[] stats =
            {
                (Busker.SetStat.Damage, drums ? "bomb damage" : "damage a note", SetStatText(Busker.SetStat.Damage, now.damage, true), now.damage / best.damage),
                (Busker.SetStat.Speed, drums ? "hits a second" : "notes a second", SetStatText(Busker.SetStat.Speed, 1f / now.interval, true), best.interval / now.interval),
                (Busker.SetStat.Crit, "crit chance", SetStatText(Busker.SetStat.Crit, now.crit, true), now.crit / best.crit),
            };
            const float gap = 14f;
            float cw = (w - gap * (stats.Length - 1)) / stats.Length;
            _statCards.Clear();
            for (int i = 0; i < stats.Length; i++)
            {
                var r = new Rect(x + i * (cw + gap), y, cw, 74);
                Pill(r, Card);
                GUI.Label(new Rect(r.x, r.y + 6, r.width, 36), stats[i].now, _statNumber);
                string change = ChangeText(stats[i].change);
                GUI.Label(new Rect(r.x, r.y + 42, r.width, 26), stats[i].name + (change == "" ? "" : $"   {change}"), _statLabel);
                DrawInfoIcon(InfoIconRect(r));
                _statCards.Add((stats[i].stat, stats[i].name, r));
            }
            y += 88;

            GUI.Label(new Rect(x, y, 200, 34), "<b>Styles</b>", _text);
            const float stylesX = 110f;
            float sw = (w - stylesX - gap * (Genres.All.Length - 1)) / Genres.All.Length;
            for (int i = 0; i < Genres.All.Length; i++)
            {
                var g = Genres.All[i];
                bool known = Career.Knows(g);
                var r = new Rect(x + stylesX + i * (sw + gap), y - 4, sw, 44);
                Pill(r, known ? Color.Lerp(Genres.ColorOf(g), Palette.Cream, 0.62f) : Card);
                GUI.Label(r, known ? $"<b>{g}</b>   Lv {Career.GenreLevel(g)}/{Career.MaxGenreLevel}" : $"{g}   not learned", Centred(_small));
            }
            return y + 54;
        }

        // ---- What a number is made of ----

        const string BetterColour = "#2B7347", WorseColour = "#B03A2E";
        const float StatTipDelay = 1f;
        readonly List<(Busker.SetStat stat, string name, Rect card)> _statCards = new List<(Busker.SetStat, string, Rect)>();
        int _statTip = -1;
        float _statTipSince, _statTipSeen;

        static Rect InfoIconRect(Rect card) => new Rect(card.xMax - 34, card.y + 10, 24, 24);

        void DrawInfoIcon(Rect r)
        {
            var old = GUI.color;
            GUI.color = Palette.UiTextSoft;
            GUI.DrawTexture(r, _circle);
            GUI.color = old;
            GUI.Label(r, "<color=#FFFFFF><size=16><b>i</b></size></color>", _textCentre);
        }

        /// <summary>Drums: a bomb's hit in the middle of its blast and, if asked, at its edge, as the set works it out (NoteProjectile.Explode).</summary>
        static string SetStatText(Busker.SetStat stat, float value, bool withEdge = false)
        {
            if (stat == Busker.SetStat.Crit) return $"{value * 100f:0.0}%";
            if (stat == Busker.SetStat.Speed) return $"{value:0.00}";
            if (Career.Instrument != Instrument.Drums) return $"{value:0.0}";
            return $"{value * NoteProjectile.ExplosionCentre:0.0}" + (withEdge ? $" <size=16>edge {value * NoteProjectile.ExplosionEdge:0.0}</size>" : "");
        }

        /// <summary>"+5%" in green or "-12%" in red; nothing if it's as good as unchanged.</summary>
        static string ChangeText(float factor)
        {
            float percent = (factor - 1f) * 100f;
            if (Mathf.Abs(percent) < 0.05f) return "";
            return $"<color={(percent > 0f ? BetterColour : WorseColour)}><b>{(percent > 0f ? "+" : "-")}{Mathf.Abs(percent):0.#}%</b></color>";
        }

        /// <summary>Resting the mouse on a number's icon for a second shows what goes into it. Drawn after the rest of the
        /// profile, so it sits on top.</summary>
        void DrawStatTip()
        {
            if (Event.current.type != EventType.Repaint) return;
            int over = _statCards.FindIndex(c =>
            {
                var icon = InfoIconRect(c.card);
                return new Rect(icon.x - 6, icon.y - 6, icon.width + 12, icon.height + 12).Contains(Event.current.mousePosition);
            });
            // (Not drawn for a moment: the profile was closed, so the second starts again.)
            if (over != _statTip || Time.unscaledTime - _statTipSeen > 0.5f)
            {
                _statTip = over;
                _statTipSince = Time.unscaledTime;
            }
            _statTipSeen = Time.unscaledTime;
            if (over < 0 || Time.unscaledTime - _statTipSince < StatTipDelay) return;

            var (stat, name, card) = _statCards[over];
            var genre = _busker.CurrentGenre;
            var (start, parts) = _busker.StatBreakdown(stat, genre);
            const float rowH = 27f, pad = 20f, width = 430f;
            bool edge = stat == Busker.SetStat.Damage && Career.Instrument == Instrument.Drums;
            float h = pad * 2 + 34 + rowH * (parts.Count + 3 + (edge ? 1 : 0)) + 14;
            var box = new Rect(Mathf.Clamp(card.xMax - width, 10f, _w - width - 10f), Mathf.Max(10f, card.y - h - 10f), width, h);
            Pill(new Rect(box.x - 3, box.y - 3, box.width + 6, box.height + 10), new Color(0.24f, 0.26f, 0.34f, 0.35f));
            Pill(box, Palette.Cream);
            float x = box.x + pad, w = box.width - pad * 2, y = box.y + pad;
            var right = new GUIStyle(_small) { alignment = TextAnchor.MiddleRight };
            void Row(string label, string value)
            {
                GUI.Label(new Rect(x, y, w, rowH), label, _small);
                GUI.Label(new Rect(x, y, w, rowH), value, right);
                y += rowH;
            }
            string Effect(Busker.StatPart part) => !part.Changes ? "no change"
                : part.Factor != 1f ? ChangeText(part.Factor)
                : $"<color={(part.Add > 0f ? BetterColour : WorseColour)}><b>{(part.Add > 0f ? "+" : "-")}{Mathf.Abs(part.Add) * 100f:0.0} points</b></color>";

            GUI.Label(new Rect(x, y, w, 30), $"<b>What makes up {name}</b>", _text);
            y += 34;
            Row("Every hero starts with", SetStatText(stat, start));
            foreach (var part in parts) if (!part.Condition) Row(part.Label, Effect(part));
            var (damage, interval, crit) = _busker.StatsFor(genre, false);
            Row("<b>Normally</b>", $"<b>{SetStatText(stat, stat == Busker.SetStat.Damage ? damage : stat == Busker.SetStat.Speed ? 1f / interval : crit)}</b>");
            Line(new Rect(x, y + 2, w, 2), Card);
            y += 7;
            foreach (var part in parts) if (part.Condition) Row(part.Label, Effect(part));
            Line(new Rect(x, y + 2, w, 2), Card);
            y += 7;
            (damage, interval, crit) = _busker.StatsFor(genre, true);
            Row("<b>Right now</b>", $"<b>{SetStatText(stat, stat == Busker.SetStat.Damage ? damage : stat == Busker.SetStat.Speed ? 1f / interval : crit)}</b>");
            if (edge) Row("At the edge of the blast", $"{damage * NoteProjectile.ExplosionEdge:0.0}");
        }

        const float SummaryHeroHeight = 34f;

        void DrawSummaryHero(float x, float y, float w)
        {
            int levels = _session.SetHeroLevels;
            GUI.Label(new Rect(x, y, w, SummaryHeroHeight), $"<b>Hero</b> +{_session.SetHeroXp:0} xp   ·   " + (levels > 0
                ? $"<b>up to level {Career.HeroLevel}!</b>  +{levels * Career.PointsPerLevel} points to spend" : $"level {Career.HeroLevel}"), _small);
        }

        /// <summary>Options: whether style levels also give damage and speed, for comparing the two ways to play.</summary>
        void DrawStyleBonusOption(Rect row)
        {
            if (OptionRow(row, Career.StyleBonuses, "Style bonuses too", "style levels add damage and speed, on top of attributes")) Career.StyleBonuses = !Career.StyleBonuses;
        }
    }
}
