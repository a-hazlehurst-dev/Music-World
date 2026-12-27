using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// The paved lanes between the town's buildings, as paths to walk along. The map lays its blocks of buildings out with
    /// the same sums (Split and Rows), so the lanes people walk are the lanes that are drawn.
    /// Worked out in the town's own pixels (TownW x TownH, before scrolling); what comes out is in town fractions.
    /// </summary>
    public static class TownLanes
    {
        public const float TownW = 1420f, TownH = 802f;
        /// <summary>How wide the lanes through a block are (pixels): room to walk, not a squeeze between walls.</summary>
        public const float LaneWidth = 20f;

        // ---- The river is drawn wider than the fractions say ----

        /// <summary>How much taller the river is drawn than its place in the town's fractions.</summary>
        public const float RiverExtra = 0.06f;
        const float RiverStretchTop = 0.9f, RiverStretchBottom = 0.96f; // open water between the two embankments
        /// <summary>A height on the map as drawn: the same as the fraction north of the river, stretched over the open
        /// water, and moved down by RiverExtra south of it.</summary>
        public static float DrawnY(float y) =>
            y <= RiverStretchTop ? y
            : y >= RiverStretchBottom ? y + RiverExtra
            : y + RiverExtra * (y - RiverStretchTop) / (RiverStretchBottom - RiverStretchTop);
        /// <summary>The other way round (for anywhere but the open water).</summary>
        static float FromDrawnY(float y) => y >= RiverStretchBottom + RiverExtra ? y - RiverExtra : y;

        static Vector2 Pixel(Vector2 f) => new Vector2(f.x * TownW, DrawnY(f.y) * TownH);
        static Vector2 Fraction(Vector2 p) => new Vector2(p.x / TownW, FromDrawnY(p.y / TownH));
        static Rect Pixels(float x0, float y0, float x1, float y1) =>
            Rect.MinMaxRect(x0 * TownW, DrawnY(y0) * TownH, x1 * TownW, DrawnY(y1) * TownH);

        // ---- The blocks of buildings ----

        public struct Block
        {
            public int Seed;
            public float X0, Y0, X1, Y1;
            /// <summary>Houses with gardens.</summary>
            public bool Homes;
            /// <summary>How far down the town (pixels) the middles of its lanes across are, where they have to pass the doors of the places
            /// in it: one along the front of each place without a road below it, and none through any of them. Null: wherever its rows fall.</summary>
            public float[] Lanes;
            /// <summary>How far across the town (pixels) the lane down its middle is; 0 for anywhere near its middle.</summary>
            public float Middle;
            public Block(int seed, float x0, float y0, float x1, float y1, bool homes = false, float[] lanes = null, float middle = 0f)
            {
                Seed = seed; X0 = x0; Y0 = y0; X1 = x1; Y1 = y1; Homes = homes; Lanes = lanes; Middle = middle;
            }
        }

        public static readonly Block[] Blocks =
        {
            // Suburbs, above the north ring.
            new Block(1, -0.4f, -0.35f, -0.275f, -0.215f, true),
            new Block(2, -0.205f, -0.35f, 0.385f, -0.215f, true),
            new Block(3, 0.455f, -0.35f, 0.745f, -0.215f, true),
            new Block(4, 0.815f, -0.35f, 1.205f, -0.215f, true),
            new Block(5, 1.275f, -0.35f, 1.4f, -0.215f, true),
            // Between the north ring and the high street.
            new Block(10, -0.4f, -0.145f, -0.275f, 0.385f, lanes: new[] { -4f, 114f }),   // Old Quarter, either side of the west ring: past the music store, the supermarket and the church gate
            new Block(11, -0.205f, -0.145f, -0.012f, 0.385f, lanes: new[] { 28f, 142f, 231f }),
            new Block(12, 0.012f, -0.145f, 0.385f, 0.385f, lanes: new[] { 14f, 128f, 241f }, middle: 401f),   // town centre: both ways through the market square
            new Block(13, 0.455f, -0.145f, 0.745f, 0.385f, lanes: new[] { 18f, 162f }, middle: 816f),
            new Block(14, 0.815f, -0.145f, 0.995f, 0.385f, lanes: new[] { 60f, 178f }),
            new Block(16, 1.015f, -0.145f, 1.205f, 0.385f, lanes: new[] { 18f, 149f }),   // University
            new Block(15, 1.275f, -0.145f, 1.4f, 0.385f, lanes: new[] { 12f, 130f }),
            // Between the high street and the river.
            new Block(20, -0.205f, 0.465f, 0.02f, 0.805f, lanes: new[] { 523f }), // beside the park, its lane between Neon Row's buildings
            new Block(21, 0.02f, 0.465f, 0.385f, 0.535f),     // above the park
            new Block(22, 0.455f, 0.465f, 0.745f, 0.725f),
            new Block(23, 0.815f, 0.465f, 0.985f, 0.725f),
            // Southbank, between the river and the south ring, and below it.
            new Block(30, -0.4f, 1.01f, -0.275f, 1.145f),
            new Block(31, -0.205f, 1.01f, -0.115f, 1.145f),
            new Block(32, -0.035f, 1.01f, 0.535f, 1.145f),
            new Block(33, 0.615f, 1.01f, 1.205f, 1.145f),
            new Block(34, 1.275f, 1.01f, 1.4f, 1.145f),
            new Block(35, -0.4f, 1.215f, -0.275f, 1.35f, true),
            new Block(36, -0.205f, 1.215f, 1.205f, 1.35f, true),
            new Block(37, 1.275f, 1.215f, 1.4f, 1.35f, true),
        };

        public static Block BlockOf(int seed) => System.Array.Find(Blocks, b => b.Seed == seed);

        /// <summary>The Old Quarter's churchyard, and the market square in the town centre (x, y, width, height).</summary>
        public static readonly Rect ChurchYard = new Rect(-0.2f, 0.19f, 0.125f, 0.185f), Market = new Rect(0.2f, 0.215f, 0.165f, 0.17f);

        public static float Rand(int seed, int k)
        {
            uint h = (uint)(seed * 73856093) ^ (uint)(k * 19349663) ^ 0x9E3779B9u;
            h ^= h >> 13; h *= 0x5BD1E995u; h ^= h >> 15;
            return (h & 0xFFFF) / 65535f;
        }

        /// <summary>A wide block (or half of one) is split in two by a lane running through from the road above to the road below:
        /// how far across the lane's middle is.</summary>
        public static bool Split(Block block, float width, int seed, out float at)
        {
            at = width * (0.4f + 0.2f * Rand(seed, 900));
            if (block.Middle > 0f && seed == block.Seed) at = block.Middle - block.X0 * TownW;
            return width > 300f;
        }

        /// <summary>The gap between the edge of a block and its buildings.</summary>
        public const float BlockPad = 5f;
        /// <summary>The shallowest row of buildings worth having.</summary>
        static float MinRow(bool homes) => homes ? 34f : 44f;

        /// <summary>
        /// The rows of buildings in a block (y and height), and the lanes between them (each lane's top). They go right across
        /// the block, so the lanes run straight through from road to road. So no building is boxed in with buildings on
        /// every side, a block three or more rows deep has a lane across it below every second row (after rows 1, 3, ...),
        /// unless the block says where its lanes are.
        /// </summary>
        public static void Rows(Rect area, Block block, List<(float y, float h)> rows, List<float> lanes)
        {
            float y = area.y + BlockPad, end = area.yMax - BlockPad;
            if (block.Lanes == null)
            {
                float minRow = MinRow(block.Homes);
                for (int r = 0; end - y >= minRow * 0.8f; r++)
                {
                    float after = r % 2 == 1 ? LaneWidth : RowGap;
                    float h = (block.Homes ? 40f : 52f) + (block.Homes ? 14f : 34f) * Rand(block.Seed, 1000 + r);
                    if (end - (y + h + after) < minRow) h = end - y; // last row takes the rest
                    rows.Add((y, h));
                    if (r % 2 == 1 && end - (y + h + after) >= minRow * 0.8f) lanes.Add(y + h);
                    y += h + after;
                }
                return;
            }
            float top = DrawnY(block.Y0) * TownH;
            foreach (float middle in block.Lanes)
            {
                float lane = area.y + middle - top - LaneWidth / 2f;
                OneOrTwoRows(y, lane, block.Seed, rows);
                lanes.Add(lane);
                y = lane + LaneWidth;
            }
            OneOrTwoRows(y, end, block.Seed, rows);
        }

        const float RowGap = 11f;

        /// <summary>Fills the ground between two lanes: with two rows back to back if it's deep enough, not quite equal.</summary>
        static void OneOrTwoRows(float from, float to, int seed, List<(float y, float h)> rows)
        {
            if (to - from < 2f * MinRow(false) + RowGap) { rows.Add((from, to - from)); return; }
            float each = (to - from - RowGap) / 2f, first = Mathf.Max(MinRow(false), each * (0.9f + 0.2f * Rand(seed, 1000 + rows.Count)));
            first = Mathf.Min(first, to - from - RowGap - MinRow(false));
            rows.Add((from, first));
            rows.Add((from + first + RowGap, to - from - first - RowGap));
        }

        // ---- The lanes as paths ----

        /// <summary>A straight path, in pixels: up and down at x = At, or across at y = At, from From to To.</summary>
        struct Line
        {
            public bool Down;
            public float At, From, To;
            public Vector2 Point(float along) => Down ? new Vector2(At, along) : new Vector2(along, At);
        }

        static List<(Vector2 a, Vector2 b)> _paths, _paved;

        /// <summary>
        /// Every lane that can be walked (start, end; town fractions): the ones between the buildings, out to the middle of
        /// the road, promenade or lane they lead to, the footpaths between neighbouring districts, and from front doors to them. A
        /// lane that runs into a place's own building or the churchyard stops there.
        /// </summary>
        public static List<(Vector2 a, Vector2 b)> Paths { get { Build(); return _paths; } }

        /// <summary>The same lanes without the last few steps out to the road, for drawing on top of the districts' ground.</summary>
        public static List<(Vector2 a, Vector2 b)> Paved { get { Build(); return _paved; } }

        /// <summary>For a place whose front door opens onto a lane: where on the lane.</summary>
        public static bool DoorLane(int place, out Vector2 at)
        {
            Build();
            return _doorLanes.TryGetValue(place, out at);
        }
        static readonly Dictionary<int, Vector2> _doorLanes = new Dictionary<int, Vector2>();

        static void Build()
        {
            if (_paths != null) return;
            var lines = new List<Line>();
            foreach (var b in Blocks) AddLanes(Pixels(b.X0, b.Y0, b.X1, b.Y1), b, b.Seed, lines);
            lines.AddRange(Footpaths());

            var solid = Solid();
            var clear = new List<Line>();
            foreach (var line in lines) AddClearParts(line, solid, clear);
            clear.AddRange(DoorLinks(clear));

            // Join each end to whatever it leads to.
            var targets = new List<Line>(clear);
            foreach (var (a, b) in TownMap.Roads) targets.Add(Between(Pixel(a), Pixel(b)));
            var paths = new List<(Vector2, Vector2)>();
            foreach (var line in clear)
                paths.Add(Ends(line, Reach(line, line.From, -1f, targets, solid), Reach(line, line.To, 1f, targets, solid)));
            _paved = clear.ConvertAll(l => Ends(l, l.From, l.To));
            _paths = paths;
        }

        static (Vector2 a, Vector2 b) Ends(Line line, float from, float to) => (Fraction(line.Point(from)), Fraction(line.Point(to)));

        /// <summary>The ground a place's own building stands on (see the map's PlaceBuildingPlot).</summary>
        static Rect Plot(int place)
        {
            var at = Pixel(TownMap.PositionOf(place));
            return new Rect(at.x - 50f, at.y - 40f, 104f, 96f);
        }

        /// <summary>From each place's front door straight down to a lane, where there's one just below it.</summary>
        static List<Line> DoorLinks(List<Line> lanes)
        {
            const float furthest = 60f;
            var links = new List<Line>();
            foreach (int place in TownMap.Places())
            {
                if (!TownMap.IsBuilding(place)) continue;
                var door = Pixel(TownMap.PathStart(place));
                var link = new Line { Down = true, At = door.x, From = door.y, To = door.y };
                float best = furthest;
                foreach (var l in lanes)
                    if (!l.Down && l.At >= door.y && l.At - door.y < best && door.x > l.From - 1f && door.x < l.To + 1f) best = l.At - door.y;
                if (best >= furthest) continue;
                link.To = door.y + best;
                _doorLanes[place] = Fraction(new Vector2(door.x, link.To));
                links.Add(link);
            }
            return links;
        }

        static void AddLanes(Rect area, Block block, int seed, List<Line> lines)
        {
            if (Split(block, area.width, seed, out float at))
            {
                lines.Add(new Line { Down = true, At = area.x + at, From = area.y, To = area.yMax });
                AddLanes(Rect.MinMaxRect(area.x, area.y, area.x + at - LaneWidth / 2f, area.yMax), block, seed * 3 + 1, lines);
                AddLanes(Rect.MinMaxRect(area.x + at + LaneWidth / 2f, area.y, area.xMax, area.yMax), block, seed * 3 + 2, lines);
                return;
            }
            var tops = new List<float>();
            Rows(area, block, new List<(float, float)>(), tops);
            foreach (float top in tops) lines.Add(new Line { At = top + LaneWidth / 2f, From = area.x, To = area.xMax });
        }

        /// <summary>
        /// Paths that aren't lanes through a block: down the strips of grass between neighbouring districts, and the rest of
        /// Neon Row's alley, below its pin (above it, it's the way to the high street).
        /// </summary>
        static IEnumerable<Line> Footpaths()
        {
            foreach (float x in new[] { 0f, 1.005f })
                yield return new Line { Down = true, At = x * TownW, From = DrawnY(-0.145f) * TownH, To = DrawnY(0.385f) * TownH };
            var alley = Pixel(System.Array.Find(Venue.All, v => v.Theme == VenueTheme.NightStrip).MapPosition);
            yield return new Line { Down = true, At = alley.x, From = alley.y, To = DrawnY(BlockOf(20).Y1) * TownH };
        }

        /// <summary>What a lane can't go through: places' own buildings, the churchyard, and
        /// the market square's stalls (either side of the way through the middle), trees and benches.</summary>
        static List<Rect> Solid()
        {
            var solid = new List<Rect> { Pixels(ChurchYard.x, ChurchYard.y, ChurchYard.xMax, ChurchYard.yMax) };
            var sq = Pixels(Market.x, Market.y, Market.xMax, Market.yMax);
            float half = sq.width / 2f - 17f, mid = sq.center.y;
            foreach (float x in new[] { sq.x, sq.xMax - half })
            {
                solid.Add(new Rect(x, sq.y + 8f, half, 22f));
                solid.Add(new Rect(x, sq.yMax - 30f, half, 22f));
            }
            foreach (float x in new[] { sq.x, sq.xMax - 34f })
            {
                solid.Add(new Rect(x, mid - 38f, 34f, 25f)); // a tree
                solid.Add(new Rect(x, mid + 16f, 34f, 5f));  // a bench
            }
            foreach (int place in TownMap.Places())
                if (TownMap.IsBuilding(place)) solid.Add(Plot(place));
            return solid;
        }

        static Line Between(Vector2 a, Vector2 b)
        {
            bool down = Mathf.Abs(a.x - b.x) < 0.5f;
            return down ? new Line { Down = true, At = a.x, From = Mathf.Min(a.y, b.y), To = Mathf.Max(a.y, b.y) }
                : new Line { At = a.y, From = Mathf.Min(a.x, b.x), To = Mathf.Max(a.x, b.x) };
        }

        /// <summary>How close to a wall the middle of a path may go.</summary>
        const float Elbow = 5f;

        /// <summary>The stretch of a line that a building covers, if it does.</summary>
        static bool Covers(Rect r, Line line, out float from, out float to)
        {
            from = (line.Down ? r.y : r.x) - Elbow;
            to = (line.Down ? r.yMax : r.xMax) + Elbow;
            return line.At > (line.Down ? r.x : r.y) - Elbow && line.At < (line.Down ? r.xMax : r.yMax) + Elbow;
        }

        /// <summary>Cuts out of a line whatever is covered, keeping the parts long enough to be worth walking.</summary>
        static void AddClearParts(Line line, List<Rect> solid, List<Line> parts)
        {
            const float shortest = 24f;
            foreach (var r in solid)
            {
                if (!Covers(r, line, out float from, out float to) || to <= line.From || from >= line.To) continue;
                var before = line; before.To = from;
                var after = line; after.From = to;
                AddClearParts(before, solid, parts);
                AddClearParts(after, solid, parts);
                return;
            }
            if (line.To - line.From >= shortest) parts.Add(line);
        }

        /// <summary>From the end of a line, straight on to the nearest road or path across its way, if there's one just ahead with
        /// nothing between; otherwise it stays a dead end.</summary>
        static float Reach(Line line, float end, float way, List<Line> targets, List<Rect> solid)
        {
            const float furthest = 60f;
            float best = furthest;
            foreach (var t in targets)
            {
                if (t.Down == line.Down || line.At < t.From - LaneWidth || line.At > t.To + LaneWidth) continue;
                float ahead = (t.At - end) * way;
                if (ahead >= 0f && ahead < best) best = ahead;
            }
            if (best >= furthest) return end;
            foreach (var r in solid)
                if (Covers(r, line, out float from, out float to) && to > Mathf.Min(end, end + best * way) + 0.1f && from < Mathf.Max(end, end + best * way) - 0.1f)
                    return end;
            return end + best * way;
        }
    }
}
