using UnityEngine;

namespace MusicWorld.Core
{
    public enum BoatKind { Cruiser, Fishing, Sail, Cargo }

    /// <summary>
    /// Boats for the town map, in the same view as the buildings, made at startup: a hull whose side shows
    /// below the deck, a planked or moulded deck lit from the top left, and a cabin, wheelhouse or mast and furled
    /// sail on top, all outlined. A motor cruiser (white with a blue stripe), a red fishing boat with crates on
    /// deck, and a blue sailing boat. 96 x 44 px, bow to the right.
    /// </summary>
    public static class BoatArt
    {
        public const int Width = 96, Height = 44;
        const int Sub = 4;
        static readonly Texture2D[] Cache = new Texture2D[4];
        static readonly Color InkC = new Color(0.24f, 0.26f, 0.34f), CreamC = new Color(0.98f, 0.96f, 0.92f);

        public static Texture2D Get(BoatKind kind)
        {
            int i = (int)kind;
            if (Cache[i] == null) Cache[i] = Build(kind);
            return Cache[i];
        }

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>The hull's half-width along its length: a squared-off stern at x 6, a rounded bow to a point at x 92.</summary>
        static float Half(float x)
        {
            if (x < 6f || x > 92f) return -1f;
            float w = 13f;
            if (x < 10f) w = 13f - (10f - x) * (10f - x) * 0.35f;
            if (x > 58f) w = 13f * Mathf.Sqrt(Mathf.Max(0f, 1f - ((x - 58f) / 34f) * ((x - 58f) / 34f)));
            return w;
        }

        static float HullDistance(float x, float y, float cy, float shrink = 0f)
        {
            float h = Half(x);
            return h < 0f ? 5f : Mathf.Abs(y - cy) - (h - shrink);
        }

        static float RoundBox(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            float cx = (x0 + x1) / 2f, cy = (y0 + y1) / 2f, hx = (x1 - x0) / 2f - r, hy = (y1 - y0) / 2f - r;
            float dx = Mathf.Abs(x - cx) - hx, dy = Mathf.Abs(y - cy) - hy;
            if (dx > 0f || dy > 0f) return Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) - r;
            return Mathf.Max(dx, dy) - r;
        }

