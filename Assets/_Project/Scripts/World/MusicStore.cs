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
        public static readonly Vector2 MapPosition = new Vector2(-0.32f, 0.06f);

        /// <summary>Monday..Sunday (open, close) hours; open == close is closed.</summary>
        public static readonly (int open, int close)[] Hours =
            { (10, 18), (10, 18), (10, 18), (10, 20), (10, 20), (9, 18), (11, 16) };

        public static bool IsOpenAt(int absoluteMinutes)
        {
            if (Career.TestMode) return true; // test mode: everywhere is open all the time
            int weekday = (absoluteMinutes / GameClock.MinutesPerDay) % 7;
            int minute = absoluteMinutes % GameClock.MinutesPerDay;
            var (open, close) = Hours[weekday];
            return open != close && minute >= open * 60 && minute < close * 60;
        }

        public static string HoursText(int weekday)
        {
            if (Career.TestMode) return "Open 24h (test)";
            var (open, close) = Hours[weekday];
            return open == close ? "Closed" : GameClock.FormatHours(open, close);
        }

        /// <summary>In test mode (ticked on the start screen) everything for sale is free.</summary>
        public static bool FreeForTesting => Career.TestMode;
        /// <summary>What an item actually costs right now (0 while testing).</summary>
        public static int PriceNow(int price) => FreeForTesting ? 0 : price;

        /// <summary>What's on the shelves. Only items marked for sale can be bought; the rest are coming later.</summary>
        public static readonly (string name, int price, string blurb, bool forSale)[] Shelf =
        {
            (Player.Busker.ChairItem, 30, "Sit at your pitch (press C by it): rest a little, but range -25%", true),
            ("Spare strings", 6, "A fresh set for when one snaps mid-song", false),
            ("Guitar picks", 2, "A handful of plectrums", false),
            ("Capo", 12, "Play in any key", false),
            ("Busking sign", 15, "\"Tips welcome!\" by the guitar case", false),
            ("Small amp", 90, "Louder, so your music reaches further", false),
        };
    }
}
