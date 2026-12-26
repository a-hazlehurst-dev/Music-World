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
        const float AttributeCardH = 118f, AttributeCardButtonH = 182f;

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
        /// A card per attribute, side by side: value out of 100 and what it gives, with buttons to spend points (and
        /// the time each takes) while there are any. Returns the y below.
        /// </summary>
        float DrawAttributeCards(float x, float y, float w)
        {
            bool spending = Career.AttributePoints > 0;
            const float gap = 8f;
            int n = AttributeDef.All.Length;
            float cardW = (w - gap * (n - 1)) / n, cardH = spending ? AttributeCardButtonH : AttributeCardH;
            for (int i = 0; i < n; i++)
            {
                var def = AttributeDef.All[i];
                int value = Career.Attribute(def.Id);
                var card = new Rect(x + i * (cardW + gap), y, cardW, cardH);
                Pill(card, Color.Lerp(def.Color, Palette.Cream, 0.62f));
                float cx = card.x + 10, cw = card.width - 20;
                GUI.Label(new Rect(cx, card.y + 6, cw, 36), $"<size={(cw > 140f ? 22 : 18)}><b>{def.Name}</b></size>", _text);

                // The bar is the attribute itself, 0 to 100.
                const float valueW = 44f;
                GUI.Label(new Rect(cx, card.y + 35, cw, 36), $"<b>{value}</b>", _textRight);
                var bar = new Rect(cx, card.y + 46, cw - valueW, 14);
                Pill(bar, Palette.Cream);
                FillBar(bar, value / (float)Career.MaxAttribute, def.Color);
                GUI.Label(new Rect(cx, card.y + 68, cw, 48), def.Effect(value), _small);

                if (!spending) continue;
                if (Career.AttributeMaxed(def.Id))
                {
                    Button(new Rect(cx, card.y + 118, cw, 54), "<size=18>Mastered</size>", Disabled, false);
                    continue;
                }
                // One point, or a level's worth (or as many as are left).
                int more = Mathf.Min(Career.PointsPerLevel, Mathf.Min(Career.AttributePoints, Career.MaxAttribute - value));
                float bw = more > 1 ? (cw - 6) / 2f : cw;
                if (Button(new Rect(cx, card.y + 118, bw, 54), PointsLabel(1, bw), def.Color, true)) TrainAttribute(def, 1);
                if (more > 1 && Button(new Rect(cx + bw + 6, card.y + 118, bw, 54), PointsLabel(more, bw), def.Color, true)) TrainAttribute(def, more);
            }
            return y + cardH + 12;
        }

        /// <summary>"+5" over "2h 30m" (smaller on the narrow cards at home).</summary>
        static string PointsLabel(int points, float width)
        {
            int minutes = points * Career.MinutesPerAttributePoint, h = minutes / 60, m = minutes % 60;
            return $"<size=20>+{points}</size>\n<size={(width < 64f ? 13 : 15)}>{(h == 0 ? $"{m} min" : m == 0 ? $"{h}h" : $"{h}h {m}m")}</size>";
        }

        /// <summary>The time goes by, then the points are in. Several can be stopped part-way, keeping those that are done.</summary>
        void TrainAttribute(AttributeDef def, int points)
        {
            int minutes = points * Career.MinutesPerAttributePoint;
            if (points == 1) PassTime(minutes, $"Working on {def.Name.ToLowerInvariant()}", () => _session.TrainAttribute(def.Id, minutes));
            else PassTime(minutes, $"Working on {def.Name.ToLowerInvariant()}", () => _session.TrainAttribute(def.Id, minutes),
                "Stop here", passed => _session.TrainAttribute(def.Id, passed));
        }

        /// <summary>Profile: the attributes, what they add up to in a set (at best, and now if different), and the styles.</summary>
        float DrawProfileAttributes(float x, float y, float w, bool penalised)
        {
            bool drums = Career.Instrument == Instrument.Drums;
            y = DrawHeroLevel(x, y, w);
            y = DrawAttributeCards(x, y, w) + 4;

            var genre = _busker.CurrentGenre;
            GUI.Label(new Rect(x, y, 200, 34), "<b>In a set</b>", _text);
            GUI.Label(new Rect(x + 170, y + 4, w - 170, 30), (Career.StyleBonuses ? $"playing {genre}   ·   " : "") +
                $"range {_busker.range * Busker.InstrumentRangeFactor:0.0}" + (drums ? $" (bombs -{Mathf.RoundToInt((1f - Busker.DrumFarDamage) * 100)}% at the edge)" : "") +
                $"   ·   crits hit x{_busker.critMultiplier:0.0} and make fans" + (drums ? "" : $"   ·   walking: powers -{Mathf.RoundToInt((1f - _busker.movingPowerFactor) * 100)}%"), _small);
            y += 40;
            var best = _busker.StatsFor(genre, false);
            var now = _busker.StatsFor(genre, true);
            // Drums: a bomb's hit in the middle of its blast and at its edge, as the set works it out (NoteProjectile.Explode).
            string DamageText(float d) => drums ? $"{d * NoteProjectile.ExplosionCentre:0.0} <size=16>edge {d * NoteProjectile.ExplosionEdge:0.0}</size>" : $"{d:0.0}";
            (string name, string best, string now)[] stats =
            {
                (drums ? "bomb damage" : "damage a note", DamageText(best.damage), DamageText(now.damage)),
                (drums ? "hits a second" : "notes a second", $"{1f / best.interval:0.00}", $"{1f / now.interval:0.00}"),
                ("crit chance", $"{best.crit * 100f:0.0}%", $"{now.crit * 100f:0.0}%"),
            };
            const float gap = 14f;
            float cw = (w - gap * (stats.Length - 1)) / stats.Length;
            for (int i = 0; i < stats.Length; i++)
            {
                var r = new Rect(x + i * (cw + gap), y, cw, 74);
                Pill(r, Card);
                GUI.Label(new Rect(r.x, r.y + 6, r.width, 36), stats[i].best, _statNumber);
                GUI.Label(new Rect(r.x, r.y + 42, r.width, 26), stats[i].name +
                    (penalised && stats[i].now != stats[i].best ? $"   <color=#B03A2E>now {stats[i].now}</color>" : ""), _statLabel);
            }
            y += 90;

            GUI.Label(new Rect(x, y, 200, 34), "<b>Styles</b>", _text);
            GUI.Label(new Rect(x + 170, y + 4, w - 170, 30), Career.StyleBonuses ? "a higher level hits harder, plays faster and makes for better songs" : "a higher level makes for better songs", _small);
            y += 40;
            float sw = (w - gap * (Genres.All.Length - 1)) / Genres.All.Length;
            for (int i = 0; i < Genres.All.Length; i++)
            {
                var g = Genres.All[i];
                bool known = Career.Knows(g);
                var r = new Rect(x + i * (sw + gap), y, sw, 48);
                Pill(r, known ? Color.Lerp(Genres.ColorOf(g), Palette.Cream, 0.62f) : Card);
                GUI.Label(r, known ? $"<b>{g}</b>   Lv {Career.GenreLevel(g)}/{Career.MaxGenreLevel}" : $"{g}   not learned", Centred(_small));
            }
            return y + 62;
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
            Pill(row, Card);
            var box = new Rect(row.x + 24, row.y + 13, 36, 36);
            bool on = Career.StyleBonuses;
            Pill(box, Palette.UiText);
            Pill(new Rect(box.x + 4, box.y + 4, box.width - 8, box.height - 8), box.Contains(Event.current.mousePosition) ? Color.white : Palette.Cream);
            if (on) Pill(new Rect(box.x + 9, box.y + 9, box.width - 18, box.height - 18), Palette.Leaf);
            GUI.Label(new Rect(box.xMax + 20, row.y, row.width - 90, row.height),
                "<b>Style bonuses too</b>   <size=18>style levels add damage and speed, on top of attributes</size>", new GUIStyle(_text) { alignment = TextAnchor.MiddleLeft });
            if (GUI.Button(row, GUIContent.none, GUIStyle.none)) Career.StyleBonuses = !on;
        }
    }
}
