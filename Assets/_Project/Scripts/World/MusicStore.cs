using MusicWorld.Core;
using MusicWorld.Music;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// The music store: a shop on the town map with its own opening hours. It sells second-hand instruments and gear; the
    /// rest of its shelves show what's coming.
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

        /// <summary>
        /// What's on the shelves: gear for one instrument is on its own tab, the rest (no instrument) on all of them. Only items
        /// marked for sale can be bought; the rest are coming later.
        /// </summary>
        public static readonly (string name, int price, string blurb, bool forSale, Instrument? instrument)[] Shelf =
        {
            (Instruments.ItemOf(Instrument.Guitar), 80, "Second-hand acoustic: one note at one person", true, Instrument.Guitar),
            (Instruments.ItemOf(Instrument.Bass), 110, "Second-hand, with a little amp: a cone of sound", true, Instrument.Bass),
            (Instruments.ItemOf(Instrument.Keyboard), 130, "Second-hand, on a stand: notes that bounce", true, Instrument.Keyboard),
            (Instruments.ItemOf(Instrument.Drums), 150, "Second-hand street kit: beats that hit a group", true, Instrument.Drums),
            (Player.Busker.ChairItem, 30, "Sit at your pitch (press C by it): rest a little, but range -25%", true, null),
            ("Busking sign", 15, "\"Tips welcome!\" by your tips case", false, null),
            ("Spare strings", 6, "A fresh set for when one snaps mid-song", false, Instrument.Guitar),
            ("Guitar picks", 2, "A handful of plectrums", false, Instrument.Guitar),
            ("Capo", 12, "Play in any key", false, Instrument.Guitar),
            ("Small amp", 90, "Louder, so your music reaches further", false, Instrument.Guitar),
            ("Bass strings", 18, "Four thick ones, wound for a deep, round sound", false, Instrument.Bass),
            ("Padded strap", 14, "A bass is heavy by the end of a set", false, Instrument.Bass),
            ("Headphone amp", 25, "Practise at home without shaking the walls", false, Instrument.Bass),
            ("Bass amp", 120, "Low notes that reach right across the street", false, Instrument.Bass),
            ("Batteries", 5, "Enough to see you through a long day", false, Instrument.Keyboard),
            ("Sustain pedal", 22, "Lets the notes ring on after you let go", false, Instrument.Keyboard),
            ("Rain cover", 12, "Keys and drizzle don't mix", false, Instrument.Keyboard),
            ("Keyboard amp", 110, "Fuller and louder than its own little speakers", false, Instrument.Keyboard),
            ("Drumsticks", 8, "A spare pair for when one splits", false, Instrument.Drums),
            ("Drum key", 4, "Keeps every skin in tune", false, Instrument.Drums),
            ("Practice pad", 20, "Drum at home without waking the street", false, Instrument.Drums),
            ("Drum stool", 35, "Better than an upturned crate", false, Instrument.Drums),
        };

        /// <summary>The gear on an instrument's tab, in shelf order.</summary>
        public static System.Collections.Generic.IEnumerable<(string name, int price, string blurb, bool forSale, Instrument? instrument)> ShelfFor(Instrument tab)
        {
            foreach (var item in Shelf)
                if (item.instrument == null || item.instrument == tab) yield return item;
        }
    }
}
