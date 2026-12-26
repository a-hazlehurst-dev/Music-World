using System.Linq;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>The fans popup on the town map: how many fans there are of each level.</summary>
    public partial class BuskingHUD
    {
        bool _fanLevelsOpen;
        /// <summary>The fan count in the top bar (on the map only, where it's a button).</summary>
        Rect _fansButton;

        /// <summary>The profile, the fans or the band popup is up, over the map.</summary>
        bool PopupOpen => _profileOpen || _fanLevelsOpen || _bandOpen;

        /// <summary>A bar for each level, 1 to 20, with the number of fans who were that level when they became one.</summary>
        void DrawFanLevels()
        {
            int[] counts = Career.FansByLevel;
            int unknown = Career.FansOfUnknownLevel;
            var panel = Panel(1120, unknown > 0 ? 570 : 520);
            float x = panel.x + 44, w = panel.width - 88, y = panel.y + 28;
            GUI.Label(new Rect(x, y, w, 56), "Your fans", _title);
            if (Button(new Rect(panel.xMax - 44 - 200, y + 2, 200, 52), "Close", ButtonTeal, true)) _fanLevelsOpen = false;
            y += 62;
            GUI.Label(new Rect(x, y, w, 30), Career.Fans == 0
                ? "No fans yet. Win someone over with a critical hit and they'll become one."
                : $"<b>{Career.Fans} fan{(Career.Fans == 1 ? "" : "s")}</b>, by the level they were when they became one. Higher levels tip more.", _small);
            y += 50;

            const float barsH = 230f, numberH = 30f, gap = 8f;
            float colW = (w - gap * (Career.TopFanLevel - 1)) / Career.TopFanLevel;
            int most = Mathf.Max(1, counts.Max());
            float floor = y + numberH + barsH;
            for (int level = 1; level <= Career.TopFanLevel; level++)
            {
                int n = counts[level];
                float cx = x + (level - 1) * (colW + gap);
                Pill(new Rect(cx, y + numberH, colW, barsH), Card);
                if (n > 0)
                {
                    float h = Mathf.Max(18f, barsH * n / most);
                    Pill(new Rect(cx, floor - h, colW, h), Palette.Heart);
                    GUI.Label(new Rect(cx - 6, floor - h - numberH, colW + 12, numberH), $"<b>{n}</b>", Centred(_small));
                }
                GUI.Label(new Rect(cx - 6, floor + 6, colW + 12, 28), n > 0 ? $"<b>{level}</b>" : $"{level}", Centred(_small));
            }
            y = floor + 34;
            GUI.Label(new Rect(x, y, w, 28), "Level", Centred(_small));
            y += 40;
            if (unknown > 0)
                GUI.Label(new Rect(x, y, w, 30), $"<b>{unknown} more</b> became fans before levels were kept. They're added when they next come to a set.", _small);
        }
    }
}
