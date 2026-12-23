using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// The town's roads as a graph. Every road is a straight line on the map; junctions are where they
    /// cross, and each place (venues, Home, Town Hall, Job Centre, workplaces) joins its nearest road by a short path.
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

        public static readonly Vector2 HomePosition = new Vector2(0.36f, 1.12f);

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
            (new Vector2(-0.24f, 0.84f), new Vector2(-0.075f, 0.84f)), // lane from the west ring to the west bridge
        };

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
        static List<List<(int to, float length)>> _edges;
        static Dictionary<int, int> _placeNode;   // location id -> its node (on the place itself)
        static Dictionary<int, Vector2> _placeJoin; // location id -> where its path meets the road

        /// <summary>Where a place's path joins the road (for drawing the paths).</summary>
        public static Vector2 PathJoin(int location)
        {
            Build();
            return _placeJoin[location];
        }

        static void Build()
        {
            if (_nodes != null) return;
            _nodes = new List<Vector2>();
            _edges = new List<List<(int, float)>>();
            _placeNode = new Dictionary<int, int>();
            _placeJoin = new Dictionary<int, Vector2>();

            // Points on each road: its ends, where it crosses other roads, and where places join it.
            var onRoad = new List<List<Vector2>>();
            for (int i = 0; i < Roads.Length; i++) onRoad.Add(new List<Vector2> { Roads[i].a, Roads[i].b });
            for (int i = 0; i < Roads.Length; i++)
                for (int j = i + 1; j < Roads.Length; j++)
                    if (Cross(Roads[i], Roads[j], out var p)) { onRoad[i].Add(p); onRoad[j].Add(p); }

            var joinRoad = new Dictionary<int, int>();
            foreach (int place in Places())
            {
                var at = PositionOf(place);
                int best = 0; float bestD = float.MaxValue; Vector2 bestP = at;
                for (int i = 0; i < Roads.Length; i++)
                {
                    var p = Closest(Roads[i], at);
                    float d = Distance(p, at);
                    if (d < bestD) { bestD = d; best = i; bestP = p; }
                }
                onRoad[best].Add(bestP);
                joinRoad[place] = best;
                _placeJoin[place] = bestP;
            }

            // Join neighbouring points along each road.
            for (int i = 0; i < Roads.Length; i++)
            {
                var a = Roads[i].a;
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

            // Each place: a node on the place itself, joined to the road by its path.
            foreach (int place in Places())
            {
                int roadNode = NodeAt(_placeJoin[place]);
                var at = PositionOf(place);
                int placeNode = Distance(at, _placeJoin[place]) < 0.001f ? roadNode : NewNode(at);
                if (placeNode != roadNode) Link(placeNode, roadNode);
                _placeNode[place] = placeNode;
            }
        }

        static int NodeAt(Vector2 p)
        {
            for (int i = 0; i < _nodes.Count; i++)
                if (Distance(_nodes[i], p) < 0.001f) return i;
            return NewNode(p);
        }

        static int NewNode(Vector2 p)
        {
            _nodes.Add(p);
            _edges.Add(new List<(int, float)>());
            return _nodes.Count - 1;
        }

        static void Link(int a, int b)
        {
            float d = Distance(_nodes[a], _nodes[b]);
            _edges[a].Add((b, d));
            _edges[b].Add((a, d));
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

        /// <summary>The shortest way from one place to another along the roads, as map points (start to end).</summary>
        public static List<Vector2> Route(int from, int to)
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
                foreach (var (v, len) in _edges[u])
                    if (dist[u] + len < dist[v]) { dist[v] = dist[u] + len; prev[v] = u; }
            }
            var path = new List<Vector2>();
            if (start != goal && prev[goal] < 0) { path.Add(_nodes[start]); path.Add(_nodes[goal]); return path; } // no road (shouldn't happen)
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

        /// <summary>Minutes to walk between two places along the roads (rounded to 5, at least 5).</summary>
        public static int TravelMinutes(int from, int to)
        {
            if (from == to) return 0;
            if (_minutesCache.TryGetValue((from, to), out int cached)) return cached;
            float minutes = RouteLength(Route(from, to)) * MinutesPerMapWidth;
            int result = Mathf.Max(MinTravelMinutes, Mathf.RoundToInt(minutes / 5f) * 5);
            _minutesCache[(from, to)] = result;
            return result;
        }

        static readonly Dictionary<(int, int), int> _minutesCache = new Dictionary<(int, int), int>();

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
