using System.Linq;
using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.Player;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The prep stage's screen: a tray of things to place along the bottom, and clicks on the ground to place them.</summary>
    public partial class BuskingHUD
    {
        void DrawPrep()
        {
            var venue = _session.CurrentVenue;
            string name = Career.BuskerName;
            bool placingChair = _session.Placing == PrepItem.Chair;

            var tray = new Rect((_w - 1400f) / 2f, _h - 214f, 1400f, 184f);
            if (tray.x < 20f) { tray.x = 20f; tray.width = _w - 40f; }
            Pill(new Rect(tray.x + 6f, tray.y + 10f, tray.width, tray.height), PanelShadow);
            Pill(tray, Palette.Cream);

            var choice = InstrumentChoice(tray);
            var band = BandToPlace(tray, choice);

            // What there is to place: the busker always, and the chair once they own one.
            float x = tray.x + 28f, y = tray.y + 22f;
            if (PrepCard(new Rect(x, y, 210f, 84f), name, $"{BuskingSession.PrepMinutesPerItem} min", _session.Placing == PrepItem.Busker))
                _session.ChooseItem(PrepItem.Busker);
            if (Button(new Rect(x, y + 98f, 210f, 42f), "<size=18>Usual pitch</size>", _session.AtUsualPitch ? Disabled : Card, !_session.AtUsualPitch))
                _session.UseUsualPitch();
            x += 226f;
            if (_busker.HasChair)
            {
                if (PrepCard(new Rect(x, y, 210f, 84f), "Chair", _session.ChairPlaced ? $"{BuskingSession.PrepMinutesPerItem} min" : "packed", placingChair))
                    _session.ChooseItem(PrepItem.Chair);
                if (Button(new Rect(x, y + 98f, 210f, 42f), "<size=18>Leave it packed</size>", _session.ChairPlaced ? Card : Disabled, _session.ChairPlaced))
                    _session.PackChair();
                x += 226f;
            }

            // How long it takes, and what that leaves.
            const float buttonW = 330f;
            float textW = tray.xMax - 28f - buttonW - 24f - x - 8f;
            var permit = _session.PrepPermit;
            bool lostPermit = _session.PrepWithPermit && permit == null;
            GUI.Label(new Rect(x + 8f, y - 4f, textW, 40f), $"<b>Setting up takes {_session.PrepMinutes} minutes</b>", _text);
            string start = GameClock.Format(_session.PrepStartsAt);
            int setMinutes = _session.PrepSetMinutes;
            string plan = lostPermit
                ? $"<color={Palette.WarningHex}><b>That's too long for your permit.</b></color> You'd be playing without one: £{BuskingSession.NoPermitFine} fine if the police check."
                : _session.PrepStartsAt > _session.PrepReadyAt
                ? $"You'll be ready at {GameClock.Format(_session.PrepReadyAt)}, then rest until your permit starts at {start}."
                : setMinutes < GameClock.SetMinutes
                ? $"You'll start at {start}. That leaves {setMinutes} minutes on your permit, so the set is shorter."
                : $"You'll start at {start} and play for an hour.";
            GUI.Label(new Rect(x + 8f, y + 40f, textW, Mathf.Max(28f, _small.CalcHeight(new GUIContent(plan), textW))), plan, _small);

            // Go, or back to the briefing.
            string blocked = PrepBlocked(venue);
            var go = new Rect(tray.xMax - 28f - buttonW, y, buttonW, 84f);
            string goLabel = blocked ?? (venue.Indoors ? $"Pay £{venue.EntryFee} and play" : permit == null ? "Start without a permit" : "Start the set");
            if (Button(go, goLabel, blocked != null ? Disabled : permit == null && venue.NeedsPermit ? Palette.Butter : Palette.Coral, blocked == null))
                PassTime(_session.PrepStartsAt - GameClock.Minutes, "Setting up", () => _session.StartSet(_session.PrepWithPermit));
            if (Button(new Rect(go.x, y + 98f, buttonW, 42f), "<size=18>Back</size>", Card, true))
            {
                _session.LeavePrep();
                return;
            }

            // Where the mouse is, on the ground: the marker there, and a click to place.
            var mouse = Event.current.mousePosition;
            bool onGround = !Passing && !tray.Contains(mouse) && !choice.Contains(mouse) && !band.Contains(mouse) && mouse.y > _topBarBottom + 64f;
            Vector3 at = GroundAt(mouse);
            string whyNot = onGround && _session.Placing != PrepItem.Nothing ? _session.WhyNotHere(_session.Placing, at) : null;
            if (_session.Markers != null) _session.Markers.Aim(onGround ? at : (Vector3?)null, whyNot);
            if (onGround && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                _session.TryPlace(at);
                Event.current.Use();
            }

            if (Passing) return;
            PrepNote(new Vector2(_w / 2f, _topBarBottom + 40f), (placingChair ? $"Click beside {name} to place the chair"
                : _session.Placing == PrepItem.Member ? $"Now click where {_session.PlacingMember.FirstName} will stand, near {name}"
                : _session.Placing == PrepItem.Nothing ? "Everyone's in place. Click a card to move someone"
                : venue.Indoors ? $"Click on the stage to choose where {name} plays" : $"Click where {name} will play. The ring shows how far the music reaches")
                + "   ·   WASD or right-drag: look around   ·   Wheel: zoom", Palette.Cream);
            if (whyNot != null) PrepNote(mouse + new Vector2(0f, -34f), $"<b>{whyNot}</b>", Palette.ReadableFill(Palette.Peach, Palette.UiText));
        }

        /// <summary>With more than one instrument to their name: which to play this set, above the tray. Returns the ground it covers.</summary>
        Rect InstrumentChoice(Rect tray)
        {
            var owned = Instruments.Owned.ToArray();
            if (owned.Length < 2) return default;
            const float bw = 170f, bh = 46f, gap = 12f, labelW = 130f, pad = 14f;
            float w = labelW + owned.Length * (bw + gap) - gap + pad * 2f;
            var r = new Rect(tray.x, tray.y - bh - pad * 2f - 10f, w, bh + pad * 2f);
            Pill(new Rect(r.x + 5f, r.y + 7f, r.width, r.height), PanelShadow);
            Pill(r, Palette.Cream);
            GUI.Label(new Rect(r.x + pad + 10f, r.y + pad + 6f, labelW, 34f), "<b>Playing</b>", _text);
            for (int i = 0; i < owned.Length; i++)
            {
                var b = new Rect(r.x + pad + labelW + i * (bw + gap), r.y + pad, bw, bh);
                bool on = owned[i] == Career.Instrument;
                if (on) Pill(new Rect(b.x - 4f, b.y - 4f, b.width + 8f, b.height + 8f), Palette.Ink);
                if (Button(b, $"<size=20>{Instruments.ItemOf(owned[i])}</size>", on ? Palette.Butter : Card, true) && !on)
                    _session.SwitchInstrument(owned[i]);
            }
            return r;
        }

        /// <summary>The band members playing this set, above the tray on the right (or above the instruments if there's no room beside them):
        /// each is placed in turn, and a click on a card picks someone to move. Returns the ground it covers.</summary>
        Rect BandToPlace(Rect tray, Rect choice)
        {
            int n = _session.BandOnStage.Count;
            if (n == 0) return default;
            const float cw = 190f, ch = 58f, gap = 10f, pad = 12f;
            float w = n * (cw + gap) - gap + pad * 2f, h = ch + pad * 2f;
            var r = new Rect(tray.xMax - w, tray.y - h - 10f, w, h);
            if (choice.width > 0f && choice.xMax + 10f > r.x) r.y = choice.y - h - 10f;
            Pill(new Rect(r.x + 5f, r.y + 7f, r.width, r.height), PanelShadow);
            Pill(r, Palette.Cream);
            for (int i = 0; i < n; i++)
            {
                var m = _session.BandOnStage[i].Member;
                var card = new Rect(r.x + pad + i * (cw + gap), r.y + pad, cw, ch);
                if (_session.PlacingMember == m) Pill(new Rect(card.x - 5f, card.y - 5f, card.width + 10f, card.height + 10f), Palette.Ink);
                if (Button(card, "", Color.Lerp(AttributeDef.For(m.Instrument).Color, Palette.Cream, 0.62f), true)) _session.ChooseMember(m);
                DrawBandFace(new Rect(card.x + 8f, card.y + 8f, 42f, 42f), m);
                GUI.Label(new Rect(card.x + 58f, card.y + 6f, cw - 62f, 24f), $"<size=17><b>{m.FirstName}</b></size>", _small);
                GUI.Label(new Rect(card.x + 58f, card.y + 30f, cw - 62f, 22f), $"<size=14>{AttributeDef.For(m.Instrument).Name}, {(_session.IsPlaced(m) ? "in place" : "waiting")}</size>", _small);
            }
            return r;
        }

        /// <summary>What stops the set from starting once everything's set up (a button label), or null.</summary>
        string PrepBlocked(Venue venue)
        {
            var permit = _session.PrepPermit;
            float rested = permit != null ? BuskingSession.WaitRestEnergy(_session.PrepStartsAt - _session.PrepReadyAt) : 0f;
            if (Career.Starving) return "Too hungry";
            if (Career.TooIll) return "Too ill";
            if (Career.Energy + rested < Career.MinGigEnergy) return "Too tired";
            if (!venue.Indoors) return null;
            if (Career.CashForGigs < venue.EntryFee) return $"Need £{venue.EntryFee}";
            return venue.IsOpenAt(_session.PrepReadyAt) ? null : "Closing: no time";
        }

        /// <summary>One thing to place: its name and how long it takes, outlined while it's the one being placed.</summary>
        bool PrepCard(Rect r, string label, string note, bool selected)
        {
            if (selected) Pill(new Rect(r.x - 5f, r.y - 5f, r.width + 10f, r.height + 10f), Palette.Ink);
            return Button(r, $"{label}\n<size=17>{note}</size>", selected ? Palette.Butter : Card, true);
        }

        void PrepNote(Vector2 centre, string text, Color fill)
        {
            float w = _small.CalcSize(new GUIContent(text)).x + 40f;
            var r = new Rect(Mathf.Clamp(centre.x - w / 2f, 8f, Mathf.Max(8f, _w - w - 8f)), centre.y - 19f, w, 38f);
            Pill(r, fill);
            GUI.Label(r, text, Centred(_small));
        }

        /// <summary>The point on the ground under a point on the HUD's canvas.</summary>
        Vector3 GroundAt(Vector2 canvas)
        {
            var world = _cam.ScreenToWorldPoint(new Vector3(canvas.x * _scale, Screen.height - canvas.y * _scale, -_cam.transform.position.z));
            world.z = 0f;
            return world;
        }
    }
}
