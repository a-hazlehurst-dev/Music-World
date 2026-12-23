using System.Collections.Generic;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// The Old Quarter church as one picture, drawn in the map's 3/4 view: the south front and the east side
    /// show, roofs are seen from above, and the walls stay upright. Built from outlined, shaded shapes at
    /// startup (four samples a pixel each way, so edges are smooth), so no image file is needed.
    /// The church's ground line sits near the bottom of the picture; it is 170 px square.
    /// </summary>
    public static class ChurchPicture
    {
        public const int Size = 170;
        const int Sub = 4;
        const float Outline = 0.8f;

        static Texture2D _texture;
        public static Texture2D Texture => _texture != null ? _texture : (_texture = Build());

        static readonly Color Ink = new Color(0.25f, 0.22f, 0.26f);
        static readonly Color Stone = new Color(0.88f, 0.82f, 0.7f);
        static readonly Color StoneSide = new Color(0.74f, 0.67f, 0.56f);
        static readonly Color StoneTop = new Color(0.8f, 0.74f, 0.62f);
        static readonly Color Slate = new Color(0.47f, 0.51f, 0.61f);
        static readonly Color SlateDark = new Color(0.37f, 0.4f, 0.49f);
        static readonly Color SlateLight = new Color(0.6f, 0.64f, 0.73f);
        static readonly Color Glass = new Color(0.3f, 0.38f, 0.6f);
        static readonly Color Belfry = new Color(0.25f, 0.24f, 0.3f);
        static readonly Color Door = new Color(0.45f, 0.29f, 0.2f);
        static readonly Color Gold = new Color(0.96f, 0.8f, 0.36f);
        static readonly Color ClockFace = new Color(0.97f, 0.95f, 0.87f);

        struct Shape { public Color Colour; public Vector2[] Points; public bool Outlined; }
        static List<Shape> _shapes;

        /// <summary>A point on the plan (x east, d north, h up) to picture pixels (y down).</summary>
        static Vector2 P(float x, float d, float h) => new Vector2(34f + x + 0.5f * d, 150f - h - 0.5f * d);

        static void Poly(Color c, bool outlined, params Vector2[] pts) => _shapes.Add(new Shape { Colour = c, Points = pts, Outlined = outlined });

        static void Block(float x0, float x1, float d0, float d1, float h, bool top = false)
        {
            if (top) Poly(StoneTop, true, P(x0, d0, h), P(x1, d0, h), P(x1, d1, h), P(x0, d1, h));
            Poly(StoneSide, true, P(x1, d0, 0f), P(x1, d1, 0f), P(x1, d1, h), P(x1, d0, h));
            Poly(Stone, true, P(x0, d0, 0f), P(x1, d0, 0f), P(x1, d0, h), P(x0, d0, h));
        }

        /// <summary>Slate roof with its ridge running east-west; the east gable shows.</summary>
        static void RoofEastWest(float x0, float x1, float d0, float d1, float h, float rise)
        {
            float m = (d0 + d1) / 2f;
            Poly(SlateDark, true, P(x0, d1, h), P(x1, d1, h), P(x1, m, h + rise), P(x0, m, h + rise));
            Poly(StoneSide, true, P(x1, d0, h), P(x1, d1, h), P(x1, m, h + rise));
            Poly(Slate, true, P(x0, d0, h), P(x1, d0, h), P(x1, m, h + rise), P(x0, m, h + rise));
            Poly(SlateLight, false, P(x0, m, h + rise), P(x1, m, h + rise), P(x1, m - 1.6f, h + rise - 2f), P(x0, m - 1.6f, h + rise - 2f));
        }

        /// <summary>Slate roof with its ridge running north-south; the south gable shows.</summary>
        static void RoofNorthSouth(float x0, float x1, float d0, float d1, float h, float rise)
        {
            float m = (x0 + x1) / 2f;
            Poly(Slate, true, P(x0, d0, h), P(x0, d1, h), P(m, d1, h + rise), P(m, d0, h + rise));
            Poly(SlateDark, true, P(x1, d0, h), P(x1, d1, h), P(m, d1, h + rise), P(m, d0, h + rise));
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
            Block(62f, 84f, 26f, 40f, 24f);
            RoofNorthSouth(62f, 84f, 26f, 40f, 24f, 14f);

            // West tower with battlements, belfry openings, a clock and a slate spire.
            const float tx0 = -26f, tx1 = 0f, td0 = 0f, td1 = 26f, th = 56f;
            Block(tx0, tx1, td0, td1, th, true);
            for (int i = 0; i < 4; i++)
            {
                float a = tx0 + 1f + i * 7f;
                Poly(Stone, true, P(a, td0, th), P(a + 4f, td0, th), P(a + 4f, td0, th + 4f), P(a, td0, th + 4f));
                float b = td0 + 1f + i * 7f;
                Poly(StoneSide, true, P(tx1, b, th), P(tx1, b + 4f, th), P(tx1, b + 4f, th + 4f), P(tx1, b, th + 4f));
            }
            Arch(-13f, td0, 40f, 48f, 6f, Belfry);
            SideArch(tx1, 13f, 40f, 48f, 6f, Belfry);
            Disc(-13f, td0, 30f, 4.5f, Ink, false);
            Disc(-13f, td0, 30f, 3.6f, ClockFace, false);
            Poly(Ink, false, P(-13.4f, td0, 30f), P(-12.6f, td0, 30f), P(-12.6f, td0, 33f), P(-13.4f, td0, 33f));
            Poly(Ink, false, P(-13f, td0, 29.6f), P(-10.5f, td0, 29.6f), P(-10.5f, td0, 30.4f), P(-13f, td0, 30.4f));
            Arch(-13f, td0, 10f, 18f, 5f, Glass);
            var apex = P(-13f, 13f, th + 46f);
            Vector2 s0 = P(tx0 + 3f, td0 + 3f, th), s1 = P(tx1 - 3f, td0 + 3f, th), s2 = P(tx1 - 3f, td1 - 3f, th);
            Poly(SlateDark, true, s1, s2, apex);
            Poly(Slate, true, s0, s1, apex);
            Poly(SlateLight, false, s0, new Vector2((s0.x + s1.x) / 2f - 3f, (s0.y + s1.y) / 2f), apex);
            Bar(apex.x - 0.9f, apex.y - 11f, apex.x + 0.9f, apex.y + 1f, Gold, true);
            Bar(apex.x - 3.6f, apex.y - 8f, apex.x + 3.6f, apex.y - 6.4f, Gold, false);

            // Nave, with tall arched windows between buttresses.
            Block(0f, 92f, 0f, 26f, 26f);
            RoofEastWest(0f, 92f, 0f, 26f, 26f, 16f);
            for (int i = 0; i < 7; i++)
            {
                float cx = 7f + i * 12.5f;
                if (cx > 58f && cx < 88f) continue;
                Arch(cx, 0f, 8f, 18f, 5f, Glass);
            }
            for (int i = 0; i < 8; i++)
            {
                float bx = 1f + i * 12.5f;
                if (bx > 58f && bx < 88f) continue;
                Poly(StoneSide, true, P(bx, -1.5f, 0f), P(bx + 2.5f, -1.5f, 0f), P(bx + 2.5f, -1.5f, 14f), P(bx, -1.5f, 17f));
            }

            // Chancel at the east end, lower, with an east window.
            Block(92f, 112f, 4f, 22f, 21f);
            RoofEastWest(92f, 112f, 4f, 22f, 21f, 11f);
            SideArch(112f, 13f, 6f, 15f, 6f, Glass);

            // South arm of the transept, in front: rose window, the door and two lancets.
            Block(62f, 84f, -16f, 0f, 24f);
            RoofNorthSouth(62f, 84f, -16f, 0f, 24f, 14f);
            Disc(73f, -16f, 29f, 5.6f, Ink, false);
            Disc(73f, -16f, 29f, 4.6f, Glass, false);
            Disc(73f, -16f, 29f, 1.6f, Gold, false);
            Arch(73f, -16f, 0f, 8f, 8f, Door);
            Arch(64.5f, -16f, 8f, 17f, 3.6f, Glass);
            Arch(81.5f, -16f, 8f, 17f, 3.6f, Glass);
        }

        static Texture2D Build()
        {
            Describe();
            int n = Size * Sub;
            var fine = new Color[n * n]; // row 0 at the top
            foreach (var s in _shapes)
            {
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                foreach (var p in s.Points) { minX = Mathf.Min(minX, p.x); minY = Mathf.Min(minY, p.y); maxX = Mathf.Max(maxX, p.x); maxY = Mathf.Max(maxY, p.y); }
                float pad = s.Outlined ? Outline + 0.5f : 0.5f;
                int x0 = Mathf.Max(0, (int)((minX - pad) * Sub)), x1 = Mathf.Min(n - 1, (int)((maxX + pad) * Sub) + 1);
                int y0 = Mathf.Max(0, (int)((minY - pad) * Sub)), y1 = Mathf.Min(n - 1, (int)((maxY + pad) * Sub) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var q = new Vector2((x + 0.5f) / Sub, (y + 0.5f) / Sub);
                        if (Inside(s.Points, q)) fine[y * n + x] = s.Colour;
                        else if (s.Outlined && EdgeDistance(s.Points, q) < Outline) fine[y * n + x] = Ink;
                        else continue;
                        fine[y * n + x].a = 1f;
                    }
            }
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float r = 0f, g = 0f, b = 0f, a = 0f;
                    for (int sy = 0; sy < Sub; sy++)
                        for (int sx = 0; sx < Sub; sx++)
                        {
                            var c = fine[(y * Sub + sy) * n + x * Sub + sx];
                            r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                        }
                    pixels[(Size - 1 - y) * Size + x] = a > 0f ? new Color(r / a, g / a, b / a, a / (Sub * Sub)) : new Color(0f, 0f, 0f, 0f);
                }
            var tex = new Texture2D(Size, Size) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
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
