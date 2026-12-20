using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// The music store: a shop on the town map with its own opening hours. For now its shelves show what's
    /// coming (gear for the inventory); buying comes when items are added.
    /// </summary>
    public static class MusicStore
    {
        public const string Name = "Riff Raff Music";
        /// <summary>On the riverside road, south of the Market Square (clear of every other pin).</summary>
        public static readonly Vector2 MapPosition = new Vector2(0.44f, 0.8f);

        /// <summary>Monday..Sunday (open, close) hours; open == close is closed.</summary>
        public static readonly (int open, int close)[] Hours =
            { (10, 18), (10, 18), (10, 18), (10, 20), (10, 20), (9, 18), (11, 16) };

        public static bool IsOpenAt(int absoluteMinutes)
        {
            int weekday = (absoluteMinutes / GameClock.MinutesPerDay) % 7;
            int minute = absoluteMinutes % GameClock.MinutesPerDay;
            var (open, close) = Hours[weekday];
            return open != close && minute >= open * 60 && minute < close * 60;
        }

        public static string HoursText(int weekday)
        {
            var (open, close) = Hours[weekday];
            return open == close ? "Closed" : GameClock.FormatHours(open, close);
        }

        /// <summary>What's on the shelves (not for sale yet: items come later).</summary>
        public static readonly (string name, int price, string blurb)[] Shelf =
        {
            ("Spare strings", 6, "A fresh set for when one snaps mid-song"),
            ("Guitar picks", 2, "A handful of plectrums"),
            ("Capo", 12, "Play in any key"),
            ("Busking sign", 15, "\"Tips welcome!\" by the guitar case"),
            ("Small amp", 90, "Louder, so your music reaches further"),
            ("Better guitar", 160, "A richer sound"),
        };
    }
}
