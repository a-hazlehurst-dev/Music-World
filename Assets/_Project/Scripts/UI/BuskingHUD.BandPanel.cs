using System.Collections.Generic;
using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.Player;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The band at a glance, bottom right on the map and during a set: a card each, with their face, what they're
    /// doing and their main meters. On the map a click opens their page.</summary>
    public partial class BuskingHUD
    {
        const float BandCardW = 140f, BandCardH = 132f, BandCardGap = 8f;
        Rect _bandPanel, _bandPanelLocal; // on the map this frame (local: inside the map's group)

        /// <summary>The band's cards in a row, or in as many rows as it takes to keep within this width.</summary>
        static Rect BandPanelRect(float right, float bottom, float width)
        {
            int n = Career.Band.Count;
            if (n == 0) return Rect.zero;
            int perRow = BandPerRow(width), rows = (n + perRow - 1) / perRow, columns = Mathf.Min(n, perRow);
            float w = columns * (BandCardW + BandCardGap) - BandCardGap, h = rows * (BandCardH + BandCardGap) - BandCardGap;
            return new Rect(right - w, bottom - h, w, h);
        }

        static int BandPerRow(float width) => Mathf.Clamp(Mathf.FloorToInt((width + BandCardGap) / (BandCardW + BandCardGap)), 1, Career.MaxBandMembers);

        void DrawBandPanel(Rect panel, bool onMap)
        {
            if (panel.width <= 0f) return;
            int perRow = Mathf.RoundToInt((panel.width + BandCardGap) / (BandCardW + BandCardGap));
            for (int i = 0; i < Career.Band.Count; i++)
            {
                var m = Career.Band[i];
                var r = new Rect(panel.x + i % perRow * (BandCardW + BandCardGap), panel.y + i / perRow * (BandCardH + BandCardGap), BandCardW, BandCardH);
                bool hover = onMap && !Passing && !Travelling && r.Contains(Event.current.mousePosition);
                DrawBandCard(r, m, onMap, hover);
                if (!onMap || !GUI.Button(r, GUIContent.none, GUIStyle.none) || Passing || Travelling) continue;
                OpenBand();
                _bandShown = m;
            }
        }

        void DrawBandCard(Rect r, BandMember m, bool onMap, bool hover)
        {
            BandPlayer player = null;
            if (!onMap)
                foreach (var p in _session.BandOnStage) if (p != null && p.Member == m) player = p;
            bool trouble = BandTrouble(m) != null;
            Pill(new Rect(r.x + 2f, r.y + 4f, r.width, r.height), new Color(0.24f, 0.26f, 0.34f, 0.18f));
            if (trouble) Pill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), Palette.Coral);
            Pill(r, Color.Lerp(AttributeDef.For(m.Instrument).Color, Palette.Cream, hover ? 0.82f : 0.7f));
            DrawBandFace(new Rect(r.x + 8f, r.y + 8f, 42f, 42f), m);

            float x = r.x + 56f, w = r.xMax - x - 6f;
            GUI.Label(new Rect(x, r.y + 6f, w, 24f), $"<size={(m.FirstName.Length > 8 ? 14 : 17)}><b>{m.FirstName}</b></size>", _small);
            string doing = onMap ? (m.SitsOut ? "sitting out" : AttributeDef.For(m.Instrument).Name) : player == null ? "sitting out" : player.Asleep ? "asleep" : "playing";
            GUI.Label(new Rect(x, r.y + 28f, w, 22f), $"<size=14>{doing}</size>", _small);

            float y = r.y + 58f;
            BandCardMeter(r, ref y, "Energy", m.Energy / Career.MaxEnergy, m.LowEnergy ? Palette.Coral : Palette.Leaf);
            BandCardMeter(r, ref y, "Food", m.Fullness / Career.MaxFullness, m.Hungry ? Palette.Coral : Palette.Butter);
            BandCardMeter(r, ref y, "Happy", m.Happiness / Career.MaxHappiness, m.LowSince >= 0 || m.FeelingLow ? Palette.Coral : Palette.Heart);
        }

        void BandCardMeter(Rect card, ref float y, string name, float fill, Color color)
        {
            GUI.Label(new Rect(card.x + 10f, y, 54f, 22f), $"<size=14>{name}</size>", _small);
            var bar = new Rect(card.x + 62f, y + 6f, card.width - 72f, 10f);
            Pill(bar, Palette.Cream);
            FillBar(bar, fill, color);
            y += 23f;
        }

        // Worked out once each: the colours come from the member's own random numbers.
        readonly Dictionary<BandMember, (Color shirt, Color skin, Color hair)> _bandLooks = new Dictionary<BandMember, (Color, Color, Color)>();

        /// <summary>Their head and shoulders in a round badge, in the colours they have on stage.</summary>
        void DrawBandFace(Rect r, BandMember m)
        {
            if (!_bandLooks.TryGetValue(m, out var look)) _bandLooks[m] = look = BandPlayer.LookOf(m);
            Dot(r, Palette.Cream);
            float k = r.width / 42f, cx = r.center.x;
            Dot(new Rect(cx - 12f * k, r.y + 25f * k, 24f * k, 15f * k), look.shirt);
            if (m.Gender == (int)World.Gender.Female) Dot(new Rect(cx - 13f * k, r.y + 5f * k, 26f * k, 28f * k), look.hair); // longer hair
            Dot(new Rect(cx - 12f * k, r.y + 4f * k, 24f * k, 22f * k), look.hair);
            Dot(new Rect(cx - 10f * k, r.y + 9f * k, 20f * k, 20f * k), look.skin);
            Dot(new Rect(cx - 11f * k, r.y + 5f * k, 22f * k, 9f * k), look.hair); // fringe
            Dot(new Rect(cx - 5.5f * k, r.y + 17f * k, 3f * k, 3f * k), Palette.Ink);
            Dot(new Rect(cx + 2.5f * k, r.y + 17f * k, 3f * k, 3f * k), Palette.Ink);
        }
    }
}
