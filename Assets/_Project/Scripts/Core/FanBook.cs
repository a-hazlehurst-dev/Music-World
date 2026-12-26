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
        public float UsualTip;    // in pounds (0 in saves from when tips were bigger: they tip like anyone)
        public int Hated = -1;     // their least favourite style (-1: not recorded)
        public float Scale;
        public Color Shirt, Skin, Hair;
    }

    public static partial class Career
    {
        /// <summary>Every fan made so far, by venue (the oldest are forgotten past MaxFansPerVenue).</summary>
        public static readonly List<FanRecord> FanBook = new List<FanRecord>();
        public const int MaxFansPerVenue = 40;

        public static void AddFan(FanRecord fan)
        {
            int count = 0;
            foreach (var f in FanBook) if (f.Venue == fan.Venue) count++;
            if (count >= MaxFansPerVenue)
                FanBook.RemoveAt(FanBook.FindIndex(f => f.Venue == fan.Venue));
            FanBook.Add(fan);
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
