using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>
    /// Collects flat shapes (boxes, rounded boxes, discs and small pictures, in the HUD's canvas units) and paints them
    /// into one picture, so that something made of thousands of pieces costs a single draw afterwards. It blends the way
    /// the screen does (in linear light when the project does), so the result matches drawing the pieces one by one.
    /// </summary>
    public class ShapePainter
    {
        enum Kind : byte { Box, Rounded, Disc, Picture }

        class Texels
        {
            public Color32[] Pixels;
            public int Width, Height;
            public bool Repeat;
        }

        struct Shape
        {
            public Kind Kind;
            public float X, Y, W, H, LeanX, LeanY, Radius;
            public float R, G, B, A;     // the tint, in the space it's blended in
            public Texels Texels;
            public Rect Uv;              // the part of the picture used, from its bottom left
        }

        readonly List<Shape> _shapes = new List<Shape>();
        readonly Dictionary<Texture2D, Texels> _texels = new Dictionary<Texture2D, Texels>();
        readonly bool _linear = QualitySettings.activeColorSpace == ColorSpace.Linear;

        public int Count => _shapes.Count;

        /// <summary>A plain box. leanX moves it across for each unit down, leanY down for each unit across (slanted walls).</summary>
        public void Box(Rect r, Color color, float leanX = 0f, float leanY = 0f) => Add(Kind.Box, r, color, 0f, leanX, leanY);
        public void Rounded(Rect r, Color color, float radius) => Add(Kind.Rounded, r, color, Mathf.Min(radius, Mathf.Min(r.width, r.height) / 2f));
        public void Disc(Rect r, Color color) => Add(Kind.Disc, r, color);

        public void Picture(Rect r, Texture2D picture, Rect uv, Color color)
        {
            if (!_texels.TryGetValue(picture, out var texels))
                _texels[picture] = texels = new Texels
                {
                    Pixels = picture.GetPixels32(), Width = picture.width, Height = picture.height, Repeat = picture.wrapMode == TextureWrapMode.Repeat,
                };
            Add(Kind.Picture, r, color, texels: texels, uv: uv);
        }

        void Add(Kind kind, Rect r, Color color, float radius = 0f, float leanX = 0f, float leanY = 0f, Texels texels = null, Rect uv = default)
        {
            if (r.width <= 0f || r.height <= 0f || color.a <= 0f) return;
            if (_linear) color = color.linear;
            _shapes.Add(new Shape
            {
                Kind = kind, X = r.x, Y = r.y, W = r.width, H = r.height, LeanX = leanX, LeanY = leanY, Radius = radius,
                R = color.r, G = color.g, B = color.b, A = Mathf.Clamp01(color.a), Texels = texels, Uv = uv,
            });
        }

        const int BandRows = 64;

        /// <summary>Paints everything, in the order it was added, on a clear picture this many pixels across and down, at
        /// `scale` pixels to a canvas unit.</summary>
        public Texture2D Paint(int width, int height, float scale)
        {
            var pixels = new Color32[width * height];
            var toLight = new float[256];
            for (int i = 0; i < 256; i++) toLight[i] = _linear ? Mathf.GammaToLinearSpace(i / 255f) : i / 255f;
            var toByte = new byte[FromLightSteps + 1];
            for (int i = 0; i <= FromLightSteps; i++)
            {
                float v = i / (float)FromLightSteps;
                toByte[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(_linear ? Mathf.LinearToGammaSpace(v) : v) * 255f);
            }
            var shapes = _shapes.ToArray();
            // In bands across the picture, each on its own core.
            Parallel.For(0, (height + BandRows - 1) / BandRows, band =>
            {
                int top = band * BandRows, bottom = Mathf.Min(height, top + BandRows);
                var light = new float[width * (bottom - top) * 4]; // premultiplied
                for (int i = 0; i < shapes.Length; i++) PaintShape(ref shapes[i], light, width, top, bottom, scale, toLight);
                for (int y = top; y < bottom; y++)
                {
                    int from = (y - top) * width * 4, to = (height - 1 - y) * width; // (textures start at the bottom)
                    for (int x = 0; x < width; x++, from += 4)
                    {
                        float a = light[from + 3];
                        if (a <= 0f) continue;
                        float k = FromLightSteps / a;
                        pixels[to + x] = new Color32(toByte[Step(light[from] * k)], toByte[Step(light[from + 1] * k)], toByte[Step(light[from + 2] * k)],
                            (byte)(Mathf.Min(a, 1f) * 255f + 0.5f));
                    }
                }
            });
            var picture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset,
            };
            picture.SetPixels32(pixels);
            picture.Apply(false, true); // (the copy in main memory isn't needed any more)
            return picture;
        }

        const int FromLightSteps = 16383;
        static int Step(float v) => v >= FromLightSteps ? FromLightSteps : (int)(v + 0.5f);

        static void PaintShape(ref Shape s, float[] light, int width, int top, int bottom, float scale, float[] toLight)
        {
            float x0 = s.X * scale, y0 = s.Y * scale, w = s.W * scale, h = s.H * scale;
            // How far it reaches, slant included.
            float acrossBy = s.LeanX * h, downBy = s.LeanY * w;
            float yMin = y0 + Mathf.Min(0f, downBy), yMax = y0 + h + Mathf.Max(0f, downBy);
            if (yMax <= top || yMin >= bottom) return;
            int fromY = Mathf.Max(top, Mathf.FloorToInt(yMin)), toY = Mathf.Min(bottom, Mathf.CeilToInt(yMax));
            int fromX = Mathf.Max(0, Mathf.FloorToInt(x0 + Mathf.Min(0f, acrossBy))), toX = Mathf.Min(width, Mathf.CeilToInt(x0 + w + Mathf.Max(0f, acrossBy)));
            for (int py = fromY; py < toY; py++)
            {
                int at = ((py - top) * width + fromX) * 4;
                // A plain row (all one colour, nothing slanted, no corners in it) can be filled straight across.
                float down = py + 0.5f - y0;
                if (s.LeanX == 0f && s.LeanY == 0f && w >= 1f && (s.Kind == Kind.Box || s.Kind == Kind.Rounded && down >= s.Radius * scale && down <= h - s.Radius * scale))
                {
                    float solid = Cover(down, h) * s.A;
                    if (solid <= 0f) continue;
                    float over = 1f - solid, sr = s.R * solid, sg = s.G * solid, sb = s.B * solid;
                    for (int px = fromX; px < toX; px++, at += 4)
                    {
                        float across = px + 0.5f - x0;
                        if (across < 0f || across >= w) continue;
                        light[at] = sr + light[at] * over;
                        light[at + 1] = sg + light[at + 1] * over;
                        light[at + 2] = sb + light[at + 2] * over;
                        light[at + 3] = solid + light[at + 3] * over;
                    }
                    continue;
                }
                for (int px = fromX; px < toX; px++, at += 4)
                {
                    // Where this pixel is on the shape, before any slant.
                    float lx = px + 0.5f - x0, ly = py + 0.5f - y0;
                    if (s.LeanX != 0f) lx -= s.LeanX * ly;
                    else if (s.LeanY != 0f) ly -= s.LeanY * lx;
                    float a = Cover(lx, w) * Cover(ly, h);
                    if (a <= 0f) continue;
                    float r = s.R, g = s.G, b = s.B;
                    if (s.Kind == Kind.Rounded) a *= RoundedAt(lx / scale, ly / scale, s.W, s.H, s.Radius);
                    else if (s.Kind == Kind.Disc) a *= DiscAt(lx, ly, w, h);
                    else if (s.Kind == Kind.Picture) a *= PictureAt(ref s, lx / w, ly / h, 1f / w, 1f / h, toLight, ref r, ref g, ref b);
                    a *= s.A;
                    if (a <= 0f) continue;
                    float keep = 1f - a;
                    light[at] = r * a + light[at] * keep;
                    light[at + 1] = g * a + light[at + 1] * keep;
                    light[at + 2] = b * a + light[at + 2] * keep;
                    light[at + 3] = a + light[at + 3] * keep;
                }
            }
        }

        /// <summary>A pixel's in if its middle is, as on the screen; something thinner than a pixel counts for the part it covers,
        /// so fine lines don't come and go.</summary>
        static float Cover(float middle, float size) =>
            size >= 1f ? (middle >= 0f && middle < size ? 1f : 0f)
            : Mathf.Max(0f, Mathf.Min(size, middle + 0.5f) - Mathf.Max(0f, middle - 0.5f));

        /// <summary>The same soft corner as PlaceholderArt.RoundedTexture.</summary>
        static float RoundedAt(float x, float y, float w, float h, float radius)
        {
            float dx = x < radius ? radius - x : x > w - radius ? x - w + radius : 0f;
            float dy = y < radius ? radius - y : y > h - radius ? y - h + radius : 0f;
            return dx <= 0f || dy <= 0f ? 1f : Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
        }

        static float DiscAt(float x, float y, float w, float h)
        {
            float nx = x / w * 2f - 1f, ny = y / h * 2f - 1f;
            return Mathf.Clamp01((1f - Mathf.Sqrt(nx * nx + ny * ny)) * Mathf.Min(w, h) * 0.5f + 0.5f);
        }

        /// <summary>The picture's colour here, tinted: blended between its pixels, or averaged when it's drawn smaller than it is.</summary>
        static float PictureAt(ref Shape s, float x, float y, float stepX, float stepY, float[] toLight, ref float r, ref float g, ref float b)
        {
            var t = s.Texels;
            float u = (s.Uv.x + x * s.Uv.width) * t.Width, v = (s.Uv.y + (1f - y) * s.Uv.height) * t.Height;
            float du = Mathf.Abs(stepX * s.Uv.width * t.Width), dv = Mathf.Abs(stepY * s.Uv.height * t.Height);
            float sumR = 0f, sumG = 0f, sumB = 0f, sumA = 0f, sum = 0f;
            void Take(int tx, int ty, float weight)
            {
                if (weight <= 0f) return;
                tx = t.Repeat ? ((tx % t.Width) + t.Width) % t.Width : Mathf.Clamp(tx, 0, t.Width - 1);
                ty = t.Repeat ? ((ty % t.Height) + t.Height) % t.Height : Mathf.Clamp(ty, 0, t.Height - 1);
                var c = t.Pixels[ty * t.Width + tx];
                float a = c.a / 255f * weight;
                sumR += toLight[c.r] * a; sumG += toLight[c.g] * a; sumB += toLight[c.b] * a; sumA += a; sum += weight;
            }
            if (du <= 1.05f && dv <= 1.05f)
            {
                int tx = Mathf.FloorToInt(u - 0.5f), ty = Mathf.FloorToInt(v - 0.5f);
                float fx = u - 0.5f - tx, fy = v - 0.5f - ty;
                Take(tx, ty, (1f - fx) * (1f - fy)); Take(tx + 1, ty, fx * (1f - fy));
                Take(tx, ty + 1, (1f - fx) * fy); Take(tx + 1, ty + 1, fx * fy);
            }
            else
            {
                float halfU = Mathf.Max(du, 1f) / 2f, halfV = Mathf.Max(dv, 1f) / 2f;
                for (int ty = Mathf.FloorToInt(v - halfV); ty < v + halfV; ty++)
                    for (int tx = Mathf.FloorToInt(u - halfU); tx < u + halfU; tx++)
                        Take(tx, ty, (Mathf.Min(tx + 1, u + halfU) - Mathf.Max(tx, u - halfU)) * (Mathf.Min(ty + 1, v + halfV) - Mathf.Max(ty, v - halfV)));
            }
            if (sumA <= 0f) return 0f;
            r *= sumR / sumA; g *= sumG / sumA; b *= sumB / sumA;
            return sumA / sum;
        }
    }
}