        static bool Sample(BoatKind kind, float x, float y, out Color col)
        {
            col = default;
            bool any = false;
            Color hull = kind == BoatKind.Cruiser ? new Color(0.97f, 0.97f, 0.98f) : kind == BoatKind.Fishing ? new Color(0.86f, 0.36f, 0.32f)
                : kind == BoatKind.Cargo ? new Color(0.27f, 0.36f, 0.5f) : new Color(0.36f, 0.5f, 0.72f);
            Color deck = kind == BoatKind.Cruiser ? new Color(0.9f, 0.86f, 0.78f) : kind == BoatKind.Fishing ? new Color(0.78f, 0.66f, 0.5f)
                : kind == BoatKind.Cargo ? new Color(0.58f, 0.4f, 0.38f) : new Color(0.84f, 0.7f, 0.52f);
            // The hull's side, showing below the deck.
            float ds = HullDistance(x, y, 23f);
            if (ds <= 0f)
            {
                col = Color.Lerp(hull, InkC, 0.15f + 0.3f * Smooth(0.5f, 1f, (y - 14f) / 22f));
                if (kind == BoatKind.Cruiser && Mathf.Abs(y - (23f + Half(x) - 3f)) < 1.2f) col = new Color(0.3f, 0.5f, 0.75f);
                if (kind == BoatKind.Cargo && y > 23f + Half(x) - 3.5f) col = new Color(0.72f, 0.3f, 0.28f); // red below the waterline
                if (ds > -1.1f) col = Color.Lerp(hull, InkC, 0.65f);
                any = true;
            }
            // The deck.
            float dd = HullDistance(x, y, 19.5f, 1.5f);
            if (dd <= 0f)
            {
                col = deck;
                if (kind != BoatKind.Cruiser && kind != BoatKind.Cargo && ((int)y) % 3 == 0) col = Color.Lerp(deck, InkC, 0.1f); // planks
                col = Color.Lerp(col, CreamC, 0.15f * Smooth(0f, 1f, (22f - y) / 10f));
                if (dd > -1f) col = kind != BoatKind.Cruiser ? Color.Lerp(hull, InkC, 0.35f) : new Color(0.82f, 0.84f, 0.88f);
                any = true;
            }
            var glass = new Color(0.24f, 0.32f, 0.46f);
            switch (kind)
            {
                case BoatKind.Cruiser:
                {
                    float c = RoundBox(x, y, 30f, 11f, 64f, 27f, 5f);
                    if (c <= 0f)
                    {
                        col = y < 23f ? new Color(0.99f, 0.99f, 1f) : new Color(0.86f, 0.88f, 0.92f);
                        if (y >= 23f && y <= 26f && x > 34f && x < 60f) col = glass;
                        if (c > -1.1f) col = new Color(0.6f, 0.63f, 0.7f);
                    }
                    float w = RoundBox(x, y, 62f, 14f, 72f, 22f, 3f);
                    if (w <= 0f) col = w < -1f ? new Color(0.3f, 0.38f, 0.52f) : new Color(0.6f, 0.63f, 0.7f); // windscreen
                    break;
                }
                case BoatKind.Cargo:
                {
                    // The bridge at the stern, then rows of containers stacked along the deck.
                    float c = RoundBox(x, y, 9f, 6f, 24f, 27f, 2f);
                    if (c <= 0f)
                    {
                        col = y < 13f ? new Color(0.99f, 0.99f, 1f) : new Color(0.86f, 0.88f, 0.92f);
                        if (y >= 13f && y <= 16f && x > 11f && x < 22f) col = glass;
                        if (c > -1.1f) col = new Color(0.55f, 0.58f, 0.65f);
                        any = true;
                    }
                    if (RoundBox(x, y, 14f, 2f, 18f, 8f, 1f) <= 0f) { col = new Color(0.85f, 0.32f, 0.28f); any = true; } // funnel
                    Color[] boxes = { new Color(0.9f, 0.45f, 0.35f), new Color(0.35f, 0.6f, 0.75f), new Color(0.95f, 0.78f, 0.35f), new Color(0.45f, 0.7f, 0.5f) };
                    for (int b = 0; b < 6; b++)
                        for (int r = 0; r < 2; r++)
                        {
                            float bx = 27f + b * 8.8f, by = 11f + r * 8f;
                            float cb = RoundBox(x, y, bx, by, bx + 8.4f, by + 7.6f, 0.8f);
                            if (cb > 0f) continue;
                            var bc = boxes[(b * 3 + r * 5) % boxes.Length];
                            col = y < by + 2.6f ? Color.Lerp(bc, CreamC, 0.25f) : Color.Lerp(bc, InkC, ((int)x) % 2 == 0 ? 0.2f : 0.08f); // lit top, ribbed side
                            if (cb > -0.8f) col = Color.Lerp(bc, InkC, 0.5f);
                        }
                    break;
                }
                case BoatKind.Fishing:
                {
                    float c = RoundBox(x, y, 18f, 10f, 40f, 26f, 3f);
                    if (c <= 0f)
                    {
                        col = y < 22f ? new Color(0.96f, 0.95f, 0.9f) : new Color(0.84f, 0.83f, 0.8f);
                        if (y >= 22f && y <= 25f && x > 21f && x < 37f) col = glass;
                        if (c > -1.1f) col = new Color(0.5f, 0.48f, 0.46f);
                    }
                    if (RoundBox(x, y, 52f, 15f, 58f, 20f, 1.5f) <= 0f) col = new Color(0.95f, 0.75f, 0.3f); // crates
                    if (RoundBox(x, y, 60f, 22f, 66f, 27f, 1.5f) <= 0f) col = new Color(0.3f, 0.55f, 0.75f);
                    if (RoundBox(x, y, 68f, 16f, 74f, 21f, 1.5f) <= 0f) col = new Color(0.95f, 0.75f, 0.3f);
                    break;
                }
                default:
                {
                    bool sail = Mathf.Abs(y - 19.5f) < 2.2f && x > 20f && x < 62f;
                    float c = RoundBox(x, y, 30f, 13f, 48f, 26f, 4f);
                    if (c <= 0f && !sail) col = c < -1f ? new Color(0.95f, 0.95f, 0.97f) : new Color(0.6f, 0.63f, 0.7f);
                    if (sail) col = y < 19.8f ? new Color(0.97f, 0.96f, 0.92f) : new Color(0.85f, 0.84f, 0.82f); // furled sail on the boom
                    if ((x - 62f) * (x - 62f) + (y - 19.5f) * (y - 19.5f) < 9f) col = new Color(0.4f, 0.32f, 0.26f); // the mast
                    break;
                }
            }
            return any;
        }

        static Texture2D Build(BoatKind kind)
        {
            var px = new Color[Width * Height];
            for (int Y = 0; Y < Height; Y++)
                for (int X = 0; X < Width; X++)
                {
                    float r = 0f, g = 0f, b = 0f; int n = 0;
                    for (int sy = 0; sy < Sub; sy++)
                        for (int sx = 0; sx < Sub; sx++)
                            if (Sample(kind, X + (sx + 0.5f) / Sub, Y + (sy + 0.5f) / Sub, out var c)) { r += c.r; g += c.g; b += c.b; n++; }
                    px[(Height - 1 - Y) * Width + X] = n > 0 ? new Color(r / n, g / n, b / n, n / (float)(Sub * Sub)) : new Color(0f, 0f, 0f, 0f);
                }
            var tex = new Texture2D(Width, Height) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
