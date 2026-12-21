using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// A busking permit: one venue, one day, a window of 1, 2 or 4 hours, or all day. Each set takes an
    /// hour, so a longer permit means several sets (with breaks if you like) until it runs out.
    /// </summary>
    public sealed class Permit
    {
        public int VenueIndex;
        public int Day;        // GameClock.DayIndex
        public int StartHour;
        public int Hours = 1;
        public bool AllDay;

        public int StartMinutes => Day * GameClock.MinutesPerDay + StartHour * 60;
        public int EndMinutes => StartMinutes + Hours * 60;
        /// <summary>The shortest set worth starting near the end of a permit.</summary>
        public const int MinSetMinutes = 15;
        /// <summary>Can a set still start at (or after) this time? Any time in the window works, as long as a few minutes are left.</summary>
        public bool HasRoomForSetAt(int absoluteMinutes) => System.Math.Max(absoluteMinutes, StartMinutes) + MinSetMinutes <= EndMinutes;
        /// <summary>How long a set started at this time can run: an hour, or less if the permit ends sooner.</summary>
        public int SetMinutesAt(int absoluteMinutes) => System.Math.Min(GameClock.SetMinutes, EndMinutes - System.Math.Max(absoluteMinutes, StartMinutes));
        public Venue Venue => Venue.All[VenueIndex];
        public string SlotText => GameClock.FormatHours(StartHour, StartHour + Hours);
        public string LengthText => AllDay ? "all day" : Hours == 1 ? "1 hour" : $"{Hours} hours";
        public string DayText => Day == GameClock.DayIndex ? "Today"
            : Day == GameClock.DayIndex + 1 ? "Tomorrow"
            : GameClock.DayNames[Day % 7];
    }

    /// <summary>
    /// The council's town hall, where busking permits are bought. It has its own opening hours
    /// and sits on the town map like a venue.
    /// </summary>
    public static class TownHall
    {
        public const string Name = "Town Hall";
        public static readonly Vector2 MapPosition = new Vector2(0.68f, 0.12f);

        /// <summary>Monday..Sunday (open, close) hours; open == close is closed.</summary>
        public static readonly (int open, int close)[] Hours =
            { (9, 17), (9, 17), (9, 17), (9, 17), (9, 17), (10, 13), (0, 0) };

        /// <summary>How many days ahead permits can be bought (today included).</summary>
        public const int DaysAhead = 7;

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

        /// <summary>Permit lengths on sale, in hours (0 = all day).</summary>
        public static readonly int[] Lengths = { 1, 2, 4, 0 };

        /// <summary>Longer permits are cheaper per hour: 2 hours for 1.8x, 4 hours for 3.2x, all day 0.7x per hour.</summary>
        public static int PriceFor(Venue venue, int hours, bool allDay)
        {
            float factor = allDay ? 0.7f * hours : hours == 1 ? 1f : hours == 2 ? 1.8f : hours == 4 ? 3.2f : hours;
            return System.Math.Max(venue.PermitPrice, (int)System.Math.Round(venue.PermitPrice * factor));
        }

        /// <summary>Start hours that can still be bought for a venue on a day: open for the whole window and not already past.</summary>
        public static List<int> AvailableHours(int venueIndex, int day, int hoursLong = 1)
        {
            var hours = new List<int>();
            var venue = Venue.All[venueIndex];
            int weekday = day % 7;
            for (int h = 0; h < 30; h++) // past 24 = after midnight, for places open late
            {
                if (!venue.IsOpenFor(weekday, h * 60, hoursLong * 60)) continue;
                if (day * GameClock.MinutesPerDay + h * 60 < GameClock.Minutes) continue; // already started
                hours.Add(h);
            }
            return hours;
        }

        /// <summary>The all-day window for a venue on a day: from opening (or the next whole hour, today) to closing.</summary>
        public static bool AllDayWindow(int venueIndex, int day, out int startHour, out int hours)
        {
            var venue = Venue.All[venueIndex];
            var (open, close) = venue.OpenHours(day % 7);
            startHour = open;
            if (day == GameClock.DayIndex)
                startHour = System.Math.Max(open, GameClock.Hour + (GameClock.Minute > 0 ? 1 : 0));
            hours = close - startHour;
            return open != close && hours >= 2;
        }
    }
}
