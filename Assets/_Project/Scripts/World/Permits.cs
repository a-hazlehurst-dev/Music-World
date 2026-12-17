using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>A busking permit: one venue, one day, one hour-long slot.</summary>
    public sealed class Permit
    {
        public int VenueIndex;
        public int Day;        // GameClock.DayIndex
        public int StartHour;

        public int StartMinutes => Day * GameClock.MinutesPerDay + StartHour * 60;
        public Venue Venue => Venue.All[VenueIndex];
        public string SlotText => $"{GameClock.Format(StartHour * 60)}-{GameClock.Format(StartHour * 60 + GameClock.SetMinutes)}";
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
        public static readonly Vector2 MapPosition = new Vector2(0.6f, 0.6f);

        /// <summary>Monday..Sunday (open, close) hours; open == close is closed.</summary>
        public static readonly (int open, int close)[] Hours =
            { (9, 17), (9, 17), (9, 17), (9, 17), (9, 17), (10, 13), (0, 0) };

        /// <summary>How many days ahead permits can be bought (today included).</summary>
        public const int DaysAhead = 7;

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
            return open == close ? "Closed" : $"{open:00}:00-{close:00}:00";
        }

        public static int PriceFor(Venue venue) => venue.PermitPrice;

        /// <summary>Slots that can still be bought for a venue on a day: open for the whole hour and not already past.</summary>
        public static List<int> AvailableHours(int venueIndex, int day)
        {
            var hours = new List<int>();
            var venue = Venue.All[venueIndex];
            int weekday = day % 7;
            for (int h = 0; h < 24; h++)
            {
                if (!venue.IsOpenFor(weekday, h * 60, GameClock.SetMinutes)) continue;
                if (day * GameClock.MinutesPerDay + h * 60 < GameClock.Minutes) continue; // already started
                hours.Add(h);
            }
            return hours;
        }
    }
}
