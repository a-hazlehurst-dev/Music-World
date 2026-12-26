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
        /// <summary>
        /// The part of the scene you can be in: the whole street outdoors, a smaller room indoors (the pub).
        /// The camera, the busker and newcomers keep inside it.
        /// </summary>
        public static float RoomHalfWidth { get; private set; } = HalfWidth;
        public static float RoomBottom { get; private set; } = Bottom;
        /// <summary>How far down the camera shows: the room's bottom, or a little past it (the roofs along Neon Row's near side).</summary>
        public static float ViewBottom { get; private set; } = Bottom;
        /// <summary>Whether the scene has the lower walkway for passers-by (not indoors, not on the narrow footbridge or in Neon Row's alley).</summary>
        public static bool HasLowerPath { get; private set; } = true;
        /// <summary>The footbridge's deck: from the top railing (at the kerb) down to here, with the river below.</summary>
        const float BridgeBottom = -4.2f;
        /// <summary>Neon Row's alley: from the bars along the top down to here, where the buildings on the near side begin.</summary>
        const float AlleyBottom = -4.2f;
        /// <summary>Playing indoors (the pub): the music fills the whole room.</summary>
        public static bool Indoors { get; private set; }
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

        public enum InterestKind { Bench, Tree, Bin, ShopWindow, Vending, Stall, Tickets, Map, PubTable, Bar, Standing }

        /// <summary>Scenery a passer-by might stop at on their way: where to stand, and what it is.</summary>
        public sealed class Interest
        {
            public InterestKind Kind;
            public Vector3 Stand;
            /// <summary>Benches seat 3: who's sitting in each seat (null = free).</summary>
            public PasserBy[] Seats;
            public const float SeatSpacing = 0.6f;

            /// <summary>Where each place is, from Stand (pub tables, the bar and standing groups); null: a row like a bench.</summary>
            public Vector3[] SeatOffsets;

            public Vector3 SeatPosition(int seat) =>
                SeatOffsets != null ? Stand + SeatOffsets[seat] : Stand + new Vector3((seat - 1) * SeatSpacing, 0f, 0f);

            public int FreeSeats
            {
                get
                {
                    if (Seats == null) return 0;
                    int n = 0;
                    foreach (var s in Seats) if (s == null) n++;
                    return n;
                }
            }

            /// <summary>Sit (or stand) someone in a particular place straight away: the pub's regulars.</summary>
            public bool TakeSeat(PasserBy who, int seat)
            {
                if (Seats == null || seat < 0 || seat >= Seats.Length || Seats[seat] != null) return false;
                Seats[seat] = who;
                return true;
            }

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

            /// <summary>Ticket booths: who's queuing, front first (one per group, the others wait beside them).</summary>
            public List<PasserBy> Queue;
            public const int MaxQueue = 5;
            public const float QueueSpacing = 0.55f;

            /// <summary>Where the n-th in the queue stands: the front at the window, the rest in a line behind.</summary>
            public Vector3 QueueSpot(int place) => Stand + new Vector3(0.12f * (place % 2), -place * QueueSpacing, 0f);

            public void ReleaseSeat(PasserBy who)
            {
                if (Queue != null) Queue.Remove(who);
                if (Seats == null) return;
                for (int i = 0; i < Seats.Length; i++)
                    if (Seats[i] == who) Seats[i] = null;
            }
        }

        public readonly List<Interest> Interests = new List<Interest>();

        void AddInterest(InterestKind kind, Vector3 stand) =>
            Interests.Add(new Interest { Kind = kind, Stand = stand, Seats = kind == InterestKind.Bench ? new PasserBy[3] : null,
                Queue = kind == InterestKind.Tickets ? new List<PasserBy>() : null });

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
            RoomHalfWidth = venue.Indoors ? PubHalfWidth : HalfWidth;
            bool bridge = venue.Theme == VenueTheme.Footbridge;
            bool alley = venue.Theme == VenueTheme.NightStrip;
            RoomBottom = venue.Indoors ? PubBottom : bridge ? BridgeBottom - 0.8f : alley ? AlleyBottom - 0.8f : Bottom;
            ViewBottom = alley ? AlleyBottom - 1.7f : RoomBottom;
            Indoors = venue.Indoors;
            HasLowerPath = !venue.Indoors && !bridge && !alley;
            Obstacles.Clear();

            switch (venue.Theme)
            {
                case VenueTheme.StationUnderpass: BuildUnderpass(busker); break;
                case VenueTheme.ParkBandstand: BuildPark(busker); break;
                case VenueTheme.Riverside: BuildRiverside(busker); break;
                case VenueTheme.NightStrip: BuildNightStrip(busker); break;
                case VenueTheme.Docks: BuildDocks(busker); break;
                case VenueTheme.Footbridge: BuildFootbridge(busker); break;
                case VenueTheme.Pub: BuildPubInterior(busker); break;
                case VenueTheme.StudentUnion: BuildPubInterior(busker, true); break;
                case VenueTheme.SkyTower: BuildPubInterior(busker, false, true); break;
                default: BuildMarketSquare(busker); break;
            }
            if (HasLowerPath) LowerPath();
            ApplyTimeOfDay(false);
        }

        public void ApplyTimeOfDay(bool evening)
        {
            IsEvening = evening;
            if (Venue != null && Venue.Indoors)
            {
                // Indoors: the same warm lamplight whatever the time; the windows show the sky outside.
                if (_globalLight != null) { _globalLight.color = new Color(1f, 0.93f, 0.82f); _globalLight.intensity = 1f; }
                foreach (var w in _windows) w.color = evening ? Hex("#2E3358") : Hex("#BFE3F2");
                foreach (var l in _lampLights) l.enabled = true;
                return;
            }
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

        /// <summary>How one station's underpass looks: its colours, name and where things are along the wall.</summary>
        sealed class StationLook
        {
            public string Name, Platforms, OtherPlatforms, WayOut;
            public Color Floor, FloorTile, Wall, WallLine, StripeA, StripeB, Ceiling;
            public float[] Tunnels;   // wall x positions (on the 3-unit poster grid) of tunnel mouths
            public float MapX;        // the network map on the wall
            public int Mirror = 1;    // flips the street props left/right
            public bool Bench;
        }

        static StationLook LookFor(string venueName)
        {
            if (venueName.StartsWith("Old Quarter"))
                return new StationLook
                {
                    Name = "OLD QUARTER", Platforms = "PLATFORMS 1-2", OtherPlatforms = "PLATFORM 3", WayOut = "WAY OUT",
                    Floor = Hex("#CFC4B4"), FloorTile = Hex("#C2B6A4"), Wall = Hex("#EFE3CF"), WallLine = Hex("#E0D0B5"),
                    StripeA = Hex("#4E7D5B"), StripeB = Hex("#8E3B46"), Ceiling = Hex("#5B4F4A"),
                    Tunnels = new[] { -18f, -9f, 15f }, MapX = 6f, Mirror = -1, Bench = true
                };
            if (venueName.StartsWith("University"))
                return new StationLook
                {
                    Name = "UNIVERSITY", Platforms = "PLATFORMS 1-3", OtherPlatforms = "PLATFORM 4", WayOut = "CAMPUS",
                    Floor = Hex("#CACBDA"), FloorTile = Hex("#BDBED0"), Wall = Hex("#E6E1F2"), WallLine = Hex("#D8D1EA"),
                    StripeA = Palette.Lavender, StripeB = Palette.Butter, Ceiling = Hex("#4F4A6E"),
                    Tunnels = new[] { -15f, 9f, 21f }, MapX = -6f, Mirror = 1, Bench = false
                };
            if (venueName.StartsWith("Southbank"))
                return new StationLook
                {
                    Name = "SOUTHBANK", Platforms = "PLATFORMS 1-2", OtherPlatforms = "RIVER LINE", WayOut = "THEATRES",
                    Floor = Hex("#C4D2D6"), FloorTile = Hex("#B6C6CB"), Wall = Hex("#DCEEF0"), WallLine = Hex("#C8E2E6"),
                    StripeA = Hex("#3C6E9E"), StripeB = Palette.Teal, Ceiling = Hex("#3E5566"),
                    Tunnels = new[] { -21f, -12f, 12f, 24f }, MapX = 6f, Mirror = -1, Bench = true
                };
            return new StationLook
            {
                Name = "CENTRAL", Platforms = "PLATFORMS 1-4", OtherPlatforms = "PLATFORMS 5-8", WayOut = "WAY OUT",
                Floor = Hex("#C9CDD8"), FloorTile = Hex("#BCC1CE"), Wall = Hex("#E3E8EE"), WallLine = Hex("#D5DCE4"),
                StripeA = Palette.Teal, StripeB = Palette.Coral, Ceiling = Hex("#5A607A"),
                Tunnels = new[] { -24f, -12f, 12f, 24f }, MapX = -6f, Mirror = 1, Bench = false
            };
        }

        void BuildUnderpass(Vector3 busker)
        {
            var look = LookFor(Venue != null ? Venue.Name : "");
            Ground(look.Floor, look.FloorTile, 0.0f, checker: true);
            Strip("FloorEdge", KerbY - 0.06f, 0.14f, Color.Lerp(look.FloorTile, Palette.Ink, 0.15f), GroundOrder + 2);

            // Tiled wall with two stripes and a ceiling with strip lights.
            var wall = Group("Wall", new Vector3(0f, KerbY, 0f));
            Shape(wall, PlaceholderArt.Square, look.Wall, new Vector3(0f, 1.5f, 0f), new Vector2(HalfWidth * 2f, 3f), BackdropOrder);
            for (float x = -HalfWidth; x < HalfWidth; x += 0.5f)
                Shape(wall, PlaceholderArt.Square, look.WallLine, new Vector3(x, 1.5f, 0f), new Vector2(0.03f, 3f), BackdropOrder + 1);
            Shape(wall, PlaceholderArt.Square, look.StripeA, new Vector3(0f, 0.35f, 0f), new Vector2(HalfWidth * 2f, 0.22f), BackdropOrder + 2);
            Shape(wall, PlaceholderArt.Square, look.StripeB, new Vector3(0f, 0.6f, 0f), new Vector2(HalfWidth * 2f, 0.08f), BackdropOrder + 2);
            Shape(wall, PlaceholderArt.Square, look.Ceiling, new Vector3(0f, 2.6f, 0f), new Vector2(HalfWidth * 2f, 0.7f), BackdropOrder + 3);

            // Along the wall, on a 3-unit grid: the station's name in the middle, tunnels to the platforms and
            // the way out, the network map, and posters everywhere else.
            Color[] posters = { Palette.Lavender, Palette.Butter, Palette.Coral, Palette.Teal, Palette.Peach };
            int p = 0, tunnel = 0;
            for (float x = -HalfWidth + 3f; x <= HalfWidth - 3f; x += 3f, p++)
            {
                if (Mathf.Abs(x) < 0.5f)
                {
                    StationNameSign(wall, look);
                    continue;
                }
                if (System.Array.IndexOf(look.Tunnels, x) >= 0)
                {
                    // Beyond the ticket gates (right): the platforms, alternating; before them: the way out.
                    string sign = x > GateX ? (tunnel++ % 2 == 0 ? look.Platforms : look.OtherPlatforms) + " ^" : look.WayOut + " ^";
                    BuildTunnel(wall, x, sign, look);
                    continue;
                }
                if (Mathf.Abs(x - look.MapX) < 0.5f)
                {
                    BuildWallMap(wall, x, look);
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

            PitchRing(busker, Color.Lerp(look.FloorTile, Palette.Ink, 0.08f));
            // The props repeat along the wider street (a copy each side of the pitch's set).
            float m = look.Mirror;
            Spread(() =>
            {
                BuildPillar(At(-6.8f, -3.6f), look);
                BuildPillar(At(6.8f, -3.6f), look);
                BuildBin(At(m * 4.6f, -3.9f));
                BuildRecyclingBins(At(m * -3.9f, -4.3f));
                BuildVendingMachine(At(m * 9.0f, -1.6f));
                BuildTicketBooth(At(m * -9.4f, -1.9f), look);
                BuildSignpost(At(m * -5.0f, -1.0f), look);
                if (look.Bench) BuildBench(At(m * 8.2f, -4.7f));
            });
            // Ticket gates across the walkway to the right: everyone coming and going passes through them.
            TicketGates.Build(this, GateX, look.StripeA);
        }

        /// <summary>Where the ticket gates cross the walkway, right of the pitch.</summary>
        public const float GateX = 7.8f;
        /// <summary>The railing that closes off the walkway beyond the gates (the paid side, up to the platform tunnels).</summary>
        public const float FenceY = -0.95f;
        public bool HasTicketGates { get; set; }

        /// <summary>
        /// At a station, the walkway beyond the ticket gates is railed off from the rest of the floor: true if
        /// someone walking along laneY can't get to this spot (it's on the other side of the railing).
        /// </summary>
        public bool BehindRailing(float laneY, Vector3 spot) =>
            HasTicketGates && spot.x > GateX + 0.6f && (laneY > FenceY) != (spot.y > FenceY);

        /// <summary>How far either side of the gates' middle the cabinets reach, with room for a person.</summary>
        const float GateReach = 0.75f;

        /// <summary>On the paid side: past the gates and behind the railing.</summary>
        static bool PaidSide(Vector3 p) => p.x > GateX && p.y > FenceY;

        /// <summary>
        /// Where to walk next on the way from one spot to another: straight there, unless this is a station and the
        /// gates or their railing are between them. Then it's to the nearest gate, through the middle of it, or round
        /// the end of the railing.
        /// </summary>
        public Vector3 Way(Vector3 from, Vector3 to)
        {
            if (!HasTicketGates) return to;
            bool paid = PaidSide(from), wantsPaid = PaidSide(to);
            bool inGate = Mathf.Abs(from.x - GateX) < GateReach - 0.02f && from.y > BuskingSession.StreetMinY - 0.1f;
            if (paid == wantsPaid && !inGate) return paid ? to : RoundTheRailing(from, to);
            // In through the gates, or out; anyone already between the cabinets carries on (or steps back out).
            float dir = paid == wantsPaid ? (paid ? 1f : -1f) : wantsPaid ? 1f : -1f;
            float lane = TicketGates.LaneMiddle(from.y);
            var before = new Vector3(GateX - dir * GateReach, lane, 0f);
            var after = new Vector3(GateX + dir * GateReach, lane, 0f);
            if (inGate || (from - before).sqrMagnitude < 0.0025f) return after;
            return paid ? before : RoundTheRailing(from, before);
        }

        /// <summary>Between two spots on the unpaid side: by the end of the railing, if it's in the way.</summary>
        static Vector3 RoundTheRailing(Vector3 from, Vector3 to)
        {
            const float x = GateX - GateReach, y = FenceY - 0.3f;
            if ((from.x > x) == (to.x > x)) return to;
            float crossing = Mathf.Lerp(from.y, to.y, (x - from.x) / (to.x - from.x));
            // (Only when one of them is beyond the end of the railing, so has to come round it.)
            return crossing > y + 0.05f && Mathf.Min(from.y, to.y) < FenceY ? new Vector3(x, y, 0f) : to;
        }

        /// <summary>A place to stand near the busker, moved clear of the ticket gates and the railing, on the busker's side.</summary>
        public Vector3 ClearOfGates(Vector3 spot, Vector3 busker)
        {
            if (!HasTicketGates) return spot;
            if (Mathf.Abs(spot.x - GateX) < GateReach && spot.y > BuskingSession.StreetMinY - 0.15f)
                spot.x = GateX + (busker.x > GateX ? GateReach : -GateReach);
            else if (spot.x > GateX && Mathf.Abs(spot.y - FenceY) < 0.2f)
                spot.y = FenceY + (busker.y > FenceY ? 0.2f : -0.2f);
            return spot;
        }

        /// <summary>The station's name on a dark board with a roundel, in the middle of the wall.</summary>
        void StationNameSign(Transform wall, StationLook look)
        {
            const float letter = 0.3f;
            float w = PixelText.Width(look.Name, letter) + 1.3f;
            PlaceholderArt.CreateRounded("StationSign", 0.12f, Palette.Ink, wall, new Vector3(0f, 1.45f, 0f), new Vector2(w, 0.9f), BackdropOrder + 3);
            PlaceholderArt.CreateShape("SignRoundel", PlaceholderArt.Ring, look.StripeB, wall, new Vector3(-w / 2f + 0.45f, 1.45f, 0f), Vector2.one * 0.5f, BackdropOrder + 4);
            PlaceholderArt.CreateRounded("SignBar", 0.03f, look.StripeB, wall, new Vector3(-w / 2f + 0.45f, 1.45f, 0f), new Vector2(0.62f, 0.1f), BackdropOrder + 5);
            PixelText.Create("StationName", look.Name, Palette.Cream, wall, new Vector3(0.3f, 1.45f, 0f), letter, BackdropOrder + 5);
        }

        /// <summary>A tunnel mouth in the wall with a sign over it. People walking by may head into it.</summary>
        void BuildTunnel(Transform wall, float x, string sign, StationLook look)
        {
            // Tiled frame, the dark opening, and the tunnel going back to a lit far end.
            PlaceholderArt.CreateRounded("TunnelFrame", 0.5f, look.StripeA, wall, new Vector3(x, 1.1f, 0f), new Vector2(2.5f, 2.25f), BackdropOrder + 3);
            Shape(wall, PlaceholderArt.Square, look.StripeA, new Vector3(x, 0.3f, 0f), new Vector2(2.5f, 0.6f), BackdropOrder + 3);
            PlaceholderArt.CreateRounded("TunnelMouth", 0.45f, Hex("#2E3142"), wall, new Vector3(x, 1.0f, 0f), new Vector2(2.1f, 2.0f), BackdropOrder + 4);
            Shape(wall, PlaceholderArt.Square, Hex("#2E3142"), new Vector3(x, 0.3f, 0f), new Vector2(2.1f, 0.6f), BackdropOrder + 4);
            PlaceholderArt.CreateRounded("TunnelInner", 0.3f, Hex("#464B60"), wall, new Vector3(x, 0.8f, 0f), new Vector2(1.4f, 1.4f), BackdropOrder + 5);
            Shape(wall, PlaceholderArt.Square, Hex("#3A3E52"), new Vector3(x, 0.12f, 0f), new Vector2(1.4f, 0.24f), BackdropOrder + 5);
            var far = PlaceholderArt.CreateRounded("TunnelEnd", 0.2f, Hex("#9AA0B8"), wall, new Vector3(x, 0.7f, 0f), new Vector2(0.7f, 0.9f), BackdropOrder + 6);
            PlaceholderArt.MakeUnlit(far); // (glows a little at dusk)
            // The sign hangs on the ceiling band above.
            const float letter = 0.2f;
            float w = PixelText.Width(sign, letter) + 0.4f;
            PlaceholderArt.CreateRounded("TunnelSign", 0.06f, Palette.Butter, wall, new Vector3(x, 2.62f, 0f), new Vector2(w, 0.4f), BackdropOrder + 5);
            PixelText.Create("TunnelSignText", sign, Palette.Ink, wall, new Vector3(x, 2.62f, 0f), letter, BackdropOrder + 6);
            Doors.Add(new Vector3(x, KerbY, 0f));
        }

        /// <summary>The network map on the wall: coloured lines and stops. People stop to work out their route.</summary>
        void BuildWallMap(Transform wall, float x, StationLook look)
        {
            PlaceholderArt.CreateRounded("MapFrame", 0.08f, Palette.Ink, wall, new Vector3(x, 1.4f, 0f), new Vector2(2.6f, 1.8f), BackdropOrder + 3);
            PlaceholderArt.CreateRounded("MapPaper", 0.05f, Palette.Cream, wall, new Vector3(x, 1.4f, 0f), new Vector2(2.4f, 1.6f), BackdropOrder + 4);
            PixelText.Create("MapTitle", "NETWORK MAP", Palette.Ink, wall, new Vector3(x, 2.05f, 0f), 0.13f, BackdropOrder + 5);
            // Four lines, each a stepped route with stops along it.
            (Color c, float y1, float y2, float bend)[] lines =
            {
                (Palette.Teal, 1.75f, 1.35f, -0.3f), (Palette.Coral, 0.95f, 1.5f, 0.35f),
                (Palette.Lavender, 1.2f, 1.2f, 0f), (Palette.Butter, 1.6f, 0.85f, 0.6f),
            };
            for (int i = 0; i < lines.Length; i++)
            {
                var (c, y1, y2, bend) = lines[i];
                float left = x - 1.0f, right = x + 1.0f, mid = x + bend;
                Shape(wall, PlaceholderArt.Square, c, new Vector3((left + mid) / 2f, y1, 0f), new Vector2(mid - left, 0.06f), BackdropOrder + 5);
                Shape(wall, PlaceholderArt.Square, c, new Vector3(mid, (y1 + y2) / 2f, 0f), new Vector2(0.06f, Mathf.Abs(y2 - y1) + 0.06f), BackdropOrder + 5);
                Shape(wall, PlaceholderArt.Square, c, new Vector3((mid + right) / 2f, y2, 0f), new Vector2(right - mid, 0.06f), BackdropOrder + 5);
                foreach (var stop in new[] { new Vector3(left + 0.15f, y1, 0f), new Vector3(mid, y1, 0f), new Vector3(right - 0.2f, y2, 0f) })
                {
                    PlaceholderArt.CreateShape("Stop", PlaceholderArt.Circle, Palette.Ink, wall, stop, Vector2.one * 0.11f, BackdropOrder + 6);
                    PlaceholderArt.CreateShape("StopDot", PlaceholderArt.Circle, Palette.Cream, wall, stop, Vector2.one * 0.06f, BackdropOrder + 7);
                }
            }
            // "You are here".
            PlaceholderArt.CreateShape("YouAreHere", PlaceholderArt.Circle, Palette.AwningRed, wall, new Vector3(x + 0.35f, 1.2f, 0f), Vector2.one * 0.16f, BackdropOrder + 8);
            AddInterest(InterestKind.Map, new Vector3(x, KerbY - 0.12f, 0f));
        }

        /// <summary>A ticket booth: a little kiosk with a window, a counter and a TICKETS board on the roof.</summary>
        void BuildTicketBooth(Vector3 pos, StationLook look)
        {
            var t = PropGroup("TicketBooth", pos);
            Block(pos, 0.85f, 0.22f, 0.15f);
            AddInterest(InterestKind.Tickets, pos + new Vector3(0f, -0.45f, 0f));
            Shadow(t, 2f);
            PlaceholderArt.CreateRounded("Body", 0.1f, look.StripeA, t, new Vector3(0f, 0.85f, 0f), new Vector2(1.7f, 1.7f), 1);
            PlaceholderArt.CreateRounded("Base", 0.06f, Color.Lerp(look.StripeA, Palette.Ink, 0.35f), t, new Vector3(0f, 0.15f, 0f), new Vector2(1.7f, 0.3f), 2);
            var glass = PlaceholderArt.CreateRounded("Window", 0.08f, Palette.Cream, t, new Vector3(0f, 1.08f, 0f), new Vector2(1.2f, 0.7f), 2);
            PlaceholderArt.MakeUnlit(glass);
            _windows.Add(glass);
            // The clerk behind the glass.
            PlaceholderArt.CreateShape("Clerk", PlaceholderArt.Circle, Hex("#C98F6B"), t, new Vector3(0.25f, 1.1f, 0f), Vector2.one * 0.3f, 3);
            PlaceholderArt.CreateShape("ClerkCap", PlaceholderArt.HalfCircle, look.StripeB, t, new Vector3(0.25f, 1.2f, 0f), new Vector2(0.32f, 0.16f), 4);
            PlaceholderArt.CreateRounded("Counter", 0.03f, Palette.Ink, t, new Vector3(0f, 0.72f, 0f), new Vector2(1.36f, 0.08f), 4);
            PlaceholderArt.CreateRounded("Roof", 0.06f, Palette.Ink, t, new Vector3(0f, 1.78f, 0f), new Vector2(1.9f, 0.2f), 3);
            PlaceholderArt.CreateRounded("Board", 0.06f, Palette.Butter, t, new Vector3(0f, 2.1f, 0f), new Vector2(1.5f, 0.42f), 3);
            PixelText.Create("BoardText", "TICKETS", Palette.Ink, t, new Vector3(0f, 2.1f, 0f), 0.22f, 4);
            YSort.Add(t.gameObject, true);
        }

        /// <summary>A post with finger signs pointing to the platforms, tickets and the way out.</summary>
        void BuildSignpost(Vector3 pos, StationLook look)
        {
            var t = PropGroup("Signpost", pos);
            Block(pos, 0.08f, 0.05f);
            Shadow(t, 0.6f);
            PlaceholderArt.CreateRounded("Post", 0.04f, Palette.Ink, t, new Vector3(0f, 1.15f, 0f), new Vector2(0.1f, 2.3f), 1);
            // The ticket booth is on the far side of the post from the busker (mirrored at some stations).
            float tickets = -look.Mirror;
            string Arrow(string text, float side) => side < 0 ? "< " + text : text + " >";
            // Platforms are through the ticket gates on the right; the way out is back to the left.
            (string text, Color fill, Color ink, float y, float side)[] fingers =
            {
                (Arrow(look.Platforms, 1f), Palette.Butter, Palette.Ink, 2.05f, 1f),
                (Arrow("TICKETS", tickets), look.StripeA, Palette.Cream, 1.6f, tickets),
                (Arrow(look.WayOut, -1f), Palette.Cream, Palette.Ink, 1.15f, -1f),
            };
            const float letter = 0.15f;
            foreach (var (text, fill, ink, y, side) in fingers)
            {
                float w = PixelText.Width(text, letter) + 0.3f;
                var c = new Vector3(side * (w / 2f - 0.05f), y, 0f);
                PlaceholderArt.CreateRounded("Finger", 0.05f, fill, t, c, new Vector2(w, 0.3f), 2);
                PixelText.Create("FingerText", text, ink, t, c, letter, 3);
            }
            YSort.Add(t.gameObject, true);
        }

        /// <summary>A pair of recycling bins (green and blue) with a little label each.</summary>
        void BuildRecyclingBins(Vector3 pos)
        {
            var t = PropGroup("RecyclingBins", pos);
            Block(pos, 0.58f, 0.14f, 0.08f);
            AddInterest(InterestKind.Bin, pos + new Vector3(0.7f, -0.05f, 0f));
            Shadow(t, 1.2f);
            (float x, Color c)[] bins = { (-0.3f, Hex("#5E9E6E")), (0.3f, Hex("#4F7FB3")) };
            foreach (var (x, c) in bins)
            {
                PlaceholderArt.CreateRounded("Body", 0.08f, c, t, new Vector3(x, 0.38f, 0f), new Vector2(0.52f, 0.76f), 1);
                PlaceholderArt.CreateRounded("Lid", 0.05f, Color.Lerp(c, Palette.Ink, 0.4f), t, new Vector3(x, 0.79f, 0f), new Vector2(0.58f, 0.1f), 2);
                PlaceholderArt.CreateShape("Symbol", PlaceholderArt.Ring, Palette.Cream, t, new Vector3(x, 0.45f, 0f), Vector2.one * 0.22f, 2);
            }
            YSort.Add(t.gameObject, true);
        }

        void BuildPillar(Vector3 pos, StationLook look)
        {
            var t = PropGroup("Pillar", pos);
            Block(pos, 0.38f, 0.15f, 0.05f);
            Shadow(t, 1.1f);
            PlaceholderArt.CreateRounded("Column", 0.12f, Color.Lerp(look.FloorTile, Palette.Ink, 0.12f), t, new Vector3(0f, 1.3f, 0f), new Vector2(0.75f, 2.6f), 1);
            PlaceholderArt.CreateRounded("Band", 0.04f, look.StripeA, t, new Vector3(0f, 1.6f, 0f), new Vector2(0.75f, 0.14f), 2);
            // A small platform number plate on each pillar.
            PlaceholderArt.CreateRounded("Plate", 0.04f, Palette.Cream, t, new Vector3(0f, 2.05f, 0f), new Vector2(0.56f, 0.32f), 2);
            PixelText.Create("PlateText", pos.x < 0 ? "<1" : "2>", Palette.Ink, t, new Vector3(0f, 2.05f, 0f), 0.16f, 3);
            YSort.Add(t.gameObject, true);
        }

        void BuildBin(Vector3 pos)
        {
            var t = PropGroup("Bin", pos);
            Block(pos, 0.27f, 0.1f);
            AddInterest(InterestKind.Bin, pos + new Vector3(0.5f, -0.05f, 0f));
            Shadow(t, 0.6f);
            PlaceholderArt.CreateRounded("Body", 0.1f, Palette.StallAwning, t, new Vector3(0f, 0.35f, 0f), new Vector2(0.5f, 0.7f), 1);
            PlaceholderArt.CreateRounded("Lid", 0.06f, Palette.Ink, t, new Vector3(0f, 0.72f, 0f), new Vector2(0.58f, 0.12f), 2);
            YSort.Add(t.gameObject, true);
        }

        void BuildVendingMachine(Vector3 pos)
        {
            var t = PropGroup("VendingMachine", pos);
            Block(pos, 0.5f, 0.2f, 0.1f);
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

        /// <summary>The park's north gate, off to the right of the bandstand: people going that way have passed the busker.</summary>
        const float ParkGateX = 9f;

        /// <summary>A gap in the hedge with a stone post either side, and the gravel path up to the high street. Some of
        /// the people strolling by leave that way.</summary>
        void BuildParkGate()
        {
            Shape(transform, PlaceholderArt.Square, Hex("#EEDDBA"), new Vector3(ParkGateX, KerbY + 1.4f, 0f), new Vector2(1.7f, 3.2f), BackdropOrder + 1);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = ParkGateX + side * 1.05f;
                PlaceholderArt.CreateRounded("GatePost", 0.05f, Hex("#C9BBA0"), transform, new Vector3(x, KerbY + 0.6f, 0f), new Vector2(0.4f, 1.3f), BackdropOrder + 2);
                PlaceholderArt.CreateRounded("GateCap", 0.05f, Hex("#A8987C"), transform, new Vector3(x, KerbY + 1.28f, 0f), new Vector2(0.54f, 0.16f), BackdropOrder + 3);
            }
            Doors.Add(new Vector3(ParkGateX, KerbY, 0f));
        }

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
                var at = new Vector3(x + Rand(-0.3f, 0.3f), KerbY + 1.6f + Rand(0f, 0.6f), 0f);
                if (Mathf.Abs(at.x - ParkGateX) < 1.9f) continue; // the way out through the north gate
                Shape(transform, PlaceholderArt.Circle, green, at, Vector2.one * r * 2f, BackdropOrder - 1);
            }
            BuildParkGate();

            // The bandstand: a round stage with posts and a striped roof edge behind the busker.
            var stage = Group("Bandstand", busker + new Vector3(0f, -0.3f, 0f));
            Shape(stage, PlaceholderArt.Circle, Hex("#D9B48A"), new Vector3(0f, -0.12f, 0f), new Vector2(4.6f, 2.3f), GroundMarkOrder);
            Shape(stage, PlaceholderArt.Circle, Hex("#F3E3C7"), Vector3.zero, new Vector2(4.4f, 2.1f), GroundMarkOrder + 1);
            Shape(stage, PlaceholderArt.ThickRing, Hex("#E2C9A2"), Vector3.zero, new Vector2(3.4f, 1.6f), GroundMarkOrder + 2);
            for (int i = 0; i < 2; i++)
            {
                float x = i == 0 ? -1.9f : 1.9f;
                var post = PropGroup("BandstandPost", busker + new Vector3(x, -0.25f, 0f));
                Block(busker + new Vector3(x, -0.25f, 0f), 0.08f, 0.05f);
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
            Block(pos, 1.2f, 0.35f, 0.2f);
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
            Block(pos, 1.0f, 0.33f, 0.42f);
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
            Block(pos, 0.3f, 0.12f);
            Shadow(t, 0.7f);
            PlaceholderArt.CreateRounded("Body", 0.2f, Hex("#A8714B"), t, new Vector3(0f, 0.35f, 0f), new Vector2(0.6f, 0.7f), 1);
            PlaceholderArt.CreateRounded("Hoop", 0.02f, Palette.Ink, t, new Vector3(0f, 0.2f, 0f), new Vector2(0.6f, 0.06f), 2);
            PlaceholderArt.CreateRounded("Hoop", 0.02f, Palette.Ink, t, new Vector3(0f, 0.5f, 0f), new Vector2(0.6f, 0.06f), 2);
            YSort.Add(t.gameObject, true);
        }

        // ================= The Local (a pub, indoors) =================

        /// <summary>The pub's ways in and out (where patrons arrive and leave), on the back wall.</summary>
        public readonly List<Vector3> Entrances = new List<Vector3>();

        // The room's colours: the pub's by default; the Student Union paints them its own (see BuildPubInterior).
        Color PubFloor = Hex("#B07A4F"), PubPlank = Hex("#9C6A43"), PubWall = Hex("#7A3B3B"),
            PubPanel = Hex("#5E3A28"), PubPanelLine = Hex("#4A2D1F"), PubWood = Hex("#6B4128"), PubBrass = Hex("#E2B85A");

        /// <summary>The pub is one cosy room: about a screen across and a screen deep.</summary>
        const float PubHalfWidth = 10.5f, PubBottom = -7.2f;

        void BuildPubInterior(Vector3 busker, bool studentUnion = false, bool skyTower = false)
        {
            float w = PubHalfWidth * 2f;
            if (skyTower)
            {
                // The Sky Tower's roof terrace: warm dark paving, the night sky behind a glass railing, slate and
                // warm string lights.
                PubFloor = Hex("#6F6660"); PubPlank = Hex("#625A54"); PubWall = Hex("#1F2B4D");
                PubPanel = Hex("#3B4660"); PubPanelLine = Hex("#2B3449"); PubWood = Hex("#4A4F5E"); PubBrass = Hex("#FFD27A");
            }
            if (studentUnion)
            {
                // The Student Union bar: a scuffed blue-grey floor, bright blue walls, pale wood and neon yellow trim.
                PubFloor = Hex("#5B6075"); PubPlank = Hex("#50546A"); PubWall = Hex("#3E6FB0");
                PubPanel = Hex("#2E3550"); PubPanelLine = Hex("#232940"); PubWood = Hex("#8A6A4A"); PubBrass = Hex("#F4D35E");
            }
            // Outside the room: dark.
            Shape(transform, PlaceholderArt.Square, Hex("#241915"), new Vector3(0f, (KerbY + 4f + Bottom) / 2f, 0f),
                new Vector2(HalfWidth * 2f, KerbY + 4f - Bottom), GroundOrder - 5);
            // Wooden floorboards.
            Shape(transform, PlaceholderArt.Square, PubFloor, new Vector3(0f, (KerbY + PubBottom) / 2f, 0f),
                new Vector2(w, KerbY - PubBottom), GroundOrder);
            for (float y = PubBottom; y < KerbY; y += 0.45f)
                Shape(transform, PlaceholderArt.Square, PubPlank, new Vector3(0f, y, 0f), new Vector2(w, 0.04f), GroundOrder + 1);
            for (int i = 0; i < 40; i++)
            {
                float y = Mathf.Floor(Rand(PubBottom, KerbY) / 0.45f) * 0.45f + 0.225f;
                Shape(transform, PlaceholderArt.Square, PubPlank, new Vector3(Rand(-PubHalfWidth, PubHalfWidth), y, 0f), new Vector2(0.04f, 0.45f), GroundOrder + 1);
            }
            Shape(transform, PlaceholderArt.Square, PubPanelLine, new Vector3(0f, KerbY - 0.05f, 0f), new Vector2(w, 0.12f), GroundOrder + 2);

            // The side walls and the front (the near edge of the room).
            foreach (float side in new[] { -1f, 1f })
            {
                Shape(transform, PlaceholderArt.Square, PubPanel, new Vector3(side * (PubHalfWidth + 0.2f), (KerbY + 3f + PubBottom) / 2f, 0f),
                    new Vector2(0.4f, KerbY + 3f - PubBottom + 0.4f), GroundMarkOrder + 6);
                Shape(transform, PlaceholderArt.Square, PubPanelLine, new Vector3(side * PubHalfWidth, (KerbY + 3f + PubBottom) / 2f, 0f),
                    new Vector2(0.06f, KerbY + 3f - PubBottom + 0.4f), GroundMarkOrder + 7);
            }
            Shape(transform, PlaceholderArt.Square, PubPanel, new Vector3(0f, PubBottom - 0.2f, 0f), new Vector2(w + 0.8f, 0.4f), GroundMarkOrder + 6);
            Shape(transform, PlaceholderArt.Square, PubPanelLine, new Vector3(0f, PubBottom, 0f), new Vector2(w, 0.06f), GroundMarkOrder + 7);

            // The back wall: deep red paper over dark wood panelling, a picture rail, and a beamed ceiling.
            var wall = Group("Wall", new Vector3(0f, KerbY, 0f));
            if (skyTower) { BuildSkyTowerBack(wall, w, busker); return; }
            Shape(wall, PlaceholderArt.Square, PubWall, new Vector3(0f, 1.5f, 0f), new Vector2(w, 3f), BackdropOrder);
            Shape(wall, PlaceholderArt.Square, PubPanel, new Vector3(0f, 0.45f, 0f), new Vector2(w, 0.9f), BackdropOrder + 1);
            for (float x = -PubHalfWidth; x < PubHalfWidth; x += 0.8f)
                Shape(wall, PlaceholderArt.Square, PubPanelLine, new Vector3(x, 0.45f, 0f), new Vector2(0.04f, 0.9f), BackdropOrder + 1);
            Shape(wall, PlaceholderArt.Square, PubPanelLine, new Vector3(0f, 0.92f, 0f), new Vector2(w, 0.07f), BackdropOrder + 2);
            Shape(wall, PlaceholderArt.Square, PubWood, new Vector3(0f, 2.75f, 0f), new Vector2(w, 0.5f), BackdropOrder + 3);
            for (float x = -PubHalfWidth + 1.5f; x < PubHalfWidth; x += 3.5f)
                Shape(wall, PlaceholderArt.Square, PubPanelLine, new Vector3(x, 2.75f, 0f), new Vector2(0.3f, 0.5f), BackdropOrder + 4);

            // Along the wall: the front door, the fireplace, a window, the open mic chalkboard behind the stage,
            // and the bar (with its shelves of bottles) along the right, with a dartboard at the end.
            BuildPubDoor(wall, -8.6f);
            if (studentUnion)
            {
                // Gig posters plastered over the wall where the pub has its fireplace, and a cheap beer sign.
                BuildPosterWall(wall, -5.4f);
                PubWindow(wall, -2.8f);
                BuildChalkboard(wall, 0.3f);
                BuildPubBar(new Vector3(6.2f, KerbY - 0.55f, 0f), 6.2f, wall);
                BuildBeerSign(wall, 6.2f);
                BuildDartboard(wall, 9.8f);
                BuildPoster(wall, -7.0f, 1.8f, Hex("#FF6B9A"), "GIG");
                BuildPoster(wall, 2.6f, 1.75f, Hex("#59D98E"), "QUIZ");
            }
            else
            {
                BuildFireplace(wall, -5.4f);
                PubWindow(wall, -2.8f);
                BuildChalkboard(wall, 0.3f);
                BuildPubBar(new Vector3(6.2f, KerbY - 0.55f, 0f), 6.2f, wall);
                BuildDartboard(wall, 9.8f);
                BuildPicture(wall, -7.0f, PubBrass);
                BuildPicture(wall, 2.6f, Palette.Cream);
            }
            // Hanging lamps from the beams, glowing.
            for (float x = -PubHalfWidth + 1.5f; x < PubHalfWidth; x += 3.5f)
            {
                var lamp = PlaceholderArt.CreateShape("PubLamp", PlaceholderArt.HalfCircle, PubBrass, wall, new Vector3(x, 2.35f, 0f), new Vector2(0.5f, 0.28f), BackdropOrder + 5);
                PlaceholderArt.MakeUnlit(lamp);
                PlaceholderArt.CreateRounded("Flex", 0.01f, Palette.Ink, wall, new Vector3(x, 2.48f, 0f), new Vector2(0.03f, 0.2f), BackdropOrder + 4);
                AddPointLight(wall, new Vector3(x, 1.8f, 0f), 4.5f);
            }

            // The stage: a low wooden platform with a rug, a mic stand and a little amp.
            var stage = Group("Stage", busker + new Vector3(0f, -0.35f, 0f));
            PlaceholderArt.CreateRounded("Platform", 0.12f, PubWood, stage, Vector3.zero, new Vector2(4.4f, 2.7f), GroundMarkOrder);
            PlaceholderArt.CreateRounded("PlatformTop", 0.1f, Hex("#8A5A38"), stage, new Vector3(0f, 0.08f, 0f), new Vector2(4.2f, 2.5f), GroundMarkOrder + 1);
            PlaceholderArt.CreateRounded("Rug", 0.2f, Hex("#9E3D3D"), stage, new Vector3(0f, 0.05f, 0f), new Vector2(3.2f, 1.8f), GroundMarkOrder + 2);
            PlaceholderArt.CreateRounded("RugBorder", 0.18f, Hex("#D9A441"), stage, new Vector3(0f, 0.05f, 0f), new Vector2(2.8f, 1.45f), GroundMarkOrder + 3);
            PlaceholderArt.CreateRounded("RugMiddle", 0.16f, Hex("#9E3D3D"), stage, new Vector3(0f, 0.05f, 0f), new Vector2(2.6f, 1.25f), GroundMarkOrder + 4);
            var mic = PropGroup("MicStand", busker + new Vector3(-1.1f, 0.15f, 0f));
            PlaceholderArt.CreateRounded("Base", 0.03f, Palette.Ink, mic, new Vector3(0f, 0.03f, 0f), new Vector2(0.4f, 0.06f), 1);
            PlaceholderArt.CreateRounded("Pole", 0.02f, Hex("#9AA0AC"), mic, new Vector3(0f, 0.6f, 0f), new Vector2(0.05f, 1.2f), 1);
            PlaceholderArt.CreateShape("Mic", PlaceholderArt.Circle, Palette.Ink, mic, new Vector3(0f, 1.22f, 0f), new Vector2(0.14f, 0.18f), 2);
            YSort.Add(mic.gameObject, true);
            var amp = PropGroup("Amp", busker + new Vector3(1.4f, 0.1f, 0f));
            Block(busker + new Vector3(1.4f, 0.1f, 0f), 0.35f, 0.12f);
            Shadow(amp, 0.8f);
            PlaceholderArt.CreateRounded("Cab", 0.05f, Hex("#2C2C34"), amp, new Vector3(0f, 0.3f, 0f), new Vector2(0.7f, 0.6f), 1);
            PlaceholderArt.CreateRounded("Grille", 0.04f, Hex("#55555F"), amp, new Vector3(0f, 0.26f, 0f), new Vector2(0.56f, 0.4f), 2);
            PlaceholderArt.CreateRounded("Panel", 0.02f, PubBrass, amp, new Vector3(0f, 0.53f, 0f), new Vector2(0.56f, 0.06f), 2);
            YSort.Add(amp.gameObject, true);

            // Tables packed in around the stage, and spots where friends stand chatting with drinks.
            foreach (var t in new[] { new Vector2(-7.4f, 0.9f), new Vector2(-3.9f, 1.0f), new Vector2(3.6f, 0.4f), new Vector2(7.6f, -0.9f),
                                      new Vector2(-7.6f, -2.6f), new Vector2(-4.4f, -5.4f), new Vector2(4.6f, -5.6f), new Vector2(8.0f, -4.4f),
                                      new Vector2(-8.4f, -6.0f) })
                BuildPubTable(new Vector3(t.x, t.y, 0f));
            foreach (var g in new[] { new Vector2(-1.2f, 1.5f), new Vector2(4.6f, -2.4f), new Vector2(-4.6f, -2.0f), new Vector2(0.4f, -5.9f),
                                      new Vector2(8.6f, 1.4f) })
                AddStandingGroup(new Vector3(g.x, g.y, 0f));
        }

        /// <summary>
        /// The Sky Tower's roof terrace above the town: the evening sky with stars, the town's skyline below it with
        /// lit windows, a glass railing along the edge of the roof, the lift up (the way in and out), a bar, warm
        /// string lights, planters, the stage and tables. The same room plan as The Local, so nobody gets stuck.
        /// </summary>
        void BuildSkyTowerBack(Transform wall, float w, Vector3 busker)
        {
            // The sky: deep blue, lighter towards the horizon, with a scatter of stars and a moon.
            Shape(wall, PlaceholderArt.Square, PubWall, new Vector3(0f, 1.5f, 0f), new Vector2(w, 3f), BackdropOrder);
            Shape(wall, PlaceholderArt.Square, Hex("#33457A"), new Vector3(0f, 0.75f, 0f), new Vector2(w, 1.5f), BackdropOrder);
            Shape(wall, PlaceholderArt.Square, Hex("#5A5F8E"), new Vector3(0f, 0.3f, 0f), new Vector2(w, 0.6f), BackdropOrder);
            for (int i = 0; i < 26; i++)
            {
                var star = PlaceholderArt.CreateShape("Star", PlaceholderArt.Circle, Palette.Cream, wall, new Vector3(Rand(-PubHalfWidth, PubHalfWidth), Rand(1.6f, 2.9f), 0f), Vector2.one * Rand(0.04f, 0.08f), BackdropOrder + 1);
                PlaceholderArt.MakeUnlit(star);
            }
            var moon = PlaceholderArt.CreateShape("Moon", PlaceholderArt.Circle, Hex("#FFF4D6"), wall, new Vector3(-6.2f, 2.45f, 0f), Vector2.one * 0.5f, BackdropOrder + 1);
            PlaceholderArt.MakeUnlit(moon);
            // The skyline: blocks of the town in silhouette, each with a few lit windows.
            for (float x = -PubHalfWidth; x < PubHalfWidth; )
            {
                float bw = Rand(0.7f, 1.6f), bh = Rand(1.1f, 2.3f); // tall enough to rise well above the railing
                var block = Hex(Rand(0f, 1f) < 0.5f ? "#2A3352" : "#323C5E");
                PlaceholderArt.CreateRounded("Skyline", 0.04f, block, wall, new Vector3(x + bw / 2f, bh / 2f, 0f), new Vector2(bw, bh), BackdropOrder + 2);
                for (float wy = 0.18f; wy < bh - 0.1f; wy += 0.22f)
                    for (float wx = x + 0.15f; wx < x + bw - 0.1f; wx += 0.22f)
                        if (Rand(0f, 1f) < 0.35f)
                        {
                            var lit = PlaceholderArt.CreateRounded("LitWindow", 0.01f, Hex("#FFD98A"), wall, new Vector3(wx, wy, 0f), new Vector2(0.09f, 0.1f), BackdropOrder + 3);
                            PlaceholderArt.MakeUnlit(lit);
                        }
                x += bw + Rand(0.05f, 0.3f);
            }
            // The glass railing along the roof's edge: tinted panes between slim posts, with a handrail on top.
            Shape(wall, PlaceholderArt.Square, new Color(0.12f, 0.18f, 0.3f, 0.35f), new Vector3(0f, 0.45f, 0f), new Vector2(w, 0.9f), BackdropOrder + 4); // dark, see-through glass
            for (float x = -PubHalfWidth; x <= PubHalfWidth; x += 1.4f)
                Shape(wall, PlaceholderArt.Square, Hex("#C9D3DC"), new Vector3(x, 0.45f, 0f), new Vector2(0.06f, 0.9f), BackdropOrder + 5);
            Shape(wall, PlaceholderArt.Square, Hex("#DDE4EA"), new Vector3(0f, 0.92f, 0f), new Vector2(w, 0.08f), BackdropOrder + 5);

            // The lift (the way in and out), the bar along the right, and planters along the railing.
            BuildPubDoor(wall, -8.6f);
            // The bar's back: a slate wall under a little canopy, holding the mirror and the shelves of bottles.
            PlaceholderArt.CreateRounded("BarBackWall", 0.08f, Hex("#3A3F4E"), wall, new Vector3(6.2f, 1.45f, 0f), new Vector2(6.6f, 2.9f), BackdropOrder + 2);
            PlaceholderArt.CreateRounded("BarCanopy", 0.06f, Hex("#2A2E3A"), wall, new Vector3(6.2f, 2.95f, 0f), new Vector2(7.2f, 0.3f), BackdropOrder + 3);
            PlaceholderArt.CreateRounded("BarCanopyTrim", 0.02f, PubBrass, wall, new Vector3(6.2f, 2.8f, 0f), new Vector2(7.0f, 0.05f), BackdropOrder + 3);
            BuildPubBar(new Vector3(6.2f, KerbY - 0.55f, 0f), 6.2f, wall);
            foreach (float px in new[] { -5.6f, -2.6f, 2.4f })
            {
                PlaceholderArt.CreateRounded("Planter", 0.06f, Hex("#5B6272"), wall, new Vector3(px, 0.22f, 0f), new Vector2(0.9f, 0.4f), BackdropOrder + 6);
                PlaceholderArt.CreateShape("Shrub", PlaceholderArt.Circle, Hex("#5E9C6A"), wall, new Vector3(px - 0.15f, 0.55f, 0f), new Vector2(0.55f, 0.45f), BackdropOrder + 6);
                PlaceholderArt.CreateShape("Shrub", PlaceholderArt.Circle, Hex("#6FB07A"), wall, new Vector3(px + 0.2f, 0.6f, 0f), new Vector2(0.45f, 0.4f), BackdropOrder + 6);
            }
            // Warm string lights swagged on a thin wire between slim posts, glowing.
            float Sag(float x) => 2.55f - 0.25f * Mathf.Abs(Mathf.Sin((x + PubHalfWidth) / 3.5f * Mathf.PI));
            for (float px = -PubHalfWidth + 0.2f; px <= PubHalfWidth; px += 3.5f)
                if (px < 2.6f || px > 9.8f) // (over the bar, the wire hangs from its canopy)
                PlaceholderArt.CreateRounded("LightPost", 0.02f, Hex("#2A2E3A"), wall, new Vector3(px, 1.3f, 0f), new Vector2(0.07f, 2.6f), BackdropOrder + 6);
            for (float x = -PubHalfWidth + 0.2f; x < PubHalfWidth; x += 0.1f)
                Shape(wall, PlaceholderArt.Square, Hex("#2A2E3A"), new Vector3(x + 0.05f, Sag(x + 0.05f), 0f), new Vector2(0.11f, 0.025f), BackdropOrder + 6);
            for (float x = -PubHalfWidth + 0.55f; x < PubHalfWidth; x += 0.7f)
            {
                var bulb = PlaceholderArt.CreateShape("Bulb", PlaceholderArt.Circle, PubBrass, wall, new Vector3(x, Sag(x) - 0.08f, 0f), Vector2.one * 0.13f, BackdropOrder + 7);
                PlaceholderArt.MakeUnlit(bulb);
            }
            // Soft pools of warm light on the paving by the bar and round the stage.
            foreach (var (pos, size) in new[] { (new Vector3(6.2f, KerbY - 1.3f, 0f), new Vector2(7.5f, 2.2f)), (busker + new Vector3(0f, -0.3f, 0f), new Vector2(7f, 4.2f)) })
                Shape(transform, PlaceholderArt.Circle, new Color(1f, 0.82f, 0.5f, 0.14f), pos, size, GroundOrder + 3);
            for (float x = -PubHalfWidth + 1.5f; x < PubHalfWidth; x += 3.5f) AddPointLight(wall, new Vector3(x, 1.8f, 0f), 4.5f);

            // The stage, a mic and an amp, as in The Local, on a slate platform.
            var stage = Group("Stage", busker + new Vector3(0f, -0.35f, 0f));
            PlaceholderArt.CreateRounded("Platform", 0.12f, PubWood, stage, Vector3.zero, new Vector2(4.4f, 2.7f), GroundMarkOrder);
            PlaceholderArt.CreateRounded("PlatformTop", 0.1f, Hex("#5E6474"), stage, new Vector3(0f, 0.08f, 0f), new Vector2(4.2f, 2.5f), GroundMarkOrder + 1);
            PlaceholderArt.CreateRounded("Rug", 0.2f, Hex("#2F5D8A"), stage, new Vector3(0f, 0.05f, 0f), new Vector2(3.2f, 1.8f), GroundMarkOrder + 2);
            PlaceholderArt.CreateRounded("RugBorder", 0.18f, PubBrass, stage, new Vector3(0f, 0.05f, 0f), new Vector2(2.8f, 1.45f), GroundMarkOrder + 3);
            PlaceholderArt.CreateRounded("RugMiddle", 0.16f, Hex("#2F5D8A"), stage, new Vector3(0f, 0.05f, 0f), new Vector2(2.6f, 1.25f), GroundMarkOrder + 4);
            var mic = PropGroup("MicStand", busker + new Vector3(-1.1f, 0.15f, 0f));
            PlaceholderArt.CreateRounded("Base", 0.03f, Palette.Ink, mic, new Vector3(0f, 0.03f, 0f), new Vector2(0.4f, 0.06f), 1);
            PlaceholderArt.CreateRounded("Pole", 0.02f, Hex("#9AA0AC"), mic, new Vector3(0f, 0.6f, 0f), new Vector2(0.05f, 1.2f), 1);
            PlaceholderArt.CreateShape("Mic", PlaceholderArt.Circle, Palette.Ink, mic, new Vector3(0f, 1.22f, 0f), new Vector2(0.14f, 0.18f), 2);
            YSort.Add(mic.gameObject, true);
            foreach (var t in new[] { new Vector2(-7.4f, 0.9f), new Vector2(-3.9f, 1.0f), new Vector2(3.6f, 0.4f), new Vector2(7.6f, -0.9f),
                                      new Vector2(-7.6f, -2.6f), new Vector2(-4.4f, -5.4f), new Vector2(4.6f, -5.6f), new Vector2(8.0f, -4.4f),
                                      new Vector2(-8.4f, -6.0f) })
                BuildPubTable(new Vector3(t.x, t.y, 0f));
            foreach (var g in new[] { new Vector2(-1.2f, 1.5f), new Vector2(4.6f, -2.4f), new Vector2(-4.6f, -2.0f), new Vector2(0.4f, -5.9f),
                                      new Vector2(8.6f, 1.4f) })
                AddStandingGroup(new Vector3(g.x, g.y, 0f));
        }

        void BuildPubDoor(Transform wall, float x)
        {
            PlaceholderArt.CreateRounded("DoorFrame", 0.06f, PubWood, wall, new Vector3(x, 0.95f, 0f), new Vector2(1.5f, 1.95f), BackdropOrder + 3);
            PlaceholderArt.CreateRounded("Door", 0.05f, Hex("#2F4F3E"), wall, new Vector3(x, 0.9f, 0f), new Vector2(1.2f, 1.8f), BackdropOrder + 4);
            var glass = PlaceholderArt.CreateRounded("DoorGlass", 0.05f, Palette.Cream, wall, new Vector3(x, 1.3f, 0f), new Vector2(0.8f, 0.6f), BackdropOrder + 5);
            PlaceholderArt.MakeUnlit(glass);
            _windows.Add(glass);
            PlaceholderArt.CreateShape("Handle", PlaceholderArt.Circle, PubBrass, wall, new Vector3(x + 0.42f, 0.85f, 0f), Vector2.one * 0.09f, BackdropOrder + 5);
            PlaceholderArt.CreateRounded("SignBack", 0.04f, Palette.Ink, wall, new Vector3(x, 2.15f, 0f), new Vector2(2.3f, 0.34f), BackdropOrder + 5);
            PixelText.Create("Entrance", "WAY IN & OUT", Hex("#7CE08A"), wall, new Vector3(x - PixelText.Width("WAY IN & OUT", 0.18f) / 2f, 2.06f, 0f), 0.18f, BackdropOrder + 6);
            var at = new Vector3(x, KerbY - 0.15f, 0f);
            Entrances.Add(at);
            Doors.Add(at);
        }

        void PubWindow(Transform wall, float x)
        {
            PlaceholderArt.CreateRounded("WindowFrame", 0.06f, PubWood, wall, new Vector3(x, 1.75f, 0f), new Vector2(1.5f, 1.15f), BackdropOrder + 3);
            Window(wall, new Vector3(x, 1.75f, 0f), new Vector2(1.3f, 0.95f), 0.05f);
            _windows[_windows.Count - 1].sortingOrder = BackdropOrder + 4;
            Shape(wall, PlaceholderArt.Square, PubWood, new Vector3(x, 1.75f, 0f), new Vector2(0.06f, 0.95f), BackdropOrder + 5);
            Shape(wall, PlaceholderArt.Square, PubWood, new Vector3(x, 1.75f, 0f), new Vector2(1.3f, 0.06f), BackdropOrder + 5);
        }

        void BuildPicture(Transform wall, float x, Color frame)
        {
            float y = Rand(1.6f, 1.95f);
            PlaceholderArt.CreateRounded("Frame", 0.03f, frame, wall, new Vector3(x, y, 0f), new Vector2(0.75f, 0.6f), BackdropOrder + 3);
            PlaceholderArt.CreateRounded("Canvas", 0.02f, Hex("#7FA6C9"), wall, new Vector3(x, y, 0f), new Vector2(0.6f, 0.45f), BackdropOrder + 4);
            PlaceholderArt.CreateShape("Hill", PlaceholderArt.HalfCircle, Hex("#6FA15A"), wall, new Vector3(x - 0.08f, y - 0.2f, 0f), new Vector2(0.5f, 0.3f), BackdropOrder + 5);
        }

        /// <summary>A gig poster on the wall: a bright sheet with a word in big letters and a stripe.</summary>
        void BuildPoster(Transform wall, float x, float y, Color color, string word)
        {
            PlaceholderArt.CreateRounded("Poster", 0.02f, color, wall, new Vector3(x, y, 0f), new Vector2(0.7f, 0.95f), BackdropOrder + 3);
            PlaceholderArt.CreateRounded("PosterStripe", 0.01f, Palette.Cream, wall, new Vector3(x, y - 0.25f, 0f), new Vector2(0.55f, 0.1f), BackdropOrder + 4);
            PixelText.Create("PosterText", word, Palette.Ink, wall, new Vector3(x, y + 0.12f, 0f), 0.18f, BackdropOrder + 4);
        }

        /// <summary>A patch of wall covered in overlapping posters and flyers.</summary>
        void BuildPosterWall(Transform wall, float x)
        {
            Color[] colors = { Hex("#FF6B9A"), Hex("#F4D35E"), Hex("#59D98E"), Hex("#7FD1FF"), Hex("#C39BFF"), Palette.Cream };
            string[] words = { "BAND", "FRESH", "PARTY", "", "LIVE", "" };
            for (int i = 0; i < 6; i++)
            {
                float px = x - 0.95f + (i % 3) * 0.95f + Rand(-0.08f, 0.08f), py = (i < 3 ? 1.95f : 0.95f) + Rand(-0.08f, 0.08f);
                if (words[i].Length > 0) BuildPoster(wall, px, py, colors[i], words[i]);
                else PlaceholderArt.CreateRounded("Flyer", 0.02f, colors[i], wall, new Vector3(px, py, 0f), new Vector2(0.5f, 0.65f), BackdropOrder + 3);
            }
        }

        /// <summary>A glowing sign over the bar: cheap beer.</summary>
        void BuildBeerSign(Transform wall, float x)
        {
            var back = PlaceholderArt.CreateRounded("SignBack", 0.08f, Hex("#232940"), wall, new Vector3(x, 2.5f, 0f), new Vector2(2.4f, 0.42f), BackdropOrder + 6);
            var text = PixelText.Create("SignText", "£2 PINTS", PubBrass, wall, new Vector3(x, 2.5f, 0f), 0.22f, BackdropOrder + 7);
            PlaceholderArt.MakeUnlit(text);
        }

        void BuildDartboard(Transform wall, float x)
        {
            PlaceholderArt.CreateShape("Board", PlaceholderArt.Circle, Palette.Ink, wall, new Vector3(x, 1.75f, 0f), Vector2.one * 0.72f, BackdropOrder + 3);
            PlaceholderArt.CreateShape("Ring", PlaceholderArt.Circle, Hex("#C0392B"), wall, new Vector3(x, 1.75f, 0f), Vector2.one * 0.56f, BackdropOrder + 4);
            PlaceholderArt.CreateShape("Inner", PlaceholderArt.Circle, Palette.Cream, wall, new Vector3(x, 1.75f, 0f), Vector2.one * 0.42f, BackdropOrder + 5);
            PlaceholderArt.CreateShape("Treble", PlaceholderArt.Circle, Hex("#2E8B57"), wall, new Vector3(x, 1.75f, 0f), Vector2.one * 0.26f, BackdropOrder + 6);
            PlaceholderArt.CreateShape("Bull", PlaceholderArt.Circle, Hex("#C0392B"), wall, new Vector3(x, 1.75f, 0f), Vector2.one * 0.08f, BackdropOrder + 7);
        }

        void BuildFireplace(Transform wall, float x)
        {
            PlaceholderArt.CreateRounded("Mantel", 0.04f, PubWood, wall, new Vector3(x, 1.3f, 0f), new Vector2(2.1f, 0.16f), BackdropOrder + 4);
            PlaceholderArt.CreateRounded("Surround", 0.06f, Hex("#8C8C8C"), wall, new Vector3(x, 0.62f, 0f), new Vector2(1.8f, 1.24f), BackdropOrder + 3);
            PlaceholderArt.CreateRounded("Hearth", 0.08f, Hex("#2A1C16"), wall, new Vector3(x, 0.5f, 0f), new Vector2(1.1f, 0.85f), BackdropOrder + 4);
            var fire = PlaceholderArt.CreateShape("Flame", PlaceholderArt.Triangle, Hex("#FF9A3C"), wall, new Vector3(x, 0.42f, 0f), new Vector2(0.6f, 0.55f), BackdropOrder + 5);
            PlaceholderArt.MakeUnlit(fire);
            var core = PlaceholderArt.CreateShape("FlameCore", PlaceholderArt.Triangle, Hex("#FFE07A"), wall, new Vector3(x, 0.36f, 0f), new Vector2(0.32f, 0.32f), BackdropOrder + 6);
            PlaceholderArt.MakeUnlit(core);
            AddPointLight(wall, new Vector3(x, 0.4f, 0f), 3f);
            PlaceholderArt.CreateShape("Clock", PlaceholderArt.Circle, Palette.Cream, wall, new Vector3(x, 1.75f, 0f), Vector2.one * 0.5f, BackdropOrder + 4);
            PlaceholderArt.CreateRounded("Hand", 0.01f, Palette.Ink, wall, new Vector3(x, 1.82f, 0f), new Vector2(0.03f, 0.16f), BackdropOrder + 5);
        }

        void BuildChalkboard(Transform wall, float x)
        {
            PlaceholderArt.CreateRounded("BoardFrame", 0.05f, PubWood, wall, new Vector3(x, 1.75f, 0f), new Vector2(3.4f, 1.3f), BackdropOrder + 3);
            PlaceholderArt.CreateRounded("Board", 0.04f, Hex("#26302B"), wall, new Vector3(x, 1.75f, 0f), new Vector2(3.2f, 1.1f), BackdropOrder + 4);
            PixelText.Create("OpenMic", "OPEN MIC", Palette.Cream, wall, new Vector3(x, 1.88f, 0f), 0.3f, BackdropOrder + 5);
            PixelText.Create("Price", "£10 TO PLAY", Hex("#F5D76E"), wall, new Vector3(x, 1.38f, 0f), 0.18f, BackdropOrder + 5);
        }

        /// <summary>A bar counter in front of the back wall: shelves of bottles and a mirror behind, beer taps on
        /// top, and room along the front for four people to stand and order.</summary>
        void BuildPubBar(Vector3 pos, float width, Transform wall)
        {
            // Behind the bar, on the wall: a mirror and two shelves of bottles.
            float wx = pos.x;
            PlaceholderArt.CreateRounded("Mirror", 0.05f, Hex("#B9C9CF"), wall, new Vector3(wx, 1.8f, 0f), new Vector2(width - 0.6f, 1.0f), BackdropOrder + 3);
            Color[] bottles = { Hex("#2E8B57"), Hex("#8B4513"), Hex("#D4A017"), Hex("#5B7DB1"), Hex("#A23B3B") };
            foreach (float sy in new[] { 1.38f, 2.12f })
            {
                PlaceholderArt.CreateRounded("Shelf", 0.02f, PubWood, wall, new Vector3(wx, sy - 0.2f, 0f), new Vector2(width - 0.4f, 0.07f), BackdropOrder + 4);
                int b = 0;
                for (float bx = wx - width / 2f + 0.5f; bx < wx + width / 2f - 0.4f; bx += 0.26f, b++)
                {
                    float h = 0.26f + 0.08f * ((b * 7) % 3);
                    PlaceholderArt.CreateRounded("Bottle", 0.04f, bottles[(b * 3 + (int)(sy * 10)) % bottles.Length], wall,
                        new Vector3(bx, sy - 0.17f + h / 2f, 0f), new Vector2(0.13f, h), BackdropOrder + 5);
                }
            }

            // The counter itself (y-sorted, so people stand in front of it).
            var bar = PropGroup("Bar", pos);
            Block(pos, width / 2f, 0.2f, 0.15f);
            PlaceholderArt.CreateRounded("Front", 0.06f, PubWood, bar, new Vector3(0f, 0.5f, 0f), new Vector2(width, 1.0f), 1);
            for (float x = -width / 2f + 0.6f; x < width / 2f; x += 1.2f)
                PlaceholderArt.CreateRounded("Panel", 0.05f, Hex("#7D4D30"), bar, new Vector3(x, 0.48f, 0f), new Vector2(0.95f, 0.7f), 2);
            PlaceholderArt.CreateRounded("Top", 0.05f, Hex("#8A5A38"), bar, new Vector3(0f, 1.02f, 0f), new Vector2(width + 0.2f, 0.16f), 3);
            PlaceholderArt.CreateRounded("FootRail", 0.02f, PubBrass, bar, new Vector3(0f, 0.12f, 0f), new Vector2(width - 0.2f, 0.05f), 3);
            for (int t = 0; t < 3; t++)
            {
                float tx = -0.9f + t * 0.9f;
                PlaceholderArt.CreateRounded("Tap", 0.02f, PubBrass, bar, new Vector3(tx, 1.25f, 0f), new Vector2(0.07f, 0.34f), 4);
                PlaceholderArt.CreateRounded("TapHandle", 0.02f, bottles[t], bar, new Vector3(tx, 1.48f, 0f), new Vector2(0.11f, 0.2f), 5);
            }
            PlaceholderArt.CreateRounded("Pint", 0.03f, Hex("#E0A43A"), bar, new Vector3(1.8f, 1.22f, 0f), new Vector2(0.16f, 0.24f), 4);
            PlaceholderArt.CreateRounded("Head", 0.03f, Palette.Cream, bar, new Vector3(1.8f, 1.36f, 0f), new Vector2(0.16f, 0.06f), 5);
            YSort.Add(bar.gameObject, true);

            // Four places along the front to stand and order.
            var spots = new Vector3[4];
            for (int i = 0; i < spots.Length; i++) spots[i] = new Vector3(-width * 0.36f + i * width * 0.24f, 0f, 0f);
            Interests.Add(new Interest { Kind = InterestKind.Bar, Stand = pos + new Vector3(0f, -0.42f, 0f), Seats = new PasserBy[4], SeatOffsets = spots });

            // The bar staff, behind the counter.
            var keep = Group("BarStaff", pos + new Vector3(-width * 0.18f, 0.55f, 0f));
            CharacterRig.Build(keep, Hex("#2F2F38"), Palette.Skin[2 % Palette.Skin.Length], Palette.Hair[1 % Palette.Hair.Length], 1f,
                Gender.Female, 34, 4321);
            YSort.Add(keep.gameObject, true); // behind the counter (higher up), in front of the wall
        }

        /// <summary>A round pub table with three stools: seats for three, drinks on top.</summary>
        void BuildPubTable(Vector3 pos)
        {
            var t = PropGroup("PubTable", pos);
            Block(pos, 0.2f, 0.1f);
            Shadow(t, 1.3f);
            PlaceholderArt.CreateRounded("Leg", 0.03f, PubWood, t, new Vector3(0f, 0.3f, 0f), new Vector2(0.12f, 0.6f), 1);
            PlaceholderArt.CreateShape("Top", PlaceholderArt.Circle, Hex("#8A5A38"), t, new Vector3(0f, 0.62f, 0f), new Vector2(1.1f, 0.42f), 2);
            PlaceholderArt.CreateShape("TopEdge", PlaceholderArt.Circle, PubWood, t, new Vector3(0f, 0.58f, 0f), new Vector2(1.1f, 0.42f), 1);
            PlaceholderArt.CreateRounded("Glass", 0.03f, Hex("#E0A43A"), t, new Vector3(-0.2f, 0.72f, 0f), new Vector2(0.12f, 0.18f), 3);
            PlaceholderArt.CreateRounded("Glass", 0.03f, Hex("#7B1E2B"), t, new Vector3(0.22f, 0.7f, 0f), new Vector2(0.11f, 0.15f), 3);
            YSort.Add(t.gameObject, true);
            // Stools at the left, right and front (sitters cover the front one).
            var seats = new[] { new Vector3(-0.78f, 0.08f, 0f), new Vector3(0.78f, 0.08f, 0f), new Vector3(0f, -0.42f, 0f) };
            foreach (var seat in seats)
            {
                var stool = PropGroup("Stool", pos + seat + new Vector3(0f, 0.02f, 0f));
                Block(pos + seat, 0.13f, 0.06f, 0.02f);
                PlaceholderArt.CreateRounded("StoolLeg", 0.02f, PubWood, stool, new Vector3(0f, 0.15f, 0f), new Vector2(0.06f, 0.3f), 1);
                PlaceholderArt.CreateShape("StoolTop", PlaceholderArt.Circle, Hex("#8A5A38"), stool, new Vector3(0f, 0.3f, 0f), new Vector2(0.4f, 0.16f), 2);
                YSort.Add(stool.gameObject, true);
            }
            Interests.Add(new Interest { Kind = InterestKind.PubTable, Stand = pos, Seats = new PasserBy[seats.Length], SeatOffsets = seats });
        }

        /// <summary>A spot where a few people stand chatting with their drinks (up to three, in a little circle).</summary>
        void AddStandingGroup(Vector3 pos)
        {
            var spots = new[] { new Vector3(-0.42f, 0.12f, 0f), new Vector3(0.42f, 0.1f, 0f), new Vector3(0.02f, -0.3f, 0f) };
            Interests.Add(new Interest { Kind = InterestKind.Standing, Stand = pos, Seats = new PasserBy[spots.Length], SeatOffsets = spots });
        }

        // ================= Neon Row (night-time) =================

        static readonly Color[] NeonColors = { Hex("#FF4FA3"), Hex("#4FE3FF"), Hex("#FFE14F"), Hex("#9B6BFF"), Hex("#59FF8C") };

        /// <summary>
        /// A narrow alley between two rows of buildings: the bars and clubs face it along the top, and the backs of
        /// the buildings on the near side close it in along the bottom (we look over their roofs).
        /// </summary>
        void BuildNightStrip(Vector3 busker)
        {
            // Dark cobbles with a few puddles catching the lights.
            Ground(Hex("#4A4C5C"), Hex("#54566A"), 0.6f);
            for (int i = 0; i < 16; i++)
            {
                var p = new Vector3(Rand(-HalfWidth + 1f, HalfWidth - 1f), Rand(AlleyBottom + 0.4f, KerbY - 1.2f), 0f);
                PlaceholderArt.CreateShape("Puddle", PlaceholderArt.Circle, Hex("#6E7397"), transform, p,
                    new Vector2(Rand(0.8f, 1.6f), Rand(0.25f, 0.4f)), GroundOrder + 3);
                PlaceholderArt.CreateShape("Glint", PlaceholderArt.Circle, NeonColors[i % NeonColors.Length], transform,
                    p + new Vector3(Rand(-0.2f, 0.2f), 0.02f, 0f), new Vector2(0.3f, 0.06f), GroundOrder + 4);
            }
            Strip("Kerb", KerbY - 0.06f, 0.14f, Hex("#6B6E82"), GroundOrder + 2);
            // The drain that runs down the middle of the alley, with a grating here and there.
            float drainY = (KerbY + AlleyBottom) / 2f;
            Strip("Drain", drainY, 0.16f, Hex("#3E4050"), GroundOrder + 2);
            for (float x = -HalfWidth + 4f; x < HalfWidth; x += 8f)
                PlaceholderArt.CreateRounded("Grating", 0.04f, Hex("#2C2D3A"), transform, new Vector3(x, drainY, 0f), new Vector2(0.7f, 0.26f), GroundOrder + 3);

            // Bars, a club and a late-night takeaway along the top, each with a neon sign, and strings of bulbs under their eaves.
            Color[] fronts = { Hex("#2E2A3F"), Hex("#3B2C3A"), Hex("#25324A"), Hex("#3A2E2A"), Hex("#2E2A3F"), Hex("#25324A"), Hex("#3B2C3A") };
            Row(4.2f, (pos, width, i) =>
            {
                BuildNightSpot(pos, width, fronts[i % fronts.Length], NeonColors[i % NeonColors.Length], i);
                BulbString(pos + new Vector3(0f, 2.72f, 0f), width);
            });
            AlleyNearSide();

            PitchRing(busker, Hex("#6B6E82"));
            // The props repeat along the alley, against its two walls (no lower row: that's the buildings).
            for (float dx = -PropRepeat; dx <= PropRepeat; dx += PropRepeat)
            {
                _propOffset = dx;
                BuildRope(At(-7.4f, 2.3f));
                BuildBin(At(8.8f, 2.6f));
                BuildBarrel(At(-9.6f, 2.8f));
                BuildLamp(At(-3.6f, -3.6f));
                BuildLamp(At(3.6f, -3.6f));
                BuildLamp(At(9.4f, -3.6f));
                BuildLamp(At(-9.4f, -3.6f));
                BuildBin(At(-6.6f, -3.8f));
                BuildBin(At(-5.9f, -3.8f));
                BuildBarrel(At(6.4f, -3.8f));
            }
            _propOffset = 0f;
        }

        /// <summary>A string of warm bulbs sagging between two points, `width` apart.</summary>
        void BulbString(Vector3 middle, float width)
        {
            const int bulbs = 7;
            for (int i = 0; i < bulbs; i++)
            {
                float u = (i + 0.5f) / bulbs * 2f - 1f;
                var bulb = PlaceholderArt.CreateShape("Bulb", PlaceholderArt.Circle, Palette.Butter, transform,
                    middle + new Vector3(u * width / 2f, -0.22f * (1f - u * u), 0f), Vector2.one * 0.11f, BackdropOrder + 6);
                PlaceholderArt.MakeUnlit(bulb);
            }
        }

        /// <summary>The buildings along the near side of the alley: the tops of their back walls, then their flat roofs.</summary>
        void AlleyNearSide()
        {
            // Their shade on the cobbles.
            Shape(transform, PlaceholderArt.Square, new Color(0f, 0f, 0f, 0.22f), new Vector3(0f, AlleyBottom + 0.14f, 0f), new Vector2(HalfWidth * 2f, 0.28f), GroundMarkOrder - 1);
            Color[] roofs = { Hex("#3A3650"), Hex("#4A3646"), Hex("#2F3D56"), Hex("#4A3B36") };
            int n = 0;
            for (float x = -HalfWidth; x < HalfWidth; n++)
            {
                float width = Mathf.Min(Rand(4.4f, 6.6f), HalfWidth - x);
                if (HalfWidth - x - width < 2f) width = HalfWidth - x;
                var c = roofs[n % roofs.Length];
                float mid = x + width / 2f, depth = AlleyBottom - Bottom;
                Shape(transform, PlaceholderArt.Square, Color.Lerp(c, Palette.Ink, 0.5f), new Vector3(mid, AlleyBottom - depth / 2f, 0f), new Vector2(width, depth), GroundMarkOrder + 1);
                Shape(transform, PlaceholderArt.Square, c, new Vector3(mid, AlleyBottom - 0.24f - depth / 2f, 0f), new Vector2(width - 0.24f, depth), GroundMarkOrder + 2);
                // The parapet along the alley catches the light.
                Shape(transform, PlaceholderArt.Square, Color.Lerp(c, Palette.Cream, 0.3f), new Vector3(mid, AlleyBottom - 0.06f, 0f), new Vector2(width - 0.06f, 0.12f), GroundMarkOrder + 3);
                // A skylight and an air-con unit on each roof.
                bool left = n % 2 == 0;
                var skylight = PlaceholderArt.CreateRounded("Skylight", 0.06f, Palette.Cream, transform,
                    new Vector3(mid + (left ? -1f : 1f) * width * 0.2f, AlleyBottom - 0.95f, 0f), new Vector2(1.1f, 0.55f), GroundMarkOrder + 3);
                PlaceholderArt.MakeUnlit(skylight);
                _windows.Add(skylight);
                var unit = new Vector3(mid + (left ? 1f : -1f) * width * 0.24f, AlleyBottom - 0.95f, 0f);
                PlaceholderArt.CreateRounded("AirCon", 0.08f, Hex("#8C90A6"), transform, unit, new Vector2(0.8f, 0.6f), GroundMarkOrder + 3);
                PlaceholderArt.CreateShape("Fan", PlaceholderArt.Circle, Hex("#5E6178"), transform, unit, Vector2.one * 0.42f, GroundMarkOrder + 4);
                x += width;
            }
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
            Block(pos, 0.8f, 0.08f);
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
            Block(position, 0.2f, 0.1f);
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
            Block(position, 0.95f, 0.15f, 0.1f);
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
            Block(position, 0.95f, 0.1f, 0.12f);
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
            Block(position, 0.1f, 0.06f);
            Shadow(t, 0.5f);
            PlaceholderArt.CreateRounded("Post", 0.06f, Palette.Ink, t, new Vector3(0f, 1.0f, 0f), new Vector2(0.13f, 2.0f), 1);
            var globe = PlaceholderArt.CreateShape("Globe", PlaceholderArt.Circle, Palette.LampGlobe, t,
                new Vector3(0f, 2.15f, 0f), Vector2.one * 0.55f, 2);
            PlaceholderArt.MakeUnlit(globe);
            AddPointLight(t, new Vector3(0f, 1.6f, 0f), 3.2f);
            YSort.Add(t.gameObject, true);
        }

        // ================= The Docks =================

        /// <summary>The harbour quay: concrete slabs, big warehouses along the top with roller doors, the harbour
        /// along the bottom behind the quay edge (bollards, a moored fishing boat), and crates and barrels about.</summary>
        void BuildDocks(Vector3 busker)
        {
            Ground(Hex("#C9C9C4"), Hex("#D3D3CE"), 0.55f);
            for (float x = -HalfWidth; x < HalfWidth; x += 4f) // saw-cut joints between the big slabs
                Shape(transform, PlaceholderArt.Square, Hex("#B4B4AF"), new Vector3(x, (KerbY + Bottom) / 2f, 0f), new Vector2(0.06f, KerbY - Bottom), GroundOrder + 2);
            Strip("Kerb", KerbY - 0.06f, 0.14f, Hex("#9EA0A4"), GroundOrder + 2);

            // Warehouses along the top: corrugated walls, a roller door, a number painted on.
            Color[] walls = { Hex("#7E93AE"), Hex("#A9665A"), Hex("#8DA39A"), Hex("#7E93AE"), Hex("#B79A6A") };
            Row(6f, (pos, width, i) =>
            {
                var shed = Group("Warehouse", pos);
                var c = walls[i % walls.Length];
                const float height = 3.4f;
                Shape(shed, PlaceholderArt.Square, c, new Vector3(0f, height / 2f, 0f), new Vector2(width - 0.2f, height), BackdropOrder);
                for (float x = -width / 2f + 0.4f; x < width / 2f - 0.2f; x += 0.35f)
                    Shape(shed, PlaceholderArt.Square, Color.Lerp(c, Palette.Ink, 0.18f), new Vector3(x, height / 2f, 0f), new Vector2(0.06f, height), BackdropOrder + 1);
                Shape(shed, PlaceholderArt.Square, Color.Lerp(c, Palette.Ink, 0.4f), new Vector3(0f, height + 0.1f, 0f), new Vector2(width - 0.1f, 0.25f), BackdropOrder + 1);
                var door = Color.Lerp(Hex("#C8CDD3"), Palette.Ink, 0.1f);
                Shape(shed, PlaceholderArt.Square, door, new Vector3(-width * 0.15f, 1.1f, 0f), new Vector2(width * 0.42f, 2.2f), BackdropOrder + 2);
                for (float y = 0.15f; y < 2.2f; y += 0.22f)
                    Shape(shed, PlaceholderArt.Square, Color.Lerp(door, Palette.Ink, 0.15f), new Vector3(-width * 0.15f, y, 0f), new Vector2(width * 0.42f, 0.04f), BackdropOrder + 3);
                Window(shed, new Vector3(width * 0.28f, 2.4f, 0f), new Vector2(0.9f, 0.5f), 0.06f);
                PixelText.Create("No", (i + 1).ToString(), Palette.Cream, shed, new Vector3(width * 0.28f, 1.3f, 0f), 0.3f, BackdropOrder + 3);
            });

            // The harbour along the bottom, below the quay's edge.
            const float waterTop = Bottom + 2.85f;
            Shape(transform, PlaceholderArt.Square, Hex("#7FC0D6"), new Vector3(0f, (waterTop + Bottom) / 2f, 0f), new Vector2(HalfWidth * 2f, waterTop - Bottom), GroundOrder + 3);
            for (int i = 0; i < Scaled(26); i++)
            {
                var p = new Vector3(Rand(-HalfWidth, HalfWidth), Rand(Bottom + 0.3f, waterTop - 0.25f), 0f);
                PlaceholderArt.CreateRounded("Ripple", 0.03f, Hex("#ADDCEA"), transform, p, new Vector2(Rand(0.5f, 1.2f), 0.06f), GroundOrder + 4);
            }
            Shape(transform, PlaceholderArt.Square, Hex("#8E9196"), new Vector3(0f, waterTop + 0.12f, 0f), new Vector2(HalfWidth * 2f, 0.3f), GroundOrder + 5); // the quay's edge
            for (float x = -HalfWidth + 1f; x < HalfWidth; x += 3f)
            {
                PlaceholderArt.CreateRounded("Bollard", 0.12f, Palette.Ink, transform, new Vector3(x, waterTop + 0.45f, 0f), new Vector2(0.32f, 0.42f), GroundOrder + 6);
                PlaceholderArt.CreateRounded("Fender", 0.04f, Palette.Wood, transform, new Vector3(x + 1.5f, waterTop - 0.05f, 0f), new Vector2(0.22f, 0.5f), GroundOrder + 6);
            }
            var boat = Group("FishingBoat", new Vector3(13.5f, waterTop - 0.75f, 0f));
            Shape(boat, PlaceholderArt.HalfCircle, Hex("#D75C51"), new Vector3(0f, 0.1f, 0f), new Vector2(2.6f, -0.9f), GroundOrder + 7);
            PlaceholderArt.CreateRounded("Wheelhouse", 0.06f, Palette.Cream, boat, new Vector3(-0.5f, 0.45f, 0f), new Vector2(0.8f, 0.6f), GroundOrder + 7);
            PlaceholderArt.CreateRounded("Window", 0.04f, Hex("#3D5272"), boat, new Vector3(-0.5f, 0.5f, 0f), new Vector2(0.55f, 0.18f), GroundOrder + 8);
            PlaceholderArt.CreateRounded("Mast", 0.03f, Palette.Ink, boat, new Vector3(0.5f, 0.9f, 0f), new Vector2(0.07f, 1.4f), GroundOrder + 7);

            BuildCargoShip(new Vector3(-1f, waterTop - 1.1f, 0f));

            PitchRing(busker, Hex("#A9ABAE"));
            Spread(() =>
            {
                BuildCrates(At(-7f, -2.6f));
                BuildCrates(At(7.6f, -2.1f));
                BuildBarrel(At(-9.4f, 2.8f));
                BuildBarrel(At(-8.8f, 2.6f));
                BuildBarrel(At(9.2f, 2.7f));
                BuildLamp(At(-3.6f, -3.4f));
                BuildLamp(At(3.6f, -3.4f));
            });
        }

        /// <summary>The cargo ship tied up along the quay: shown only while one is in (see Harbour and Update).</summary>
        Transform _cargoShip;

        void BuildCargoShip(Vector3 pos)
        {
            var ship = Group("CargoShip", pos);
            _cargoShip = ship;
            const int o = 1; // sorted by its place on the ground (in front of the quay's props), see YSort below
            PlaceholderArt.CreateRounded("Hull", 0.5f, Hex("#455C80"), ship, new Vector3(0f, 0f, 0f), new Vector2(16f, 1.8f), o);
            PlaceholderArt.CreateRounded("Waterline", 0.3f, Hex("#B84C47"), ship, new Vector3(0f, -0.7f, 0f), new Vector2(15.6f, 0.4f), o + 1);
            PlaceholderArt.CreateRounded("Deck", 0.2f, Hex("#B86B57"), ship, new Vector3(0f, 0.95f, 0f), new Vector2(15.6f, 0.3f), o + 1);
            // The bridge and funnel at the stern (left), containers stacked along the rest.
            PlaceholderArt.CreateRounded("Bridge", 0.12f, Palette.Cream, ship, new Vector3(-6.2f, 2.1f, 0f), new Vector2(2.2f, 2.1f), o + 2);
            PlaceholderArt.CreateRounded("BridgeWindows", 0.06f, Hex("#3D5272"), ship, new Vector3(-6.2f, 2.7f, 0f), new Vector2(1.8f, 0.35f), o + 3);
            PlaceholderArt.CreateRounded("Funnel", 0.1f, Hex("#D9564B"), ship, new Vector3(-6.6f, 3.55f, 0f), new Vector2(0.6f, 0.9f), o + 2);
            Color[] boxes = { Hex("#E5735A"), Hex("#5A9BBF"), Hex("#F2C75A"), Hex("#73B37F") };
            for (int b = 0; b < 9; b++)
                for (int r = 0; r < (b < 7 ? 2 : 1); r++)
                {
                    var c = boxes[(b * 3 + r * 5) % boxes.Length];
                    var at = new Vector3(-4.3f + b * 1.25f, 1.55f + r * 0.95f, 0f);
                    PlaceholderArt.CreateRounded("Container", 0.05f, c, ship, at, new Vector2(1.18f, 0.9f), o + 2 + r * 2);
                    for (float rx = -0.42f; rx <= 0.43f; rx += 0.21f)
                        PlaceholderArt.CreateRounded("Rib", 0.01f, Color.Lerp(c, Palette.Ink, 0.25f), ship, at + new Vector3(rx, 0f, 0f), new Vector2(0.04f, 0.8f), o + 3 + r * 2);
                }
            YSort.Add(ship.gameObject, true);
            ship.gameObject.SetActive(Harbour.ShipInNow);
        }

        void Update()
        {
            // The ship comes and goes during a set.
            if (_cargoShip != null)
            {
                bool shipIn = Harbour.ShipInNow;
                if (_cargoShip.gameObject.activeSelf != shipIn) _cargoShip.gameObject.SetActive(shipIn);
            }
        }

        /// <summary>A stack of wooden crates on a pallet.</summary>
        void BuildCrates(Vector3 pos)
        {
            var t = PropGroup("Crates", pos);
            Block(pos, 0.9f, 0.2f);
            Shadow(t, 2f);
            var wood = Hex("#C49A64");
            PlaceholderArt.CreateRounded("Pallet", 0.03f, Hex("#9C774C"), t, new Vector3(0f, 0.06f, 0f), new Vector2(1.9f, 0.12f), 1);
            foreach (var (x, y) in new[] { (-0.45f, 0.48f), (0.45f, 0.48f), (0f, 1.3f) })
            {
                PlaceholderArt.CreateRounded("Crate", 0.05f, wood, t, new Vector3(x, y, 0f), new Vector2(0.84f, 0.8f), 2);
                PlaceholderArt.CreateRounded("Slat", 0.02f, Color.Lerp(wood, Palette.Ink, 0.3f), t, new Vector3(x, y, 0f), new Vector2(0.84f, 0.07f), 3);
                PlaceholderArt.CreateRounded("Slat", 0.02f, Color.Lerp(wood, Palette.Ink, 0.3f), t, new Vector3(x, y, 0f), new Vector2(0.07f, 0.8f), 3);
            }
            YSort.Add(t.gameObject, true);
        }

        // ================= The Footbridge =================

        /// <summary>On the old wooden footbridge: a planked deck between railings, the river and the far bank
        /// (its trees and houses) beyond the top railing, the river below the bottom one, lamps and benches.</summary>
        void BuildFootbridge(Vector3 busker)
        {
            // The river fills the whole scene; the deck is a narrow band across it.
            Shape(transform, PlaceholderArt.Square, Hex("#86C9DB"), new Vector3(0f, (KerbY + 6f + Bottom) / 2f, 0f), new Vector2(HalfWidth * 2f, KerbY + 6f - Bottom), GroundOrder);
            for (int i = 0; i < Scaled(40); i++)
            {
                float y = Rand(Bottom + 0.3f, BridgeBottom - 0.6f);
                PlaceholderArt.CreateRounded("Ripple", 0.03f, Hex("#B4E0EA"), transform, new Vector3(Rand(-HalfWidth, HalfWidth), y, 0f), new Vector2(Rand(0.5f, 1.2f), 0.06f), GroundOrder + 1);
            }
            // The deck's shadow on the water, then the planks (running across the bridge).
            Shape(transform, PlaceholderArt.Square, new Color(0.15f, 0.3f, 0.4f, 0.25f), new Vector3(0f, BridgeBottom - 0.35f, 0f), new Vector2(HalfWidth * 2f, 0.5f), GroundOrder + 2);
            var plank = Hex("#D9B98F");
            float deckMid = (KerbY + BridgeBottom) / 2f, deckH = KerbY - BridgeBottom;
            Shape(transform, PlaceholderArt.Square, plank, new Vector3(0f, deckMid, 0f), new Vector2(HalfWidth * 2f, deckH), GroundOrder + 3);
            for (float x = -HalfWidth; x < HalfWidth; x += 0.45f)
                Shape(transform, PlaceholderArt.Square, Hex("#C4A177"), new Vector3(x, deckMid, 0f), new Vector2(0.05f, deckH), GroundOrder + 4);
            Shape(transform, PlaceholderArt.Square, Hex("#A9845A"), new Vector3(0f, BridgeBottom - 0.06f, 0f), new Vector2(HalfWidth * 2f, 0.14f), GroundOrder + 4); // the deck's edge

            // Beyond the top railing: the river, then the far bank with trees and a few houses.
            Shape(transform, PlaceholderArt.Square, Hex("#86C9DB"), new Vector3(0f, KerbY + 1.4f, 0f), new Vector2(HalfWidth * 2f, 2.8f), BackdropOrder - 3);
            for (int i = 0; i < Scaled(10); i++)
                PlaceholderArt.CreateRounded("Ripple", 0.03f, Hex("#B4E0EA"), transform, new Vector3(Rand(-HalfWidth, HalfWidth), KerbY + Rand(0.4f, 2.4f), 0f), new Vector2(Rand(0.5f, 1.2f), 0.06f), BackdropOrder - 2);
            Shape(transform, PlaceholderArt.Square, Hex("#A8D59A"), new Vector3(0f, KerbY + 5.8f, 0f), new Vector2(HalfWidth * 2f, 6f), BackdropOrder - 3);
            Color[] houses = { Hex("#F2B48A"), Hex("#F7D48A"), Hex("#A9C7D9"), Hex("#E9A08F") };
            for (float x = -HalfWidth + 1f; x < HalfWidth; x += Rand(2.2f, 3.4f))
            {
                if (Rand(0f, 1f) < 0.45f)
                {
                    var c = houses[(int)(Rand(0f, 3.99f))];
                    Shape(transform, PlaceholderArt.Square, c, new Vector3(x, KerbY + 3.9f, 0f), new Vector2(1.4f, 1.2f), BackdropOrder - 2);
                    Shape(transform, PlaceholderArt.Triangle, Color.Lerp(c, Palette.Ink, 0.35f), new Vector3(x, KerbY + 4.7f, 0f), new Vector2(1.6f, -0.6f), BackdropOrder - 2);
                }
                else Shape(transform, PlaceholderArt.Circle, Color.Lerp(Palette.Leaf, Hex("#4FA873"), Rand(0f, 1f)), new Vector3(x, KerbY + 3.9f, 0f), Vector2.one * Rand(1f, 1.5f), BackdropOrder - 2);
            }
            BridgeRailing(KerbY + 0.05f, BackdropOrder);
            // The bottom railing, along the deck's lower edge (in front of everyone on the bridge).
            BridgeRailing(BridgeBottom - 0.1f, GroundOrder + 6);

            PitchRing(busker, Hex("#C4A177"));
            // Benches and lamps along the top railing, repeated across the bridge (no lower row: that's the river).
            for (float dx = -2f * PropRepeat; dx <= 2f * PropRepeat; dx += PropRepeat)
            {
                _propOffset = dx;
                BuildBench(At(-6.4f, 2.4f));
                BuildBench(At(6.6f, 2.4f));
                BuildLamp(At(-3.6f, 2.6f));
                BuildLamp(At(3.6f, 2.6f));
                BuildLamp(At(-9.8f, 2.6f));
                BuildLamp(At(9.8f, 2.6f));
            }
            _propOffset = 0f;
        }

        /// <summary>A wooden railing the width of the scene: a top rail on posts, with a lower rail between.</summary>
        void BridgeRailing(float y, int order)
        {
            var rail = Group("Railing", new Vector3(0f, y, 0f));
            var wood = Hex("#9C774C");
            PlaceholderArt.CreateRounded("Rail", 0.04f, wood, rail, new Vector3(0f, 0.75f, 0f), new Vector2(HalfWidth * 2f, 0.14f), order + 1);
            PlaceholderArt.CreateRounded("LowRail", 0.03f, wood, rail, new Vector3(0f, 0.38f, 0f), new Vector2(HalfWidth * 2f, 0.08f), order + 1);
            for (float x = -HalfWidth; x <= HalfWidth; x += 1.2f)
                PlaceholderArt.CreateRounded("Post", 0.04f, Color.Lerp(wood, Palette.Ink, 0.25f), rail, new Vector3(x, 0.4f, 0f), new Vector2(0.14f, 0.85f), order);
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

        /// <summary>A prop's solid footprint on the ground (half sizes), for people to walk round.</summary>
        void Block(Vector3 position, float rx, float ry, float dy = 0f)
        {
            var w = transform.position + position;
            Obstacles.Add(w.x, w.y + dy, rx, ry);
        }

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
