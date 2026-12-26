using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>What's stopping you playing: a red tile each at the end of the map's tray of buttons, with the reason and
    /// what to do about it on hover. Low food gets an amber one first, as a warning, before starving turns it red.</summary>
    public partial class BuskingHUD
    {
        enum CantPlay { Starving, LowFood, TooIll, TooTired }

        readonly List<CantPlay> _cantPlay = new List<CantPlay>();    // what applies this frame, in the order of the tiles
        readonly List<Rect> _cantPlayTiles = new List<Rect>();       // where each one's tile is (last drawn)
        int _cantPlayTipOn = -1;                                     // the reason whose tile the mouse is on
        float _cantPlayTipSince, _cantPlayTipSeen;

        /// <summary>Works out which tiles the tray needs this frame.</summary>
        void FindCantPlay()
        {
            _cantPlay.Clear();
            if (Career.Starving) _cantPlay.Add(CantPlay.Starving);
            else if (Career.Hungry) _cantPlay.Add(CantPlay.LowFood); // a warning: you can still play
            if (Career.TooIll) _cantPlay.Add(CantPlay.TooIll);
            if (Career.Energy < Career.MinGigEnergy) _cantPlay.Add(CantPlay.TooTired);
        }

        static string CantPlayText(CantPlay why)
        {
            switch (why)
            {
                case CantPlay.Starving: return "You're starving and can't play. Go home and eat.";
                case CantPlay.LowFood:
                    return $"Low on food ({Career.FullnessShown}): you play slower, and happiness and health drop faster. Get something to eat.";
                case CantPlay.TooIll: return $"Too ill to play (health {Career.HealthShown}): go home, eat and sleep.";
                default: return $"Too tired to play (energy {Career.EnergyShown}): rest here, or go home.";
            }
        }

        /// <summary>The tiles, from the left: red (amber for a warning), so they stand out from the buttons beside them.</summary>
        void DrawCantPlayTiles(float x, float y)
        {
            _cantPlayTiles.Clear();
            foreach (var why in _cantPlay)
            {
                var r = new Rect(x, y, MapIconSize, MapIconSize);
                _cantPlayTiles.Add(r);
                bool hover = r.Contains(Event.current.mousePosition) && !Passing;
                var body = hover ? new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f) : r;
                Pill(new Rect(body.x + 2f, body.y + 4f, body.width, body.height), new Color(0.24f, 0.26f, 0.34f, 0.2f));
                var colour = why == CantPlay.LowFood ? OffPeakAmber : FineRed;
                var fill = hover ? Color.Lerp(colour, Color.white, 0.15f) : colour;
                Pill(body, fill);
                DrawCantPlayPicture(why, body.center, fill);
                // A click shows the reason straight away.
                if (GUI.Button(r, GUIContent.none, GUIStyle.none) && !Passing)
                {
                    _cantPlayTipOn = (int)why;
                    _cantPlayTipSince = Time.unscaledTime - FineTipDelay;
                }
                x += MapIconSize + MapIconGap;
            }
        }

        /// <summary>An empty plate with a knife and fork, a medical cross, or a flat battery.</summary>
        void DrawCantPlayPicture(CantPlay why, Vector2 c, Color tile)
        {
            var ink = why == CantPlay.LowFood ? Palette.UiText : Palette.Cream; // dark on the amber
            switch (why)
            {
                case CantPlay.Starving:
                case CantPlay.LowFood:
                    Dot(new Rect(c.x - 14f, c.y - 14f, 28f, 28f), ink);
                    Dot(new Rect(c.x - 10f, c.y - 10f, 20f, 20f), tile);
                    Dot(new Rect(c.x - 8f, c.y - 8f, 16f, 16f), ink);
                    for (int i = 0; i < 3; i++) Line(new Rect(c.x - 25f + i * 3.5f, c.y - 15f, 2f, 10f), ink); // fork
                    Line(new Rect(c.x - 25f, c.y - 6f, 9f, 3f), ink);
                    Line(new Rect(c.x - 22f, c.y - 4f, 3f, 19f), ink);
                    Line(new Rect(c.x + 18f, c.y - 15f, 5f, 17f), ink);                                        // knife
                    Line(new Rect(c.x + 18f, c.y, 3f, 15f), ink);
                    break;
                case CantPlay.TooIll:
                    SmallBox(new Rect(c.x - 7f, c.y - 20f, 14f, 40f), ink);
                    SmallBox(new Rect(c.x - 20f, c.y - 7f, 40f, 14f), ink);
                    break;
                default:
                    SmallBox(new Rect(c.x - 22f, c.y - 13f, 40f, 26f), ink);
                    Line(new Rect(c.x + 18f, c.y - 5f, 4f, 10f), ink);
                    Line(new Rect(c.x - 18f, c.y - 9f, 32f, 18f), tile);
                    Line(new Rect(c.x - 16f, c.y - 7f, 5f, 14f), ink); // the last sliver of charge
                    break;
            }
        }

        /// <summary>Resting the mouse on a tile for a second says what's wrong and what to do. Drawn after the map, so it
        /// sits on top.</summary>
        void DrawCantPlayTip()
        {
            if (Event.current.type != EventType.Repaint) return;
            var mouse = Event.current.mousePosition;
            int at = Passing || Travelling || _choice != null || _summaryCard.Contains(mouse) ? -1 : _cantPlayTiles.FindIndex(t => t.Contains(mouse));
            int on = at < 0 || at >= _cantPlay.Count ? -1 : (int)_cantPlay[at];
            // (Not drawn for a moment: another screen was open, so the second starts again.)
            if (on != _cantPlayTipOn || Time.unscaledTime - _cantPlayTipSeen > 0.5f) _cantPlayTipSince = Time.unscaledTime;
            _cantPlayTipOn = on;
            _cantPlayTipSeen = Time.unscaledTime;
            if (on < 0 || Time.unscaledTime - _cantPlayTipSince < FineTipDelay) return;

            string text = CantPlayText((CantPlay)on);
            float width = _small.CalcSize(new GUIContent(text)).x + 40f;
            var box = new Rect(Mathf.Clamp(_cantPlayTiles[at].center.x - width / 2f, MapLeft, Mathf.Max(MapLeft, _w - width - 10f)), _mapStrip.yMax + 8f, width, 44f);
            Pill(new Rect(box.x + 2f, box.y + 4f, box.width, box.height), new Color(0.24f, 0.26f, 0.34f, 0.3f));
            Pill(box, Palette.Cream);
            GUI.Label(box, text, Centred(_small));
        }
    }
}
