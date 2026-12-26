using System.Collections.Generic;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// Generates the flat vector shapes the game is drawn with, at runtime, so no image files are needed.
    /// Sizes are in world units, and 1 unit = 1 tile (128 px at PPU 128), matching the tile sheets.
    /// </summary>
    public static class PlaceholderArt
    {
        const int Res = 128;

        static Sprite _square;
        static Sprite _circle;
        static Sprite _ring;
        static Sprite _thickRing;
        static Sprite _halfCircle;
        static Sprite _heart, _walker, _beard, _sideHair;
        static Texture2D _briefcase, _townHall, _car, _calendarIcon, _homeIcon, _restIcon, _bandIcon;
        static Sprite _wedgeUpper, _wedgeLower;
        static Sprite _triangle, _coneFill, _coneWave;
        static Texture2D _white;
        static Material _unlit;
        static readonly Dictionary<float, Sprite> RoundedByRadius = new Dictionary<float, Sprite>();
        static readonly Dictionary<int, Texture2D> RoundedTextures = new Dictionary<int, Texture2D>();

        public static Sprite Square => _square != null ? _square : (_square = MakeSquare());
        public static Sprite Circle => _circle != null ? _circle : (_circle = MakeShape(Res, Res, (x, y) => Disc(x, y, 0f)));
        /// <summary>Thin ring (range indicator).</summary>
        public static Sprite Ring => _ring != null ? _ring : (_ring = MakeShape(256, 256, (x, y) => Disc(x, y, 0.965f)));

        /// <summary>Thick ring (the busker's pitch marked on the paving).</summary>
        public static Sprite ThickRing => _thickRing != null ? _thickRing : (_thickRing = MakeShape(256, 256, (x, y) => Disc(x, y, 0.86f)));

        /// <summary>Top half of a circle, flat edge at the bottom (hair, awning scallops).</summary>
        public static Sprite HalfCircle => _halfCircle != null ? _halfCircle
            : (_halfCircle = MakeShape(Res, Res / 2, (x, y) => Disc(x, y * 0.5f + 0.5f, 0f), new Vector2(0.5f, 0f)));

        /// <summary>A bass note's cone of sound pointing right, its tip in the middle of the picture and its reach half the width:
        /// solid along the middle, fading out to either side as the hit does.</summary>
        public static Sprite ConeFill => _coneFill != null ? _coneFill : (_coneFill = MakeShape(256, 256, (x, y) => Cone(x, y, 0f)));
        /// <summary>One wave of that sound: the curved strip at the front of the cone.</summary>
        public static Sprite ConeWave => _coneWave != null ? _coneWave : (_coneWave = MakeShape(256, 256, (x, y) => Cone(x, y, 0.94f)));

        static float Cone(float x, float y, float inner)
        {
            if (x <= 0f) return 0f;
            float off = Mathf.Atan2(Mathf.Abs(y), x) * Mathf.Rad2Deg / Music.SoundCone.HalfAngle;
            return off >= 1f ? 0f : Disc(x, y, inner) * Mathf.Lerp(1f, 0.25f, off) * Mathf.Clamp01((1f - off) * 12f);
        }

        public static Sprite Heart => _heart != null ? _heart : (_heart = MakeShape(Res, Res, HeartShape));

        /// <summary>How many head widths across the beard and side hair pictures are: draw them that much bigger, centred on the head.</summary>
        public const float HeadPictureScale = 1.25f;

        /// <summary>A beard that follows the jaw: sideburns down from the hair, joining under the mouth, with the face left clear.</summary>
        public static Sprite Beard => _beard != null ? _beard : (_beard = MakeShape(Res, Res, BeardShape));

        /// <summary>The hair left round the sides of a bald head, close to it, tapering up to the temples.</summary>
        public static Sprite SideHair => _sideHair != null ? _sideHair : (_sideHair = MakeShape(Res, Res, SideHairShape));

        /// <summary>A person walking, side on, mid-stride (the walk choice when travelling on the map).</summary>
        public static Sprite Walker => _walker != null ? _walker : (_walker = MakeShape(Res, Res, WalkerShape));

        /// <summary>A brown leather briefcase with a gold clasp, in full colour (the Job Centre's map pin).</summary>
        public static Texture2D Briefcase => _briefcase != null ? _briefcase : (_briefcase = MakePicture(Res, Res, BriefcasePixel));

        /// <summary>A wall calendar with red binding, rings and a day ringed in coral (the map's Calendar button).</summary>
        public static Texture2D CalendarIcon => _calendarIcon != null ? _calendarIcon : (_calendarIcon = MakePicture(Res, Res, CalendarPixel));

        /// <summary>A little house with a tiled roof, a chimney, a door and a lit window (the map's Go home button).</summary>
        public static Texture2D HomeIcon => _homeIcon != null ? _homeIcon : (_homeIcon = MakePicture(Res, Res, HomePixel));

        /// <summary>A crescent moon with a star and a sleepy "z" (the map's Rest button).</summary>
        public static Texture2D RestIcon => _restIcon != null ? _restIcon : (_restIcon = MakePicture(Res, Res, RestPixel));

        /// <summary>Three people side by side, the middle one in front (the map's band button).</summary>
        public static Texture2D BandIcon => _bandIcon != null ? _bandIcon : (_bandIcon = MakePicture(Res, Res, BandPixel));

        /// <summary>A columned town hall with a clock tower, a flag and steps, in full colour (the Town Hall's map pin).</summary>
        public static Texture2D TownHall => _townHall != null ? _townHall : (_townHall = MakePicture(Res, Res, TownHallPixel));

        /// <summary>A square cut corner to corner (top-left to bottom-right), keeping the upper-right half: stretched,
        /// it makes the slanted ends of a wall seen at an angle.</summary>
        public static Sprite WedgeUpperRight => _wedgeUpper != null ? _wedgeUpper : (_wedgeUpper = MakeShape(64, 64, (x, y) => Wedge(x, y, true)));

        /// <summary>The same cut, keeping the lower-left half.</summary>
        public static Sprite WedgeLowerLeft => _wedgeLower != null ? _wedgeLower : (_wedgeLower = MakeShape(64, 64, (x, y) => Wedge(x, y, false)));

        static float Wedge(float x, float y, bool upper)
        {
            float u = (x + 1f) * 0.5f, v = (1f - y) * 0.5f;
            float d = (upper ? u - v : v - u) * 64f * 0.7071f;
            return Mathf.Clamp01(d + 0.5f);
        }

        /// <summary>A car seen from above, nose at the top: white body (tint it with GUI.color), dark outline,
        /// glass, wheels, headlights and tail lights.</summary>
        public static Texture2D Car => _car != null ? _car : (_car = MakePicture(32, 64, CarPixel));

        static readonly Color CarTyre = new Color(0.18f, 0.18f, 0.22f), CarOutline = new Color(0.35f, 0.35f, 0.4f),
            CarRoof = new Color(0.88f, 0.88f, 0.9f), CarGlass = new Color(0.22f, 0.27f, 0.36f),
            CarLamp = new Color(1f, 0.97f, 0.8f), CarTail = new Color(0.9f, 0.35f, 0.3f);

        static Color CarPixel(float u, float v)
        {
            const float px = 1f / 32f;
            var c = new Color(0f, 0f, 0f, 0f);
            foreach (float wu in new[] { 0.1f, 0.9f })
                foreach (float wv in new[] { 0.24f, 0.76f })
                    c = Over(c, CarTyre, Cover(RoundBox(u, v, wu, wv, 0.09f, 0.1f, 0.04f), px));
            float body = RoundBox(u, v, 0.5f, 0.5f, 0.4f, 0.47f, 0.2f);
            c = Over(c, CarOutline, Cover(body, px));
            c = Over(c, Color.white, Cover(body + 0.045f, px));
            c = Over(c, CarGlass, Cover(RoundBox(u, v, 0.5f, 0.34f, 0.31f, 0.085f, 0.06f), px));   // windscreen
            c = Over(c, CarRoof, Cover(RoundBox(u, v, 0.5f, 0.53f, 0.3f, 0.12f, 0.05f), px));      // roof
            c = Over(c, CarGlass, Cover(RoundBox(u, v, 0.5f, 0.75f, 0.28f, 0.055f, 0.04f), px));   // rear window
            foreach (float lu in new[] { 0.24f, 0.76f })
            {
                c = Over(c, CarLamp, Cover(RoundBox(u, v, lu, 0.07f, 0.07f, 0.025f, 0.02f), px));
                c = Over(c, CarTail, Cover(RoundBox(u, v, lu, 0.935f, 0.07f, 0.02f, 0.015f), px));
            }
            return c;
        }

        /// <summary>Downward-pointing triangle (bubble tails, note flags).</summary>
        public static Sprite Triangle => _triangle != null ? _triangle : (_triangle = MakeShape(Res, Res, (x, y) =>
        {
            float halfWidth = (y + 1f) * 0.5f;
            return Mathf.Clamp01((halfWidth - Mathf.Abs(x)) * Res * 0.5f);
        }));

        /// <summary>A 1x1 white texture for IMGUI.</summary>
        public static Texture2D White
        {
            get
            {
                if (_white == null)
                {
                    _white = Keep(new Texture2D(1, 1));
                    _white.SetPixel(0, 0, Color.white);
                    _white.Apply();
                }
                return _white;
            }
        }

        /// <summary>Material that ignores 2D lights, for things that glow (lit windows, lamp globes).</summary>
        public static Material Unlit
        {
            get
            {
                if (_unlit == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                    if (shader != null) _unlit = new Material(shader);
                }
                return _unlit;
            }
        }

        /// <summary>Rounded rectangle sprite (9-sliced) whose corners have the given radius in world units.</summary>
        public static Sprite Rounded(float radius)
        {
            radius = Mathf.Max(0.01f, radius);
            if (RoundedByRadius.TryGetValue(radius, out var cached) && cached != null) return cached;
            const int size = 64;
            const int border = 31;
            var tex = RoundedTexture(size, border);
            float ppu = border / radius;
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), ppu, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            RoundedByRadius[radius] = Keep(sprite);
            return sprite;
        }

        /// <summary>White rounded-rect texture, for IMGUI backgrounds (set GUIStyle.border to the radius).</summary>
        public static Texture2D RoundedTexture(int size, int radius)
        {
            int key = size * 1000 + radius;
            if (RoundedTextures.TryGetValue(key, out var tex) && tex != null) return tex;
            tex = Keep(new Texture2D(size, size) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp });
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(radius - d + 0.5f));
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            RoundedTextures[key] = tex;
            return tex;
        }

        public static SpriteRenderer CreateShape(string name, Sprite sprite, Color color, Transform parent,
            Vector3 localPosition, Vector2 size, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        /// <summary>A rounded rectangle of any size (uses sliced drawing, so scale stays 1).</summary>
        public static SpriteRenderer CreateRounded(string name, float radius, Color color, Transform parent,
            Vector3 localPosition, Vector2 size, int sortingOrder)
        {
            var sr = CreateShape(name, Rounded(radius), color, parent, localPosition, Vector2.one, sortingOrder);
            sr.drawMode = SpriteDrawMode.Sliced;
            sr.size = new Vector2(Mathf.Max(size.x, radius * 2f), Mathf.Max(size.y, radius * 2f));
            return sr;
        }

        public static void MakeUnlit(SpriteRenderer sr)
        {
            if (Unlit != null) sr.sharedMaterial = Unlit;
        }

        // ---- Shape generation ----

        delegate float ShapeFn(float x, float y); // x, y in -1..1, returns coverage 0..1

        static float Disc(float x, float y, float inner)
        {
            float d = Mathf.Sqrt(x * x + y * y);
            float edge = Res * 0.5f;
            float outer = Mathf.Clamp01((1f - d) * edge);
            float hole = inner > 0f ? Mathf.Clamp01((d - inner) * edge * 2f) : 1f;
            return outer * hole;
        }

        // In these two the head is a circle of radius 1 round the middle.

        /// <summary>1 inside an oval, 0 outside, with a soft edge about a pixel wide.</summary>
        static float Oval(float x, float y, float cy, float rx, float ry)
        {
            float d = (1f - Mathf.Sqrt(x * x / (rx * rx) + (y - cy) * (y - cy) / (ry * ry))) * Mathf.Min(rx, ry);
            return Mathf.Clamp01(d * Res * 0.5f / HeadPictureScale + 0.5f);
        }

        static float BeardShape(float x, float y)
        {
            x *= HeadPictureScale; y *= HeadPictureScale;
            float jaw = Oval(x, y, -0.1f, 1.03f, 1.05f), face = Oval(x, y, 0.26f, 0.88f, 0.84f);
            // Fades out at the top, where it meets the hair.
            return jaw * (1f - face) * Mathf.Clamp01((0.2f - y) * 12f);
        }

        static float SideHairShape(float x, float y)
        {
            x *= HeadPictureScale; y *= HeadPictureScale;
            float head = Oval(x, y, 0f, 1.03f, 1.03f), crown = Oval(x, y, 0.3f, 0.88f, 1.2f);
            return head * (1f - crown) * Mathf.Clamp01((y + 0.22f) * 12f);
        }

        static float HeartShape(float x, float y)
        {
            // A proper heart (two round lobes and a straight-sided point at the bottom), from its signed distance,
            // with a one-pixel soft edge so it's crisp at any size.
            const float scale = 0.64f;
            float d = HeartDistance(x * scale, y * scale + 0.55f);
            float pixel = scale * 2f / Res;
            return Mathf.Clamp01(0.5f - d / pixel);
        }

        static float WalkerShape(float x, float y)
        {
            // In the picture's own terms: u across (0 left, 1 right), v down (0 top, 1 bottom).
            float u = (x + 1f) * 0.5f, v = (1f - y) * 0.5f;
            // A pedestrian-sign figure: leaning into the stride, knees and elbows bent, feet flat and on the toe.
            float d = Mathf.Sqrt((u - 0.575f) * (u - 0.575f) + (v - 0.105f) * (v - 0.105f)) - 0.09f;         // head
            d = Mathf.Min(d, Capsule(u, v, 0.535f, 0.26f, 0.47f, 0.52f, 0.085f));      // body
            d = Mathf.Min(d, Capsule(u, v, 0.535f, 0.26f, 0.62f, 0.41f, 0.042f));      // front arm: upper
            d = Mathf.Min(d, Capsule(u, v, 0.62f, 0.41f, 0.69f, 0.51f, 0.04f));        //   and forearm
            d = Mathf.Min(d, Capsule(u, v, 0.535f, 0.26f, 0.44f, 0.40f, 0.042f));      // back arm: upper
            d = Mathf.Min(d, Capsule(u, v, 0.44f, 0.40f, 0.35f, 0.49f, 0.04f));        //   and forearm
            d = Mathf.Min(d, Capsule(u, v, 0.47f, 0.52f, 0.575f, 0.705f, 0.06f));      // front leg: thigh
            d = Mathf.Min(d, Capsule(u, v, 0.575f, 0.705f, 0.63f, 0.89f, 0.054f));     //   shin
            d = Mathf.Min(d, Capsule(u, v, 0.63f, 0.90f, 0.73f, 0.905f, 0.036f));      //   foot, flat
            d = Mathf.Min(d, Capsule(u, v, 0.47f, 0.52f, 0.42f, 0.715f, 0.06f));       // back leg: thigh
            d = Mathf.Min(d, Capsule(u, v, 0.42f, 0.715f, 0.31f, 0.87f, 0.054f));      //   shin
            d = Mathf.Min(d, Capsule(u, v, 0.30f, 0.88f, 0.34f, 0.935f, 0.036f));      //   foot, on the toe
            float pixel = 1f / Res;
            return Mathf.Clamp01(0.5f - d / pixel);
        }

        static readonly Color CaseDark = new Color(0.36f, 0.2f, 0.12f), CaseLeather = new Color(0.78f, 0.5f, 0.3f),
            CaseFlap = new Color(0.87f, 0.62f, 0.4f), CaseGold = new Color(0.98f, 0.8f, 0.36f), CaseGoldDark = new Color(0.7f, 0.5f, 0.18f);

        static Color BriefcasePixel(float u, float v)
        {
            float px = 1f / Res;
            var c = new Color(0f, 0f, 0f, 0f);
            // Handle: a rounded loop.
            float outer = RoundBox(u, v, 0.5f, 0.22f, 0.17f, 0.1f, 0.08f), hole = RoundBox(u, v, 0.5f, 0.25f, 0.1f, 0.07f, 0.04f);
            c = Over(c, CaseDark, Cover(Mathf.Max(outer, -hole), px));
            // The case: a dark outline round brown leather, a lighter flap on top and a seam under it.
            float body = RoundBox(u, v, 0.5f, 0.6f, 0.42f, 0.27f, 0.09f), inner = body + 0.035f;
            c = Over(c, CaseDark, Cover(body, px));
            c = Over(c, CaseLeather, Cover(inner, px));
            c = Over(c, CaseFlap, Cover(Mathf.Max(inner, v - 0.5f), px));
            c = Over(c, CaseDark, Cover(Mathf.Max(inner, Mathf.Abs(v - 0.51f) - 0.016f), px));
            // Two faint straps down the front.
            c = Over(c, CaseDark, 0.35f * Cover(Mathf.Max(inner, Mathf.Abs(u - 0.3f) - 0.018f), px));
            c = Over(c, CaseDark, 0.35f * Cover(Mathf.Max(inner, Mathf.Abs(u - 0.7f) - 0.018f), px));
            // Gold clasp on the seam.
            float clasp = RoundBox(u, v, 0.5f, 0.51f, 0.085f, 0.065f, 0.025f);
            c = Over(c, CaseGoldDark, Cover(clasp, px));
            c = Over(c, CaseGold, Cover(clasp + 0.022f, px));
            return c;
        }

        static readonly Color HallInk = new Color(0.27f, 0.24f, 0.32f), HallStone = new Color(0.97f, 0.93f, 0.85f),
            HallShade = new Color(0.84f, 0.77f, 0.66f), HallRoof = new Color(0.47f, 0.55f, 0.75f), HallRoofLight = new Color(0.6f, 0.68f, 0.86f),
            HallFlag = new Color(0.88f, 0.33f, 0.28f), HallDoor = new Color(0.45f, 0.3f, 0.24f), HallClock = new Color(1f, 0.98f, 0.92f);

        static Color TownHallPixel(float u, float v)
        {
            float px = 1f / Res;
            const float line = 0.03f; // outline thickness
            var c = new Color(0f, 0f, 0f, 0f);
            // Flag on a pole.
            c = Over(c, HallInk, Cover(Capsule(u, v, 0.5f, 0.03f, 0.5f, 0.16f, 0.012f), px));
            c = Over(c, HallFlag, Cover(RoundBox(u, v, 0.575f, 0.06f, 0.065f, 0.032f, 0.01f), px));
            // Clock tower with a little dome.
            float dome = CircleDist(u, v, 0.5f, 0.21f, 0.075f), tower = Mathf.Min(RoundBox(u, v, 0.5f, 0.3f, 0.1f, 0.1f, 0.01f), dome);
            c = Over(c, HallInk, Cover(tower - line, px));
            c = Over(c, HallStone, Cover(tower, px));
            c = Over(c, HallRoofLight, Cover(Mathf.Max(dome, v - 0.205f), px));
            float face = CircleDist(u, v, 0.5f, 0.3f, 0.055f);
            c = Over(c, HallInk, Cover(face, px));
            c = Over(c, HallClock, Cover(face + 0.014f, px));
            c = Over(c, HallInk, Cover(Capsule(u, v, 0.5f, 0.3f, 0.5f, 0.265f, 0.008f), px));
            c = Over(c, HallInk, Cover(Capsule(u, v, 0.5f, 0.3f, 0.528f, 0.3f, 0.008f), px));
            // Pediment roof, with a lighter inner triangle.
            float roof = Pediment(u, v, 0.36f, 0.5f, 0.42f);
            c = Over(c, HallInk, Cover(roof - line, px));
            c = Over(c, HallRoof, Cover(roof, px));
            c = Over(c, HallRoofLight, Cover(Pediment(u, v, 0.4f, 0.475f, 0.33f), px));
            // The hall: stone, a frieze under the roof, columns (shaded gaps between them) and an arched door.
            float body = RoundBox(u, v, 0.5f, 0.67f, 0.36f, 0.17f, 0.01f);
            c = Over(c, HallInk, Cover(body - line, px));
            c = Over(c, HallStone, Cover(body, px));
            c = Over(c, HallShade, Cover(Mathf.Max(body, Mathf.Abs(v - 0.535f) - 0.025f), px));
            foreach (float gx in new[] { 0.255f, 0.38f, 0.62f, 0.745f })
                c = Over(c, HallShade, Cover(Mathf.Max(body, RoundBox(u, v, gx, 0.68f, 0.035f, 0.11f, 0f)), px));
            float door = Mathf.Min(RoundBox(u, v, 0.5f, 0.74f, 0.06f, 0.08f, 0f), CircleDist(u, v, 0.5f, 0.66f, 0.06f));
            c = Over(c, HallDoor, Cover(Mathf.Max(door, v - 0.82f), px));
            // Two steps.
            float step = RoundBox(u, v, 0.5f, 0.865f, 0.4f, 0.03f, 0.01f);
            c = Over(c, HallInk, Cover(step - line, px));
            c = Over(c, HallShade, Cover(step, px));
            step = RoundBox(u, v, 0.5f, 0.925f, 0.45f, 0.03f, 0.01f);
            c = Over(c, HallInk, Cover(step - line, px));
            c = Over(c, HallStone, Cover(step, px));
            return c;
        }

        // ---- Little people for the town map ----

        static readonly System.Collections.Generic.Dictionary<(Color, Color, Color, int), Texture2D> _mapPeople =
            new System.Collections.Generic.Dictionary<(Color, Color, Color, int), Texture2D>();
        /// <summary>The size a map person is drawn at, in screen pixels (their feet at the bottom middle).</summary>
        public const float MapPersonW = 14f, MapPersonH = 21f;

        /// <summary>
        /// A little person for the town map, as one outlined picture: shadow, legs, shirt, head and hair. Frame 0 and
        /// 1 are the two halves of a stride, 2 is standing still. Made once for each look and cached.
        /// </summary>
        public static Texture2D MapPerson(Color shirt, Color skin, Color hair, int frame)
        {
            var key = (shirt, skin, hair, frame);
            if (_mapPeople.TryGetValue(key, out var tex) && tex != null) return tex;
            tex = MakePicture(42, 63, (u, v) => MapPersonPixel(u * MapPersonW, v * MapPersonH, shirt, skin, hair, frame));
            _mapPeople[key] = tex;
            return tex;
        }

        static Color MapPersonPixel(float x, float y, Color shirt, Color skin, Color hair, int frame)
        {
            const float px = MapPersonW / 42f, line = 0.9f;
            var ink = new Color(0.24f, 0.26f, 0.34f);
            var c = new Color(0f, 0f, 0f, 0f);
            float sx = (y - 18.8f) / 1.5f, ex = (x - 7f) / 5.5f;
            c = Over(c, new Color(0f, 0f, 0f), 0.2f * Cover(Mathf.Sqrt(ex * ex + sx * sx) - 1f, px * 0.25f)); // shadow
            float stride = frame == 0 ? -0.5f : frame == 1 ? -1.6f : -0.2f; // legs a little apart, then wide apart, mid-stride
            float legs = Mathf.Min(Capsule(x, y, 5.6f, 12.5f, 5.6f + stride, 19f, 1.25f), Capsule(x, y, 8.4f, 12.5f, 8.4f - stride, 19f, 1.25f));
            c = Over(c, ink, Cover(legs, px));
            float body = RoundBox(x, y, 7f, 11f, 3.9f, 4.6f, 2.6f);
            c = Over(c, ink, Cover(body, px));
            c = Over(c, shirt, Cover(body + line, px));
            c = Over(c, Color.Lerp(shirt, ink, 0.18f), Cover(Mathf.Max(body + line, 8.6f - x), px)); // shaded side, lit from the top left
            float head = CircleDist(x, y, 7f, 4.3f, 3.4f);
            c = Over(c, ink, Cover(head, px));
            c = Over(c, skin, Cover(head + line, px));
            c = Over(c, hair, Cover(Mathf.Max(head + line, y - 4.1f), px));
            return c;
        }

        // ---- The map's control icons, in the same outlined, shaded style as the Town Hall ----

        static readonly Color IconInk = new Color(0.27f, 0.24f, 0.32f), IconPaper = new Color(0.99f, 0.97f, 0.92f),
            IconPaperShade = new Color(0.88f, 0.84f, 0.76f), IconRed = new Color(0.88f, 0.36f, 0.3f), IconRedLight = new Color(0.96f, 0.52f, 0.44f),
            IconMetal = new Color(0.75f, 0.77f, 0.82f), IconRoof = new Color(0.82f, 0.42f, 0.32f), IconRoofLight = new Color(0.93f, 0.56f, 0.44f),
            IconWood = new Color(0.55f, 0.36f, 0.25f), IconGlass = new Color(1f, 0.86f, 0.45f), IconMoon = new Color(1f, 0.88f, 0.5f),
            IconMoonShade = new Color(0.92f, 0.72f, 0.32f);

        static Color CalendarPixel(float u, float v)
        {
            float px = 1f / Res;
            const float line = 0.035f;
            var c = new Color(0f, 0f, 0f, 0f);
            // The page, with a red band along the top and a darker fold down the right.
            float page = RoundBox(u, v, 0.5f, 0.56f, 0.38f, 0.34f, 0.07f);
            c = Over(c, IconInk, Cover(page, px));
            c = Over(c, IconPaper, Cover(page + line, px));
            c = Over(c, IconPaperShade, Cover(Mathf.Max(page + line, 0.8f - u), px));
            c = Over(c, IconRed, Cover(Mathf.Max(page + line, v - 0.38f), px));
            c = Over(c, IconRedLight, Cover(Mathf.Max(page + line, Mathf.Max(v - 0.3f, 0.6f - u)), px));
            c = Over(c, IconInk, Cover(Mathf.Max(page, Mathf.Abs(v - 0.385f) - 0.014f), px));
            // A grid of days, one ringed.
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 4; col++)
                {
                    float dx = 0.27f + col * 0.153f, dy = 0.5f + row * 0.125f;
                    c = Over(c, IconPaperShade, Cover(RoundBox(u, v, dx, dy, 0.045f, 0.035f, 0.012f), px));
                    c = Over(c, new Color(0.6f, 0.58f, 0.6f), Cover(RoundBox(u, v, dx, dy, 0.045f, 0.035f, 0.012f) + 0.012f, px) * 0.6f);
                }
            float ring = Mathf.Abs(CircleDist(u, v, 0.27f + 2 * 0.153f, 0.625f, 0.075f)) - 0.014f;
            c = Over(c, IconRed, Cover(ring, px));
            // Two binding rings over the top edge.
            foreach (float rx in new[] { 0.33f, 0.67f })
            {
                float r = Capsule(u, v, rx, 0.13f, rx, 0.29f, 0.04f);
                c = Over(c, IconInk, Cover(r, px));
                c = Over(c, IconMetal, Cover(r + 0.018f, px));
            }
            return c;
        }

        static Color HomePixel(float u, float v)
        {
            float px = 1f / Res;
            const float line = 0.035f;
            var c = new Color(0f, 0f, 0f, 0f);
            // Chimney, behind the roof.
            float chimney = RoundBox(u, v, 0.7f, 0.22f, 0.055f, 0.1f, 0.01f);
            c = Over(c, IconInk, Cover(chimney, px));
            c = Over(c, IconRoof, Cover(chimney + line, px));
            // The walls, shaded on the right.
            float walls = RoundBox(u, v, 0.5f, 0.68f, 0.3f, 0.22f, 0.02f);
            c = Over(c, IconInk, Cover(walls, px));
            c = Over(c, IconPaper, Cover(walls + line, px));
            c = Over(c, IconPaperShade, Cover(Mathf.Max(walls + line, 0.62f - u), px));
            // The roof: a gable overhanging the walls, lighter on the lit side.
            float roof = Pediment(u, v, 0.12f, 0.5f, 0.43f);
            c = Over(c, IconInk, Cover(roof - line, px));
            c = Over(c, IconRoof, Cover(roof, px));
            c = Over(c, IconRoofLight, Cover(Mathf.Max(roof + 0.02f, u - 0.5f), px));
            // The door and a lit window.
            float door = Mathf.Min(RoundBox(u, v, 0.38f, 0.78f, 0.075f, 0.12f, 0f), CircleDist(u, v, 0.38f, 0.66f, 0.075f));
            c = Over(c, IconInk, Cover(Mathf.Max(door - line * 0.8f, v - 0.885f), px));
            c = Over(c, IconWood, Cover(Mathf.Max(door, v - 0.9f), px));
            c = Over(c, IconGlass, Cover(CircleDist(u, v, 0.425f, 0.79f, 0.014f), px));
            float window = RoundBox(u, v, 0.64f, 0.67f, 0.075f, 0.07f, 0.015f);
            c = Over(c, IconInk, Cover(window, px));
            c = Over(c, IconGlass, Cover(window + line * 0.8f, px));
            c = Over(c, IconInk, Cover(Mathf.Max(window, Mathf.Min(Mathf.Abs(u - 0.64f), Mathf.Abs(v - 0.67f)) - 0.01f), px));
            return c;
        }

        static Color BandPixel(float u, float v)
        {
            float px = 1f / Res;
            var c = new Color(0f, 0f, 0f, 0f);
            void Person(float x, float top, float size, Color shirt, Color skin, Color hair)
            {
                const float line = 0.03f;
                float body = Mathf.Max(CircleDist(u, v, x, top + 0.5f * size, 0.27f * size), v - 0.88f);
                body = Mathf.Min(body, RoundBox(u, v, x, (top + 0.5f * size + 0.88f) / 2f, 0.27f * size, (0.88f - top - 0.5f * size) / 2f, 0.02f));
                c = Over(c, IconInk, Cover(body - line, px));
                c = Over(c, shirt, Cover(body, px));
                float head = CircleDist(u, v, x, top, 0.18f * size);
                c = Over(c, IconInk, Cover(head - line, px));
                c = Over(c, skin, Cover(head, px));
                c = Over(c, hair, Cover(Mathf.Max(head, v - top + 0.03f * size), px));
            }
            Person(0.25f, 0.36f, 0.75f, Palette.Bass, Palette.Skin[2], Palette.Hair[1]);
            Person(0.75f, 0.36f, 0.75f, Palette.AwningRed, Palette.Skin[0], Palette.Hair[3]);
            Person(0.5f, 0.36f, 1f, Palette.BuskerShirt, Palette.Skin[0], Palette.Hair[0]);
            return c;
        }

        static Color RestPixel(float u, float v)
        {
            float px = 1f / Res;
            const float line = 0.035f;
            var c = new Color(0f, 0f, 0f, 0f);
            // The crescent: a disc with a bite out of its upper right.
            float moon = Mathf.Max(CircleDist(u, v, 0.44f, 0.56f, 0.32f), -CircleDist(u, v, 0.62f, 0.42f, 0.26f));
            c = Over(c, IconInk, Cover(moon, px));
            c = Over(c, IconMoon, Cover(moon + line, px));
            c = Over(c, IconMoonShade, Cover(Mathf.Max(moon + line, -CircleDist(u, v, 0.5f, 0.5f, 0.3f)), px));
            // A star.
            float star = Mathf.Min(Capsule(u, v, 0.74f, 0.6f, 0.74f, 0.74f, 0.012f), Capsule(u, v, 0.67f, 0.67f, 0.81f, 0.67f, 0.012f));
            star = Mathf.Min(star, CircleDist(u, v, 0.74f, 0.67f, 0.03f));
            c = Over(c, IconMoon, Cover(star - 0.012f, px));
            // A sleepy "z".
            float z = Mathf.Min(Mathf.Min(Capsule(u, v, 0.66f, 0.14f, 0.82f, 0.14f, 0.022f), Capsule(u, v, 0.82f, 0.14f, 0.66f, 0.3f, 0.022f)),
                Capsule(u, v, 0.66f, 0.3f, 0.82f, 0.3f, 0.022f));
            c = Over(c, IconInk, Cover(z, px));
            return c;
        }

        static float CircleDist(float u, float v, float cx, float cy, float r) => Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy)) - r;

        /// <summary>Signed distance (near enough) to a triangular roof: apex at (0.5, top), base at v = base, half-width half.</summary>
        static float Pediment(float u, float v, float top, float bottom, float half)
        {
            float k = (bottom - top) / half;
            return Mathf.Max(Mathf.Max((top + k * Mathf.Abs(u - 0.5f) - v) / Mathf.Sqrt(1f + k * k), v - bottom), Mathf.Abs(u - 0.5f) - half);
        }

        /// <summary>Signed distance to a rounded box centred on (cx, cy) with half-size (hx, hy), corner radius r.</summary>
        static float RoundBox(float u, float v, float cx, float cy, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(u - cx) - hx + r, qy = Mathf.Abs(v - cy) - hy + r;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static float Cover(float d, float pixel) => Mathf.Clamp01(0.5f - d / pixel);

        /// <summary>Paint `col` at coverage `a` over `c` (straight alpha).</summary>
        static Color Over(Color c, Color col, float a)
        {
            float outA = a + c.a * (1f - a);
            if (outA <= 0f) return new Color(0f, 0f, 0f, 0f);
            float k = c.a * (1f - a);
            return new Color((col.r * a + c.r * k) / outA, (col.g * a + c.g * k) / outA, (col.b * a + c.b * k) / outA, outA);
        }

        /// <summary>A full-colour picture from fn(u, v): u across from the left, v down from the top, both 0..1.</summary>
        static Texture2D MakePicture(int width, int height, System.Func<float, float, Color> fn)
        {
            var tex = Keep(new Texture2D(width, height) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp });
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = fn((x + 0.5f) / width, 1f - (y + 0.5f) / height);
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>Distance from (px, py) to a rounded bar from (ax, ay) to (bx, by), radius r (negative inside).</summary>
        static float Capsule(float px, float py, float ax, float ay, float bx, float by, float r)
        {
            float pax = px - ax, pay = py - ay, bax = bx - ax, bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
            float dx = pax - bax * h, dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        /// <summary>Signed distance to a heart about 1.1 tall, point at (0, 0), lobes at the top (negative inside).</summary>
        static float HeartDistance(float px, float py)
        {
            px = Mathf.Abs(px);
            if (py + px > 1f)
            {
                float dx = px - 0.25f, dy = py - 0.75f;
                return Mathf.Sqrt(dx * dx + dy * dy) - 0.35355339f;
            }
            float t = 0.5f * Mathf.Max(px + py, 0f);
            float a = px * px + (py - 1f) * (py - 1f);
            float b = (px - t) * (px - t) + (py - t) * (py - t);
            return Mathf.Sqrt(Mathf.Min(a, b)) * (px - py > 0f ? 1f : -1f);
        }

        /// <summary>Stops Unity unloading a generated texture or sprite while the caches here still use it.</summary>
        static T Keep<T>(T obj) where T : Object
        {
            obj.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return obj;
        }

        static Sprite MakeSquare()
        {
            var tex = Keep(new Texture2D(4, 4) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();
            return Keep(Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f));
        }

        static Sprite MakeShape(int width, int height, ShapeFn fn, Vector2? pivot = null)
        {
            var tex = Keep(new Texture2D(width, height) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp });
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float nx = (x + 0.5f) / width * 2f - 1f;
                    float ny = (y + 0.5f) / height * 2f - 1f;
                    pixels[y * width + x] = new Color(1f, 1f, 1f, fn(nx, ny));
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Keep(Sprite.Create(tex, new Rect(0, 0, width, height), pivot ?? new Vector2(0.5f, 0.5f), Mathf.Max(width, height)));
        }
    }
}
