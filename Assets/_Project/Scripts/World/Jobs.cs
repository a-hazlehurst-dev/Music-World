using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>A day job: a shift of a few hours for a fixed wage. Tiring, but steady money.</summary>
    public sealed class Job
    {
        public string Title;
        public string Description;
        public int Hours;
        public int Pay;
        public float Energy;          // energy the shift uses
        public int LatestStartHour;   // can't start the shift after this hour
        public string DoneText;       // "You handed out leaflets for 2 hours"
    }

    /// <summary>
    /// The Job Centre: a pin on the town map with its own opening hours. Each day it has a few
    /// shifts on the board; take one and you work it straight away (time passes, energy drops).
    /// </summary>
    public static class JobCentre
    {
        public const string Name = "Job Centre";
        public static readonly Vector2 MapPosition = new Vector2(0.24f, 0.28f);

        /// <summary>Monday..Sunday (open, close) hours; open == close is closed.</summary>
        public static readonly (int open, int close)[] Hours =
            { (9, 17), (9, 17), (9, 17), (9, 17), (9, 17), (9, 13), (0, 0) };

        /// <summary>How many shifts are on the board each day.</summary>
        public const int JobsPerDay = 3;
        /// <summary>Extra hunger per hour of work, on top of the usual.</summary>
        public const float HungerPerWorkHour = 2f;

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

        // Title, description, hours, pay range, energy, latest start, what you did.
        static readonly (string title, string desc, int hours, int payMin, int payMax, float energy, int latest, string done)[] Pool =
        {
            ("Hand out leaflets", "Stand outside the shops handing out flyers for a new pizza place.", 2, 9, 12, 15f, 15, "handed out leaflets"),
            ("Wash up at the café", "The café's dishwasher is broken again. Bring rubber gloves.", 3, 17, 21, 25f, 14, "washed up at the café"),
            ("Stack shelves", "The supermarket needs an extra pair of hands for the delivery.", 4, 26, 30, 35f, 18, "stacked shelves"),
            ("Walk some dogs", "Three dogs, one lead each, all very excited.", 1, 6, 8, 10f, 18, "walked the dogs"),
            ("Help at a market stall", "Unload the van and set up the fruit and veg.", 2, 12, 14, 20f, 12, "helped at the market stall"),
            ("Deliver parcels", "A bag of parcels and a map of the town. Comfy shoes advised.", 3, 20, 24, 30f, 15, "delivered parcels"),
            ("Wash cars", "A charity car wash in the supermarket car park.", 2, 10, 13, 20f, 16, "washed cars"),
        };

        static int _cachedDay = -1;
        static readonly List<Job> _today = new List<Job>();

        /// <summary>Today's board. The same jobs all day; a new set tomorrow.</summary>
        public static List<Job> JobsFor(int day)
        {
            if (day == _cachedDay) return _today;
            _cachedDay = day;
            _today.Clear();
            var rng = new System.Random(day * 7919 + 101);
            var picks = new List<int>();
            while (picks.Count < JobsPerDay)
            {
                int i = rng.Next(Pool.Length);
                if (!picks.Contains(i)) picks.Add(i);
            }
            foreach (int i in picks)
            {
                var p = Pool[i];
                _today.Add(new Job
                {
                    Title = p.title, Description = p.desc, Hours = p.hours,
                    Pay = rng.Next(p.payMin, p.payMax + 1), Energy = p.energy, LatestStartHour = p.latest, DoneText = p.done,
                });
            }
            return _today;
        }

        public static void ResetCache() => _cachedDay = -1;
    }
}
