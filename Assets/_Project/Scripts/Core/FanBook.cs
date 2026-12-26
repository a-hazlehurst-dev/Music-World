using System;
using System.Collections.Generic;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// A fan you made: who they are, what they look like, where you won them over and at what time of day.
    /// They belong to that venue and may turn up there again, most likely around the same hour.
    /// </summary>
    [Serializable]
    public sealed class FanRecord
    {
        public int Venue;          // where they became a fan
        public int Hour;           // the hour of day they became a fan: they tend to come by around then
        public int Day = -1;       // the day they became a fan (they don't come back until another day)
        public string Name;
        public int Age, Gender, Agenda, Genre, Seed;
        public int Level;          // theirs when they became a fan (0 in saves from before it was kept: set the next time they come)
        public int Hated = -1;     // the style they disliked most, in saves from before Tastes (-1: not recorded)
        public float[] Tastes;     // what they think of each style, 0-100 (see Taste; missing in older saves)
        public float Scale;
        public Color Shirt, Skin, Hair;
    }

    public static partial class Career
    {
        /// <summary>Every fan made so far, by venue (the oldest are forgotten past MaxFansPerVenue).</summary>
        public static readonly List<FanRecord> FanBook = new List<FanRecord>();
        public const int MaxFansPerVenue = 40;

        public const int TopFanLevel = BuskingSession.MaxPersonLevel;
        /// <summary>How many fans were each level (1-20) when they became one, forgotten ones included.</summary>
        public static readonly int[] FansByLevel = new int[TopFanLevel + 1];
        /// <summary>Fans from before levels were kept: the breakdown and these add up to Fans.</summary>
        public static int FansOfUnknownLevel
        {
            get
            {
                int known = 0;
                foreach (int n in FansByLevel) known += n;
                return Math.Max(0, Fans - known);
            }
        }

        static void CountFanLevel(int level) => FansByLevel[Math.Max(1, Math.Min(TopFanLevel, level))]++;

        /// <summary>A fan from an older save has come back: they get a level now.</summary>
        public static void SetFanLevel(FanRecord fan, int level)
        {
            if (fan.Level > 0) return;
            fan.Level = level;
            if (FansOfUnknownLevel > 0) CountFanLevel(level);
        }

        public static void AddFan(FanRecord fan)
        {
            int count = 0;
            foreach (var f in FanBook) if (f.Venue == fan.Venue) count++;
            if (count >= MaxFansPerVenue)
                FanBook.RemoveAt(FanBook.FindIndex(f => f.Venue == fan.Venue));
            FanBook.Add(fan);
            if (fan.Level > 0) CountFanLevel(fan.Level);
        }

        public static int FansAt(int venue)
        {
            int n = 0;
            foreach (var f in FanBook) if (f.Venue == venue) n++;
            return n;
        }

        /// <summary>How likely a fan is to come by at this hour: much likelier within an hour of when they became a fan.</summary>
        public static float FanHourWeight(FanRecord fan, int hour)
        {
            int d = Math.Abs(fan.Hour - hour) % 24;
            d = Math.Min(d, 24 - d);
            return d == 0 ? 1f : d == 1 ? 0.5f : 0.08f;
        }
    }
}
