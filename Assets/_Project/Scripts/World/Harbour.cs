using MusicWorld.Core;

namespace MusicWorld.World
{
    /// <summary>
    /// The cargo ships that call at the docks. A ship comes in through the drawbridge when it opens at 9am and
    /// 3pm, ties up at the docks once the bridge is down (9:20, 3:20), and leaves at the next opening (noon,
    /// 6pm). Sunday has only the morning ship. While a ship is in, the quay is busy with dock workers and
    /// people watching it unload; with no ship in, the Docks is very quiet.
    /// </summary>
    public static class Harbour
    {
        /// <summary>When a ship is tied up at the docks (minutes of the day), Monday to Saturday.</summary>
        static readonly (int from, int to)[] Weekdays =
        {
            (9 * 60 + TownMap.DrawbridgeUpMinutes, 12 * 60),
            (15 * 60 + TownMap.DrawbridgeUpMinutes, 18 * 60),
        };
        static readonly (int from, int to)[] Sundays = { (9 * 60 + TownMap.DrawbridgeUpMinutes, 12 * 60) };

        /// <summary>How busy the Docks is with a ship in, and without one.</summary>
        public const float ShipInCrowd = 2f, NoShipCrowd = 0.3f;

        /// <summary>The ship calls for a weekday (0 = Monday).</summary>
        public static (int from, int to)[] Calls(int weekday) => weekday == 6 ? Sundays : Weekdays;

        /// <summary>Is a ship tied up at the docks at this minute of the day?</summary>
        public static bool ShipIn(int weekday, int minuteOfDay)
        {
            foreach (var (from, to) in Calls(weekday))
                if (minuteOfDay >= from && minuteOfDay < to) return true;
            return false;
        }

        public static bool ShipInNow => ShipIn(GameClock.Weekday, GameClock.MinuteOfDay);

        /// <summary>A short status for the venue card and the "Open now" list, e.g. "ship in till 12pm".</summary>
        public static string StatusText(bool shortForm = false)
        {
            int weekday = GameClock.Weekday, now = GameClock.MinuteOfDay;
            foreach (var (from, to) in Calls(weekday))
            {
                if (now >= from && now < to) return $"ship in till {GameClock.Format(to)}";
                if (now < from) return shortForm ? "no ship in" : $"no ship in, next at {GameClock.Format(from)}";
            }
            return shortForm ? "no ship in" : "no ship in, none due today";
        }

        /// <summary>The day's ship times, e.g. "9:20am-12pm and 3:20pm-6pm".</summary>
        public static string CallsText(int weekday)
        {
            var calls = Calls(weekday);
            var parts = new string[calls.Length];
            for (int i = 0; i < calls.Length; i++) parts[i] = $"{GameClock.Format(calls[i].from)}-{GameClock.Format(calls[i].to)}";
            return string.Join(" and ", parts);
        }
    }
}
