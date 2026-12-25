using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>The ground finishes the town map is paved with, one small repeating texture each.</summary>
    public enum Paving { Slabs, Flags, Plaza, Cobbles, Brick, Concrete }

    /// <summary>
    /// Small repeating textures for the open ground between buildings on the town map, made at startup so no
    /// image files are needed: square slabs in the town, smaller flags in the suburbs, a chequer of big stone
    /// squares in the town-centre plazas, cobbles in the Old Quarter, red brick at the University and big
    /// concrete slabs in the industrial Southbank. Draw them tiled (one texel to one map pixel).
    /// </summary>
    public static class PavingArt
    {
        static readonly Texture2D[] Cache = new Texture2D[6];

        public static Texture2D Get(Paving kind)
        {
            int i = (int)kind;
            if (Cache[i] == null) Cache[i] = Build(kind);
            return Cache[i];
        }

        static float Noise(int x, int y)
        {
            uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ 0x9E3779B9u;
            h ^= h >> 13; h *= 0x5BD1E995u; h ^= h >> 15;
            return (h & 0xffff) / 65535f;
        }

        static Texture2D Build(Paving kind)
        {
            int w, h;
            switch (kind)
            {
                case Paving.Slabs: w = h = 48; break;
                case Paving.Flags: w = h = 40; break;
                case Paving.Plaza: w = h = 64; break;
                case Paving.Cobbles: w = 24; h = 16; break;
                case Paving.Brick: w = 16; h = 16; break;
                default: w = h = 64; break;
            }
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = Pixel(kind, x, h - 1 - y); // y down, as the map is drawn
            var tex = new Texture2D(w, h) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.DontUnloadUnusedAsset };
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Color Tone(Color c, float t) => new Color(c.r + t, c.g + t, c.b + t, 1f);

        static Color Pixel(Paving kind, int x, int y)
        {
            switch (kind)
            {
                case Paving.Slabs:
                {
                    // 12 px square slabs, each a shade apart, with thin joints.
                    var c = new Color(0.93f, 0.92f, 0.88f);
                    int sx = x / 12, sy = y / 12;
                    if (x % 12 == 0 || y % 12 == 0) return Tone(c, -0.06f);
                    return Tone(c, (Noise(sx, sy) - 0.5f) * 0.035f);
                }
                case Paving.Flags:
                {
                    // Smaller warm flags laid in rows that stagger.
                    var c = new Color(0.94f, 0.92f, 0.86f);
                    int row = y / 8, off = (row % 2) * 5, fx = (x + off) % 10;
                    if (y % 8 == 0 || fx == 0) return Tone(c, -0.055f);
                    return Tone(c, (Noise((x + off) / 10, row) - 0.5f) * 0.03f);
                }
                case Paving.Plaza:
                {
                    // Big stone squares in a soft chequer, with a darker band every other row of squares.
                    var c = new Color(0.92f, 0.9f, 0.85f);
                    int sx = x / 16, sy = y / 16;
                    if (x % 16 == 0 || y % 16 == 0) return Tone(c, -0.07f);
                    float t = ((sx + sy) % 2 == 0) ? 0.012f : -0.03f;
                    if ((x % 16 == 1 || y % 16 == 1)) t += 0.02f; // a lit edge
                    return Tone(c, t);
                }
                case Paving.Cobbles:
                {
                    // Small rounded setts in staggered rows: dark joints, a lit top-left on each stone.
                    var c = new Color(0.84f, 0.79f, 0.7f);
                    int row = y / 4, off = (row % 2) * 3, cx = (x + off) % 6, cy = y % 4;
                    if (cy == 0 || cx == 0) return Tone(c, -0.1f);
                    bool corner = (cx == 1 || cx == 5) && (cy == 1 || cy == 3);
                    if (corner) return Tone(c, -0.05f);
                    float t = (Noise((x + off) / 6, row) - 0.5f) * 0.06f;
                    if (cy == 1 || cx == 1) t += 0.03f;
                    return Tone(c, t);
                }
                case Paving.Brick:
                {
                    // Warm red brick paving in a stretcher bond.
                    var c = new Color(0.86f, 0.72f, 0.64f);
                    int row = y / 4, off = (row % 2) * 4, bx = (x + off) % 8;
                    if (y % 4 == 0 || bx == 0) return new Color(0.9f, 0.86f, 0.8f);
                    return Tone(c, (Noise((x + off) / 8, row) - 0.5f) * 0.06f);
                }
                default:
                {
                    // Big concrete slabs with saw-cut joints and the odd stain.
                    var c = new Color(0.84f, 0.84f, 0.82f);
                    if (x % 32 == 0 || y % 32 == 0) return Tone(c, -0.08f);
                    float t = (Noise(x / 32, y / 32) - 0.5f) * 0.03f + (Noise(x, y) - 0.5f) * 0.015f;
                    float dx = x - 44f, dy = y - 18f;
                    if (dx * dx + dy * dy < 30f) t -= 0.035f; // an oil stain
                    return Tone(c, t);
                }
            }
        }
    }
}
