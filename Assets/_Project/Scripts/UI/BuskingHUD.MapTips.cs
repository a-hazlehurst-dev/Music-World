using System.Collections.Generic;
using MusicWorld.Core;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The map's tooltips: resting the mouse on a place (or its row in the open-now list) or on one of the
    /// tray's buttons for a second says what it is, in one small box beside it. The fine and can't-play icons have the
    /// same (see DrawFineTip and DrawCantPlayTip).</summary>
    public partial class BuskingHUD
    {
        /// <summary>Seconds the mouse has to rest on an icon on the map before its tooltip comes up.</summary>
        const float MapTipDelay = 1f;

        // The place the mouse is on this frame. Drawn after the whole map, so nothing covers it.
        int _placeTip = int.MinValue, _placeTipWas = int.MinValue;
        bool _placeTipFromList, _placeTipWasFromList;
        Rect _placeTipIcon; // the pin or the list's row, on the screen
        string _placeTipName;
        readonly List<string> _placeTipLines = new List<string>();
        float _placeTipSince, _placeTipSeen;

        /// <summary>The mouse is on this place's pin (centre and size as drawn on the map).</summary>
        void PointAtPlace(int place, Vector2 centre, float size, string name, string line)
        {
            // (With the rim and the little badges at its corners.)
            float half = size / 2f + 12f;
            SetPlaceTip(place, new Rect(centre.x + _mapOrigin.x - half, centre.y + _mapOrigin.y - half, half * 2f, half * 2f), false, name);
            _placeTipLines.Add(line);
        }

        void SetPlaceTip(int place, Rect icon, bool fromList, string name)
        {
            _placeTip = place;
            _placeTipIcon = icon;
            _placeTipFromList = fromList;
            _placeTipName = name;
            _placeTipLines.Clear();
        }

        void PointAtVenue(int i, Rect icon, bool fromList)
        {
            SetPlaceTip(i, icon, fromList, Venue.All[i].Name);
            AddVenueTipLines(i);
        }

        string WalkText(int place) => place == _session.ControlledLocation && !_session.ControlledOnTheRoad ? (_session.Controlled != null ? $"{_session.Controlled.FirstName}'s here" : "you're here") : $"{_session.WalkTo(place)} min walk";

        /// <summary>A venue in a few short lines: when it's open or at its peak and how far; what's stopping you or what it
        /// costs; the crowd and tips; and what they like there.</summary>
        void AddVenueTipLines(int i)
        {
            var v = Venue.All[i];
            int today = GameClock.Weekday;
            string hours = v.HoursLabel(today);
            if (!Career.TestMode)
            {
                if (v.AlwaysOpen) hours = v.IsPeakAt(GameClock.Minutes) || v.IsOffPeakAllDay(today) ? hours : $"Off peak now, {hours.ToLower()}";
                else if (v.IsOpenAt(GameClock.Minutes)) hours = v.Hours[today].open == v.Hours[today].close ? "Open now" : $"Open {hours}";
                else hours = v.Hours[today].open == v.Hours[today].close ? "Closed today" : $"Closed now, open {hours}";
            }
            _placeTipLines.Add($"{hours} · {WalkText(i)}");
            if (v.Theme == VenueTheme.Docks)
            {
                string ship = Harbour.StatusText();
                _placeTipLines.Add(char.ToUpper(ship[0]) + ship.Substring(1));
            }
            if (!v.IsOpen(Career.Fans))
                _placeTipLines.Add($"<color=#B03A2E>Locked: needs {v.FansNeeded} fans ({v.FansNeeded - Career.Fans} more)</color>");
            else if (!v.NeedsPermit)
                _placeTipLines.Add($"£{v.EntryFee} to play, no permit needed");
            else
            {
                var current = BuskingSession.CurrentPermit(i);
                var next = current == null ? BuskingSession.NextPermit(i) : null;
                _placeTipLines.Add(current != null ? $"You have a permit till {GameClock.FormatHour(current.StartHour + current.Hours)}"
                    : next != null ? $"You have a permit {next.DayText} {next.SlotText}"
                    : $"Permit from £{v.PermitPrice} an hour");
            }
            _placeTipLines.Add($"Crowd x{v.SpawnMultiplier * v.CrowdAt(GameClock.Hour):0.##} · Tips x{v.TipMultiplier:0.#} · {FansHereText(Career.FansAt(i))}");
            int played = Career.RecentSetsAt(i);
            if (played > 0)
            {
                float next = Career.NextSetInspiration(i);
                if (Career.TooManyInARow(i))
                    _placeTipLines.Add($"Next set is the {Career.Ordinal(Career.SetsInARowAt(i) + 1)} in a row here: {next:0} inspiration");
                else _placeTipLines.Add($"Played {(played == 1 ? "once" : $"{played} times")} in {Career.InspirationDays} days, next set {(next > 0f ? "+" : "")}{next:0} inspiration");
            }
            if (v.FavouredGenres.Length > 0) _placeTipLines.Add($"Likes {string.Join(" and ", v.FavouredGenres)}");
        }

        /// <summary>The tooltip for the place the mouse is resting on.</summary>
        void DrawPlaceTip()
        {
            if (Event.current.type != EventType.Repaint) return;
            var mouse = Event.current.mousePosition;
            bool over = _placeTip != int.MinValue && !Passing && !Travelling && _choice == null && !_mapDragging && !_summaryCard.Contains(mouse);
            // (Not drawn for a moment: another screen was open, so the second starts again.)
            if (!over || _placeTip != _placeTipWas || _placeTipFromList != _placeTipWasFromList || Time.unscaledTime - _placeTipSeen > 0.5f)
                _placeTipSince = Time.unscaledTime;
            _placeTipWas = over ? _placeTip : int.MinValue;
            _placeTipWasFromList = _placeTipFromList;
            _placeTipSeen = Time.unscaledTime;
            if (!over || Time.unscaledTime - _placeTipSince < MapTipDelay) return;

            // Pointing at the hero there: a click on them does something else.
            if (!_placeTipFromList && _placeTip == Career.Location && OverHero(mouse - _mapOrigin)) _placeTipLines.Add(_session.Controlled != null ? (_session.OrdersOn ? $"Click to give {Career.BuskerName} orders" : $"Click to walk {Career.BuskerName} again") : "Click for your profile");

            const float padX = 20f, padY = 12f, nameH = 30f, lineH = 25f;
            string name = $"<b>{_placeTipName}</b>";
            float width = _text.CalcSize(new GUIContent(name)).x;
            foreach (var line in _placeTipLines) width = Mathf.Max(width, _small.CalcSize(new GUIContent(line)).x);
            var box = PlaceTipRect(_placeTipIcon, width + padX * 2f + 4f, padY * 2f + nameH + lineH * _placeTipLines.Count);
            TipBox(box);
            GUI.Label(new Rect(box.x + padX, box.y + padY, box.width - padX * 2f, nameH), name, _text);
            for (int i = 0; i < _placeTipLines.Count; i++)
                GUI.Label(new Rect(box.x + padX, box.y + padY + nameH + i * lineH, box.width - padX * 2f, lineH), _placeTipLines[i], _small);
        }

        /// <summary>Beside the icon without covering it: under it if there's room, else over it, or to its right or left.
        /// Always inside the map's free part, and clear of the panels on it.</summary>
        Rect PlaceTipRect(Rect icon, float width, float height)
        {
            const float gap = 6f;
            var free = _mapContent;
            var best = Rect.zero;
            float least = float.MaxValue;
            for (int side = 0; side < 4; side++)
            {
                float x = side == 2 ? icon.xMax + gap : side == 3 ? icon.x - gap - width : icon.center.x - width / 2f;
                float y = side == 0 ? icon.yMax + gap : side == 1 ? icon.y - gap - height : icon.center.y - height / 2f;
                x = Mathf.Clamp(x, free.x, Mathf.Max(free.x, free.xMax - width));
                y = Mathf.Clamp(y, free.y, Mathf.Max(free.y, free.yMax - height));
                var r = new Rect(x, y, width, height);
                // Under or over it, it can slide along to clear the list.
                if (side < 2 && Shared(r, _openList) > 0f) r.x = Mathf.Max(free.x, _openList.x - 10f - width);
                float covers = Shared(r, icon) * 10f + Shared(r, _openList) + Shared(r, _visitRect) + Shared(r, _ordersRect) + Shared(r, _summaryCard);
                if (covers >= least) continue;
                least = covers;
                best = r;
                if (covers <= 0f) break;
            }
            return best;
        }

        /// <summary>The area two boxes share.</summary>
        static float Shared(Rect a, Rect b) =>
            Mathf.Max(0f, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.x, b.x)) * Mathf.Max(0f, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.y, b.y));

        /// <summary>A tooltip's box: cream with a soft shadow.</summary>
        void TipBox(Rect box)
        {
            Pill(new Rect(box.x + 2f, box.y + 4f, box.width, box.height), new Color(0.24f, 0.26f, 0.34f, 0.3f));
            Pill(box, Palette.Cream);
        }

        /// <summary>One line in a box under one of the tray's icons.</summary>
        void DrawTrayTip(Rect icon, string text)
        {
            float width = _small.CalcSize(new GUIContent(text)).x + 40f;
            var box = new Rect(Mathf.Clamp(icon.center.x - width / 2f, MapLeft, Mathf.Max(MapLeft, _w - width - 10f)), _mapStrip.yMax + 8f, width, 44f);
            TipBox(box);
            GUI.Label(box, text, Centred(_small));
        }

        // The tray button (calendar, home, rest) the mouse is on this frame.
        string _mapButtonTip;
        Rect _mapButtonTipAt, _mapButtonTipWas;
        float _mapButtonTipSince, _mapButtonTipSeen;

        /// <summary>What the tray's button under the mouse does.</summary>
        void DrawMapButtonTip()
        {
            if (Event.current.type != EventType.Repaint) return;
            bool over = _mapButtonTip != null && !Passing && !Travelling && _choice == null && !_summaryCard.Contains(Event.current.mousePosition);
            if (!over || _mapButtonTipAt.x != _mapButtonTipWas.x || Time.unscaledTime - _mapButtonTipSeen > 0.5f) _mapButtonTipSince = Time.unscaledTime;
            _mapButtonTipWas = over ? _mapButtonTipAt : Rect.zero;
            _mapButtonTipSeen = Time.unscaledTime;
            if (over && Time.unscaledTime - _mapButtonTipSince >= MapTipDelay) DrawTrayTip(_mapButtonTipAt, _mapButtonTip);
        }
    }
}
