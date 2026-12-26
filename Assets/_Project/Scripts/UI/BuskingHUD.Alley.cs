using MusicWorld.Core;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    // Neon Row on the map: a narrow alley from the high street down between two pairs of buildings, across the
    // little lane behind the shops, with the pin in the alley itself.
    public partial class BuskingHUD
    {
        const float AlleyHalf = 38f; // half the alley's width, wall to wall

        static int NeonRowIndex => System.Array.FindIndex(Venue.All, v => v.Theme == VenueTheme.NightStrip);

        /// <summary>The middle of the alley, where Neon Row's pin is.</summary>
        Vector2 AlleyPin(Rect town)
        {
            var at = Venue.All[NeonRowIndex].MapPosition;
            return new Vector2(town.x + at.x * town.width, town.y + RY(at.y) * town.height);
        }

        /// <summary>The alley and its buildings, above the lane (0) and below it (1): no other building may stand there.</summary>
        Rect AlleyBlock(Rect town, int part)
        {
            var pin = AlleyPin(town);
            return part == 0 ? new Rect(pin.x - 83f, pin.y - 74f, 162f, 138f) : new Rect(pin.x - 83f, pin.y + 84f, 162f, 112f);
        }

        /// <summary>One of the four buildings that make the alley: which part of it, and which side (-1 left, 1 right).</summary>
        Rect AlleyBuildingPlot(Rect town, int part, int side)
        {
            var block = AlleyBlock(town, part);
            float middle = AlleyPin(town).x;
            return side < 0 ? Rect.MinMaxRect(block.x, block.y, middle - AlleyHalf, block.yMax)
                : Rect.MinMaxRect(middle + AlleyHalf, block.y, block.xMax, block.yMax);
        }

        /// <summary>The alley: dark cobbles with a drain down the middle, crates and bins against the walls, and its buildings.</summary>
        void DrawAlley(Rect town)
        {
            var cobble = new Color(0.44f, 0.44f, 0.53f);
            var joint = new Color(0.38f, 0.38f, 0.47f);
            float middle = AlleyPin(town).x;
            // The buildings on the left cast their shade over it, so all of it goes down before any of them.
            var alley = Rect.MinMaxRect(middle - AlleyHalf - 10f, AlleyBlock(town, 0).y, middle + AlleyHalf + 6f, AlleyBlock(town, 1).yMax);
            Line(alley, cobble);
            int row = 0;
            for (float y = alley.y + 6f; y < alley.yMax - 1f; y += 6f, row++)
            {
                Line(new Rect(alley.x, y, alley.width, 1f), joint);
                for (float x = alley.x + (row % 2 == 0 ? 5f : 10f); x < alley.xMax; x += 10f)
                    Line(new Rect(x, y - 5f, 1f, 5f), joint);
            }
            Line(new Rect(middle - 1.5f, alley.y, 3f, alley.height), Color.Lerp(joint, Palette.Ink, 0.3f));

            Color[] walls = { new Color(0.5f, 0.4f, 0.62f), new Color(0.76f, 0.42f, 0.56f), new Color(0.36f, 0.46f, 0.64f), new Color(0.58f, 0.42f, 0.44f) };
            bool wasOld = _oldTown, wasIndustrial = _industrial;
            _oldTown = false; _industrial = false;
            for (int part = 0; part < 2; part++)
                for (int side = -1; side <= 1; side += 2)
                {
                    int n = part * 2 + (side + 1) / 2;
                    Building(AlleyBuildingPlot(town, part, side), walls[n], 7300 + n * 17, true, 20f);
                }
            _oldTown = wasOld; _industrial = wasIndustrial;

            // Bins and crates against the walls, below the pin and further down.
            float upper = AlleyBlock(town, 0).yMax, lower = AlleyBlock(town, 1).yMax;
            AlleyBin(new Vector2(middle + AlleyHalf - 9f, upper - 12f), new Color(0.35f, 0.55f, 0.5f));
            AlleyBin(new Vector2(middle + AlleyHalf - 9f, lower - 40f), new Color(0.35f, 0.55f, 0.5f));
            AlleyBin(new Vector2(middle + AlleyHalf - 9f, lower - 28f), new Color(0.62f, 0.4f, 0.4f));
            AlleyBin(new Vector2(middle - AlleyHalf + 9f, lower - 60f), Palette.Wood);
        }

        void AlleyBin(Vector2 at, Color colour)
        {
            Line(new Rect(at.x - 4f, at.y + 3f, 12f, 4f), new Color(0.1f, 0.1f, 0.16f, 0.25f));
            Line(new Rect(at.x - 5f, at.y - 5f, 10f, 11f), Color.Lerp(colour, Palette.Ink, 0.5f));
            Line(new Rect(at.x - 4f, at.y - 1f, 8f, 6f), colour);
            Line(new Rect(at.x - 4f, at.y - 4f, 8f, 3f), Color.Lerp(colour, Palette.Cream, 0.3f));
        }

        /// <summary>The alley's neon, drawn live: signs hanging off the walls either side, glowing after dark.</summary>
        void DrawAlleyNeon(Rect town)
        {
            if (NothingToDraw) return;
            float glow = GameClock.IsEvening ? 0.4f + 0.1f * Mathf.Sin(Time.unscaledTime * 3f) : 0.12f;
            var pink = new Color(1f, 0.5f, 0.78f);
            var teal = new Color(0.45f, 0.95f, 0.95f);
            var yellow = new Color(1f, 0.88f, 0.4f);
            float middle = AlleyPin(town).x, left = middle - AlleyHalf + 1f, right = middle + AlleyHalf - 10f;
            var top = AlleyBlock(town, 0);
            var bottom = AlleyBlock(town, 1);
            AlleySign(new Rect(left, top.y + 14f, 9f, 24f), pink, glow);
            AlleySign(new Rect(right, top.y + 8f, 9f, 24f), teal, glow);
            AlleySign(new Rect(left, bottom.y + 12f, 9f, 26f), yellow, glow);
            AlleySign(new Rect(right, bottom.y + 26f, 9f, 26f), pink, glow);
        }

        void AlleySign(Rect board, Color tube, float glow)
        {
            Tile(new Rect(board.x - 5f, board.y - 5f, board.width + 10f, board.height + 10f), new Color(tube.r, tube.g, tube.b, glow));
            Tile(board, new Color(0.22f, 0.16f, 0.28f));
            Line(new Rect(board.x + 2f, board.y + 3f, 2f, board.height - 6f), tube);
            for (float y = board.y + 4f; y < board.yMax - 4f; y += 5f)
                Line(new Rect(board.x + 5.5f, y, 2f, 2.5f), tube);
        }
    }
}
