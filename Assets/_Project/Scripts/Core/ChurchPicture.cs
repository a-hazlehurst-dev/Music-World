using System.Collections.Generic;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// The Old Quarter church as one picture, drawn in the map's 3/4 view: the south front and the east side
    /// show and roofs are seen from above. Built from outlined, shaded shapes at
    /// startup (four samples a pixel each way, so edges are smooth), so no image file is needed.
    /// Walls lean up and to the left by 0.45 of their height and the plan is seen from straight above, exactly
    /// as the map's other buildings are drawn. The picture is 176 x 140 px.
    /// </summary>
    public static class ChurchPicture
    {
        public const int Width = 176, Height = 140;
        /// <summary>Where the south front of the nave meets the ground, in picture pixels from the top-left.</summary>
        public static readonly Vector2 Ground = new Vector2(56f, 122f);
        const int Sub = 4;
        const float Outline = 1.1f;

        static Texture2D _texture;
        public static Texture2D Texture => _texture != null ? _texture : (_texture = Build());

        // The Old Quarter's own colours: old stone walls shaded like its houses, terracotta tiled roofs with a
        // darker ridge, warm brown outlines, small dark leaded windows with pale sills, and a slate spire.
        static readonly Color Ink = new Color(0.54f, 0.374f, 0.301f);
        static readonly Color Stone = new Color(0.78f, 0.728f, 0.628f);
        static readonly Color StoneSide = new Color(0.648f, 0.614f, 0.558f);
        static readonly Color StoneTop = new Color(0.72f, 0.677f, 0.596f);
        static readonly Color RoofTile = new Color(0.811f, 0.544f, 0.452f);
        static readonly Color TileDark = new Color(0.743f, 0.502f, 0.414f);
        static readonly Color Ridge = new Color(0.608f, 0.416f, 0.339f);
        static readonly Color Spire = new Color(0.558f, 0.582f, 0.638f);
        static readonly Color SpireDark = new Color(0.522f, 0.524f, 0.559f);
        static readonly Color SpireLight = new Color(0.665f, 0.677f, 0.708f);
        static readonly Color Glass = new Color(0.24f, 0.26f, 0.32f);
        static readonly Color Sill = new Color(0.984f, 0.961f, 0.918f);
        static readonly Color Belfry = new Color(0.25f, 0.24f, 0.3f);
        static readonly Color Door = new Color(0.42f, 0.27f, 0.19f);
        static readonly Color Gold = new Color(0.96f, 0.8f, 0.36f);
        static readonly Color ClockFace = new Color(0.97f, 0.95f, 0.87f);
        static readonly Color Shade = new Color(0.24f, 0.26f, 0.34f);

        struct Shape { public Color Colour; public Vector2[] Points; public bool Outlined; }
        static List<Shape> _shapes;

        /// <summary>A point on the plan (x east, d north, h up) to picture pixels (y down).</summary>
        static Vector2 P(float x, float d, float h) => new Vector2(56f + x - 0.45f * h, 122f - d - h);

        static void Poly(Color c, bool outlined, params Vector2[] pts) => _shapes.Add(new Shape { Colour = c, Points = pts, Outlined = outlined });

        static void Block(float x0, float x1, float d0, float d1, float h, bool top = false)
        {
            if (top) Poly(StoneTop, true, P(x0, d0, h), P(x1, d0, h), P(x1, d1, h), P(x0, d1, h));
            Poly(StoneSide, true, P(x1, d0, 0f), P(x1, d1, 0f), P(x1, d1, h), P(x1, d0, h));
            Poly(Stone, true, P(x0, d0, 0f), P(x1, d0, 0f), P(x1, d0, h), P(x0, d0, h));
            // Courses of stone, as on the Old Quarter's stone houses.
            Color front = Color.Lerp(Stone, Shade, 0.15f), side = Color.Lerp(StoneSide, Shade, 0.15f);
            for (float c = 3.5f; c < h - 1f; c += 3.5f)
            {
                Poly(front, false, P(x0 + 0.8f, d0, c), P(x1 - 0.8f, d0, c), P(x1 - 0.8f, d0, c + 0.6f), P(x0 + 0.8f, d0, c + 0.6f));
                Poly(side, false, P(x1, d0 + 0.8f, c), P(x1, d1 - 0.8f, c), P(x1, d1 - 0.8f, c + 0.6f), P(x1, d0 + 0.8f, c + 0.6f));
            }
        }

        /// <summary>RoofTile roof with its ridge running east-west; the east gable shows.</summary>
        static void RoofEastWest(float x0, float x1, float d0, float d1, float h, float rise)
        {
            float m = (d0 + d1) / 2f;
            Poly(TileDark, true, P(x0, d1, h), P(x1, d1, h), P(x1, m, h + rise), P(x0, m, h + rise));
            Poly(StoneSide, true, P(x1, d0, h), P(x1, d1, h), P(x1, m, h + rise));
            Poly(RoofTile, true, P(x0, d0, h), P(x1, d0, h), P(x1, m, h + rise), P(x0, m, h + rise));
            // Rows of tiles along the front slope.
            float climb = 0.35f * rise / (m - d0);
            for (float t = 0.2f; t < 0.9f; t += 0.2f)
            {
                float dd = d0 + (m - d0) * t, hh = h + rise * t;
                Poly(TileDark, false, P(x0 + 1f, dd, hh), P(x1 - 1f, dd, hh), P(x1 - 1f, dd + 0.35f, hh + climb), P(x0 + 1f, dd + 0.35f, hh + climb));
            }
            Poly(Ridge, false, P(x0, m + 0.8f, h + rise), P(x1, m + 0.8f, h + rise), P(x1, m - 1.2f, h + rise - 1.5f), P(x0, m - 1.2f, h + rise - 1.5f));
        }

        /// <summary>RoofTile roof with its ridge running north-south; the south gable shows.</summary>
        static void RoofNorthSouth(float x0, float x1, float d0, float d1, float h, float rise)
        {
            float m = (x0 + x1) / 2f;
            Poly(RoofTile, true, P(x0, d0, h), P(x0, d1, h), P(m, d1, h + rise), P(m, d0, h + rise));
            Poly(TileDark, true, P(x1, d0, h), P(x1, d1, h), P(m, d1, h + rise), P(m, d0, h + rise));
            Poly(Ridge, false, P(m - 0.8f, d0, h + rise), P(m - 0.8f, d1, h + rise), P(m + 1.2f, d1, h + rise - 1.5f), P(m + 1.2f, d0, h + rise - 1.5f));
            Poly(Stone, true, P(x0, d0, h), P(x1, d0, h), P(m, d0, h + rise));
        }

        /// <summary>An arched opening on a south-facing wall at depth d.</summary>
        static void Arch(float cx, float d, float h0, float h1, float w, Color c)
        {
            var pts = new List<Vector2> { P(cx + w / 2f, d, h0) };
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * i / 9f;
                pts.Add(P(cx + w / 2f * Mathf.Cos(a), d, h1 + w / 2f * Mathf.Sin(a)));
            }
            pts.Add(P(cx - w / 2f, d, h0));
            Poly(c, true, pts.ToArray());
        }

        /// <summary>An arched opening on an east-facing wall at x, centred at depth cd.</summary>
        static void SideArch(float x, float cd, float h0, float h1, float w, Color c)
        {
            var pts = new List<Vector2> { P(x, cd + w / 2f, h0) };
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * i / 9f;
                pts.Add(P(x, cd + w / 2f * Mathf.Cos(a), h1 + w / 2f * Mathf.Sin(a)));
            }
            pts.Add(P(x, cd - w / 2f, h0));
            Poly(c, true, pts.ToArray());
        }

        static void Disc(float x, float d, float h, float r, Color c, bool outlined)
        {
            var pts = new Vector2[24];
            for (int i = 0; i < 24; i++)
            {
                float a = 2f * Mathf.PI * i / 24f;
                pts[i] = P(x + r * Mathf.Cos(a), d, h + r * Mathf.Sin(a));
            }
            Poly(c, outlined, pts);
        }

        static void Bar(float x0, float y0, float x1, float y1, Color c, bool outlined) =>
            Poly(c, outlined, new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1));

        static void Describe()
        {
            _shapes = new List<Shape>();
            // North arm of the transept, behind the nave.
            Block(62f, 84f, 26f, 40f, 13f);
            RoofNorthSouth(62f, 84f, 26f, 40f, 13f, 9f);

            // West tower with battlements, belfry openings, a clock and a slate spire.
            const float tx0 = -24f, tx1 = 0f, td0 = 1f, td1 = 25f, th = 30f;
            Block(tx0, tx1, td0, td1, th, true);
            for (int i = 0; i < 4; i++)
            {
                float a = tx0 + 1f + i * 6.5f;
                Poly(Stone, true, P(a, td0, th), P(a + 4f, td0, th), P(a + 4f, td0, th + 3f), P(a, td0, th + 3f));
                float b = td0 + 1f + i * 6.5f;
                Poly(StoneSide, true, P(tx1, b, th), P(tx1, b + 4f, th), P(tx1, b + 4f, th + 3f), P(tx1, b, th + 3f));
            }
            Arch(-12f, td0, 21f, 25f, 5f, Belfry);
            SideArch(tx1, 13f, 21f, 25f, 5f, Belfry);
            Disc(-12f, td0, 14f, 4f, Ink, false);
            Disc(-12f, td0, 14f, 3.2f, ClockFace, false);
            Poly(Ink, false, P(-12.4f, td0, 14f), P(-11.6f, td0, 14f), P(-11.6f, td0, 16.6f), P(-12.4f, td0, 16.6f));
            Poly(Ink, false, P(-12f, td0, 13.6f), P(-9.8f, td0, 13.6f), P(-9.8f, td0, 14.4f), P(-12f, td0, 14.4f));
            Arch(-12f, td0, 3f, 7f, 4f, Glass);
            var apex = P(-12f, 13f, th + 26f);
            Vector2 s0 = P(tx0 + 3f, td0 + 3f, th), s1 = P(tx1 - 3f, td0 + 3f, th), s2 = P(tx1 - 3f, td1 - 3f, th);
            Poly(SpireDark, true, s1, s2, apex);
            Poly(Spire, true, s0, s1, apex);
            Poly(SpireLight, false, s0, new Vector2((s0.x + s1.x) / 2f - 3f, (s0.y + s1.y) / 2f), apex);
            Bar(apex.x - 0.9f, apex.y - 11f, apex.x + 0.9f, apex.y + 1f, Gold, true);
            Bar(apex.x - 3.6f, apex.y - 8f, apex.x + 3.6f, apex.y - 6.4f, Gold, false);

            // Nave, with tall arched windows between buttresses.
            Block(0f, 92f, 0f, 26f, 14f);
            RoofEastWest(0f, 92f, 0f, 26f, 14f, 10f);
            for (int i = 0; i < 7; i++)
            {
                float cx = 7f + i * 12.5f;
                if (cx > 58f && cx < 88f) continue;
                Arch(cx, 0f, 3f, 8f, 4.5f, Glass);
                Poly(Sill, false, P(cx - 3f, 0f, 2f), P(cx + 3f, 0f, 2f), P(cx + 3f, 0f, 3f), P(cx - 3f, 0f, 3f));
            }
            for (int i = 0; i < 8; i++)
            {
                float bx = 1f + i * 12.5f;
                if (bx > 58f && bx < 88f) continue;
                Poly(StoneSide, true, P(bx, 0f, 0f), P(bx + 2.5f, 0f, 0f), P(bx + 2.5f, 0f, 8f), P(bx, 0f, 10f));
            }

            // Chancel at the east end, lower, with an east window.
            Block(92f, 112f, 4f, 22f, 11f);
            RoofEastWest(92f, 112f, 4f, 22f, 11f, 7f);
            SideArch(112f, 13f, 2f, 6f, 5f, Glass);

            // South arm of the transept, in front: rose window, the door and two lancets.
            Block(62f, 84f, -16f, 0f, 13f);
            RoofNorthSouth(62f, 84f, -16f, 0f, 13f, 9f);
            Disc(73f, -16f, 15.5f, 4.2f, Ink, false);
            Disc(73f, -16f, 15.5f, 3.4f, Glass, false);
            Disc(73f, -16f, 15.5f, 1.2f, Gold, false);
            Arch(73f, -16f, 0f, 5f, 6f, Door);
            Arch(65.5f, -16f, 4f, 8f, 3f, Glass);
            Arch(80.5f, -16f, 4f, 8f, 3f, Glass);
        }

        static Texture2D Build()
        {
            Describe();
            int nw = Width * Sub, nh = Height * Sub;
            var fine = new Color[nw * nh]; // row 0 at the top
            foreach (var s in _shapes)
            {
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                foreach (var p in s.Points) { minX = Mathf.Min(minX, p.x); minY = Mathf.Min(minY, p.y); maxX = Mathf.Max(maxX, p.x); maxY = Mathf.Max(maxY, p.y); }
                float pad = s.Outlined ? Outline + 0.5f : 0.5f;
                int x0 = Mathf.Max(0, (int)((minX - pad) * Sub)), x1 = Mathf.Min(nw - 1, (int)((maxX + pad) * Sub) + 1);
                int y0 = Mathf.Max(0, (int)((minY - pad) * Sub)), y1 = Mathf.Min(nh - 1, (int)((maxY + pad) * Sub) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var q = new Vector2((x + 0.5f) / Sub, (y + 0.5f) / Sub);
                        if (Inside(s.Points, q)) fine[y * nw + x] = s.Colour;
                        else if (s.Outlined && EdgeDistance(s.Points, q) < Outline) fine[y * nw + x] = Ink;
                        else continue;
                        fine[y * nw + x].a = 1f;
                    }
            }
            var pixels = new Color[Width * Height];
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    for (int sy = 0; sy < Sub; sy++)
                        for (int sx = 0; sx < Sub; sx++)
                        {
                            var c = fine[(y * Sub + sy) * nw + x * Sub + sx];
                            r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                        }
                    pixels[(Height - 1 - y) * Width + x] = a > 0f ? new Color(r / a, g / a, b / a, a / (Sub * Sub)) : new Color(0f, 0f, 0f, 0f);
                }
            var tex = new Texture2D(Width, Height) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
            tex.SetPixels(pixels);
            tex.Apply();
            _shapes = null;
            return tex;
        }

        static bool Inside(Vector2[] pts, Vector2 q)
        {
            bool inside = false;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
                if ((pts[i].y > q.y) != (pts[j].y > q.y) && q.x < (pts[j].x - pts[i].x) * (q.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x)
                    inside = !inside;
            return inside;
        }

        static float EdgeDistance(Vector2[] pts, Vector2 q)
        {
            float best = float.MaxValue;
            for (int i = 0, j = pts.Length - 1; i < pts.Length; j = i++)
            {
                Vector2 a = pts[j], ab = pts[i] - pts[j], aq = q - a;
                float t = Mathf.Clamp01((aq.x * ab.x + aq.y * ab.y) / Mathf.Max(ab.x * ab.x + ab.y * ab.y, 1e-6f));
                best = Mathf.Min(best, (aq - ab * t).magnitude);
            }
            return best;
        }
    }
}
