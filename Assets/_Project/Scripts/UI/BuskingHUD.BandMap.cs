using System.Collections.Generic;
using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The band out on the map: a character each. They go about with the hero, or the player takes one of them over
    /// (by their card or the character) and sends them somewhere by themself.</summary>
    public partial class BuskingHUD
    {
        BandMember _walker;        // whose journey is being shown (null: the hero's, and whoever's with them)
        BandMember _pressedMember; // the press on the map was on them
        bool HeroTravelling => OneJourney ? _walker == null : Career.HeroWalk.On;

        /// <summary>Everyone's place on the map this frame, inside the map's group, for clicks and tips.</summary>
        readonly List<(BandMember member, Rect r)> _bandOnMap = new List<(BandMember, Rect)>();
        const float MemberGap = 58f;

        BandMember MemberUnder(Vector2 at)
        {
            for (int i = _bandOnMap.Count - 1; i >= 0; i--)
                if (Vector2.Distance(at, _bandOnMap[i].r.center) <= _bandOnMap[i].r.width / 2f && Career.Band.Contains(_bandOnMap[i].member)) return _bandOnMap[i].member;
            return null;
        }

        /// <summary>A press on one of the band, before the pin behind them can take it (see the hero's).</summary>
        void PressBandOnMap()
        {
            if (_session.CurrentPhase != BuskingSession.Phase.Map || _showCalendar) _bandOnMap.Clear();
            var e = Event.current;
            if (_bandOnMap.Count == 0 || e.type != EventType.MouseDown || e.button != 0 || PopupOpen || _optionsOpen || _newspaperOpen ||
                Passing || Travelling || _choice != null || OnMapPanel(e.mousePosition) || _summaryCard.Contains(e.mousePosition)) return;
            var member = MemberUnder(e.mousePosition - _mapOrigin);
            if (member == null) return;
            StartMapDrag(e.mousePosition);
            _pressedMember = member;
            e.Use();
        }

        /// <summary>Someone's card or character was clicked (null: the hero's). The first click takes them over, and one on whoever's
        /// already being walked about opens their page.</summary>
        void ClickCharacter(BandMember member)
        {
            if (_session.Controlled != member)
            {
                _choice = null;
                _session.Control(member);
                CentreMapOn(MapPositionOf(_session.ControlledLocation));
            }
            else if (member == null) _profileOpen = true;
            else
            {
                OpenBand();
                _bandShown = member;
            }
        }

        /// <summary>The band's characters: in a row under the pin of the place where they are, or following the hero along the road.</summary>
        void DrawBandOnMap(Rect town)
        {
            if (Event.current.type == EventType.Repaint) _bandOnMap.Clear();
            if (_session.OrdersOn && !OneJourney)
            {
                DrawEveryone(town);
                return;
            }
            Vector2 OnScreen(Vector2 p) => new Vector2(town.x + p.x * town.width, town.y + RY(p.y) * town.height);
            float t = Travelling ? Mathf.Clamp01((Time.unscaledTime - _travelStart) / _travelDuration) : 0f;
            float minute = Travelling ? MinuteAtProgress(EaseInOut(t)) : 0f;
            // Off the row and onto the road over the first few minutes, and back at the other end.
            float onRoad = Mathf.Clamp01(Mathf.Min(minute, _travelMinutes - minute) / 4f);
            float back = minute;
            var last = Vector2.zero;
            bool onTrain = false;
            if (Travelling) last = OnScreen(JourneyAt(minute, out onTrain));

            for (int i = 0; i < Career.Band.Count; i++)
            {
                var m = Career.Band[i];
                bool walking = Travelling && (_walker == m || (_walker == null && !m.Away));
                Vector2 feet;
                if (!walking) feet = RowPlace(OnScreen(MapPositionOf(m.Location)), m, m.Location);
                else if (_walker == m)
                {
                    if (onTrain) DrawTrain(town, minute);
                    feet = Vector2.Lerp(RowPlace(last, m, null), last + new Vector2(0f, -12f), onRoad);
                }
                else
                {
                    if (onTrain) continue; // in the train with the hero
                    // The next one along, a step behind whoever's in front.
                    var ahead = last;
                    while (back > 0f && (last - ahead).magnitude < 44f)
                    {
                        back = Mathf.Max(0f, back - 0.1f);
                        last = OnScreen(JourneyAt(back, out _));
                    }
                    feet = Vector2.Lerp(RowPlace(OnScreen(JourneyAt(minute, out _)), m, null), last + new Vector2(0f, -12f), onRoad);
                }
                float bob = walking ? Mathf.Abs(Mathf.Sin((Time.unscaledTime - _travelStart) * 16f + i)) * 6f : 0f;
                DrawBandCharacter(m, feet, bob);
            }
            // (The hero's own arrival is seen to where they're drawn.)
            if (Travelling && _walker != null && t >= 1f) FinishTravel();
        }

        /// <summary>Where someone's feet are in the row under a pin. The row is made up of whoever's at that place (null: of the ones walking).</summary>
        Vector2 RowPlace(Vector2 pin, BandMember who, int? location)
        {
            int n = 0, at = 0;
            foreach (var m in Career.Band)
            {
                if (m.Walk.On && m != who) continue; // off on a journey of their own
                if (location == null ? (_walker != null ? m != _walker : m.Away) : m.Location != location) continue;
                if (m == who) at = n;
                n++;
            }
            return new Vector2(pin.x + (at - (n - 1) / 2f) * MemberGap, pin.y + 100f);
        }

        void DrawBandCharacter(BandMember m, Vector2 feet, float bob)
        {
            if (!_bandLooks.TryGetValue(m, out var look)) _bandLooks[m] = look = Player.BandPlayer.LookOf(m);
            Dot(new Rect(feet.x - 20f, feet.y - 6f, 40f, 12f), new Color(0.24f, 0.26f, 0.34f, 0.25f)); // shadow
            feet.y -= bob;
            var badge = new Rect(feet.x - 28f, feet.y - 60f, 56f, 56f);
            if (!Travelling && Event.current.type == EventType.Repaint) _bandOnMap.Add((m, badge));
            bool hover = !Travelling && !Passing && _mouseInMap && MemberUnder(Event.current.mousePosition) == m;
            // Whoever's being walked about has a ring that breathes.
            if (_session.Controlled == m)
            {
                float grow = 5f + 2f * Mathf.Sin(Time.unscaledTime * 4f);
                Dot(new Rect(badge.x - grow, badge.y - grow, badge.width + grow * 2f, badge.height + grow * 2f), Palette.Ink);
            }
            else if (hover) Dot(new Rect(badge.x - 4f, badge.y - 4f, badge.width + 8f, badge.height + 8f), Palette.Coral);
            Dot(badge, Color.Lerp(AttributeDef.For(m.Instrument).Color, Palette.Cream, 0.6f));
            DrawMapMusician(feet.x, feet.y + 3f, m.Instrument, look.shirt, look.skin, look.hair, m.Gender == (int)Gender.Female);
            if (!hover && _session.Controlled != m) return;
            var style = Centred(_small);
            string busy = _session.OrdersOn ? DoingText(m) : null;
            string name = $"<size=16><b>{m.FirstName}</b>{(busy != null ? $", {busy}" : "")}</size>";
            float w = style.CalcSize(new GUIContent(name)).x + 20f;
            var tag = new Rect(feet.x - w / 2f, feet.y + bob + 2f, w, 26f);
            Pill(tag, Palette.Cream);
            GUI.Label(tag, name, style);
        }

        /// <summary>What a click on a card would do, over the card the mouse is on.</summary>
        void DrawBandCardTip(Rect card, BandMember m)
        {
            string name = m != null ? m.FirstName : Career.BuskerName;
            string where = BuskingSession.NameOf(m != null ? m.Location : Career.Location);
            bool walking = m != null ? m.OnTheRoad : Career.HeroWalk.On;
            string text = $"{Money.Text(m != null ? m.Cash : Career.Cash)}   ·   {(walking ? $"On the way to {Career.PlaceName(m != null && m.Walk.On ? m.Walk.To : Career.HeroWalk.To)}" : where == "Home" ? "At home" : $"At {where}")}   ·   " +
                (_session.Controlled != m ? (_session.OrdersOn ? $"Click to give {name} orders" : $"Click to walk {name} about") : m != null ? $"Click again for {name}'s page" : "Click for your profile");
            float w = _small.CalcSize(new GUIContent(text)).x + 40f;
            var box = new Rect(Mathf.Min(card.center.x - w / 2f, _w - w - 10f), _bandPanel.y - 52f, w, 44f);
            TipBox(box);
            GUI.Label(box, text, Centred(_small));
        }
    }
}
