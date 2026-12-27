namespace MusicWorld.Core
{
    /// <summary>
    /// In-game time: day number, weekday and time of day, counted in minutes from the start of the game.
    /// It only moves between gigs: playing a set (1 hour), travelling to another venue (30 minutes),
    /// waiting, and going home to sleep.
    /// </summary>
    public static class GameClock
    {
        public static readonly string[] DayNames = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        public static readonly string[] ShortDayNames = { "Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun" };

        public const int MinutesPerDay = 24 * 60;
        public const int SetMinutes = 60;
        public const int TravelMinutes = 30;
        public const int WakeUpHour = 8;

        /// <summary>Minutes since midnight at the start of day 1 (a Monday).</summary>
        public static int Minutes { get; private set; }

        public static int DayIndex => Minutes / MinutesPerDay;           // 0 = day 1
        public static int DayNumber => DayIndex + 1;
        public static int Weekday => DayIndex % 7;                       // 0 = Monday
        public static int MinuteOfDay => Minutes % MinutesPerDay;
        public static int Hour => MinuteOfDay / 60;
        public static int Minute => MinuteOfDay % 60;

        public static string DayName => DayNames[Weekday];
        public static string TimeText => Format(MinuteOfDay);
        public static string DateText => $"{DayName}, day {DayNumber}";

        /// <summary>Dusk look from 6pm until morning.</summary>
        public static bool IsEvening => IsEveningAt(MinuteOfDay);
        public static bool IsEveningAt(int minuteOfDay) => minuteOfDay >= 18 * 60 || minuteOfDay < 6 * 60;


        public static void Reset() => Minutes = WakeUpHour * 60 + 30; // Monday 08:30, at home
        /// <summary>Sets the clock straight from a saved game.</summary>
        public static void LoadMinutes(int minutes) => Minutes = minutes;

        /// <summary>Time passes: the busker gets hungrier as it does. (Resting, being low on energy doesn't wear them down.)</summary>
        public static void Advance(int minutes, bool resting = false)
        {
            // An hour at a time, so a long stretch (a work shift) counts each hour by how the busker was doing in it.
            while (minutes > 0)
            {
                int step = System.Math.Min(minutes, 60 - Minutes % 60);
                minutes -= step;
                Minutes += step;
                Career.GetHungry(Career.HungerPerHour * step / 60f);
                Career.OnTimePassed(Minutes - step, Minutes, resting); // short of sleep? might turn grumpy
                Career.BandAwake(Minutes - step, Minutes, resting);
            }
            Career.SettleInspiration();
        }

        public static void AdvanceTo(int absoluteMinutes, bool resting = false)
        {
            if (absoluteMinutes > Minutes) Advance(absoluteMinutes - Minutes, resting);
        }

        /// <summary>Sleep for a while: the clock moves on, and you wake up a bit peckish (less hungry than awake).</summary>
        public static void Sleep(int minutes)
        {
            if (minutes <= 0) return;
            Career.RecordSleep(Minutes, Minutes + minutes);
            Minutes += minutes;
            Career.GetHungry(Career.NightHunger * minutes / (8f * 60f), true); // a full night's sleep: NightHunger
            Career.BandSleeps(minutes);
            Career.SettleInspiration();
        }

        /// <summary>12-hour time, e.g. "2:20 pm" or "12:00 am" for midnight.</summary>
        public static string Format(int minuteOfDay)
        {
            minuteOfDay = ((minuteOfDay % MinutesPerDay) + MinutesPerDay) % MinutesPerDay;
            int h = minuteOfDay / 60;
            return $"{Hour12(h)}:{minuteOfDay % 60:00} {(h < 12 ? "am" : "pm")}";
        }

        /// <summary>A whole hour, short, e.g. "9am", "12pm", "12am" (midnight; 24 also means midnight).</summary>
        public static string FormatHour(int hour)
        {
            hour = ((hour % 24) + 24) % 24;
            return $"{Hour12(hour)}{(hour < 12 ? "am" : "pm")}";
        }

        /// <summary>A range of whole hours, e.g. "9am-5pm".</summary>
        public static string FormatHours(int fromHour, int toHour) => $"{FormatHour(fromHour)}-{(toHour % 24 == 0 ? "midnight" : FormatHour(toHour))}";

        static int Hour12(int hour) => hour % 12 == 0 ? 12 : hour % 12;

        static GameClock() => Reset();
    }
}
