using UnityEngine;

namespace MusicWorld.Core
{
    public enum CarKind { Saloon, Hatchback, Estate, Sports, Convertible, Pickup, Van, Taxi, Police, Bus, Lorry }

    /// <summary>
    /// The town map's vehicles seen from above, nose at the top. The everyday ones have a white body to tint with a
    /// paint colour; the taxi, police car and bus come in their own colours.
    /// </summary>
    public static class CarArt
    {
        /// <summary>Texture pixels to a map pixel.</summary>
        const float Scale = 4f;
        static readonly Texture2D[] Cache = new Texture2D[11];

        static readonly Color Tyre = new Color(0.18f, 0.18f, 0.22f), Outline = new Color(0.35f, 0.35f, 0.4f),
            Roof = new Color(0.88f, 0.88f, 0.9f), Glass = new Color(0.22f, 0.27f, 0.36f), Crease = new Color(0.72f, 0.72f, 0.76f),
            Lamp = new Color(1f, 0.97f, 0.8f), Tail = new Color(0.9f, 0.35f, 0.3f), Seat = new Color(0.55f, 0.38f, 0.28f),
            TaxiYellow = new Color(0.99f, 0.78f, 0.25f), BusRed = new Color(0.86f, 0.27f, 0.25f), PoliceBlue = new Color(0.2f, 0.42f, 0.85f);

        /// <summary>How wide and long each kind is on the map, in pixels.</summary>
        public static Vector2 Size(CarKind kind)
        {
            switch (kind)
            {
                case CarKind.Hatchback: return new Vector2(10f, 16f);
                case CarKind.Estate: return new Vector2(10f, 20f);
                case CarKind.Sports: return new Vector2(10f, 18f);
                case CarKind.Convertible: return new Vector2(10f, 17f);
                case CarKind.Pickup: return new Vector2(10f, 20f);
                case CarKind.Van: return new Vector2(11f, 20f);
                case CarKind.Bus: return new Vector2(12f, 34f);
                case CarKind.Lorry: return new Vector2(12f, 31f);
                default: return new Vector2(10f, 19f);
            }
        }

        /// <summary>Whether it's painted any colour, rather than coming in its own.</summary>
        public static bool AnyColour(CarKind kind) => kind != CarKind.Taxi && kind != CarKind.Police && kind != CarKind.Bus;

        static readonly Color[] Paints =
        {
            Palette.Coral, Palette.Teal, Palette.Butter, Palette.Cream, Palette.Lavender, Palette.AwningRed, Palette.Leaf,
            new Color(0.36f, 0.5f, 0.78f), new Color(0.72f, 0.75f, 0.8f), new Color(0.68f, 0.56f, 0.46f), Color.white,
        };

        /// <summary>A paint colour for the i-th vehicle: white for the ones in their own colours, so nothing tints them.</summary>
        public static Color Paint(CarKind kind, int i) =>
            AnyColour(kind) ? Paints[((i % Paints.Length) + Paints.Length) % Paints.Length] : Color.white;

        public static Texture2D Get(CarKind kind)
        {
            int i = (int)kind;
            if (Cache[i] == null)
            {
                var size = Size(kind);
                Cache[i] = PlaceholderArt.MakePicture((int)(size.x * Scale), (int)(size.y * Scale),
                    (u, v) => Pixel(kind, size, (u - 0.5f) * size.x, v * size.y));
            }
            return Cache[i];
        }

        /// <summary>Paints a rounded box, x0..x1 across from the middle and y0..y1 down from the nose (map pixels).</summary>
        static Color Box(Color c, Color col, float x, float y, float x0, float y0, float x1, float y1, float round) =>
            PlaceholderArt.Over(c, col, PlaceholderArt.Cover(
                PlaceholderArt.RoundBox(x, y, (x0 + x1) / 2f, (y0 + y1) / 2f, (x1 - x0) / 2f, (y1 - y0) / 2f, round), 1f / Scale));

