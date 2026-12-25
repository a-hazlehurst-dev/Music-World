using System.Collections.Generic;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// Tiny blocky lettering for signs in the world (station names, "TICKETS", platform arrows), drawn from a
    /// built-in 3x5 pixel font into a texture, so no font asset is needed. Letters are tinted by the
    /// renderer's colour, and the sign sorts and lights like any other sprite.
    /// Supports A-Z, 0-9, space, - . ' & $ £ and the arrows &lt; &gt; ^ (drawn as arrows).
    /// </summary>
    public static class PixelText
    {
        // Each glyph is 5 rows, top to bottom; '#' is ink.
        static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            ['$'] = new[] { ".##", "##.", ".#.", ".##", "##." },
            ['£'] = new[] { ".##", ".#.", "###", ".#.", "###" },
            ['A'] = new[] { ".#.", "#.#", "###", "#.#", "#.#" },
            ['B'] = new[] { "##.", "#.#", "##.", "#.#", "##." },
            ['C'] = new[] { ".##", "#..", "#..", "#..", ".##" },
            ['D'] = new[] { "##.", "#.#", "#.#", "#.#", "##." },
            ['E'] = new[] { "###", "#..", "##.", "#..", "###" },
            ['F'] = new[] { "###", "#..", "##.", "#..", "#.." },
            ['G'] = new[] { ".##", "#..", "#.#", "#.#", ".##" },
            ['H'] = new[] { "#.#", "#.#", "###", "#.#", "#.#" },
            ['I'] = new[] { "###", ".#.", ".#.", ".#.", "###" },
            ['J'] = new[] { "..#", "..#", "..#", "#.#", ".#." },
            ['K'] = new[] { "#.#", "#.#", "##.", "#.#", "#.#" },
            ['L'] = new[] { "#..", "#..", "#..", "#..", "###" },
            ['M'] = new[] { "#...#", "##.##", "#.#.#", "#...#", "#...#" },
            ['N'] = new[] { "#..#", "##.#", "#.##", "#..#", "#..#" },
            ['O'] = new[] { ".#.", "#.#", "#.#", "#.#", ".#." },
            ['P'] = new[] { "##.", "#.#", "##.", "#..", "#.." },
            ['Q'] = new[] { ".#.", "#.#", "#.#", "##.", ".##" },
            ['R'] = new[] { "##.", "#.#", "##.", "#.#", "#.#" },
            ['S'] = new[] { ".##", "#..", ".#.", "..#", "##." },
            ['T'] = new[] { "###", ".#.", ".#.", ".#.", ".#." },
            ['U'] = new[] { "#.#", "#.#", "#.#", "#.#", "###" },
            ['V'] = new[] { "#.#", "#.#", "#.#", "#.#", ".#." },
            ['W'] = new[] { "#...#", "#...#", "#.#.#", "##.##", "#...#" },
            ['X'] = new[] { "#.#", "#.#", ".#.", "#.#", "#.#" },
            ['Y'] = new[] { "#.#", "#.#", ".#.", ".#.", ".#." },
            ['Z'] = new[] { "###", "..#", ".#.", "#..", "###" },
            ['0'] = new[] { "###", "#.#", "#.#", "#.#", "###" },
            ['1'] = new[] { ".#.", "##.", ".#.", ".#.", "###" },
            ['2'] = new[] { "##.", "..#", ".#.", "#..", "###" },
            ['3'] = new[] { "##.", "..#", ".#.", "..#", "##." },
            ['4'] = new[] { "#.#", "#.#", "###", "..#", "..#" },
            ['5'] = new[] { "###", "#..", "##.", "..#", "##." },
            ['6'] = new[] { ".##", "#..", "###", "#.#", "###" },
            ['7'] = new[] { "###", "..#", ".#.", ".#.", ".#." },
            ['8'] = new[] { "###", "#.#", "###", "#.#", "###" },
            ['9'] = new[] { "###", "#.#", "###", "..#", "##." },
            [' '] = new[] { "..", "..", "..", "..", ".." },
            ['-'] = new[] { "...", "...", "###", "...", "..." },
            ['.'] = new[] { ".", ".", ".", ".", "#" },
            ['\''] = new[] { "#", "#", ".", ".", "." },
            ['&'] = new[] { ".#.", "#.#", ".#.", "#.#", ".##" },
            ['<'] = new[] { "..#..", ".#...", "#####", ".#...", "..#.." },
            ['>'] = new[] { "..#..", "...#.", "#####", "...#.", "..#.." },
            ['^'] = new[] { "..#..", ".###.", "#.#.#", "..#..", "..#.." },
        };

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>Width of the text in units, at the given letter height.</summary>
        public static float Width(string text, float height)
        {
            var (w, h) = PixelSize(text);
            return w * height / h;
        }

        /// <summary>A line of sign lettering, centred on localPosition, `height` units tall (the letters' cap height).</summary>
        public static SpriteRenderer Create(string name, string text, Color color, Transform parent, Vector3 localPosition,
            float height, int sortingOrder)
        {
            return PlaceholderArt.CreateShape(name, SpriteFor(text.ToUpperInvariant()), color, parent, localPosition,
                Vector2.one * height, sortingOrder);
        }

        static (int w, int h) PixelSize(string text)
        {
            int w = 0;
            foreach (char ch in text.ToUpperInvariant())
                w += (Glyphs.TryGetValue(ch, out var g) ? g[0].Length : 3) + 1;
            return (Mathf.Max(1, w - 1), 5);
        }

        static Sprite SpriteFor(string text)
        {
            if (Cache.TryGetValue(text, out var cached) && cached != null) return cached;
            var (w, h) = PixelSize(text);
            var tex = new Texture2D(w, h) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[w * h];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(1f, 1f, 1f, 0f);
            int x = 0;
            foreach (char ch in text)
            {
                if (!Glyphs.TryGetValue(ch, out var g)) g = Glyphs[' '];
                for (int row = 0; row < 5; row++)
                for (int col = 0; col < g[row].Length; col++)
                    if (g[row][col] == '#') pixels[(4 - row) * w + x + col] = Color.white;
                x += g[0].Length + 1;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            // One unit tall at scale 1 (pixels per unit = the 5 rows), so CreateShape's scale is the letter height.
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), h);
            Cache[text] = sprite;
            return sprite;
        }
    }
}
