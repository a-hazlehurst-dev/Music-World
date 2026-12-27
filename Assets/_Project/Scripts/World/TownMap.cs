using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// The town's roads as a graph. Every road is a straight line on the map; junctions are where they
    /// cross, and each place (venues, Home, Town Hall, Job Centre, workplaces) joins the lane at its door or its nearest road by a short path.
    /// Travel follows the shortest route along roads and paths, and the further it is, the longer it takes.
    /// Positions are fractions of the town centre map (0..1 across, 0..1 down); the outskirts go beyond.
    /// </summary>
    public static class TownMap
    {
        /// <summary>The map is wider than it is tall: a step down counts this much of a step across.</summary>
        public const float Aspect = 780f / 1420f;
        /// <summary>Walking time for one map-width of distance (the town centre is about one map wide).</summary>
        public const float MinutesPerMapWidth = 45f;
        public const int MinTravelMinutes = 5;

        public static readonly Vector2 HomePosition = new Vector2(0.36f, 1.065f); // its plot clear of the south ring's pavement

        /// <summary>How far below a place a road can be for its path to go down to it (see Build).</summary>
        const float DoorRoadReach = 0.12f;

        /// <summary>Road centrelines (start, end). They match the roads drawn on the map.</summary>
        public static readonly (Vector2 a, Vector2 b)[] Roads =
        {
            // Town centre.
            (new Vector2(-0.4f, 0.425f), new Vector2(1.4f, 0.425f)),   // the high street, east-west
            (new Vector2(0.42f, -0.35f), new Vector2(0.42f, 0.76f)),    // market street, north-south
            (new Vector2(0.78f, -0.35f), new Vector2(0.78f, 0.76f)),    // station road, north-south
            (new Vector2(0.42f, 0.76f), new Vector2(1.0f, 0.76f)),     // river road
            (new Vector2(0.575f, 0.76f), new Vector2(0.575f, 1.18f)),  // the old bridge, on to Southbank
            // Outskirts: ring roads.
            (new Vector2(-0.4f, -0.18f), new Vector2(1.4f, -0.18f)),   // north ring, through the suburbs
            (new Vector2(-0.24f, -0.35f), new Vector2(-0.24f, 1.21f)), // west ring
            (new Vector2(1.24f, -0.35f), new Vector2(1.24f, 1.21f)),   // east ring
            (new Vector2(-0.4f, 1.18f), new Vector2(1.4f, 1.18f)),     // south ring
            (new Vector2(-0.075f, 0.84f), new Vector2(-0.075f, 1.18f)),// west bridge
            (new Vector2(-0.24f, 0.84f), new Vector2(-0.075f, 0.84f)), // walkway from the west ring to the footbridge
            // The riverside promenades (walkable; the south one runs just below the harbour drawbridge's end).
            (new Vector2(-0.4f, 0.869f), new Vector2(1.0f, 0.869f)),   // north bank
            (new Vector2(-0.4f, 0.997f), new Vector2(1.4f, 0.997f)),   // south bank
        };

        /// <summary>The bandstand has a second way in, on its north side: a path out through the park's north gate and between
        /// the buildings there, up to the high street. (Its other path goes down to the promenade: see PathJoin.)</summary>
        public static readonly Vector2 ParkGate = new Vector2(0.2113f, 0.55f), ParkGateRoad = new Vector2(0.2113f, 0.425f);
        const int ParkGateRoadIndex = 0; // the high street

        /// <summary>Every place you can travel to, by Career location id.</summary>
        public static IEnumerable<int> Places()
        {
            yield return Career.Home;
            yield return Career.AtTownHall;
            yield return Career.AtJobCentre;
            yield return Career.AtMusicStore;
            foreach (var job in JobCentre.All) yield return job.Location;
            for (int i = 0; i < Venue.All.Length; i++) yield return i;
        }

        public static Vector2 PositionOf(int location) =>
            location == Career.Home ? HomePosition
            : location == Career.AtTownHall ? TownHall.MapPosition
            : location == Career.AtJobCentre ? JobCentre.MapPosition
            : location == Career.AtMusicStore ? MusicStore.MapPosition
            : Career.IsWorkplace(location) ? JobCentre.All[Career.WorkplaceJob(location)].MapPosition
            : Venue.All[Mathf.Clamp(location, 0, Venue.All.Length - 1)].MapPosition;

        /// <summary>Distance as walked: across counts in full, down is scaled by the map's aspect.</summary>
        public static float Distance(Vector2 a, Vector2 b)
        {
            float dx = a.x - b.x, dy = (a.y - b.y) * Aspect;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // ---- The graph ----

        static List<Vector2> _nodes;
        static List<List<(int to, float length, bool bridge)>> _edges;
        static Dictionary<int, int> _placeNode;   // location id -> its node (on the place itself)
        static Dictionary<int, Vector2> _placeJoin; // location id -> where its path meets the road

        static Dictionary<int, Vector2> _placeCorner; // building places whose path turns a corner: where it turns

        /// <summary>Where a place's path joins the road, or the lane at its door (for drawing the paths).</summary>
        public static Vector2 PathJoin(int location)
        {
            Build();
            return _placeJoin[location];
        }

        /// <summary>
        /// Places that are a building of their own on the map: everywhere but the outdoor spots (Market Square, the
        /// underpasses, the bandstand, the riverside, the docks, the footbridge and Neon Row, an alley between buildings).
        /// </summary>
        public static bool IsBuilding(int place) =>
            place < 0 || place >= Venue.All.Length || Venue.All[place].Indoors;

        /// <summary>A building's front door, below its pin (the map draws the door 62 px below the pin on an 802 px
        /// high town; see the HUD's PlaceBuildingPlot).</summary>
        public const float DoorDrop = 62f / 802f;
        /// <summary>How far right of the pin a path turns to go round a building to a road behind it.</summary>
        const float CornerOut = 70f / 1420f;

        /// <summary>Where a place's path starts: a building's front door, otherwise the place itself.</summary>
        public static Vector2 PathStart(int location) =>
            IsBuilding(location) ? PositionOf(location) + new Vector2(0f, DoorDrop) : PositionOf(location);

        /// <summary>For a building whose road is behind it: where its path turns, along the front from the door
        /// and then round the side up to the road.</summary>
        public static bool PathCorner(int location, out Vector2 corner)
        {
            Build();
            return _placeCorner.TryGetValue(location, out corner);
        }

        static void Build()
        {
            if (_nodes != null) return;
            _nodes = new List<Vector2>();
            _edges = new List<List<(int, float, bool)>>();
            _placeNode = new Dictionary<int, int>();
            _placeJoin = new Dictionary<int, Vector2>();
            _placeCorner = new Dictionary<int, Vector2>();

            // The roads, then the lanes between the buildings. Points on each: its ends, where it crosses others, and where
            // places join it.
            var lines = new List<(Vector2 a, Vector2 b)>(Roads);
            lines.AddRange(TownLanes.Paths);
            var onRoad = new List<List<Vector2>>();
            foreach (var line in lines) onRoad.Add(new List<Vector2> { line.a, line.b });
            for (int i = 0; i < lines.Count; i++)
                for (int j = i + 1; j < lines.Count; j++)
                    if (Cross(lines[i], lines[j], out var p)) { onRoad[i].Add(p); onRoad[j].Add(p); }

            foreach (int place in Places())
            {
                // A door on a lane: that's the way in and out.
                if (TownLanes.DoorLane(place, out var lane))
                {
                    _placeJoin[place] = lane;
                    continue;
                }
                var at = PositionOf(place);
                int best = 0; float bestD = float.MaxValue; Vector2 bestP = at;
                for (int i = 0; i < Roads.Length; i++)
                {
                    var p = Closest(Roads[i], at);
                    float d = Distance(p, at);
                    if (d < bestD) { bestD = d; best = i; bestP = p; }
                }
                // Buildings have their front door at the bottom: if the nearest road is behind a place (above it)
                // but there's one close below, its path goes down to that one instead, to the door.
                if (bestP.y < at.y - 0.001f)
                    for (int i = 0; i < Roads.Length; i++)
                    {
                        var p = Closest(Roads[i], at);
                        if (p.y > at.y + 0.001f && p.y - at.y <= DoorRoadReach && Mathf.Abs(p.x - at.x) < 0.001f)
                        { best = i; bestP = p; break; }
                    }
                // A building's path leaves from its front door: straight down to a road below; along the front
                // to a road at the side; or along the front and round the side up to a road behind.
                if (IsBuilding(place))
                {
                    var door = at + new Vector2(0f, DoorDrop);
                    bool below = bestP.y > at.y + 0.001f && Mathf.Abs(bestP.x - at.x) < 0.001f;
                    bool roadUpDown = Mathf.Abs(Roads[best].a.x - Roads[best].b.x) < 0.001f;
                    if (!below && roadUpDown) bestP = Closest(Roads[best], door);
                    else if (!below)
                    {
                        var corner = new Vector2(at.x + CornerOut, door.y);
                        _placeCorner[place] = corner;
                        bestP = Closest(Roads[best], corner);
                    }
                }
                onRoad[best].Add(bestP);
                _placeJoin[place] = bestP;
            }

            onRoad[ParkGateRoadIndex].Add(ParkGateRoad);

            // Where the places' own paths cross a lane, you can turn off along it.
            var turnings = new List<(Vector2 a, Vector2 b, List<Vector2> at)>();
            void Path(Vector2 a, Vector2 b)
            {
                var at = new List<Vector2>();
                for (int i = Roads.Length; i < lines.Count; i++)
                    if (Cross((a, b), lines[i], out var p)) { onRoad[i].Add(p); at.Add(p); }
                turnings.Add((a, b, at));
            }
            foreach (int place in Places())
            {
                Vector2 from = PathStart(place), to = _placeJoin[place];
                if (_placeCorner.TryGetValue(place, out var corner)) { Path(from, corner); from = corner; }
                if (Distance(from, to) >= 0.001f && !IsBandstand(place)) Path(from, to); // (the bandstand's paths curve)
            }
            Path(ParkGate, ParkGateRoad);

            // Join neighbouring points along each road and lane.
            for (int i = 0; i < lines.Count; i++)
            {
                var a = lines[i].a;
                var pts = onRoad[i];
                pts.Sort((p, q) => Distance(a, p).CompareTo(Distance(a, q)));
                int prev = -1;
                foreach (var p in pts)
                {
                    int n = NodeAt(p);
                    if (prev >= 0 && prev != n) Link(prev, n);
                    prev = n;
                }
            }

            foreach (var (a, b, at) in turnings)
            {
                at.Sort((p, q) => Distance(a, p).CompareTo(Distance(a, q)));
                int prev = NodeAt(a);
                at.Add(b);
                foreach (var p in at)
                {
                    int n = NodeAt(p);
                    if (n != prev) Link(prev, n);
                    prev = n;
                }
            }

            // Each place: a node on the place itself, and for a building, the way out of its front door.
            foreach (int place in Places())
            {
                var at = PositionOf(place);
                int placeNode = NodeAt(at);
                if (IsBuilding(place)) Link(placeNode, NodeAt(PathStart(place)));
                if (IsBandstand(place))
                {
                    Link(placeNode, NodeAt(_placeJoin[place]));
                    Link(placeNode, NodeAt(ParkGate));
                }
                _placeNode[place] = placeNode;
            }
        }

        static bool IsBandstand(int place) =>
            place >= 0 && place < Venue.All.Length && Venue.All[place].Theme == VenueTheme.ParkBandstand;

        static int NodeAt(Vector2 p)
        {
            for (int i = 0; i < _nodes.Count; i++)
                if (Distance(_nodes[i], p) < 0.001f) return i;
            return NewNode(p);
        }

        static int NewNode(Vector2 p)
        {
            _nodes.Add(p);
            _edges.Add(new List<(int, float, bool)>());
            return _nodes.Count - 1;
        }

        static void Link(int a, int b)
        {
            float d = Distance(_nodes[a], _nodes[b]);
            bool bridge = OnDrawbridge(_nodes[a], _nodes[b]);
            _edges[a].Add((b, d, bridge));
            _edges[b].Add((a, d, bridge));
        }

        static Vector2 Closest((Vector2 a, Vector2 b) road, Vector2 p)
        {
            var ab = road.b - road.a;
            float len2 = ab.x * ab.x + ab.y * ab.y;
            float t = len2 > 0f ? Mathf.Clamp01(((p.x - road.a.x) * ab.x + (p.y - road.a.y) * ab.y) / len2) : 0f;
            return new Vector2(road.a.x + ab.x * t, road.a.y + ab.y * t);
        }

        /// <summary>Where two straight roads cross, if they do (roads here are horizontal or vertical).</summary>
        static bool Cross((Vector2 a, Vector2 b) r, (Vector2 a, Vector2 b) s, out Vector2 p)
        {
            p = default;
            bool rH = Mathf.Abs(r.a.y - r.b.y) < 0.0001f, sH = Mathf.Abs(s.a.y - s.b.y) < 0.0001f;
            if (rH == sH) return false; // parallel
            var h = rH ? r : s;
            var v = rH ? s : r;
            float x = v.a.x, y = h.a.y;
            const float e = 0.0001f;
            bool onH = x >= Mathf.Min(h.a.x, h.b.x) - e && x <= Mathf.Max(h.a.x, h.b.x) + e;
            bool onV = y >= Mathf.Min(v.a.y, v.b.y) - e && y <= Mathf.Max(v.a.y, v.b.y) + e;
            if (!onH || !onV) return false;
            p = new Vector2(x, y);
            return true;
        }

        /// <summary>
        /// The shortest way from one place to another along the roads, as map points (start to end). If that way
        /// crosses the harbour drawbridge and the bridge will be up when you get to it, it goes round by another
        /// bridge instead (so nobody is ever caught on it when it opens). `later` is how many minutes from now you
        /// set off (the walk from the station after a train ride, say).
        /// </summary>
        public static List<Vector2> Route(int from, int to, int later = 0)
        {
            var route = CachedRoute(from, to, false);
            if (DrawbridgeUpWhenCrossing(route, GameClock.Minutes + later))
                route = CachedRoute(from, to, true) ?? route;
            return new List<Vector2>(route);
        }

        static readonly Dictionary<(int, int, bool), List<Vector2>> _routeCache = new Dictionary<(int, int, bool), List<Vector2>>();

        static List<Vector2> CachedRoute(int from, int to, bool avoidBridge)
        {
            if (_routeCache.TryGetValue((from, to, avoidBridge), out var cached)) return cached;
            var route = ShortestRoute(from, to, avoidBridge);
            _routeCache[(from, to, avoidBridge)] = route;
            return route;
        }

        /// <summary>Dijkstra along the roads; null if there's no way (only possible when avoiding the bridge).</summary>
        static List<Vector2> ShortestRoute(int from, int to, bool avoidBridge)
        {
            Build();
            int start = _placeNode[from], goal = _placeNode[to];
            int n = _nodes.Count;
            var dist = new float[n];
            var prev = new int[n];
            var done = new bool[n];
            for (int i = 0; i < n; i++) { dist[i] = float.MaxValue; prev[i] = -1; }
            dist[start] = 0f;
            for (int k = 0; k < n; k++)
            {
                int u = -1;
                for (int i = 0; i < n; i++)
                    if (!done[i] && (u < 0 || dist[i] < dist[u])) u = i;
                if (u < 0 || dist[u] == float.MaxValue || u == goal) break;
                done[u] = true;
                foreach (var (v, len, bridge) in _edges[u])
                    if (!(avoidBridge && bridge) && dist[u] + len < dist[v]) { dist[v] = dist[u] + len; prev[v] = u; }
            }
            var path = new List<Vector2>();
            if (start != goal && prev[goal] < 0)
            {
                if (avoidBridge) return null;
                path.Add(_nodes[start]); path.Add(_nodes[goal]); return path; // no road (shouldn't happen)
            }
            for (int at = goal; at >= 0; at = prev[at]) path.Add(_nodes[at]);
            path.Reverse();
            return path;
        }

        public static float RouteLength(List<Vector2> route)
        {
            float total = 0f;
            for (int i = 1; i < route.Count; i++) total += Distance(route[i - 1], route[i]);
            return total;
        }

        /// <summary>Minutes to walk between two places along the roads (rounded to 5, at least 5): the long way
        /// round when the drawbridge is up.</summary>
        public static int TravelMinutes(int from, int to, int later = 0) => from == to ? 0 : MinutesFor(Route(from, to, later));

        static int MinutesFor(List<Vector2> route) =>
            Mathf.Max(MinTravelMinutes, Mathf.RoundToInt(RouteLength(route) * MinutesPerMapWidth / 5f) * 5);

        // ---- The harbour drawbridge (on the east ring road) ----

        public const float DrawbridgeX = 1.24f, DrawbridgeTop = 0.485f, DrawbridgeBottom = 0.995f;
        /// <summary>When it opens each day (minute of the day), and for how long, to let the boats through.</summary>
        public static readonly int[] DrawbridgeOpens = { 9 * 60, 12 * 60, 15 * 60, 18 * 60, 21 * 60 };
        public const int DrawbridgeUpMinutes = 20;

        /// <summary>If the bridge is up at this minute of the day, the minute it comes down; otherwise -1.</summary>
        public static int DrawbridgeDownAt(int minuteOfDay)
        {
            foreach (int open in DrawbridgeOpens)
                if (minuteOfDay >= open && minuteOfDay < open + DrawbridgeUpMinutes) return open + DrawbridgeUpMinutes;
            return -1;
        }

        /// <summary>The next minute of the day (may be past midnight, so over 1440) that the bridge opens.</summary>
        public static int NextDrawbridgeOpening(int minuteOfDay)
        {
            foreach (int open in DrawbridgeOpens)
                if (open > minuteOfDay) return open;
            return DrawbridgeOpens[0] + 24 * 60;
        }

        /// <summary>Minutes to spare either side of the bridge being up: nobody steps onto it just as it opens.</summary>
        const float DrawbridgeMargin = 2f;

        /// <summary>Whether a walk setting off at `start` (absolute game minutes) would be on the bridge while it's up.</summary>
        static bool DrawbridgeUpWhenCrossing(List<Vector2> route, int start)
        {
            float length = RouteLength(route), walked = 0f, first = -1f, last = -1f;
            if (length <= 0f) return false;
            for (int i = 1; i < route.Count; i++)
            {
                Vector2 a = route[i - 1], b = route[i];
                float leg = Distance(a, b);
                if (OnDrawbridge(a, b))
                {
                    // Where on this stretch the bridge itself starts and ends.
                    float on = Mathf.InverseLerp(a.y, b.y, a.y < b.y ? DrawbridgeTop : DrawbridgeBottom);
                    float off = Mathf.InverseLerp(a.y, b.y, a.y < b.y ? DrawbridgeBottom : DrawbridgeTop);
                    if (first < 0f) first = walked + leg * on;
                    last = walked + leg * off;
                }
                walked += leg;
            }
            if (first < 0f) return false;
            float minutes = MinutesFor(route) / length;
            float from = start % (24 * 60) + first * minutes - DrawbridgeMargin, to = start % (24 * 60) + last * minutes + DrawbridgeMargin;
            for (int day = 0; day <= 1; day++)
                foreach (int open in DrawbridgeOpens)
                    if (day * 24 * 60 + open < to && day * 24 * 60 + open + DrawbridgeUpMinutes > from) return true;
            return false;
        }

        static bool OnDrawbridge(Vector2 a, Vector2 b) =>
            Mathf.Abs(a.x - DrawbridgeX) < 0.001f && Mathf.Abs(b.x - DrawbridgeX) < 0.001f
            && Mathf.Min(a.y, b.y) < DrawbridgeBottom && Mathf.Max(a.y, b.y) > DrawbridgeTop;

        /// <summary>A point part-way along a route, by distance walked.</summary>
        public static Vector2 PointAlong(List<Vector2> route, float distance)
        {
            for (int i = 1; i < route.Count; i++)
            {
                float seg = Distance(route[i - 1], route[i]);
                if (distance <= seg && seg > 0f) return Vector2.Lerp(route[i - 1], route[i], distance / seg);
                distance -= seg;
            }
            return route[route.Count - 1];
        }
    }
}