        static Color Pixel(CarKind kind, Vector2 size, float x, float y)
        {
            float half = size.x / 2f, end = size.y, side = Mathf.Abs(x); // (both sides are the same)
            bool big = kind == CarKind.Bus || kind == CarKind.Lorry;
            var c = new Color(0f, 0f, 0f, 0f);
            // Wheels, showing a little either side.
            c = Box(c, Tyre, side, y, half - 2f, end * 0.24f - 1.9f, half, end * 0.24f + 1.9f, 0.6f);
            c = Box(c, Tyre, side, y, half - 2f, end * 0.76f - 1.9f, half, end * 0.76f + 1.9f, 0.6f);
            // The body, outlined.
            float b = half - 0.8f, corner = big ? 1.2f : kind == CarKind.Van || kind == CarKind.Pickup ? 1.6f : kind == CarKind.Sports ? 2.8f : 2.2f;
            var body = kind == CarKind.Taxi ? TaxiYellow : kind == CarKind.Bus ? BusRed : Color.white;
            c = Box(c, Outline, side, y, -b, 0.4f, b, end - 0.4f, corner);
            c = Box(c, body, side, y, -b + 0.6f, 1f, b - 0.6f, end - 1f, corner - 0.5f);
            // Head and tail lights.
            c = Box(c, Lamp, side, y, half - 3.6f, 1f, half - 1.9f, 1.9f, 0.3f);
            c = Box(c, Tail, side, y, half - 3.6f, end - 1.8f, half - 1.9f, end - 1f, 0.3f);

            switch (kind)
            {
                case CarKind.Hatchback:
                    c = Cabin(c, side, y, 4.2f, 6f, 12f, 13.8f, Roof);
                    break;
                case CarKind.Estate:
                    c = Cabin(c, side, y, 5.4f, 7.3f, 16.6f, 18.2f, Roof);
                    c = Box(c, Outline, side, y, 2.1f, 8.4f, 2.6f, 15.8f, 0.2f); // roof rails
                    break;
                case CarKind.Sports:
                    c = Box(c, Outline, side, y, 0.7f, 1.4f, 1.5f, end - 1.4f, 0.2f); // racing stripes
                    c = Cabin(c, side, y, 7.2f, 9f, 11.8f, 13.6f, Roof);
                    c = Box(c, Outline, side, y, -3.8f, 15.7f, 3.8f, 16.6f, 0.3f); // spoiler
                    break;
                case CarKind.Convertible:
                    c = Box(c, Glass, side, y, -3.2f, 5.2f, 3.2f, 6.7f, 0.6f);
                    c = Box(c, Outline, side, y, -3.2f, 6.9f, 3.2f, 13.2f, 1f); // open top
                    c = Box(c, Seat, side, y, 0.4f, 7.8f, 2.7f, 9.8f, 0.6f);
                    c = Box(c, Seat, side, y, -2.7f, 10.8f, 2.7f, 12.6f, 0.6f);
                    break;
                case CarKind.Pickup:
                    c = Cabin(c, side, y, 4.6f, 6.4f, 9.2f, 10.2f, Roof);
                    c = Box(c, Outline, side, y, -3.5f, 11f, 3.5f, 18.6f, 0.5f); // the open back
                    c = Box(c, Crease, side, y, -2.9f, 11.6f, 2.9f, 18f, 0.3f);
                    c = Box(c, Seat, x, y, -2.4f, 12.2f, 0.6f, 15.2f, 0.3f);     // a crate in it
                    break;
                case CarKind.Van:
                    c = Box(c, Glass, side, y, -3.6f, 2.8f, 3.6f, 5f, 0.7f);
                    c = Box(c, Crease, side, y, -4.1f, 5.8f, 4.1f, 6.3f, 0.1f);
                    c = Box(c, Crease, side, y, 2.2f, 7.6f, 2.6f, 17.6f, 0.1f); // ribs along the roof
                    c = Box(c, Crease, side, y, 0f, 7.6f, 0.2f, 17.6f, 0.1f);
                    break;
                case CarKind.Lorry:
                    c = Box(c, Glass, side, y, -4.2f, 2f, 4.2f, 3.9f, 0.6f);
                    c = Box(c, Outline, side, y, -half, 7.4f, half, 8.2f, 0f);  // the gap behind the cab
                    c = Box(c, Outline, side, y, -5.7f, 8.2f, 5.7f, end - 0.9f, 0.6f);
                    c = Box(c, Roof, side, y, -5.1f, 8.8f, 5.1f, end - 1.5f, 0.3f); // the box
                    for (float rib = 12f; rib < end - 3f; rib += 3.6f) c = Box(c, Crease, side, y, -5.1f, rib, 5.1f, rib + 0.4f, 0f);
                    break;
                case CarKind.Bus:
                    c = Box(c, Glass, side, y, -4.3f, 1.8f, 4.3f, 3.7f, 0.6f);
                    c = Box(c, Glass, side, y, 4f, 5f, 4.7f, end - 3f, 0.2f);       // the windows down each side
                    c = Box(c, Palette.Cream, side, y, -3.2f, 5.4f, 3.2f, end - 2.8f, 1f);
                    c = Box(c, BusRed, side, y, -2.5f, 6.1f, 2.5f, end - 3.5f, 0.7f);
                    c = Box(c, Crease, side, y, -1.5f, 9f, 1.5f, 12f, 0.4f);        // roof hatches
                    c = Box(c, Crease, side, y, -1.5f, end - 11f, 1.5f, end - 8f, 0.4f);
                    break;
                case CarKind.Taxi:
                    c = Cabin(c, side, y, 5f, 6.9f, 13f, 15f, TaxiYellow);
                    c = Box(c, Glass, side, y, -2.4f, 9f, 2.4f, 10.9f, 0.4f);       // the sign on the roof, lit
                    c = Box(c, Lamp, side, y, -1.9f, 9.4f, 1.9f, 10.5f, 0.2f);
                    break;
                case CarKind.Police:
                    c = Box(c, PoliceBlue, side, y, 3f, 3.4f, 3.7f, end - 3f, 0.1f); // a stripe down each side
                    c = Cabin(c, side, y, 5f, 6.9f, 13f, 15f, Roof);
                    c = Box(c, Glass, side, y, -3f, 8.9f, 3f, 10.9f, 0.5f);         // the light bar
                    c = Box(c, PoliceBlue, side, y, 0.6f, 9.2f, 2.7f, 10.6f, 0.3f);
                    break;
                default:
                    c = Cabin(c, side, y, 5f, 6.9f, 12.4f, 14.6f, Roof);
                    break;
            }
            return c;
        }

        /// <summary>A windscreen, a roof and a rear window: from the top of one to the bottom of the other.</summary>
        static Color Cabin(Color c, float side, float y, float screen, float roof, float roofEnd, float rearEnd, Color top)
        {
            c = Box(c, Glass, side, y, -3.4f, screen, 3.4f, rearEnd, 1.2f);
            return Box(c, top, side, y, -2.8f, roof, 2.8f, roofEnd, 0.7f);
        }
    }
}
