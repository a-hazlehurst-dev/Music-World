using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>The bright pastel palette from the chosen flat vector art style.</summary>
    public static class Palette
    {
        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        // Neutrals
        public static readonly Color Ink = Hex("#3D4357");          // outlines, doors, legs, text
        public static readonly Color Cream = Hex("#FBF5EA");        // windows, bubbles, panels
        public static readonly Color Paving = Hex("#EEE7DB");
        public static readonly Color PavingTile = Hex("#E5DCCD");
        public static readonly Color Kerb = Hex("#D3C9B8");
        public static readonly Color PitchRing = Hex("#DCCFBC");
        public static readonly Color Shadow = new Color(0.24f, 0.26f, 0.34f, 0.16f);

        // Buildings
        public static readonly Color Coral = Hex("#F2876E");
        public static readonly Color Butter = Hex("#FCD27E");
        public static readonly Color Teal = Hex("#7BB3C5");
        public static readonly Color Lavender = Hex("#A68FC9");
        public static readonly Color Peach = Hex("#F6B48F");
        public static readonly Color AwningRed = Hex("#EE6461");

        // Props
        public static readonly Color Leaf = Hex("#5DBB82");
        public static readonly Color LeafLight = Hex("#86D3A3");
        public static readonly Color Wood = Hex("#C98B5E");
        public static readonly Color StallAwning = Hex("#3FA9A0");
        public static readonly Color LampGlobe = Hex("#FFD35C");
        public static readonly Color WindowLit = Hex("#FFE27A");
        public static readonly Color CaseLining = Hex("#E8574F");
        public static readonly Color Coin = Hex("#FFD35C");
        public static readonly Color Heart = Hex("#EE5A75");

        // People
        public static readonly Color[] Skin = { Hex("#F6D2B5"), Hex("#EDB993"), Hex("#C98E68"), Hex("#8E5C3E") };
        public static readonly Color[] Hair = { Hex("#D9674A"), Hex("#3A3242"), Hex("#F0C15A"), Hex("#7A4A2E"), Hex("#25222B") };
        public static readonly Color[] Shirts =
        {
            Hex("#A67CD6"), Hex("#5B8DEF"), Hex("#F08FA8"), Hex("#5DC08F"),
            Hex("#F7A93B"), Hex("#5BC0D6"), Hex("#F07A5A"), Hex("#E6C34F")
        };
        public static readonly Color BuskerShirt = Hex("#F7B73B");
        public static readonly Color Guitar = Hex("#F2995A");
        public static readonly Color Bass = Hex("#4C86C6");
        public static readonly Color GuitarNeck = Hex("#8A4E2C");

        // Evening (dusk) lighting
        public static readonly Color DuskAmbient = Hex("#9C8FD6");
        public static readonly Color LampLight = Hex("#FFD9A0");

        public static Color Pick(Color[] colors) => colors[Random.Range(0, colors.Length)];

        // ---- Readable text ----

        /// <summary>Dark text for the UI: at least 4.5:1 against every panel, card and button colour we use.</summary>
        public static readonly Color UiText = new Color(0.16f, 0.17f, 0.23f);
        /// <summary>Secondary (smaller, softer) UI text, still at least 4.5:1 on the light panels.</summary>
        public static readonly Color UiTextSoft = new Color(0.30f, 0.32f, 0.39f);
        /// <summary>Warnings (tired, hungry) in text: a dark red that stays readable on cream.</summary>
        public const string WarningHex = "#B03A2E";

        static float Channel(float c) => c <= 0.03928f ? c / 12.92f : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
        static float Luminance(Color c) => 0.2126f * Channel(c.r) + 0.7152f * Channel(c.g) + 0.0722f * Channel(c.b);

        /// <summary>WCAG contrast ratio between two colours (1 to 21).</summary>
        public static float Contrast(Color a, Color b)
        {
            float la = Luminance(a), lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        /// <summary>The same hue, darkened just enough to reach the given contrast against a light background.</summary>
        public static Color Readable(Color text, Color background, float minContrast = 4.5f)
        {
            var c = text;
            for (int i = 0; i < 20 && Contrast(c, background) < minContrast; i++)
                c = new Color(c.r * 0.88f, c.g * 0.88f, c.b * 0.88f, text.a);
            return c;
        }

        /// <summary>A background lightened just enough for dark text on it to reach the given contrast.</summary>
        public static Color ReadableFill(Color fill, Color text, float minContrast = 4.5f)
        {
            var c = fill;
            for (int i = 0; i < 20 && Contrast(text, c) < minContrast; i++)
                c = Color.Lerp(c, Color.white, 0.12f);
            c.a = fill.a;
            return c;
        }

        /// <summary>
        /// Text styles keep the same look when the mouse is over them or they're pressed: Unity's default
        /// label turns its text white on hover, which made labels hard to read. Only buttons change on hover
        /// (their fill lightens), and that's drawn separately.
        /// </summary>
        public static GUIStyle NoHover(GUIStyle s)
        {
            foreach (var state in new[] { s.hover, s.active, s.focused, s.onNormal, s.onHover, s.onActive, s.onFocused })
            {
                state.textColor = s.normal.textColor;
                state.background = s.normal.background;
            }
            return s;
        }
    }
}
