using System.Collections.Generic;
using System.Text;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// A part-time job: you get hired at the Job Centre, then go to the workplace on your shift days
    /// and work the shift there. Steady money when tips are thin, but it costs time and energy.
    /// </summary>
    public sealed class Job
    {
        public int Id;
        public string Title;
        public string Description;
        public string Workplace;
        public Vector2 MapPosition;
        /// <summary>Shift days, Monday = 0 .. Sunday = 6.</summary>
        public int[] Days;
        public int StartHour, EndHour;
        /// <summary>Pay for a full shift; turning up late pays only for the time worked.</summary>
        public int Pay;
        /// <summary>Energy a full shift uses.</summary>
        public float Energy;
        public string DoneText;       // "loaded boats at the docks"

        /// <summary>The map location id of this job's workplace.</summary>
        public int Location => Career.WorkplaceLocation(Id);
        public int ShiftHours => EndHour - StartHour;
        public bool WorksOn(int weekday) => System.Array.IndexOf(Days, weekday) >= 0;

        /// <summary>"Mon, Tue, Thu".</summary>
        public string DaysText
        {
            get
            {
                var sb = new StringBuilder();
                foreach (int d in Days) sb.Append(sb.Length == 0 ? "" : ", ").Append(GameClock.ShortDayNames[d]);
                return sb.ToString();
            }
        }

        /// <summary>"6am-12pm".</summary>
        public string HoursText => GameClock.FormatHours(StartHour, EndHour);
        /// <summary>"Mon, Tue, Thu 6am-12pm".</summary>
        public string ScheduleText => $"{DaysText} {HoursText}";

        /// <summary>Do this job's shifts overlap another's on any day?</summary>
        public bool ClashesWith(Job other)
        {
            if (other == this) return false;
            foreach (int d in Days)
                if (other.WorksOn(d) && StartHour < other.EndHour && other.StartHour < EndHour) return true;
            return false;
        }

        /// <summary>The start of the next shift that hasn't ended yet (absolute minutes), from the given time.</summary>
        public int NextShiftStart(int absoluteMinutes)
        {
            int day = absoluteMinutes / GameClock.MinutesPerDay;
            for (int d = day; d < day + 8; d++)
            {
                if (!WorksOn(d % 7)) continue;
                int end = d * GameClock.MinutesPerDay + EndHour * 60;
                if (end > absoluteMinutes) return d * GameClock.MinutesPerDay + StartHour * 60;
            }
            return int.MaxValue;
        }
    }

    /// <summary>
    /// The Job Centre: a pin on the town map with its own opening hours, and a board of part-time jobs.
    /// Take a job there; each has its own workplace and weekly shifts.
    /// </summary>
    public static class JobCentre
    {
        public const string Name = "Job Centre";
        public static readonly Vector2 MapPosition = new Vector2(0.9f, 0.14f);

        /// <summary>Monday..Sunday (open, close) hours; open == close is closed.</summary>
        public static readonly (int open, int close)[] Hours =
            { (9, 17), (9, 17), (9, 17), (9, 17), (9, 17), (9, 13), (0, 0) };

        /// <summary>Extra hunger per hour of work, on top of the usual.</summary>
        public const float HungerPerWorkHour = 2f;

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

        /// <summary>Every job going in town. Mon = 0 .. Sun = 6.</summary>
        public static readonly Job[] All =
        {
            new Job { Id = 0, Title = "Dock worker", Workplace = "Harbour Docks", MapPosition = new Vector2(1.12f, 1.065f), // on Southbank, behind the quay
                Description = "Load and unload the boats. Hard graft and an early start.",
                Days = new[] { 0, 1, 3 }, StartHour = 6, EndHour = 12, Pay = 45, Energy = 45f, DoneText = "loaded boats at the docks" },
            new Job { Id = 1, Title = "Washer-up", Workplace = "Corner Café", MapPosition = new Vector2(0.62f, 0.3f),
                Description = "The lunchtime rush at the café. Bring rubber gloves.",
                Days = new[] { 2, 4, 5 }, StartHour = 11, EndHour = 14, Pay = 21, Energy = 25f, DoneText = "washed up at the café" },
            new Job { Id = 2, Title = "Shelf stacker", Workplace = "Supermarket", MapPosition = new Vector2(-0.1f, 0.1f),
                Description = "Unpack the evening delivery and fill the shelves.",
                Days = new[] { 0, 2, 4 }, StartHour = 19, EndHour = 22, Pay = 24, Energy = 30f, DoneText = "stacked shelves" },
            new Job { Id = 3, Title = "Parcel sorter", Workplace = "Sorting Office", MapPosition = new Vector2(1.06f, -0.06f), // its plot wholly on the campus block, clear of the green strip
                Description = "Sort the morning post into sacks before the vans go out.",
                Days = new[] { 1, 3, 5 }, StartHour = 7, EndHour = 10, Pay = 22, Energy = 25f, DoneText = "sorted parcels" },
            new Job { Id = 4, Title = "Library assistant", Workplace = "University Library", MapPosition = new Vector2(1.32f, 0.08f),
                Description = "Shelve books and say \"shh\". Quiet, easy work.",
                Days = new[] { 0, 2 }, StartHour = 13, EndHour = 17, Pay = 28, Energy = 20f, DoneText = "shelved books at the library" },
            new Job { Id = 5, Title = "Bar back", Workplace = "The Ferry Inn", MapPosition = new Vector2(0.85f, 1.065f),
                Description = "Collect glasses and change the barrels on a busy night.",
                Days = new[] { 4, 5 }, StartHour = 18, EndHour = 23, Pay = 35, Energy = 35f, DoneText = "worked behind the bar" },
        };

        public static Job ByLocation(int location) =>
            Career.IsWorkplace(location) ? All[Career.WorkplaceJob(location)] : null;
    }
}
