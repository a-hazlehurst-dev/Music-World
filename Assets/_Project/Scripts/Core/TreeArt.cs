using UnityEngine;

namespace MusicWorld.Core
{
    public enum TreeKind { Round, Oval, Conifer }

    /// <summary>
    /// Trees for the town map, made at startup: a leafy crown built from overlapping rounded clumps (or a
    /// conifer's stacked tiers), lit from the top left with soft leaf bumps, outlined in dark green, on a short
    /// trunk, so they stand up from the ground in the same view as the buildings. 48 x 56 px; the trunk's foot
    /// is at Foot (from the top-left).
    /// </summary>
    public static class TreeArt
    {
        public const int Width = 48, Height = 56;
        public static readonly Vector2 Foot = new Vector2(24f, 52f);
        const int Sub = 4;

        static readonly Texture2D[] Cache = new Texture2D[3];

        public static Texture2D Get(TreeKind kind)
        {
            int i = (int)kind;
            if (Cache[i] == null) Cache[i] = Build(kind);
            return Cache[i];
        }

        static readonly Vector3[] RoundBlobs = { new Vector3(24, 22, 14), new Vector3(15, 27, 10), new Vector3(33, 27, 10), new Vector3(24, 32, 11), new Vector3(19, 16, 9), new Vector3(30, 17, 8) };
        static readonly Vector3[] OvalBlobs = { new Vector3(24, 14, 8), new Vector3(24, 24, 10), new Vector3(24, 34, 10), new Vector3(20, 20, 7), new Vector3(28, 28, 7) };
        static readonly Vector3[] Tiers = { new Vector3(6, 8, 16), new Vector3(14, 12, 18), new Vector3(23, 15, 20) }; // apex y, half width, height

        static readonly Color Leaf = new Color(0x5D / 255f, 0xBB / 255f, 0x82 / 255f);
        static readonly Color InkC = new Color(0x3D / 255f, 0x43 / 255f, 0x57 / 255f);
        static readonly Color CreamC = new Color(0xFB / 255f, 0xF5 / 255f, 0xEA / 255f);
        static readonly Color Trunk = new Color(0.52f, 0.38f, 0.28f), TrunkDark = new Color(0.36f, 0.26f, 0.2f);

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static Texture2D Build(TreeKind kind)
        {
            Color baseC = Color.Lerp(Leaf, InkC, 0.12f), hi = Color.Lerp(Leaf, CreamC, 0.28f);
            Color dk = Color.Lerp(Leaf, InkC, 0.42f), outline = Color.Lerp(Leaf, InkC, 0.6f);
            var px = new Color[Width * Height];
            for (int Y = 0; Y < Height; Y++)
                for (int X = 0; X < Width; X++)
                {
                    float r = 0f, g = 0f, b = 0f; int n = 0;
                    for (int sy = 0; sy < Sub; sy++)
                        for (int sx = 0; sx < Sub; sx++)
                        {
                            float x = X + (sx + 0.5f) / Sub, y = Y + (sy + 0.5f) / Sub;
                            if (!Sample(kind, x, y, baseC, hi, dk, outline, out var c)) continue;
                            r += c.r; g += c.g; b += c.b; n++;
                        }
                    px[(Height - 1 - Y) * Width + X] = n > 0 ? new Color(r / n, g / n, b / n, n / (float)(Sub * Sub)) : new Color(0f, 0f, 0f, 0f);
                }
            var tex = new Texture2D(Width, Height) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static bool Sample(TreeKind kind, float x, float y, Color baseC, Color hi, Color dk, Color outline, out Color c)
        {
            c = default;
            bool found = false;
            if (kind == TreeKind.Conifer)
            {
                float best = float.MaxValue; Vector3 tier = Tiers[0];
                foreach (var t in Tiers)
                {
                    float d;
                    if (y >= t.x && y <= t.x + t.z) d = Mathf.Max(Mathf.Abs(x - 24f) - t.y * (y - t.x) / t.z, y - (t.x + t.z));
                    else d = Mathf.Min(Mathf.Abs(y - t.x), Mathf.Abs(y - t.x - t.z)) + Mathf.Max(0f, Mathf.Abs(x - 24f) - t.y);
                    if (d < best) { best = d; tier = t; }
                }
                if (best <= 0f)
                {
                    float u = (x - 24f) / Mathf.Max(1f, tier.y * (y - tier.x) / tier.z + 0.01f), v = (y - tier.x) / tier.z;
                    float l = 0.5f - 0.45f * u + 0.25f * (1f - v);
                    c = Color.Lerp(dk, baseC, Smooth(0.1f, 0.6f, l));
                    c = Color.Lerp(c, hi, Smooth(0.75f, 1.1f, l) * 0.8f);
                    if (v > 0.82f) c = Color.Lerp(c, dk, 0.6f);
                    if (best > -0.9f) c = outline;
                    found = true;
                }
            }
            else
            {
                var blobs = kind == TreeKind.Round ? RoundBlobs : OvalBlobs;
                float best = float.MaxValue, depth = float.MinValue; Vector3 sel = default; bool inside = false;
                foreach (var bl in blobs)
                {
                    float dist = Mathf.Sqrt((x - bl.x) * (x - bl.x) + (y - bl.y) * (y - bl.y));
                    best = Mathf.Min(best, dist - bl.z);
                    if (bl.z - dist > 0f && bl.z - dist > depth) { depth = bl.z - dist; sel = bl; inside = true; }
                }
                if (best <= 0f && inside)
                {
                    float nx = (x - sel.x) / sel.z, ny = (y - sel.y) / sel.z;
                    float l = 0.5f + 0.5f * (nx * 0.6f + ny * 0.75f) * -1f;
                    c = Color.Lerp(dk, baseC, Smooth(0.15f, 0.55f, l));
                    c = Color.Lerp(c, hi, Smooth(0.7f, 1f, l) * 0.85f);
                    // Leaf clumps: small soft bumps lit on their upper left.
                    float gx = x / 5f, gy = y / 5f, fx = gx - Mathf.Floor(gx) - 0.5f, fy = gy - Mathf.Floor(gy) - 0.5f;
                    float bump = -(fx * 0.7f + fy * 0.7f) * (1f - Mathf.Min(1f, Mathf.Sqrt(fx * fx + fy * fy) * 1.6f));
                    c = Color.Lerp(c, bump > 0f ? hi : dk, Mathf.Min(0.35f, Mathf.Abs(bump) * 0.9f));
                    if (Mathf.Sqrt((x - sel.x) * (x - sel.x) + (y - sel.y) * (y - sel.y)) > sel.z - 0.9f) c = Color.Lerp(c, dk, 0.6f);
                    if (best > -1.1f) c = outline;
                    found = true;
                }
            }
            if (!found && Mathf.Abs(x - 24f) < 2.2f && y > 34f && y <= Height - 4f)
            {
                c = x < 24.6f ? Trunk : TrunkDark;
                if (Mathf.Abs(x - 24f) > 1.4f) c = Color.Lerp(TrunkDark, InkC, 0.3f);
                found = true;
            }
            return found;
        }
    }
}
