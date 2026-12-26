using System.Collections.Generic;
using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The band popup: who's in the band, and a notice board for each place that takes "musician wanted" ads.</summary>
    public partial class BuskingHUD
    {
        bool _bandOpen;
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
        }

        /// <summary>The map tray's band button, with how many new answers there are.</summary>
        void DrawBandTile(Rect r)
        {
            int answers = Career.NewAnswers;
            string tip = answers > 0 ? $"{answers} new answer{(answers == 1 ? "" : "s")} to your ad" : "Your band";
            if (MapIconButton(r, PlaceholderArt.BandIcon, Palette.Butter, tip)) OpenBand();
            if (answers == 0) return;
            var badge = new Rect(r.xMax - 20f, r.y - 8f, 30f, 28f);
            Pill(badge, Palette.Coral);
            GUI.Label(badge, $"<size=17>{answers}</size>", _buttonText);
        }

        void DrawBand()
        {
            var panel = Panel(1300, 940);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 28;
            GUI.Label(new Rect(x, y, w, 56), "Your band", _title);
            if (Button(new Rect(panel.xMax - 44 - 200, y + 2, 200, 52), "Close", ButtonTeal, true)) _bandOpen = false;
            y += 62;
            GUI.Label(new Rect(x, y, w, 30), $"Members play beside {Career.BuskerName} in every set. Each takes {Career.BandCut * 100m:0}% of the tips. The higher their skill, the harder they hit.", _small);
            y += 44;

            const float gap = 14f, memberH = 128f;
            int slots = Career.MaxBandMembers + 1;
            float mw = (w - gap * (slots - 1)) / slots;
            var hero = new Rect(x, y, mw, memberH);
            Pill(hero, Palette.Butter);
            GUI.Label(new Rect(hero.x + 16, hero.y + 10, mw - 32, 34), $"<b>{Career.BuskerName}</b>", _text);
            GUI.Label(new Rect(hero.x + 16, hero.y + 44, mw - 32, 28), Capital(Instruments.NameOf(Career.Instrument)), _small);
            SkillBar(new Rect(hero.x + 16, hero.y + 80, mw - 32, 28), Career.InstrumentAttribute, Career.Instrument);
            for (int i = 0; i < Career.MaxBandMembers; i++)
            {
                var r = new Rect(x + (i + 1) * (mw + gap), y, mw, memberH);
                if (i >= Career.Band.Count)
                {
                    Pill(r, Card);
                    GUI.Label(r, "<color=#5F6472>empty place</color>", Centred(_small));
                    continue;
                }
                var m = Career.Band[i];
                Pill(r, Color.Lerp(AttributeDef.For(m.Instrument).Color, Palette.Cream, 0.62f));
                GUI.Label(new Rect(r.x + 16, r.y + 10, mw - 32, 34), $"<b>{m.Name}</b>", _text);
                GUI.Label(new Rect(r.x + 16, r.y + 44, mw - 32, 28), $"{Capital(Instruments.NameOf(m.Instrument))}, {m.Age}", _small);
                SkillBar(new Rect(r.x + 16, r.y + 80, mw - 32 - 104, 28), m.Skill, m.Instrument);
                bool sure = _leaving == m;
                if (Button(new Rect(r.xMax - 104, r.y + 76, 92, 38), sure ? "<size=16>Sure?</size>" : "<size=16>Let go</size>", sure ? Palette.Coral : Card, true))
                {
                    if (sure) Career.LeaveBand(m);
                    _leaving = sure ? null : m;
                }
            }
            y += memberH + 24;

            GUI.Label(new Rect(x, y, w, 36), "<b>Musician wanted</b>", _text);
            GUI.Label(new Rect(x + 230, y + 4, w - 230, 30), Career.BandFull ? "Your band is full. Let someone go to look for another player."
                : $"Place an ad for the instrument you need. Answers come over the next few days, and an ad stays up for {Career.AdDays}.", _small);
            y += 46;
            var places = (AdPlace[])System.Enum.GetValues(typeof(AdPlace));
            float cw = (w - gap * (places.Length - 1)) / places.Length;
            var here = BoardHere();
            for (int i = 0; i < places.Length; i++)
                DrawBoard(places[i], new Rect(x + i * (cw + gap), y, cw, panel.yMax - 34 - y), here == places[i]);
        }

        static string Capital(string s) => char.ToUpperInvariant(s[0]) + s.Substring(1);

        void SkillBar(Rect r, int skill, Instrument instrument)
        {
            GUI.Label(new Rect(r.x, r.y, 92, r.height), $"Skill <b>{skill}</b>", _small);
            var bar = new Rect(r.x + 92, r.y + r.height / 2f - 6f, r.width - 92, 12);
            Pill(bar, Palette.Cream);
            FillBar(bar, skill / (float)Career.MaxAttribute, AttributeDef.For(instrument).Color);
        }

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
                GUI.Label(new Rect(card.x + 14, card.y + 8, w - 130, 30), $"<b>{who.Name}</b>, {who.Age}", _small);
                SkillBar(new Rect(card.x + 14, card.y + 44, w - 142, 28), who.Skill, who.Instrument);
                if (Button(new Rect(card.xMax - 112, card.y + 6, 100, 34), "<size=16>Join</size>", Palette.Leaf, true))
                {
                    Career.JoinBand(ad, who);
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

        // ---- The set summary ----

        float SummaryBandHeight => _session.SetBandSize > 0 ? 34f : 0f;

        void DrawSummaryBand(float x, float y, float w)
        {
            if (_session.SetBandSize == 0) return;
            GUI.Label(new Rect(x, y, w, 34), $"<b>Your band</b> took {Money.Text(_session.SetBandPay)}   ·   {Career.BuskerName} keeps {Money.Text(_session.SetTips - _session.SetBandPay)}", _small);
        }
    }
}
