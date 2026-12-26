using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The fine ticket in the map's tray of buttons with the list of fines it shows on hover, and the Town Hall's fines desk.</summary>
    public partial class BuskingHUD
    {
        const float FineIconW = 38f, FineIconH = 28f;
        const float FineTipDelay = 1f;
        /// <summary>Most fines listed one by one; any more are counted underneath.</summary>
        const int FineTipMost = 8;
        Rect _fineIcon;      // the ticket's tile on the map (last drawn)
        float _fineTipSince = -1f, _fineTipSeen;

        static readonly Color FineRed = new Color(0.75f, 0.2f, 0.16f);

        /// <summary>The fourth tile in the map's tray while anything's owed: the ticket, on red once a fine is overdue. Its
        /// list comes up on hover (see DrawFineTip), or straight away with a click.</summary>
        void DrawFineTile(Rect r)
        {
            _fineIcon = r;
            bool hover = r.Contains(Event.current.mousePosition) && !Passing;
            var body = hover ? new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f) : r;
            var color = Career.HasOverdueFine ? FineRed : Card;
            Pill(new Rect(body.x + 2f, body.y + 4f, body.width, body.height), new Color(0.24f, 0.26f, 0.34f, 0.2f));
            Pill(body, hover ? Color.Lerp(color, Color.white, 0.25f) : color);
            const float size = 1.25f;
            DrawTicket(new Rect(body.center.x - FineIconW * size / 2f, body.center.y - FineIconH * size / 2f, FineIconW * size, FineIconH * size));
            if (GUI.Button(r, GUIContent.none, GUIStyle.none) && !Passing) _fineTipSince = Time.unscaledTime - FineTipDelay;
        }

        /// <summary>A little yellow ticket with a red band, like the one the police leave by the guitar case.</summary>
        void DrawTicket(Rect r)
        {
            float k = r.height / FineIconH;
            SmallBox(new Rect(r.x + 2f, r.y + 3f, r.width, r.height), new Color(0.24f, 0.26f, 0.34f, 0.25f));
            SmallBox(r, new Color(0.98f, 0.86f, 0.36f));
            Line(new Rect(r.x + 5f * k, r.y + 4f * k, r.width - 10f * k, 4f * k), FineRed);
            GUI.Label(new Rect(r.x, r.y + 7f * k, r.width, r.height - 7f * k), $"<size={Mathf.RoundToInt(17f * k)}><b>£</b></size>", _textCentre);
        }

        /// <summary>A box with small corners.</summary>
        void SmallBox(Rect r, Color color)
        {
            var old = GUI.backgroundColor;
            GUI.backgroundColor = color;
            GUI.Box(r, GUIContent.none, _tile);
            GUI.backgroundColor = old;
        }

        /// <summary>Resting the mouse on the ticket for a second lists every fine: what for, where, how much and by when.
        /// Drawn after the map, so it sits on top.</summary>
        void DrawFineTip()
        {
            if (Event.current.type != EventType.Repaint) return;
            var mouse = Event.current.mousePosition;
            bool over = Career.Fines.Count > 0 && !Passing && !Travelling && _choice == null && !_summaryCard.Contains(mouse) &&
                _fineIcon.Contains(mouse);
            // (Not drawn for a moment: another screen was open, so the second starts again.)
            if (!over) _fineTipSince = -1f;
            else if (_fineTipSince < 0f || Time.unscaledTime - _fineTipSeen > 0.5f) _fineTipSince = Time.unscaledTime;
            _fineTipSeen = Time.unscaledTime;
            if (!over || Time.unscaledTime - _fineTipSince < FineTipDelay) return;

            int listed = Mathf.Min(Career.Fines.Count, FineTipMost), more = Career.Fines.Count - listed;
            const float width = 500f, pad = 20f, fineH = 58f, rowH = 28f;
            var box = new Rect(Mathf.Clamp(_fineIcon.x - 16f, 10f, _w - width - 10f), _mapStrip.yMax + 8f, width,
                pad * 2f + 38f + listed * fineH + (more > 0 ? rowH : 0f) + 12f + rowH * 2f);
            Pill(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 10f), new Color(0.24f, 0.26f, 0.34f, 0.35f));
            Pill(box, Palette.Cream);
            float x = box.x + pad, w = box.width - pad * 2f, y = box.y + pad;
            GUI.Label(new Rect(x, y, w, 30f), Career.Fines.Count == 1 ? "<b>Your fine</b>" : $"<b>Your {Career.Fines.Count} fines</b>", _text);
            y += 38f;
            for (int i = 0; i < listed; i++)
            {
                var f = Career.Fines[i];
                GUI.Label(new Rect(x, y, w - 80f, rowH), FineWhat(f), _small);
                GUI.Label(new Rect(x, y, w, rowH), $"<b>£{f.Amount}</b>", _textRight);
                GUI.Label(new Rect(x, y + 24f, w, rowH), $"<size=16>{FineWhen(f)}</size>", _small);
                y += fineH;
            }
            if (more > 0)
            {
                GUI.Label(new Rect(x, y, w, rowH), $"and {more} more", _small);
                y += rowH;
            }
            Line(new Rect(x, y, w, 2f), Card);
            y += 10f;
            GUI.Label(new Rect(x, y, w, rowH), "<b>Total</b>", _text);
            GUI.Label(new Rect(x, y, w, rowH), $"<b>£{Career.FinesOwed}</b>", _textRight);
            y += rowH;
            GUI.Label(new Rect(x, y, w, rowH), $"<size=16>Pay at the Town Hall. Late fines go up £{Career.LateFeePerDay} a day.</size>", _small);
        }

        /// <summary>What a fine is for and where. (Playing without a permit is the only thing the police fine for.)</summary>
        static string FineWhat(Career.Fine f) => "Playing without a permit" + (string.IsNullOrEmpty(f.Venue) ? "" : $", {f.Venue}");

        static string FineWhen(Career.Fine f) => f.Overdue
            ? $"<color=#B03A2E><b>Overdue</b>, was due {FineDay(f.DueDay)}: £{f.Base} + £{f.LateFee} late fee</color>"
            : $"Given {FineDay(f.Day)}, pay by {FineDay(f.DueDay)} ({(f.DaysLeft == 0 ? "today" : f.DaysLeft == 1 ? "tomorrow" : $"{f.DaysLeft} days left")})";

        static string FineDay(int day) => $"{GameClock.ShortDayNames[day % 7]}, day {day + 1}";

        // ---- The Town Hall's fines desk ----

        bool _finesDesk; // paying fines rather than buying permits
        Vector2 _finesScroll;

        /// <summary>Every fine with its own Pay button, and one to pay the lot.</summary>
        void DrawFinesDesk()
        {
            var panel = Panel(1300, 960);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 30;
            GUI.Label(new Rect(x, y, w, 56), "Town Hall: fines desk", _title);
            y += 64;
            GUI.Label(new Rect(x, y, w, 34), $"You owe <b>£{Career.FinesOwed}</b>   ·   you have <b>{Money.Text(Career.Cash)}</b>", _text);
            y += 36;
            GUI.Label(new Rect(x, y, w, 30), Career.HasOverdueFine
                ? $"<color=#B03A2E><b>Overdue fines go up £{Career.LateFeePerDay} a day.</b> Until they're paid there are no new permits, and the police will stop your sets.</color>"
                : $"Pay within {Career.FineDays} days. After that a fine goes up £{Career.LateFeePerDay} a day, there are no new permits, and the police will stop your sets.", _small);
            y += 46;

            const float rowH = 82f, gap = 10f, payW = 250f;
            var view = Rect.MinMaxRect(x, y, x + w, panel.yMax - 124);
            var content = new Rect(0, 0, w - 20, Career.Fines.Count * (rowH + gap));
            bool mouseInView = view.Contains(Event.current.mousePosition);
            Career.Fine paying = null;
            _finesScroll = GUI.BeginScrollView(view, _finesScroll, content, false, false);
            for (int i = 0; i < Career.Fines.Count; i++)
            {
                var f = Career.Fines[i];
                var row = new Rect(0, i * (rowH + gap), content.width, rowH);
                Pill(row, Card);
                DrawTicket(new Rect(row.x + 22, row.center.y - FineIconH / 2f, FineIconW, FineIconH));
                float tx = row.x + 80, tw = row.width - 80 - payW - 30;
                GUI.Label(new Rect(tx, row.y + 11, tw, 32), $"<b>{FineWhat(f)}</b>", _text);
                GUI.Label(new Rect(tx, row.y + 43, tw, 28), FineWhen(f), _small);
                bool can = Career.CanPay(f);
                if (Button(new Rect(row.xMax - payW - 16, row.y + 13, payW, 54), can ? $"Pay £{f.Amount}" : $"£{f.Amount}\n<size=15>not enough cash</size>",
                        can ? Palette.Butter : Disabled, can && mouseInView)) paying = f;
            }
            GUI.EndScrollView();
            if (paying != null) Career.PayFine(paying);

            float bw = (w - 16) / 2f;
            if (Button(new Rect(x, panel.yMax - 100, bw, 66), "Back to permits", Palette.Coral, true)) _finesDesk = false;
            if (Career.Fines.Count == 0) return;
            bool all = Career.CanPayAllFines;
            if (Button(new Rect(x + bw + 16, panel.yMax - 100, bw, 66), all ? $"Pay all £{Career.FinesOwed}" : $"Pay all £{Career.FinesOwed}  <size=18>(not enough cash)</size>",
                    all ? Palette.Butter : Disabled, all)) Career.PayAllFines();
        }
    }
}
