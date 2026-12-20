using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MusicWorld.World
{
    /// <summary>
    /// Builds the busking spot for a venue in the flat pastel style, and switches it between a
    /// bright day look and a purple dusk with lit windows and glowing lamps.
    /// Every venue shares the same layout: buildings or scenery along the top, a walkway where
    /// passers-by cross (y between StreetMinY and StreetMaxY), and the busker's pitch below it.
    /// 1 unit = 1 tile (128 px at PPU 128).
    /// </summary>
    public class VenueScene : MonoBehaviour
    {
        public const float KerbY = 3.5f;
        /// <summary>Half the width of the whole scene: much wider than the screen, so the camera follows the busker.</summary>
        public const float HalfWidth = 30f;
        /// <summary>The props around the pitch repeat this far to each side.</summary>
        const float PropRepeat = 21f;
        float _propOffset, _propDrop;
        /// <summary>How far down the lower row of props sits.</summary>
        const float LowerPropDrop = -8f;

        /// <summary>A prop position, shifted to the copy being built.</summary>
        Vector3 At(float x, float y) => new Vector3(x + _propOffset, y + _propDrop, 0f);

        /// <summary>Builds a set of props around the pitch, then again on each side along the wider street.</summary>
        void Spread(System.Action place)
        {
            // Around the pitch, each side of it, and a staggered row further down (below the lower walkway).
            foreach (var (dx, dy) in new[] { (0f, 0f), (-PropRepeat, 0f), (PropRepeat, 0f), (-PropRepeat / 2f, LowerPropDrop), (PropRepeat / 2f, LowerPropDrop) })
            {
                _propOffset = dx;
                _propDrop = dy;
                place();
            }
            _propOffset = _propDrop = 0f;
        }

        /// <summary>Scatter counts were tuned for a 28-wide scene: scale them to keep the same density.</summary>
        static int Scaled(int count) => Mathf.RoundToInt(count * HalfWidth / 14f * (KerbY - Bottom) / 10.5f);
        /// <summary>The bottom of the scene: well below the screen, so the camera follows the busker down too.</summary>
        public const float Bottom = -15f;
        /// <summary>A second walkway across the lower half of the scene (passers-by use it as well as the street).</summary>
        public const float LowerPathMinY = -8.6f, LowerPathMaxY = -5.6f;

        // Background layers sit far behind anything y-sorted.
        const int GroundOrder = -2000;
        const int GroundMarkOrder = -1900;
        const int BackdropOrder = -1500;

        readonly List<SpriteRenderer> _windows = new List<SpriteRenderer>();
        readonly List<Light2D> _lampLights = new List<Light2D>();
        Light2D _globalLight;
        System.Random _rng;

        public Venue Venue { get; private set; }

        public enum InterestKind { Bench, Tree, Bin, ShopWindow, Vending, Stall }

        /// <summary>Scenery a passer-by might stop at on their way: where to stand, and what it is.</summary>
        public sealed class Interest
        {
            public InterestKind Kind;
            public Vector3 Stand;
            /// <summary>Benches seat 3: who's sitting in each seat (null = free).</summary>
            public PasserBy[] Seats;
            public const float SeatSpacing = 0.6f;

            public Vector3 SeatPosition(int seat) => Stand + new Vector3((seat - 1) * SeatSpacing, 0f, 0f);

            /// <summary>Takes the free seat nearest to where they're coming from; -1 if the bench is full.</summary>
            public int ClaimSeat(PasserBy who, Vector3 from)
            {
                if (Seats == null) return -1;
                int best = -1;
                float bestDist = float.MaxValue;
                for (int i = 0; i < Seats.Length; i++)
                {
                    if (Seats[i] != null) continue;
                    float d = Mathf.Abs(SeatPosition(i).x - from.x);
                    if (d < bestDist) { bestDist = d; best = i; }
                }
                if (best >= 0) Seats[best] = who;
                return best;
            }

            public void ReleaseSeat(PasserBy who)
            {
                if (Seats == null) return;
                for (int i = 0; i < Seats.Length; i++)
                    if (Seats[i] == who) Seats[i] = null;
            }
        }

        public readonly List<Interest> Interests = new List<Interest>();

        void AddInterest(InterestKind kind, Vector3 stand) =>
            Interests.Add(new Interest { Kind = kind, Stand = stand, Seats = kind == InterestKind.Bench ? new PasserBy[3] : null });

        /// <summary>Shop and pub doors along the top of the street (world position of the doorstep).</summary>
        public readonly List<Vector3> Doors = new List<Vector3>();
        public bool IsEvening { get; private set; }

        public static VenueScene Create(Venue venue, Light2D globalLight, Vector3 buskerPosition)
        {
            var scene = new GameObject("Venue: " + venue.Name).AddComponent<VenueScene>();
            scene.Build(venue, globalLight, buskerPosition);
            return scene;
        }

        void Build(Venue venue, Light2D globalLight, Vector3 busker)
        {
            Venue = venue;
            _globalLight = globalLight;
            _rng = new System.Random(7 + (int)venue.Theme);

            switch (venue.Theme)
            {
                case VenueTheme.StationUnderpass: BuildUnderpass(busker); break;
                case VenueTheme.ParkBandstand: BuildPark(busker); break;
                case VenueTheme.Riverside: BuildRiverside(busker); break;
                case VenueTheme.NightStrip: BuildNightStrip(busker); break;
                default: BuildMarketSquare(busker); break;
            }
            LowerPath();
            ApplyTimeOfDay(false);
        }

        public void ApplyTimeOfDay(bool evening)
        {
            IsEvening = evening;
            if (_globalLight != null)
            {
                _globalLight.color = evening ? Palette.DuskAmbient : Color.white;
                _globalLight.intensity = evening ? 0.95f : 1f;
            }
            foreach (var w in _windows) w.color = evening ? Palette.WindowLit : Palette.Cream;
            foreach (var l in _lampLights) l.enabled = evening;
        }

        // ================= Market Square =================

        void BuildMarketSquare(Vector3 busker)
        {
            Ground(Palette.Paving, Palette.PavingTile, 0.55f);
            Strip("Kerb", KerbY - 0.06f, 0.14f, Palette.Kerb, GroundOrder + 2);

            Color[] colors = { Palette.Lavender, Palette.Teal, Palette.Coral, Palette.Butter, Palette.Teal, Palette.Lavender, Palette.Coral };
            Row(4.2f, (pos, width, i) => BuildShop(pos, width, colors[i % colors.Length], i % 2 == 1));

            PitchRing(busker, Palette.PitchRing);
            // Trees stand on the near side of the square, well away from the shop windows.
            // The props repeat along the wider street (a copy each side of the pitch's set).
            Spread(() =>
            {
                BuildTree(At(-9.4f, -3.9f), 0.85f);
                BuildTree(At(8.6f, -3.9f), 0.8f);
                BuildTree(At(-5.6f, -4.4f), 0.7f);
                BuildStall(At(-7.0f, -2.6f));
                BuildBench(At(6.4f, -1.6f));
                BuildLamp(At(3.9f, -4.1f));
                BuildLamp(At(-3.6f, -3.9f));
                BuildLamp(At(7.8f, 3.2f));
            });
        }

        void BuildShop(Vector3 basePos, float width, Color color, bool awning)
        {
            var shop = Group("Shop", basePos);
            const float height = 2.8f;
            Shape(shop, PlaceholderArt.Square, color, new Vector3(0f, height / 2f, 0f), new Vector2(width, height), BackdropOrder);

            UpperWindows(shop, width, 2.0f);
            Window(shop, new Vector3(-width * 0.22f, 0.62f, 0f), new Vector2(width * 0.34f, 0.6f), 0.1f);
            AddInterest(InterestKind.ShopWindow, new Vector3(basePos.x - width * 0.22f, KerbY - 0.12f, 0f));
            PlaceholderArt.CreateRounded("Door", 0.07f, Palette.Ink, shop,
                new Vector3(width * 0.12f, 0.55f, 0f), new Vector2(0.55f, 1.1f), BackdropOrder + 2);
            Doors.Add(basePos + new Vector3(width * 0.12f, 0f, 0f));
            if (awning) Awning(shop, width, 1.42f, Palette.AwningRed, Palette.Cream);
        }

        // ================= Station Underpass =================

        void BuildUnderpass(Vector3 busker)
        {
            var floor = Hex("#C9CDD8");
            Ground(floor, Hex("#BCC1CE"), 0.0f, checker: true);
            Strip("FloorEdge", KerbY - 0.06f, 0.14f, Hex("#A9AFBE"), GroundOrder + 2);

            // Tiled wall with a stripe, posters and a ceiling with strip lights.
            var wall = Group("Wall", new Vector3(0f, KerbY, 0f));
            Shape(wall, PlaceholderArt.Square, Hex("#E3E8EE"), new Vector3(0f, 1.5f, 0f), new Vector2(HalfWidth * 2f, 3f), BackdropOrder);
            for (float x = -HalfWidth; x < HalfWidth; x += 0.5f)
                Shape(wall, PlaceholderArt.Square, Hex("#D5DCE4"), new Vector3(x, 1.5f, 0f), new Vector2(0.03f, 3f), BackdropOrder + 1);
            Shape(wall, PlaceholderArt.Square, Palette.Teal, new Vector3(0f, 0.35f, 0f), new Vector2(HalfWidth * 2f, 0.22f), BackdropOrder + 2);
            Shape(wall, PlaceholderArt.Square, Palette.Coral, new Vector3(0f, 0.6f, 0f), new Vector2(HalfWidth * 2f, 0.08f), BackdropOrder + 2);
            Shape(wall, PlaceholderArt.Square, Hex("#5A607A"), new Vector3(0f, 2.6f, 0f), new Vector2(HalfWidth * 2f, 0.7f), BackdropOrder + 3);

            Color[] posters = { Palette.Lavender, Palette.Butter, Palette.Coral, Palette.Teal, Palette.Peach };
            int p = 0;
            for (float x = -HalfWidth + 3f; x <= HalfWidth - 3f; x += 3f, p++)
            {
                if (Mathf.Abs(x) < 0.5f)
                {
                    // Station sign in the middle.
                    PlaceholderArt.CreateRounded("StationSign", 0.12f, Palette.Ink, wall, new Vector3(0f, 1.45f, 0f), new Vector2(2.6f, 0.8f), BackdropOrder + 3);
                    PlaceholderArt.CreateRounded("SignStripe", 0.05f, Palette.AwningRed, wall, new Vector3(0f, 1.45f, 0f), new Vector2(2.2f, 0.18f), BackdropOrder + 4);
                    PlaceholderArt.CreateShape("SignRoundel", PlaceholderArt.Ring, Palette.AwningRed, wall, new Vector3(0f, 1.45f, 0f), Vector2.one * 0.6f, BackdropOrder + 4);
                    continue;
                }
                var c = posters[p % posters.Length];
                PlaceholderArt.CreateRounded("Poster", 0.06f, c, wall, new Vector3(x, 1.45f, 0f), new Vector2(1.1f, 1.4f), BackdropOrder + 3);
                PlaceholderArt.CreateRounded("PosterArt", 0.2f, Palette.Cream, wall, new Vector3(x, 1.6f, 0f), new Vector2(0.6f, 0.6f), BackdropOrder + 4);
                PlaceholderArt.CreateRounded("PosterText", 0.03f, Palette.Ink, wall, new Vector3(x, 1.0f, 0f), new Vector2(0.7f, 0.08f), BackdropOrder + 4);
            }
            for (float x = -HalfWidth + 2f; x <= HalfWidth - 2f; x += 4f)
            {
                var strip = PlaceholderArt.CreateRounded("CeilingLight", 0.06f, Palette.Cream, wall, new Vector3(x, 2.33f, 0f), new Vector2(1.8f, 0.14f), BackdropOrder + 4);
                PlaceholderArt.MakeUnlit(strip);
                _windows.Add(strip);
                AddPointLight(wall, new Vector3(x, 1.8f, 0f), 3.5f);
            }

            PitchRing(busker, Hex("#B3B9C8"));
            // The props repeat along the wider street (a copy each side of the pitch's set).
            Spread(() =>
            {
                BuildPillar(At(-6.8f, -3.6f));
                BuildPillar(At(6.8f, -3.6f));
                BuildBin(At(-8.6f, -1.4f));
                BuildBin(At(4.6f, -3.9f));
                BuildVendingMachine(At(9.0f, -1.6f));
            });
        }

        void BuildPillar(Vector3 pos)
        {
            var t = PropGroup("Pillar", pos);
            Shadow(t, 1.1f);
            PlaceholderArt.CreateRounded("Column", 0.12f, Hex("#AEB4C3"), t, new Vector3(0f, 1.3f, 0f), new Vector2(0.75f, 2.6f), 1);
            PlaceholderArt.CreateRounded("Band", 0.04f, Palette.Teal, t, new Vector3(0f, 1.6f, 0f), new Vector2(0.75f, 0.14f), 2);
            YSort.Add(t.gameObject, true);
        }

        void BuildBin(Vector3 pos)
        {
            var t = PropGroup("Bin", pos);
            AddInterest(InterestKind.Bin, pos + new Vector3(0.5f, -0.05f, 0f));
            Shadow(t, 0.6f);
            PlaceholderArt.CreateRounded("Body", 0.1f, Palette.StallAwning, t, new Vector3(0f, 0.35f, 0f), new Vector2(0.5f, 0.7f), 1);
            PlaceholderArt.CreateRounded("Lid", 0.06f, Palette.Ink, t, new Vector3(0f, 0.72f, 0f), new Vector2(0.58f, 0.12f), 2);
            YSort.Add(t.gameObject, true);
        }

        void BuildVendingMachine(Vector3 pos)
        {
            var t = PropGroup("VendingMachine", pos);
            AddInterest(InterestKind.Vending, pos + new Vector3(0f, -0.35f, 0f));
            Shadow(t, 1.2f);
            PlaceholderArt.CreateRounded("Body", 0.1f, Palette.Coral, t, new Vector3(0f, 0.9f, 0f), new Vector2(1.0f, 1.8f), 1);
            var glass = PlaceholderArt.CreateRounded("Glass", 0.06f, Palette.Cream, t, new Vector3(-0.1f, 1.1f, 0f), new Vector2(0.6f, 1.0f), 2);
            PlaceholderArt.MakeUnlit(glass);
            _windows.Add(glass);
            for (int i = 0; i < 3; i++)
                PlaceholderArt.CreateShape("Can", PlaceholderArt.Circle, new[] { Palette.Teal, Palette.Butter, Palette.Lavender }[i], t,
                    new Vector3(-0.25f + i * 0.15f, 1.1f, 0f), Vector2.one * 0.12f, 3);
            YSort.Add(t.gameObject, true);
        }

        // ================= Park Bandstand =================

        void BuildPark(Vector3 busker)
        {
            var grass = Hex("#B5DDA4");
            Shape(transform, PlaceholderArt.Square, grass, new Vector3(0f, (KerbY + 3f + Bottom) / 2f, 0f),
                new Vector2(HalfWidth * 2f, KerbY + 3f - Bottom), GroundOrder);
            for (int i = 0; i < Scaled(90); i++)
            {
                var pos = new Vector3(Rand(-HalfWidth, HalfWidth), Rand(Bottom, KerbY + 3f), 0f);
                Shape(transform, PlaceholderArt.HalfCircle, Hex("#A2D28F"), pos, new Vector2(0.35f, 0.35f), GroundOrder + 1);
            }

            // Gravel path the strollers walk along.
            float pathMid = (BuskingSession.StreetMinY + BuskingSession.StreetMaxY) / 2f;
            float pathHeight = BuskingSession.StreetMaxY - BuskingSession.StreetMinY + 0.4f;
            PlaceholderArt.CreateRounded("Path", 0.6f, Hex("#EEDDBA"), transform, new Vector3(0f, pathMid, 0f),
                new Vector2(HalfWidth * 2f + 2f, pathHeight), GroundOrder + 2);

            // Hedge and a line of trees across the top.
            PlaceholderArt.CreateRounded("Hedge", 0.4f, Hex("#6DBB7F"), transform, new Vector3(0f, KerbY + 0.45f, 0f),
                new Vector2(HalfWidth * 2f + 2f, 0.9f), BackdropOrder);
            for (float x = -HalfWidth; x <= HalfWidth; x += 1.6f)
            {
                float r = Rand(0.75f, 1.05f);
                var green = Color.Lerp(Palette.Leaf, Hex("#4FA873"), Rand(0f, 1f));
                Shape(transform, PlaceholderArt.Circle, green, new Vector3(x + Rand(-0.3f, 0.3f), KerbY + 1.6f + Rand(0f, 0.6f), 0f),
                    Vector2.one * r * 2f, BackdropOrder - 1);
            }

            // The bandstand: a round stage with posts and a striped roof edge behind the busker.
            var stage = Group("Bandstand", busker + new Vector3(0f, -0.3f, 0f));
            Shape(stage, PlaceholderArt.Circle, Hex("#D9B48A"), new Vector3(0f, -0.12f, 0f), new Vector2(4.6f, 2.3f), GroundMarkOrder);
            Shape(stage, PlaceholderArt.Circle, Hex("#F3E3C7"), Vector3.zero, new Vector2(4.4f, 2.1f), GroundMarkOrder + 1);
            Shape(stage, PlaceholderArt.ThickRing, Hex("#E2C9A2"), Vector3.zero, new Vector2(3.4f, 1.6f), GroundMarkOrder + 2);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -1.9f : 1.9f;
                var post = PropGroup("BandstandPost", busker + new Vector3(x, -0.25f, 0f));
                PlaceholderArt.CreateRounded("Post", 0.06f, Palette.Cream, post, new Vector3(0f, 1.1f, 0f), new Vector2(0.14f, 2.2f), 1);
                PlaceholderArt.CreateShape("Cap", PlaceholderArt.Circle, Palette.AwningRed, post, new Vector3(0f, 2.25f, 0f), Vector2.one * 0.24f, 2);
                YSort.Add(post.gameObject, true);
            }

            // The props repeat along the wider street (a copy each side of the pitch's set).
            Spread(() =>
            {
                BuildFlowerBed(At(-7.2f, -3.1f));
                BuildFlowerBed(At(7.4f, -2.6f));
                BuildBench(At(-4.6f, -4.1f));
                BuildBench(At(5.2f, -4.2f));
                BuildTree(At(-9.6f, -1.6f), 0.9f);
                BuildTree(At(9.8f, -0.9f), 0.85f);
                BuildLamp(At(-3.2f, -1.2f));
                BuildLamp(At(3.2f, -1.2f));
            });
        }

        void BuildFlowerBed(Vector3 pos)
        {
            var t = PropGroup("FlowerBed", pos);
            PlaceholderArt.CreateRounded("Bed", 0.35f, Hex("#A6795A"), t, new Vector3(0f, 0.2f, 0f), new Vector2(2.4f, 0.8f), 1);
            Color[] flowers = { Palette.Heart, Palette.Butter, Palette.Lavender, Palette.Cream, Palette.Coral };
            for (int i = 0; i < 12; i++)
            {
                var p = new Vector3(Rand(-1f, 1f), Rand(0.05f, 0.4f), 0f);
                PlaceholderArt.CreateShape("Leaf", PlaceholderArt.Circle, Palette.Leaf, t, p + new Vector3(0f, -0.05f, 0f), Vector2.one * 0.22f, 2);
                PlaceholderArt.CreateShape("Flower", PlaceholderArt.Circle, flowers[i % flowers.Length], t, p, Vector2.one * 0.14f, 3);
            }
            YSort.Add(t.gameObject, true);
        }

        // ================= Riverside =================

        void BuildRiverside(Vector3 busker)
        {
            // Boardwalk planks.
            var plank = Hex("#E2C39C");
            Shape(transform, PlaceholderArt.Square, plank, new Vector3(0f, (KerbY + Bottom) / 2f, 0f),
                new Vector2(HalfWidth * 2f, KerbY - Bottom), GroundOrder);
            for (float y = Bottom; y < KerbY; y += 0.5f)
                Shape(transform, PlaceholderArt.Square, Hex("#D3B08A"), new Vector3(0f, y, 0f), new Vector2(HalfWidth * 2f, 0.04f), GroundOrder + 1);
            for (int i = 0; i < Scaled(40); i++)
            {
                float y = Mathf.Floor(Rand(Bottom, KerbY) * 2f) / 2f + 0.25f;
                Shape(transform, PlaceholderArt.Square, Hex("#D3B08A"), new Vector3(Rand(-HalfWidth, HalfWidth), y, 0f), new Vector2(0.04f, 0.5f), GroundOrder + 1);
            }
            Strip("Kerb", KerbY - 0.06f, 0.14f, Hex("#B98F67"), GroundOrder + 2);

            // Pubs and a boathouse along the top.
            Color[] fronts = { Hex("#3F7F72"), Hex("#B85C4B"), Hex("#3F7F72"), Hex("#4F6C9E"), Hex("#B85C4B"), Hex("#3F7F72"), Hex("#4F6C9E") };
            Row(4.2f, (pos, width, i) => BuildPub(pos, width, fronts[i % fronts.Length], i % 2 == 0));

            // The river along the bottom, behind a railing.
            const float riverTop = Bottom + 2.85f; // (keeps clear of the lower walkway and props)
            Shape(transform, PlaceholderArt.Square, Hex("#86C9DB"), new Vector3(0f, (riverTop + Bottom) / 2f, 0f),
                new Vector2(HalfWidth * 2f, riverTop - Bottom), GroundOrder + 3);
            for (int i = 0; i < Scaled(26); i++)
            {
                var p = new Vector3(Rand(-HalfWidth, HalfWidth), Rand(Bottom + 0.3f, riverTop - 0.25f), 0f);
                PlaceholderArt.CreateRounded("Ripple", 0.03f, Hex("#B4E0EA"), transform, p, new Vector2(Rand(0.5f, 1.2f), 0.06f), GroundOrder + 4);
            }
            var boat = Group("Boat", new Vector3(6.2f, riverTop - 0.45f, 0f));
            Shape(boat, PlaceholderArt.HalfCircle, Palette.Coral, new Vector3(0f, 0.1f, 0f), new Vector2(1.8f, -0.7f), GroundOrder + 5);
            PlaceholderArt.CreateRounded("Cabin", 0.06f, Palette.Cream, boat, new Vector3(-0.1f, 0.3f, 0f), new Vector2(0.7f, 0.4f), GroundOrder + 5);

            var railing = Group("Railing", new Vector3(0f, riverTop + 0.1f, 0f));
            PlaceholderArt.CreateRounded("Rail", 0.04f, Palette.Ink, railing, new Vector3(0f, 0.55f, 0f), new Vector2(HalfWidth * 2f, 0.08f), GroundOrder + 6);
            for (float x = -HalfWidth; x <= HalfWidth; x += 1f)
                PlaceholderArt.CreateRounded("Post", 0.03f, Palette.Ink, railing, new Vector3(x, 0.28f, 0f), new Vector2(0.07f, 0.56f), GroundOrder + 6);

            PitchRing(busker, Hex("#C9A57D"));
            // The props repeat along the wider street (a copy each side of the pitch's set).
            Spread(() =>
            {
                BuildPicnicTable(At(-6.6f, -2.4f));
                BuildPicnicTable(At(6.8f, -2.0f));
                BuildBarrel(At(-9.2f, 2.9f));
                BuildBarrel(At(-8.6f, 2.7f));
                BuildLamp(At(-3.6f, -3.4f));
                BuildLamp(At(3.6f, -3.4f));
                BuildLamp(At(9.6f, -3.4f));
            });
        }

        void BuildPub(Vector3 basePos, float width, Color color, bool sign)
        {
            var pub = Group("Pub", basePos);
            const float height = 2.8f;
            Shape(pub, PlaceholderArt.Square, color, new Vector3(0f, height / 2f, 0f), new Vector2(width, height), BackdropOrder);
            Shape(pub, PlaceholderArt.Square, Color.Lerp(color, Palette.Ink, 0.35f), new Vector3(0f, 1.32f, 0f), new Vector2(width, 0.12f), BackdropOrder + 1);
            UpperWindows(pub, width, 2.0f);
            Window(pub, new Vector3(-width * 0.25f, 0.62f, 0f), new Vector2(width * 0.3f, 0.6f), 0.08f);
            AddInterest(InterestKind.ShopWindow, new Vector3(basePos.x - width * 0.25f, KerbY - 0.12f, 0f));
            Window(pub, new Vector3(width * 0.32f, 0.62f, 0f), new Vector2(width * 0.2f, 0.6f), 0.08f);
            PlaceholderArt.CreateRounded("Door", 0.07f, Palette.Ink, pub, new Vector3(width * 0.05f, 0.55f, 0f), new Vector2(0.55f, 1.1f), BackdropOrder + 2);
            Doors.Add(basePos + new Vector3(width * 0.05f, 0f, 0f));
            if (sign)
            {
                PlaceholderArt.CreateRounded("SignBoard", 0.08f, Palette.Wood, pub, new Vector3(0f, 1.6f, 0f), new Vector2(width * 0.55f, 0.38f), BackdropOrder + 3);
                PlaceholderArt.CreateRounded("SignText", 0.03f, Palette.Cream, pub, new Vector3(0f, 1.6f, 0f), new Vector2(width * 0.4f, 0.08f), BackdropOrder + 4);
            }
            // Hanging baskets.
            for (int i = -1; i <= 1; i += 2)
            {
                var basket = new Vector3(i * width * 0.42f, 1.62f, 0f);
                Shape(pub, PlaceholderArt.Circle, Palette.Leaf, basket, Vector2.one * 0.42f, BackdropOrder + 3);
                Shape(pub, PlaceholderArt.Circle, Palette.Heart, basket + new Vector3(-0.08f, 0.06f, 0f), Vector2.one * 0.12f, BackdropOrder + 4);
                Shape(pub, PlaceholderArt.Circle, Palette.Butter, basket + new Vector3(0.1f, -0.04f, 0f), Vector2.one * 0.12f, BackdropOrder + 4);
            }
        }

        void BuildPicnicTable(Vector3 pos)
        {
            var t = PropGroup("PicnicTable", pos);
            AddInterest(InterestKind.Bench, pos + new Vector3(0f, -0.45f, 0f));
            Shadow(t, 2.2f);
            PlaceholderArt.CreateRounded("BenchBack", 0.06f, Hex("#B98F67"), t, new Vector3(0f, 0.75f, 0f), new Vector2(1.9f, 0.18f), 1);
            PlaceholderArt.CreateRounded("Top", 0.08f, Palette.Wood, t, new Vector3(0f, 0.5f, 0f), new Vector2(2.0f, 0.4f), 2);
            PlaceholderArt.CreateRounded("BenchFront", 0.06f, Hex("#B98F67"), t, new Vector3(0f, 0.16f, 0f), new Vector2(1.9f, 0.18f), 3);
            PlaceholderArt.CreateShape("Glass", PlaceholderArt.Circle, Palette.Butter, t, new Vector3(-0.5f, 0.56f, 0f), Vector2.one * 0.16f, 4);
            PlaceholderArt.CreateShape("Glass", PlaceholderArt.Circle, Palette.Butter, t, new Vector3(0.4f, 0.52f, 0f), Vector2.one * 0.16f, 4);
            YSort.Add(t.gameObject, true);
        }

        void BuildBarrel(Vector3 pos)
        {
            var t = PropGroup("Barrel", pos);
            Shadow(t, 0.7f);
            PlaceholderArt.CreateRounded("Body", 0.2f, Hex("#A8714B"), t, new Vector3(0f, 0.35f, 0f), new Vector2(0.6f, 0.7f), 1);
            PlaceholderArt.CreateRounded("Hoop", 0.02f, Palette.Ink, t, new Vector3(0f, 0.2f, 0f), new Vector2(0.6f, 0.06f), 2);
            PlaceholderArt.CreateRounded("Hoop", 0.02f, Palette.Ink, t, new Vector3(0f, 0.5f, 0f), new Vector2(0.6f, 0.06f), 2);
            YSort.Add(t.gameObject, true);
        }

        // ================= Neon Row (night-time) =================

        static readonly Color[] NeonColors = { Hex("#FF4FA3"), Hex("#4FE3FF"), Hex("#FFE14F"), Hex("#9B6BFF"), Hex("#59FF8C") };

        void BuildNightStrip(Vector3 busker)
        {
            // Dark tarmac with a few puddles catching the lights.
            Ground(Hex("#4A4C5C"), Hex("#54566A"), 0.6f);
            for (int i = 0; i < Scaled(8); i++)
            {
                var p = new Vector3(Rand(-HalfWidth + 1f, HalfWidth - 1f), Rand(Bottom + 0.4f, KerbY - 1.2f), 0f);
                var puddle = PlaceholderArt.CreateShape("Puddle", PlaceholderArt.Circle, Hex("#6E7397"), transform, p,
                    new Vector2(Rand(0.8f, 1.6f), Rand(0.25f, 0.4f)), GroundOrder + 2);
                PlaceholderArt.CreateShape("Glint", PlaceholderArt.Circle, NeonColors[i % NeonColors.Length], transform,
                    p + new Vector3(Rand(-0.2f, 0.2f), 0.02f, 0f), new Vector2(0.3f, 0.06f), GroundOrder + 3);
            }
            Strip("Kerb", KerbY - 0.06f, 0.14f, Hex("#6B6E82"), GroundOrder + 2);

            // Bars, a club and a late-night takeaway along the top, each with a neon sign.
            Color[] fronts = { Hex("#2E2A3F"), Hex("#3B2C3A"), Hex("#25324A"), Hex("#3A2E2A"), Hex("#2E2A3F"), Hex("#25324A"), Hex("#3B2C3A") };
            Row(4.2f, (pos, width, i) => BuildNightSpot(pos, width, fronts[i % fronts.Length], NeonColors[i % NeonColors.Length], i));

            PitchRing(busker, Hex("#6B6E82"));
            // The props repeat along the wider street (a copy each side of the pitch's set).
            Spread(() =>
            {
                BuildRope(At(-7.4f, 2.3f));
                BuildBin(At(8.8f, 2.6f));
                BuildBarrel(At(-9.6f, 2.8f));
                BuildLamp(At(-3.6f, -3.6f));
                BuildLamp(At(3.6f, -3.6f));
                BuildLamp(At(9.4f, -3.6f));
                BuildLamp(At(-9.4f, -3.6f));
            });
        }

        /// <summary>A bar or club front: dark walls, a glowing doorway and windows, and a neon sign that lights up.</summary>
        void BuildNightSpot(Vector3 basePos, float width, Color color, Color neon, int index)
        {
            var spot = Group("NightSpot", basePos);
            const float height = 2.8f;
            Shape(spot, PlaceholderArt.Square, color, new Vector3(0f, height / 2f, 0f), new Vector2(width, height), BackdropOrder);
            UpperWindows(spot, width, 2.1f);
            Window(spot, new Vector3(-width * 0.26f, 0.62f, 0f), new Vector2(width * 0.3f, 0.6f), 0.08f);
            AddInterest(InterestKind.ShopWindow, new Vector3(basePos.x - width * 0.26f, KerbY - 0.12f, 0f));

            // Doorway glowing in the sign's colour.
            var door = PlaceholderArt.CreateRounded("Door", 0.07f, Color.Lerp(neon, Palette.Ink, 0.55f), spot,
                new Vector3(width * 0.14f, 0.55f, 0f), new Vector2(0.6f, 1.1f), BackdropOrder + 2);
            PlaceholderArt.MakeUnlit(door);
            Doors.Add(basePos + new Vector3(width * 0.14f, 0f, 0f));

            // The neon sign: a bright outline with a glowing bar of "lettering" inside.
            var signPos = new Vector3(0f, 1.55f, 0f);
            float signW = width * 0.62f;
            var outline = PlaceholderArt.CreateRounded("NeonFrame", 0.12f, neon, spot, signPos, new Vector2(signW, 0.48f), BackdropOrder + 3);
            PlaceholderArt.MakeUnlit(outline);
            PlaceholderArt.CreateRounded("NeonBack", 0.09f, Color.Lerp(color, Palette.Ink, 0.4f), spot, signPos, new Vector2(signW - 0.1f, 0.38f), BackdropOrder + 4);
            // A few glowing "letters" (or a star, a cocktail glass, a note...).
            int letters = 3 + index % 3;
            float step = (signW - 0.5f) / letters;
            for (int l = 0; l < letters; l++)
            {
                var letter = PlaceholderArt.CreateRounded("NeonLetter", 0.03f, neon, spot,
                    signPos + new Vector3(-signW / 2f + 0.25f + step * (l + 0.5f), 0f, 0f), new Vector2(step * 0.6f, 0.2f), BackdropOrder + 5);
                PlaceholderArt.MakeUnlit(letter);
            }
            AddPointLight(spot, signPos + new Vector3(0f, -0.6f, 0f), 2.4f);
        }

        /// <summary>A velvet rope on brass posts outside the club.</summary>
        void BuildRope(Vector3 pos)
        {
            var t = PropGroup("Rope", pos);
            Shadow(t, 1.8f);
            for (int i = -1; i <= 1; i += 2)
            {
                PlaceholderArt.CreateRounded("Post", 0.04f, Palette.Coin, t, new Vector3(i * 0.75f, 0.4f, 0f), new Vector2(0.1f, 0.8f), 1);
                PlaceholderArt.CreateShape("Knob", PlaceholderArt.Circle, Palette.Coin, t, new Vector3(i * 0.75f, 0.82f, 0f), Vector2.one * 0.16f, 2);
            }
            PlaceholderArt.CreateShape("Rope", PlaceholderArt.HalfCircle, Hex("#C0304A"), t, new Vector3(0f, 0.74f, 0f), new Vector2(1.5f, -0.3f), 1);
            YSort.Add(t.gameObject, true);
        }

        // ================= Shared props =================

        void BuildTree(Vector3 position, float radius)
        {
            var tree = PropGroup("Tree", position);
            // Admirers stand beside the trunk, on the side nearer the middle of the street.
            AddInterest(InterestKind.Tree, position + new Vector3(position.x > 0f ? -0.55f : 0.55f, -0.15f, 0f));
            Shadow(tree, radius * 1.6f);
            const float trunkHeight = 0.75f;
            PlaceholderArt.CreateRounded("Trunk", 0.08f, Palette.Wood, tree,
                new Vector3(0f, trunkHeight / 2f, 0f), new Vector2(0.24f, trunkHeight + 0.2f), 1);
            float leavesY = trunkHeight + radius * 0.75f;
            PlaceholderArt.CreateShape("Leaves", PlaceholderArt.Circle, Palette.Leaf, tree,
                new Vector3(0f, leavesY, 0f), Vector2.one * radius * 2f, 2);
            PlaceholderArt.CreateShape("Highlight", PlaceholderArt.Circle, Palette.LeafLight, tree,
                new Vector3(-radius * 0.05f, leavesY + radius * 0.35f, 0f), new Vector2(radius * 0.95f, radius * 0.75f), 3);
            YSort.Add(tree.gameObject, true);
        }

        void BuildStall(Vector3 position)
        {
            var t = PropGroup("MarketStall", position);
            AddInterest(InterestKind.Stall, position + new Vector3(0f, -0.35f, 0f));
            Shadow(t, 2.2f);
            PlaceholderArt.CreateRounded("Crate", 0.08f, Palette.Wood, t, new Vector3(0f, 0.5f, 0f), new Vector2(1.9f, 1.0f), 1);
            Color[] fruit = { Palette.AwningRed, Palette.Butter, Palette.Leaf, Palette.Lavender, Palette.Coral };
            for (int i = 0; i < 9; i++)
            {
                PlaceholderArt.CreateShape("Fruit", PlaceholderArt.Circle, fruit[i % fruit.Length], t,
                    new Vector3(-0.8f + i * 0.2f, 1.02f + (i % 2) * 0.05f, 0f), Vector2.one * 0.24f, 2);
            }
            PlaceholderArt.CreateRounded("Awning", 0.2f, Palette.StallAwning, t, new Vector3(0f, 1.45f, 0f), new Vector2(2.3f, 0.55f), 3);
            for (int i = 0; i < 2; i++)
            {
                PlaceholderArt.CreateShape("AwningSpot", PlaceholderArt.Circle, Palette.Cream, t,
                    new Vector3(-0.55f + i * 0.75f, 1.32f, 0f), new Vector2(0.42f, 0.32f), 4);
            }
            YSort.Add(t.gameObject, true);
        }

        void BuildBench(Vector3 position)
        {
            var t = PropGroup("Bench", position);
            AddInterest(InterestKind.Bench, position + new Vector3(0f, -0.06f, 0f));
            Shadow(t, 2f);
            PlaceholderArt.CreateRounded("LegL", 0.04f, Palette.Ink, t, new Vector3(-0.7f, 0.15f, 0f), new Vector2(0.1f, 0.3f), 1);
            PlaceholderArt.CreateRounded("LegR", 0.04f, Palette.Ink, t, new Vector3(0.7f, 0.15f, 0f), new Vector2(0.1f, 0.3f), 1);
            PlaceholderArt.CreateRounded("Seat", 0.1f, Palette.Wood, t, new Vector3(0f, 0.42f, 0f), new Vector2(1.9f, 0.42f), 2);
            YSort.Add(t.gameObject, true);
        }

        void BuildLamp(Vector3 position)
        {
            var t = PropGroup("StreetLamp", position);
            Shadow(t, 0.5f);
            PlaceholderArt.CreateRounded("Post", 0.06f, Palette.Ink, t, new Vector3(0f, 1.0f, 0f), new Vector2(0.13f, 2.0f), 1);
            var globe = PlaceholderArt.CreateShape("Globe", PlaceholderArt.Circle, Palette.LampGlobe, t,
                new Vector3(0f, 2.15f, 0f), Vector2.one * 0.55f, 2);
            PlaceholderArt.MakeUnlit(globe);
            AddPointLight(t, new Vector3(0f, 1.6f, 0f), 3.2f);
            YSort.Add(t.gameObject, true);
        }

        // ================= Building blocks =================

        delegate void RowBuilder(Vector3 position, float width, int index);

        /// <summary>Fills the top edge with buildings of the given width.</summary>
        void Row(float width, RowBuilder build)
        {
            float x = -HalfWidth;
            int i = 0;
            while (x < HalfWidth)
            {
                build(new Vector3(x + width / 2f, KerbY, 0f), width, i);
                x += width;
                i++;
            }
        }

        void Ground(Color baseColor, Color tileColor, float skipChance, bool checker = false)
        {
            Shape(transform, PlaceholderArt.Square, baseColor, new Vector3(0f, (KerbY + Bottom) / 2f, 0f),
                new Vector2(HalfWidth * 2f, KerbY - Bottom), GroundOrder);
            for (int x = -(int)HalfWidth; x < (int)HalfWidth; x++)
            {
                for (int y = (int)Bottom; y < (int)KerbY; y++)
                {
                    bool draw = checker ? ((x + y) & 1) == 0 : _rng.NextDouble() >= skipChance;
                    if (!draw) continue;
                    PlaceholderArt.CreateRounded("Tile", 0.08f, tileColor, transform,
                        new Vector3(x + 0.5f, y + 0.5f, 0f), new Vector2(0.9f, 0.9f), GroundOrder + 1);
                }
            }
        }

        void Strip(string name, float y, float height, Color color, int order)
        {
            Shape(transform, PlaceholderArt.Square, color, new Vector3(0f, y, 0f), new Vector2(HalfWidth * 2f, height), order);
        }

        /// <summary>A faint path across the lower half: a second walkway for passers-by.</summary>
        void LowerPath()
        {
            float mid = (LowerPathMinY + LowerPathMaxY) / 2f;
            Shape(transform, PlaceholderArt.Square, new Color(0f, 0f, 0f, 0.06f), new Vector3(0f, mid, 0f),
                new Vector2(HalfWidth * 2f, LowerPathMaxY - LowerPathMinY), GroundMarkOrder - 2);
            foreach (float y in new[] { LowerPathMinY, LowerPathMaxY })
                Shape(transform, PlaceholderArt.Square, new Color(0f, 0f, 0f, 0.12f), new Vector3(0f, y, 0f),
                    new Vector2(HalfWidth * 2f, 0.08f), GroundMarkOrder - 1);
        }

        void PitchRing(Vector3 busker, Color color)
        {
            Shape(transform, PlaceholderArt.ThickRing, color, busker + new Vector3(0f, -0.35f, 0f), new Vector2(4.8f, 2.9f), GroundMarkOrder);
        }

        void UpperWindows(Transform parent, float width, float y)
        {
            int count = Mathf.FloorToInt(width / 1.05f);
            float spacing = width / count;
            for (int w = 0; w < count; w++)
                Window(parent, new Vector3(-width / 2f + spacing * (w + 0.5f), y, 0f), new Vector2(0.44f, 0.55f), 0.08f);
        }

        void Window(Transform parent, Vector3 pos, Vector2 size, float radius)
        {
            var win = PlaceholderArt.CreateRounded("Window", radius, Palette.Cream, parent, pos, size, BackdropOrder + 2);
            PlaceholderArt.MakeUnlit(win);
            _windows.Add(win);
        }

        void Awning(Transform parent, float width, float y, Color a, Color b)
        {
            const float stripe = 0.32f;
            int stripes = Mathf.FloorToInt(width / stripe);
            float start = -stripes * stripe / 2f + stripe / 2f;
            for (int s = 0; s < stripes; s++)
            {
                Color c = s % 2 == 0 ? a : b;
                var pos = new Vector3(start + s * stripe, y, 0f);
                Shape(parent, PlaceholderArt.Square, c, pos, new Vector2(stripe, 0.2f), BackdropOrder + 3);
                // Scalloped edge: half circles hanging below the stripe.
                Shape(parent, PlaceholderArt.HalfCircle, c, pos + new Vector3(0f, -0.1f, 0f), new Vector2(stripe, -stripe), BackdropOrder + 3);
            }
        }

        void AddPointLight(Transform parent, Vector3 localPos, float radius)
        {
            var lightGo = new GameObject("LampLight");
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.localPosition = localPos;
            var light = lightGo.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = Palette.LampLight;
            light.intensity = 0.75f;
            light.pointLightInnerRadius = 0.3f;
            light.pointLightOuterRadius = radius;
            light.enabled = false;
            _lampLights.Add(light);
        }

        Transform Group(string name, Vector3 position)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            t.localPosition = position;
            return t;
        }

        Transform PropGroup(string name, Vector3 position) => Group(name, position);

        void Shadow(Transform parent, float width)
        {
            PlaceholderArt.CreateShape("Shadow", PlaceholderArt.Circle, Palette.Shadow, parent,
                Vector3.zero, new Vector2(width, width * 0.3f), 0);
        }

        SpriteRenderer Shape(Transform parent, Sprite sprite, Color color, Vector3 pos, Vector2 size, int order)
        {
            return PlaceholderArt.CreateShape(sprite.name, sprite, color, parent, pos, size, order);
        }

        float Rand(float min, float max) => min + (float)_rng.NextDouble() * (max - min);

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
