using System;
using System.Collections.Generic;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// The solid bits of scenery people walk around: each prop's footprint on the ground, as an oval.
    /// Passers-by steer round them (see Steer); other people are not obstacles.
    /// </summary>
    public static class Obstacles
    {
        struct Footprint { public float X, Y, Rx, Ry; }

        static readonly List<Footprint> All = new List<Footprint>();

        /// <summary>How much room a person needs round a prop (their own half-width).</summary>
        const float PersonRadius = 0.16f;
        /// <summary>How far ahead people look for something in their way.</summary>
        const float LookAhead = 1.1f;

        /// <summary>
        /// What people walk round: a prop on its own, or a little cluster too close together to walk between (a table and
        /// its stools, two crates), taken as one oval round the lot so nobody wanders into a gap that goes nowhere.
        /// </summary>
        static readonly List<Footprint> Solids = new List<Footprint>();
        static bool _solidsReady;

        /// <summary>Clusters bigger than this (half-widths) stay as separate props: a row of them isn't one oval.</summary>
        const float LargestCluster = 2.2f;

        public static int Count => All.Count;

        public static void Clear()
        {
            All.Clear();
            Solids.Clear();
            _solidsReady = false;
        }

        /// <summary>A prop's footprint: an oval centred on (x, y), rx across and ry deep (half sizes).</summary>
        public static void Add(float x, float y, float rx, float ry)
        {
            All.Add(new Footprint { X = x, Y = y, Rx = rx, Ry = ry });
            _solidsReady = false;
        }

        static void BuildSolids()
        {
            if (_solidsReady) return;
            _solidsReady = true;
            Solids.Clear();
            Solids.AddRange(All);
            // Keep joining pairs with no room between them until there are none left.
            for (int i = 0; i < Solids.Count; i++)
                for (int j = i + 1; j < Solids.Count; j++)
                {
                    if (!TooClose(Solids[i], Solids[j])) continue;
                    var both = Round(Solids[i], Solids[j]);
                    if (both.Rx > LargestCluster) continue;
                    Solids[i] = both;
                    Solids.RemoveAt(j);
                    i = -1; // start again: the bigger oval may now reach another
                    break;
                }
        }

        /// <summary>No room for a person between two footprints?</summary>
        static bool TooClose(Footprint a, Footprint b)
        {
            for (int k = 0; k < 32; k++)
            {
                double t = k * Math.PI / 16.0;
                if (InsideRoomy(b, a.X + (a.Rx + PersonRadius) * (float)Math.Cos(t), a.Y + (a.Ry + PersonRadius) * (float)Math.Sin(t))) return true;
            }
            return InsideRoomy(a, b.X, b.Y);
        }

        /// <summary>An oval round two others.</summary>
        static Footprint Round(Footprint a, Footprint b)
        {
            float x0 = Math.Min(a.X - a.Rx, b.X - b.Rx), x1 = Math.Max(a.X + a.Rx, b.X + b.Rx);
            float y0 = Math.Min(a.Y - a.Ry, b.Y - b.Ry), y1 = Math.Max(a.Y + a.Ry, b.Y + b.Ry);
            var f = new Footprint { X = (x0 + x1) / 2f, Y = (y0 + y1) / 2f, Rx = (x1 - x0) / 2f, Ry = (y1 - y0) / 2f };
            float scale = 1f;
            foreach (var o in new[] { a, b })
                for (int k = 0; k < 16; k++)
                {
                    double t = k * Math.PI / 8.0;
                    float dx = (o.X + o.Rx * (float)Math.Cos(t) - f.X) / f.Rx, dy = (o.Y + o.Ry * (float)Math.Sin(t) - f.Y) / f.Ry;
                    scale = Math.Max(scale, (float)Math.Sqrt(dx * dx + dy * dy));
                }
            f.Rx *= scale;
            f.Ry *= scale;
            return f;
        }

        /// <summary>Inside a footprint, with a person's room round it?</summary>
        static bool InsideRoomy(Footprint f, float px, float py) => Outness(f, px, py, out _, out _) < 1f;

        /// <summary>How far out from a footprint's middle a point is: 1 at its edge (with a person's room), and which way
        /// (with the oval squashed into a circle).</summary>
        static float Outness(Footprint f, float px, float py, out float ux, out float uy)
        {
            ux = (px - f.X) / (f.Rx + PersonRadius);
            uy = (py - f.Y) / (f.Ry + PersonRadius);
            float d = (float)Math.Sqrt(ux * ux + uy * uy);
            if (d > 1e-4f) { ux /= d; uy /= d; }
            else { ux = 0f; uy = -1f; } // dead centre: the front
            return d;
        }

        /// <summary>How far along the street walkers look when choosing which side of a prop to pass.</summary>
        const float LaneLookAhead = 2.4f;

        /// <summary>
        /// Someone walking along the street at (x, y), going dir (-1 or 1), who wants to keep to `lane`: the nearest
        /// line to it, between min and max, that's clear of every prop just ahead. So they've moved over by the time
        /// they reach a bench or a lamp post in their lane, rather than walking up to it and getting held up.
        /// </summary>
        public static float ClearLane(float x, float y, float dir, float lane, float min, float max)
        {
            BuildSolids();
            // Right beside a prop: stay on this side of it until past.
            foreach (var f in Solids)
            {
                float room = f.Ry + PersonRadius;
                if (Math.Abs(f.X - x) >= f.Rx + PersonRadius || f.Y + room <= min || f.Y - room >= max) continue;
                if (y >= f.Y) min = Math.Max(min, f.Y + room);
                else max = Math.Min(max, f.Y - room);
            }
            if (min > max) return y;
            float wanted = Math.Max(min, Math.Min(max, lane));
            float best = wanted, bestCost = LaneCost(x, y, dir, lane, wanted);
            foreach (var f in Solids)
            {
                if (!Ahead(f, x, dir)) continue;
                for (int side = -1; side <= 1; side += 2)
                {
                    float line = f.Y + side * (f.Ry + PersonRadius + 0.02f);
                    if (line < min || line > max) continue;
                    float cost = LaneCost(x, y, dir, lane, line);
                    if (cost < bestCost) { bestCost = cost; best = line; }
                }
            }
            return best;
        }

        static bool Ahead(Footprint f, float x, float dir)
        {
            float along = (f.X - x) * dir, reach = f.Rx + PersonRadius;
            return along + reach > 0f && along - reach < LaneLookAhead;
        }

        /// <summary>How good a line is to walk along: clear as far as they look beats everything, then the smallest step
        /// aside (and between two much the same, the side they're already on).</summary>
        static float LaneCost(float x, float y, float dir, float lane, float line)
        {
            float clear = LaneLookAhead;
            foreach (var f in Solids)
                if (Ahead(f, x, dir) && Math.Abs(line - f.Y) < f.Ry + PersonRadius)
                    clear = Math.Min(clear, Math.Max(0f, (f.X - x) * dir - f.Rx - PersonRadius));
            return (LaneLookAhead - clear) * 10f + Math.Abs(line - lane) + 0.5f * Math.Abs(line - y);
        }

        /// <summary>Is a prop in the way of something this big (half sizes) standing at this spot?</summary>
        public static bool Blocks(Vector3 spot, float rx, float ry)
        {
            foreach (var f in All)
            {
                float dx = (spot.x - f.X) / (f.Rx + rx), dy = (spot.y - f.Y) / (f.Ry + ry);
                if (dx * dx + dy * dy < 1f) return true;
            }
            return false;
        }

        /// <summary>
        /// A step from `from` to `to`, turned so it goes round any prop in the way (same length). To a goal that's in
        /// among some props (a bench to sit on, a stool at a table) it goes round to that side of them and straight in;
        /// someone who starts in among them comes straight out first.
        /// </summary>
        public static Vector3 Steer(Vector3 from, Vector3 to, bool hasGoal, Vector3 goal)
        {
            if (All.Count == 0) return to;
            BuildSolids();
            float mx = to.x - from.x, my = to.y - from.y;
            float len = (float)Math.Sqrt(mx * mx + my * my);
            if (len < 1e-5f) return to;
            float dx = mx / len, dy = my / len;

            // The props the goal is in among: round to the goal's side of them, then in.
            int goalIn = -1;
            if (hasGoal)
                for (int i = 0; i < Solids.Count; i++)
                    if (InsideRoomy(Solids[i], goal.x, goal.y)) { goalIn = i; break; }
            int open = -1; // the props they're allowed into
            if (goalIn >= 0)
            {
                var f = Solids[goalIn];
                Outness(f, goal.x, goal.y, out float gx, out float gy);
                Outness(f, from.x, from.y, out float ux, out float uy);
                if (gx * ux + gy * uy > 0.9f) open = goalIn;
                else
                {
                    goal = new Vector3(f.X + gx * 1.05f * (f.Rx + PersonRadius), f.Y + gy * 1.05f * (f.Ry + PersonRadius), 0f);
                    float ax = goal.x - from.x, ay = goal.y - from.y, al = (float)Math.Sqrt(ax * ax + ay * ay);
                    if (al > 1e-4f) { dx = ax / al; dy = ay / al; }
                }
            }

            // In among some props (getting up from a seat): out by the shortest way, front or back rather than the long
            // way along a bench, and on towards where they're going as they do.
            for (int i = 0; i < Solids.Count; i++)
            {
                if (i == open) continue;
                var f = Solids[i];
                if (Outness(f, from.x, from.y, out _, out _) >= 0.85f) continue;
                float a = f.Rx + PersonRadius, b = f.Ry + PersonRadius, px = from.x - f.X, py = from.y - f.Y;
                float across = a * (float)Math.Sqrt(Math.Max(0f, 1f - py * py / (b * b))) - Math.Abs(px);
                float down = b * (float)Math.Sqrt(Math.Max(0f, 1f - px * px / (a * a))) - Math.Abs(py);
                float wx = down <= across ? 0.5f * dx : px >= 0f ? 1f : -1f;
                float wy = down > across ? 0.5f * dy : py > 0f ? 1f : -1f;
                float wl = (float)Math.Sqrt(wx * wx + wy * wy);
                return new Vector3(from.x + wx / wl * len, from.y + wy / wl * len, to.z);
            }

            // 1. Look ahead: something in the way? Bend round the nearest, on the side we're already on.
            int hit = -1;
            float hitT = float.MaxValue, hitCx = 0f, hitCy = 0f, hitK = 1f, hitR = 1f;
            for (int i = 0; i < Solids.Count; i++)
            {
                var f = Solids[i];
                if (i == open) continue;
                float r = f.Rx + PersonRadius, k = r / (f.Ry + PersonRadius); // squash the oval into a circle of radius r
                float px = from.x - f.X, py = (from.y - f.Y) * k;
                if (px * px + py * py < r * r) continue; // already up against it: handled below
                float sx = dx, sy = dy * k, sl = (float)Math.Sqrt(sx * sx + sy * sy);
                sx /= sl; sy /= sl;
                float t = -(px * sx + py * sy);
                if (t <= 0f || t > LookAhead + r) continue;
                // Don't swerve for a prop beyond the goal.
                if (hasGoal)
                {
                    float gx = goal.x - from.x, gy = goal.y - from.y;
                    float reach = t - r;
                    if (reach > 0f && gx * gx + gy * gy < reach * reach) continue;
                }
                float cx = px + sx * t, cy = py + sy * t;
                if (cx * cx + cy * cy >= r * r) continue;
                if (t < hitT) { hitT = t; hit = i; hitCx = cx; hitCy = cy; hitK = k; hitR = r; }
            }
            if (hit >= 0)
            {
                float sx = dx, sy = dy * hitK, sl = (float)Math.Sqrt(sx * sx + sy * sy);
                sx /= sl; sy /= sl;
                float cd = (float)Math.Sqrt(hitCx * hitCx + hitCy * hitCy);
                float nx, ny;
                if (cd > 1e-3f) { nx = hitCx / cd; ny = hitCy / cd; }
                else
                {
                    // Dead centre: go round the side nearer the middle of the street (below for props up top).
                    nx = -sy; ny = sx;
                    if (ny * (Solids[hit].Y > from.y ? 1f : -1f) > 0f) { nx = -nx; ny = -ny; }
                }
                // Along the line that just brushes past it on that side.
                float px = from.x - Solids[hit].X, py = (from.y - Solids[hit].Y) * hitK, away = (float)Math.Sqrt(px * px + py * py);
                double turn = Math.Asin(Math.Min(1f, hitR * 1.02f / away));
                float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), ix = -px / away, iy = -py / away;
                float lx = ix * cos - iy * sin, ly = iy * cos + ix * sin, rx = ix * cos + iy * sin, ry = iy * cos - ix * sin;
                bool left = lx * nx + ly * ny > rx * nx + ry * ny;
                sx = left ? lx : rx;
                sy = left ? ly : ry;
                float wx = sx, wy = sy / hitK, wl = (float)Math.Sqrt(wx * wx + wy * wy);
                if (wl > 1e-5f) { dx = wx / wl; dy = wy / wl; }
            }

            // 2. Up against something: slide along it rather than into it.
            for (int i = 0; i < Solids.Count; i++)
            {
                var f = Solids[i];
                if (i == open) continue;
                float r = f.Rx + PersonRadius, k = r / (f.Ry + PersonRadius);
                float px = from.x - f.X, py = (from.y - f.Y) * k, pl = (float)Math.Sqrt(px * px + py * py);
                if (pl >= r || pl < 1e-4f) continue;
                px /= pl; py /= pl;
                float sx = dx, sy = dy * k;
                float inward = sx * px + sy * py;
                if (inward >= 0f) continue; // moving away: fine
                sx -= px * inward; sy -= py * inward;
                if (sx * sx + sy * sy < 1e-6f) { sx = -py; sy = px; }
                float wx = sx, wy = sy / k, wl = (float)Math.Sqrt(wx * wx + wy * wy);
                if (wl > 1e-5f) { dx = wx / wl; dy = wy / wl; }
            }

            // 3. Wedged in a corner between two props (sliding along one walks into the other): step straight
            // out, along the props' outward directions added together, so nobody can get trapped in the gap.
            float ex = from.x + dx * len, ey = from.y + dy * len;
            float ox = 0f, oy = 0f;
            int contacts = 0;
            bool deeper = false;
            for (int i = 0; i < Solids.Count; i++)
            {
                var f = Solids[i];
                if (i == open) continue;
                float before = Depth(f, from.x, from.y);
                if (before <= 0f) continue;
                contacts++;
                if (Depth(f, ex, ey) > before + 1e-5f) deeper = true;
                float rx = f.Rx + PersonRadius, ry = f.Ry + PersonRadius;
                float nx = (from.x - f.X) / (rx * rx), ny = (from.y - f.Y) / (ry * ry), nl = (float)Math.Sqrt(nx * nx + ny * ny);
                if (nl > 1e-5f) { ox += nx / nl; oy += ny / nl; }
            }
            if (contacts >= 2 && deeper)
            {
                float ol = (float)Math.Sqrt(ox * ox + oy * oy);
                if (ol > 1e-4f) { ex = from.x + ox / ol * len; ey = from.y + oy / ol * len; }
            }
            return new Vector3(ex, ey, to.z);
        }

        /// <summary>How far inside a footprint (with a person's room) a point is: 0 outside, up to 1 at its centre.</summary>
        static float Depth(Footprint f, float px, float py)
        {
            float rx = f.Rx + PersonRadius, ry = f.Ry + PersonRadius;
            float dx = (px - f.X) / rx, dy = (py - f.Y) / ry;
            return Math.Max(0f, 1f - (float)Math.Sqrt(dx * dx + dy * dy));
        }

        /// <summary>
        /// A spot to stand on, moved out of any prop (and out of a gap between two props) if it's in one: for
        /// places people choose to stand, like a spot in the busker's crowd.
        /// </summary>
        public static Vector3 OutOfTheWay(Vector3 spot)
        {
            for (int pass = 0; pass < 8; pass++)
            {
                bool moved = false;
                foreach (var f in All)
                {
                    float rx = f.Rx + PersonRadius + 0.06f, ry = f.Ry + PersonRadius + 0.06f;
                    float dx = (spot.x - f.X) / rx, dy = (spot.y - f.Y) / ry, d = (float)Math.Sqrt(dx * dx + dy * dy);
                    if (d >= 1f) continue;
                    if (d < 1e-4f) { dx = 0f; dy = -1f; d = 1f; } // dead centre: step in front of it
                    spot.x = f.X + dx / d * rx;
                    spot.y = f.Y + dy / d * ry;
                    moved = true;
                }
                if (!moved) break;
            }
            return spot;
        }
    }
}
