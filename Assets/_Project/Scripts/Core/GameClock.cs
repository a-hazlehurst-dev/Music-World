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
        /// <summary>After this hour the busker has to go home.</summary>
        public const int BedtimeHour = 23;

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

        public static bool IsBedtime => Hour >= BedtimeHour || Hour < WakeUpHour - 2;

        public static void Reset() => Minutes = WakeUpHour * 60 + 30; // Monday 08:30, at home

        /// <summary>Time passes: the busker gets hungrier as it does.</summary>
        public static void Advance(int minutes)
        {
            if (minutes <= 0) return;
            Minutes += minutes;
            Career.GetHungry(Career.HungerPerHour * minutes / 60f);
        }

        public static void AdvanceTo(int absoluteMinutes)
        {
            if (absoluteMinutes > Minutes) Advance(absoluteMinutes - Minutes);
        }

        /// <summary>Go home and sleep: the next morning at 08:00.</summary>
        public static void SleepUntilMorning()
        {
            // After midnight, wake up later the same day rather than skipping a whole day.
            int day = Hour < WakeUpHour ? DayIndex : DayIndex + 1;
            Minutes = day * MinutesPerDay + WakeUpHour * 60;
            Career.GetHungry(Career.NightHunger); // wake up peckish
        }

        public static string Format(int minuteOfDay)
        {
            minuteOfDay = ((minuteOfDay % MinutesPerDay) + MinutesPerDay) % MinutesPerDay;
            return $"{minuteOfDay / 60:00}:{minuteOfDay % 60:00}";
        }

        static GameClock() => Reset();
    }
}
