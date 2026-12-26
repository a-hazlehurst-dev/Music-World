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

        public static int Count => All.Count;

        public static void Clear() => All.Clear();

        /// <summary>A prop's footprint: an oval centred on (x, y), rx across and ry deep (half sizes).</summary>
        public static void Add(float x, float y, float rx, float ry) =>
            All.Add(new Footprint { X = x, Y = y, Rx = rx, Ry = ry });

        /// <summary>Inside a footprint, with a person's room round it?</summary>
        static bool InsideRoomy(Footprint f, float px, float py)
        {
            float rx = f.Rx + PersonRadius, ry = f.Ry + PersonRadius;
            float dx = (px - f.X) / rx, dy = (py - f.Y) / ry;
            return dx * dx + dy * dy < 1f;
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
        /// A step from `from` to `to`, turned so it goes round any prop in the way (same length).
        /// A prop that the goal itself is in (a bench they're sitting on, a stool) is ignored.
        /// </summary>
        public static Vector3 Steer(Vector3 from, Vector3 to, bool hasGoal, Vector3 goal)
        {
            if (All.Count == 0) return to;
            float mx = to.x - from.x, my = to.y - from.y;
            float len = (float)Math.Sqrt(mx * mx + my * my);
            if (len < 1e-5f) return to;
            float dx = mx / len, dy = my / len;

            // 1. Look ahead: something in the way? Bend round the nearest, on the side we're already on.
            int hit = -1;
            float hitT = float.MaxValue, hitCx = 0f, hitCy = 0f, hitK = 1f, hitR = 1f;
            for (int i = 0; i < All.Count; i++)
            {
                var f = All[i];
                if (hasGoal && InsideRoomy(f, goal.x, goal.y)) continue;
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
                    if (ny * (All[hit].Y > from.y ? 1f : -1f) > 0f) { nx = -nx; ny = -ny; }
                }
                float push = 1.5f * (hitR - cd) / hitR + 0.4f;
                sx += nx * push; sy += ny * push;
                float wx = sx, wy = sy / hitK, wl = (float)Math.Sqrt(wx * wx + wy * wy);
                if (wl > 1e-5f) { dx = wx / wl; dy = wy / wl; }
            }

            // 2. Up against something: slide along it rather than into it.
            for (int i = 0; i < All.Count; i++)
            {
                var f = All[i];
                if (hasGoal && InsideRoomy(f, goal.x, goal.y)) continue;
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
            for (int i = 0; i < All.Count; i++)
            {
                var f = All[i];
                if (hasGoal && InsideRoomy(f, goal.x, goal.y)) continue;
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
