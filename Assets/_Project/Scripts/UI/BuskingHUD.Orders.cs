using System.Collections.Generic;
using MusicWorld.Core;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>
    /// The trial's orders on the map (see BandOrders): a card at the bottom to tell whoever's selected what to do, and to start and stop the clock; the
    /// ways everyone's been told to go; and all of them on the move at once.
    /// </summary>
    public partial class BuskingHUD
    {
        float _runMinute; // the part of a minute that's gone since the clock last moved on
        /// <summary>Game minutes a second while anyone's walking, and when nobody is (so there's less to watch).</summary>
        const float WalkingPace = 10f, WaitingPace = 40f;
        Rect _ordersRect; // the card this frame (zero: not up)
        const float OrdersH = 128f, OrdersW = 720f;

        string ControlledName => _session.Controlled != null ? _session.Controlled.FirstName : Career.BuskerName;

        /// <summary>Keeps the clock going while it's running, once a frame.</summary>
        void UpdateOrders()
        {
            if (!_session.Running)
            {
                _runMinute = 0f;
                return;
            }
            if (_mapInert || _choice != null)
            {
                _session.Pause();
                return;
            }
            if (Event.current.type != EventType.Repaint) return;
            bool walking = Career.HeroWalk.On || Career.Band.Exists(m => m.Walk.On);
            _runMinute += Mathf.Min(Time.unscaledDeltaTime, 0.1f) * (walking ? WalkingPace : WaitingPace);
            for (; _runMinute >= 1f && _session.Running; _runMinute--) _session.RunMinute();
            if (_session.Running) return;
            _runMinute = 0f;
            CentreMapOn(PlaceOnMap(_session.Controlled));
        }

        /// <summary>A click on a place (or a choice of train) tells whoever's selected to go there.</summary>
        void OrderTrip(int location, System.Action arrive, TrainTrip trip)
        {
            _session.OrderGo(_session.Controlled, location, trip != null);
            if (_session.Controlled != null) return;
            _visitAction = arrive;
            _visitFor = location;
        }

        // ---- Everyone on the map ----

        /// <summary>A journey worked out once: its stretches, as AddWalk and AddRide lay them down.</summary>
        sealed class Journey
        {
            public Walk Walk;
            public readonly List<Vector2> Points = new List<Vector2>();
            public readonly List<float> Minutes = new List<float>();
            public readonly List<bool> Train = new List<bool>();
        }

        // By who's on it (the hero's under their own key), one for the walk they're on and one for the way they've been told to go.
        readonly Dictionary<(object who, bool planned), Journey> _journeys = new Dictionary<(object, bool), Journey>();

        Journey JourneyOf(Walk walk, BandMember who, bool planned = false)
        {
            var key = (who != null ? (object)who : this, planned);
            if (_journeys.TryGetValue(key, out var journey) && journey.Walk.Equals(walk)) return journey;
            _journeys[key] = journey = new Journey { Walk = walk };
            var (points, minutes, train) = (_legPoints, _legMinutes, _legTrain);
            (_legPoints, _legMinutes, _legTrain) = (journey.Points, journey.Minutes, journey.Train);
            var trip = walk.ByTrain ? Rail.BestTrip(walk.From, walk.To) : null;
            if (trip == null) AddWalk(walk.From, walk.To);
            else
            {
                AddWalk(walk.From, trip.BoardAt);
                if (_legPoints.Count == 0) AddPoint(TownMap.PositionOf(walk.From), 0f, false);
                AddRide(trip);
                AddWalk(trip.LeaveAt, walk.To);
            }
            (_legPoints, _legMinutes, _legTrain) = (points, minutes, train);
            return journey;
        }

        /// <summary>Where someone is on their way right now (town fractions).</summary>
        /// <param name="minute">Minutes since they set off, and how many are left.</param>
        Vector2 Follow(Walk walk, BandMember who, out float minute, out float left, out bool onTrain, float behind = 0f)
        {
            var journey = JourneyOf(walk, who);
            // (These are the stretches the train's drawn along too.)
            (_legPoints, _legMinutes, _legTrain) = (journey.Points, journey.Minutes, journey.Train);
            minute = Mathf.Clamp(SmoothGameMinutes - walk.LeftAt, 0f, walk.ArrivesAt - walk.LeftAt);
            left = walk.ArrivesAt - walk.LeftAt - minute;
            return JourneyAt(Mathf.Max(0f, minute - behind), out onTrain);
        }

        Vector2 PlaceOnMap(BandMember who)
        {
            var walk = who != null && who.Walk.On ? who.Walk : who == null || !who.Away ? Career.HeroWalk : default;
            return walk.On ? Follow(walk, who != null && who.Walk.On ? who : null, out _, out _, out _) : MapPositionOf(who != null ? who.Location : Career.Location);
        }

        bool AnyoneOnTrain() => Career.HeroWalk.On && Career.HeroWalk.ByTrain || Career.Band.Exists(m => m.Walk.On && m.Walk.ByTrain);

        /// <summary>Each of the band where they are: walking by themself, along with the hero, or in the row under a pin.</summary>
        void DrawEveryone(Rect town)
        {
            Vector2 OnScreen(Vector2 p) => new Vector2(town.x + p.x * town.width, town.y + RY(p.y) * town.height);
            const float step = 2f; // minutes between one walker and the next, when they're on the same road at the same time
            int withHero = 0;
            for (int i = 0; i < Career.Band.Count; i++)
            {
                var m = Career.Band[i];
                bool follows = !m.Away && Career.HeroWalk.On;
                if (!m.Walk.On && !follows)
                {
                    DrawBandCharacter(m, RowPlace(OnScreen(MapPositionOf(m.Location)), m, m.Location), 0f);
                    continue;
                }
                int ahead = follows ? ++withHero : 0;
                if (!follows)
                {
                    if (Career.HeroWalk.On && Career.HeroWalk.From == m.Walk.From && Career.HeroWalk.LeftAt == m.Walk.LeftAt) ahead++;
                    for (int j = 0; j < i; j++)
                        if (Career.Band[j].Walk.On && Career.Band[j].Walk.From == m.Walk.From && Career.Band[j].Walk.LeftAt == m.Walk.LeftAt) ahead++;
                }
                var walk = follows ? Career.HeroWalk : m.Walk;
                var on = OnScreen(Follow(walk, follows ? null : m, out float minute, out float left, out bool onTrain, ahead * step));
                if (onTrain && follows) continue; // in the train with the hero
                if (onTrain) DrawTrain(town, minute);
                // Off the row and onto the road over the first few minutes, and into the row where they're going at the end.
                float onRoad = Mathf.Clamp01(Mathf.Min(minute, left) / 4f);
                var row = OnScreen(MapPositionOf(minute < left ? walk.From : walk.To)) + new Vector2(0f, 100f);
                var feet = Vector2.Lerp(row, on + new Vector2(0f, -12f), onRoad);
                DrawBandCharacter(m, feet, _session.Running ? Mathf.Abs(Mathf.Sin(Time.unscaledTime * 16f + i)) * 6f : 0f);
            }
        }

        /// <summary>What someone's up to in a word, or null if they're just with the hero (or are the hero, doing nothing).</summary>
        string DoingText(BandMember m) => (m != null ? m.OnTheRoad : Career.HeroWalk.On) ? "walking"
            : m == null ? (_session.HeroHasOrder ? _session.Running ? "resting" : "has orders" : null)
            : m.Doing == BandTask.Rest ? "resting" : m.Doing == BandTask.Eat ? "eating" : m.Doing == BandTask.Practise ? "practising" : m.Doing == BandTask.Wait ? "waiting"
            : m.Order.Given ? "has orders"
            : m.Away ? (m.AwayAt == Career.Home ? "at home" : "elsewhere") : null;

        // ---- The ways they've been told to go ----

        /// <summary>A dotted line in each one's own colour, from where they are to where they'll end up, while the clock's stopped.</summary>
        void DrawOrderedRoutes(Rect town)
        {
            if (!_session.OrdersOn || _session.Running || Passing) return;
            DrawOrderedRoute(town, null, Career.HeroWalk, _session.HeroDestination, _session.HeroByTrain, TitleColor);
            foreach (var m in Career.Band) DrawOrderedRoute(town, m, m.Walk, m.Order.Given ? m.Order.Place : m.Location, m.Order.ByTrain, AttributeDef.For(m.Instrument).Color);
        }

        void DrawOrderedRoute(Rect town, BandMember who, Walk walk, int to, bool train, Color color)
        {
            if (walk.On)
            {
                Follow(walk, who, out float minute, out _, out _);
                DotsAlong(town, JourneyOf(walk, who), minute, color);
            }
            // Nobody sets off again till they've got to where they're going.
            int from = walk.On ? walk.To : who == null ? Career.Location : who.Location;
            if (from == to || walk.On && who != null && !who.Order.Given) return;
            if (who != null && !who.Away && Career.HeroWalk.On) from = Career.HeroWalk.To;
            if (from != to) DotsAlong(town, JourneyOf(new Walk { From = from, To = to, ByTrain = train, LeftAt = GameClock.Minutes }, who, true), 0f, color);
        }

        void DotsAlong(Rect town, Journey journey, float fromMinute, Color color)
        {
            const float apart = 26f;
            Vector2 OnScreen(Vector2 p) => new Vector2(town.x + p.x * town.width, town.y + RY(p.y) * town.height);
            float next = apart;
            var dark = Color.Lerp(color, Palette.Ink, 0.25f);
            for (int i = 1; i < journey.Points.Count; i++)
            {
                if (journey.Minutes[i] <= fromMinute) continue;
                Vector2 a = OnScreen(journey.Points[i - 1]), b = OnScreen(journey.Points[i]);
                if (journey.Minutes[i - 1] < fromMinute)
                    a = Vector2.Lerp(a, b, (fromMinute - journey.Minutes[i - 1]) / (journey.Minutes[i] - journey.Minutes[i - 1]));
                float length = (b - a).magnitude;
                for (; next <= length; next += apart)
                {
                    var p = Vector2.Lerp(a, b, next / length);
                    Dot(new Rect(p.x - 7f, p.y - 7f, 14f, 14f), Palette.Cream);
                    Dot(new Rect(p.x - 5f, p.y - 5f, 10f, 10f), dark);
                }
                next -= length;
            }
        }

        // ---- The card ----

        Rect OrdersRect()
        {
            if (!_session.OrdersOn || OneJourney || Passing || _choice != null || _showCalendar || _mapInert || _session.ShowLastSetSummary) return Rect.zero;
            float left = MapLeft, right = _w - Mathf.Max(OpenListW, _bandPanel.width) - 40f, w = Mathf.Min(OrdersW, right - left);
            return new Rect(Mathf.Clamp((_w - w) / 2f, left, Mathf.Max(left, right - w)), _h - 20f - OrdersH, w, OrdersH);
        }

        /// <summary>"Chloe: go to the Town Hall, then rest", or what they'll do if nobody says.</summary>
        string OrdersText(BandMember m)
        {
            if (m == null)
            {
                bool goes = _session.HeroDestination != Career.Location || Career.HeroWalk.On;
                string rest = _session.HeroRests ? goes ? ", then rest for an hour" : "Rest here for an hour" : "";
                return goes ? $"Go to {Career.PlaceName(_session.HeroDestination)}{rest}" : rest != "" ? rest : "Click a place to go to";
            }
            if (!m.Order.Given) return m.Walk.On ? $"On the way to {Career.PlaceName(m.Walk.To)}" : $"No orders: {RoutineText(m.Routine).ToLowerInvariant()}";
            string task = m.Order.Task == BandTask.Rest ? "rest till they're fresh" : m.Order.Task == BandTask.Eat ? "eat" : m.Order.Task == BandTask.Wait ? "wait there"
                : m.Order.Task == BandTask.Practise ? $"practise {AttributeDef.For(m.Order.Attribute).Name.ToLowerInvariant()}{(m.Order.Points > 1 ? $" x{m.Order.Points}" : "")}" : null;
            if (m.Order.Place == m.Location && !m.OnTheRoad) return task == null ? "Stay here" : Capital(task == "wait there" ? "wait here" : task);
            return $"Go to {Career.PlaceName(m.Order.Place)}{(task != null ? $", then {task}" : "")}";
        }

        static string RoutineText(BandRoutine routine) => routine == BandRoutine.PractiseThenRest ? "Practise, then rest"
            : routine == BandRoutine.RestAndEat ? "Rest and eat" : $"Stay with {Career.BuskerName}";

        static void NextRoutine(BandMember m) => m.Routine = (BandRoutine)(((int)m.Routine + 1) % 3);

        void DrawOrders()
        {
            if (_ordersRect.width <= 0f) return;
            var r = _ordersRect;
            var m = _session.Controlled;
            Pill(new Rect(r.x + 3f, r.y + 5f, r.width, r.height), new Color(0.24f, 0.26f, 0.34f, 0.2f));
            Pill(r, Palette.Cream);
            float x = r.x + 14f, inner = r.width - 28f;
            const float playW = 132f;

            // What's been happening, or who it's for and what they've been told.
            var face = new Rect(x, r.y + 12f, 44f, 44f);
            if (m == null) DrawFace(face, (Palette.BuskerShirt, Palette.Skin[0], Palette.Hair[0]), false);
            else DrawBandFace(face, m);
            float textW = inner - 54f - playW - 10f;
            string text, news = OrderNewsText();
            if (_session.Running) text = $"<b>{GameClock.TimeText}</b>\n<size=16>It stops when someone's done or needs you</size>";
            else text = $"<b>{ControlledName}</b>   <size=17>{OrdersText(m)}</size>\n<size=16>{news ?? "The clock's stopped. Give everyone their orders, then press Play."}</size>";
            GUI.Label(new Rect(x + 54f, r.y + 6f, textW, 56f), text, _small);
            DrawPlayButton(new Rect(r.xMax - 14f - playW, r.y + 12f, playW, 44f));

            // The orders.
            float y = r.y + 70f, h = 44f;
            const float gap = 8f;
            bool Order(ref float at, float share, string label, Color color, bool enabled = true)
            {
                var button = new Rect(at, y, share * (inner - gap * (m == null ? 1 : 5)), h);
                at = button.xMax + gap;
                return Button(button, $"<size={(inner < 660f ? 15 : 17)}>{label}</size>", enabled && !_session.Running ? color : Disabled, enabled && !_session.Running);
            }
            if (m == null)
            {
                if (Order(ref x, 0.7f, "Rest for an hour", ButtonTeal)) _session.OrderDo(null, BandTask.Rest);
                if (Order(ref x, 0.3f, "Clear", Card, _session.HeroHasOrder)) _session.CancelOrder(null);
                return;
            }
            if (Order(ref x, 0.11f, "Rest", ButtonTeal)) _session.OrderDo(m, BandTask.Rest);
            if (Order(ref x, 0.1f, "Eat", Palette.Butter)) _session.OrderDo(m, BandTask.Eat);
            var next = m.NextToPractise;
            if (Order(ref x, 0.21f, m.Points > 0 ? $"Practise ({m.Points})" : "Practise", Palette.Lavender, m.Points > 0 && next != null)) _session.OrderDo(m, BandTask.Practise, next.Value);
            if (Order(ref x, 0.11f, "Wait", Palette.Peach)) _session.OrderDo(m, BandTask.Wait);
            if (Order(ref x, 0.35f, $"Habit: {RoutineText(m.Routine).ToLowerInvariant().Replace(Career.BuskerName.ToLowerInvariant(), Career.BuskerName)}", Card)) NextRoutine(m);
            if (Order(ref x, 0.12f, "Clear", Card, m.Order.Given)) _session.CancelOrder(m);
        }

        /// <summary>Why the clock stopped, if it wasn't the player who stopped it.</summary>
        static string OrderNewsText()
        {
            if (Career.OrderNews.Count == 0) return null;
            var (who, what) = Career.OrderNews[0];
            int more = Career.OrderNews.Count - 1;
            return $"<color=#B03A2E><b>{(who != null ? who.FirstName : Career.BuskerName)} {what}.</b></color>{(more > 0 ? $" And {more} more." : "")}";
        }

        /// <summary>Play, or Pause while it's running. (Drawn by hand: ordinary buttons are switched off while everyone's on the move.)</summary>
        void DrawPlayButton(Rect r)
        {
            bool running = _session.Running;
            var fill = Palette.ReadableFill(running ? Palette.Butter : Palette.Leaf, Palette.UiText);
            if (r.Contains(Event.current.mousePosition)) fill = Color.Lerp(fill, Color.white, 0.18f);
            Pill(new Rect(r.x, r.y + 4f, r.width, r.height), new Color(0.24f, 0.26f, 0.34f, 0.18f));
            Pill(r, fill);
            GUI.Label(r, running ? "Pause" : "Play", _buttonText);
            if (!GUI.Button(r, GUIContent.none, GUIStyle.none)) return;
            if (running) _session.Pause();
            else _session.Play();
        }
    }
}
