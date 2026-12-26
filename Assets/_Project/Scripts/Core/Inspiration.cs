using System;
using System.Collections.Generic;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>A set the busker played: at which venue (its index) and on which day.</summary>
    [Serializable]
    public struct VenueDay { public int Venue, Day; }

    /// <summary>
    /// The busker's inspiration, 0..100. Playing lifts it, most at a venue they haven't played for a few days; going back
    /// to the same one too often in that time wears it down, and so does a day without a set. Writing a song uses
    /// some of it, and the more there is, the better the song.
    /// </summary>
    public static partial class Career
    {
        public const float MaxInspiration = 100f, StartingInspiration = 60f;
        /// <summary>How many game days count when a venue's been played too often (today and the ones before it).</summary>
        public const int InspirationDays = 3;
        /// <summary>What the first, second, third... set at one venue in those days does; the last is for every one after.</summary>
        static readonly float[] InspirationBySet = { 10f, 5f, 2f, -4f, -8f };
        /// <summary>This many sets in a row at one venue are fine. Each one after that lowers inspiration by another 4, to 12 at most.</summary>
        public const int SetsInARowAllowed = 2;
        const float InARowStep = 4f, InARowMost = 12f;
        /// <summary>With fewer venues than this open to the busker there's not much choice: coming back after playing somewhere else
        /// never does less than the second set.</summary>
        public const int VenuesToChooseFrom = 4;
        public const float NoSetInspiration = 10f, WriteSongInspiration = 25f;
        /// <summary>At this much, inspiration makes a new song no better or worse; each point either side is worth 0.15 quality.</summary>
        public const float PlainInspiration = 60f, QualityPerInspiration = 0.15f;
        public const float LowInspiration = 30f;

        public static float Inspiration = StartingInspiration;
        public static int InspirationShown => Mathf.RoundToInt(Inspiration);
        public static bool Uninspired => Inspiration < LowInspiration;

        /// <summary>The sets of the last few days.</summary>
        public static readonly List<VenueDay> RecentSets = new List<VenueDay>();
        /// <summary>The first day not yet checked for having had a set in it.</summary>
        static int _inspirationDay;
        /// <summary>The venue of the last set, and how many in a row have been there (over any number of days).</summary>
        static int _rowVenue = -1, _rowSets;

        /// <summary>What inspiration adds to a new song's quality: -9 with none, +6 when full.</summary>
        public static float InspirationQuality => (Inspiration - PlainInspiration) * QualityPerInspiration;

        /// <summary>How much of it writing a song would use now (an uninspired busker can still write).</summary>
        public static float WriteSongInspirationNow => Mathf.Min(WriteSongInspiration, Inspiration);

        public static void ChangeInspiration(float delta) => Inspiration = Mathf.Clamp(Inspiration + delta, 0f, MaxInspiration);

        /// <summary>How many sets they've played at this venue in the last few days.</summary>
        public static int RecentSetsAt(int venue)
        {
            int n = 0;
            foreach (var s in RecentSets) if (s.Venue == venue && s.Day > GameClock.DayIndex - InspirationDays) n++;
            return n;
        }

        /// <summary>How many sets in a row they've played at this venue. Playing anywhere else ends the run, and so does keeping away
        /// for a few days.</summary>
        public static int SetsInARowAt(int venue) => venue == _rowVenue && RecentSetsAt(venue) > 0 ? _rowSets : 0;

        static int VenuesOpen
        {
            get
            {
                int open = 0;
                foreach (var v in Venue.All) if (v.IsOpen(Fans)) open++;
                return open;
            }
        }

        /// <summary>The next set at this venue would be one too many in a row. (Not if it's the only one open: there's nowhere else to go.)</summary>
        public static bool TooManyInARow(int venue) => SetsInARowAt(venue) >= SetsInARowAllowed && VenuesOpen > 1;

        /// <summary>What the next full set at this venue would do.</summary>
        public static float NextSetInspiration(int venue)
        {
            float change = InspirationBySet[Mathf.Min(RecentSetsAt(venue), InspirationBySet.Length - 1)];
            if (TooManyInARow(venue))
                return Mathf.Min(change, -Mathf.Min(InARowMost, InARowStep * (SetsInARowAt(venue) + 1 - SetsInARowAllowed)));
            return VenuesOpen < VenuesToChooseFrom ? Mathf.Max(change, InspirationBySet[1]) : change;
        }

        /// <summary>A set's over (the clock hasn't moved on yet). A short one lifts them less, and one that was cut off not
        /// at all. Returns how much inspiration changed, and why.</summary>
        public static (float change, string why) InspireFromSet(int venue, int minutes, bool cutOff)
        {
            SettleInspiration();
            float change = NextSetInspiration(venue);
            bool tooMany = TooManyInARow(venue);
            if (change > 0f) change *= cutOff ? 0f : Mathf.Min(1f, minutes / (float)GameClock.SetMinutes);
            _rowSets = SetsInARowAt(venue) + 1;
            _rowVenue = venue;
            RecentSets.Add(new VenueDay { Venue = venue, Day = GameClock.DayIndex });
            float before = Inspiration;
            ChangeInspiration(change);
            int times = RecentSetsAt(venue);
            string why = cutOff && change >= 0f ? "the set was cut short"
                : tooMany ? $"{Ordinal(_rowSets)} set in a row here"
                : times == 1 ? $"first set here in {InspirationDays} days" : $"played here {times} times in {InspirationDays} days";
            return (Inspiration - before, why);
        }

        /// <summary>"3rd", "4th", "21st"...</summary>
        public static string Ordinal(int n) =>
            n + (n % 100 >= 11 && n % 100 <= 13 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th");

        /// <summary>Time has moved on: each day that ended without a set costs some inspiration.</summary>
        public static void SettleInspiration()
        {
            for (; _inspirationDay < GameClock.DayIndex; _inspirationDay++)
                if (!RecentSets.Exists(s => s.Day == _inspirationDay)) ChangeInspiration(-NoSetInspiration);
            RecentSets.RemoveAll(s => s.Day <= GameClock.DayIndex - InspirationDays);
        }

        static void ResetInspiration()
        {
            Inspiration = StartingInspiration;
            RecentSets.Clear();
            _rowVenue = -1;
            _rowSets = 0;
            _inspirationDay = GameClock.DayIndex;
        }

        static void SaveInspiration(SaveData d)
        {
            d.Inspiration = Inspiration;
            d.InspirationDay = _inspirationDay;
            d.RecentSets.AddRange(RecentSets);
            d.SetsInARow = _rowSets;
        }

        /// <summary>(A save from before inspiration starts as a new hero does.)</summary>
        static void LoadInspiration(SaveData d)
        {
            ResetInspiration();
            if (d.Inspiration < 0f) return;
            Inspiration = Mathf.Clamp(d.Inspiration, 0f, MaxInspiration);
            _inspirationDay = d.InspirationDay;
            if (d.RecentSets == null || d.RecentSets.Count == 0) return; // (no run either: it ends after a few days away)
            RecentSets.AddRange(d.RecentSets);
            // The run is at the last set's venue. A save from before runs were counted has only the last few days to go by.
            _rowVenue = RecentSets[RecentSets.Count - 1].Venue;
            _rowSets = d.SetsInARow;
            if (_rowSets == 0)
                for (int i = RecentSets.Count - 1; i >= 0 && RecentSets[i].Venue == _rowVenue; i--) _rowSets++;
        }
    }
}
