using System.Collections.Generic;
using MusicWorld.Core;

namespace MusicWorld.World
{
    /// <summary>
    /// What's coming up in the next 24 hours, for the ticker tape along the top: your permits and work
    /// shifts, places opening and closing, the morning paper and bedtime.
    /// </summary>
    public static class Upcoming
    {
        public enum Kind { Now, Permit, Shift, Opens, Closes, Paper, Bedtime }

        public struct Item
        {
            public int Minute;   // absolute game minute (Now items use the current time)
            public Kind Kind;
            public string Text;
        }

        public const int WindowMinutes = 24 * 60;

        /// <summary>Everything in the next 24 hours from now, soonest first; things happening now come first.</summary>
        public static List<Item> Next24Hours()
        {
            int now = GameClock.Minutes;
            int end = now + WindowMinutes;
            var items = new List<Item>();
            void Add(int minute, Kind kind, string text) => items.Add(new Item { Minute = minute, Kind = kind, Text = text });

            // Happening now.
            foreach (var p in Career.Permits)
                if (now >= p.StartMinutes && now < p.EndMinutes)
                    Add(now, Kind.Now, $"Permit at {Venue.All[p.VenueIndex].Name} till {GameClock.FormatHour(p.StartHour + p.Hours)}");
            foreach (int id in Career.Jobs)
            {
                var job = JobCentre.All[id];
                int start = GameClock.DayIndex * GameClock.MinutesPerDay + job.StartHour * 60;
                if (job.WorksOn(GameClock.Weekday) && now >= start && now < start - job.StartHour * 60 + job.EndHour * 60 && !Career.WorkedShiftToday(id))
                    Add(now, Kind.Now, $"{job.Title} shift at {job.Workplace} till {GameClock.FormatHour(job.EndHour)}");
            }

            // Your permits.
            foreach (var p in Career.Permits)
            {
                string venue = Venue.All[p.VenueIndex].Name;
                if (p.StartMinutes > now && p.StartMinutes < end)
                    Add(p.StartMinutes, Kind.Permit, $"Permit starts at {venue} ({(p.AllDay ? "all day" : p.Hours == 1 ? "1 hour" : $"{p.Hours} hours")})");
                if (p.EndMinutes > now && p.EndMinutes <= end)
                    Add(p.EndMinutes, Kind.Permit, $"Permit at {venue} ends");
            }

            // Your work shifts.
            for (int day = GameClock.DayIndex; day <= GameClock.DayIndex + 1; day++)
                foreach (int id in Career.Jobs)
                {
                    var job = JobCentre.All[id];
                    if (!job.WorksOn(day % 7)) continue;
                    int start = day * GameClock.MinutesPerDay + job.StartHour * 60;
                    if (start > now && start < end)
                        Add(start, Kind.Shift, $"{job.Title} shift at {job.Workplace} ({job.HoursText})");
                }

            // Places opening and closing (all on the hour).
            int firstHour = (now / 60 + 1) * 60;
            for (int t = firstHour; t < end; t += 60)
            {
                for (int i = 0; i < Venue.All.Length; i++)
                    Change(Venue.All[i].Name, Venue.All[i].IsOpenAt(t - 1), Venue.All[i].IsOpenAt(t), t);
                Change(TownHall.Name, TownHall.IsOpenAt(t - 1), TownHall.IsOpenAt(t), t);
                Change(JobCentre.Name, JobCentre.IsOpenAt(t - 1), JobCentre.IsOpenAt(t), t);
            }
            void Change(string name, bool was, bool isOpen, int t)
            {
                if (was == isOpen) return;
                Add(t, isOpen ? Kind.Opens : Kind.Closes, $"{name} {(isOpen ? "opens" : "closes")}");
            }

            // The morning paper, if the reporter liked you.
            if (Career.PendingArticle != null)
            {
                int paper = (Career.PendingArticle.Day + 1) * GameClock.MinutesPerDay + GameClock.WakeUpHour * 60;
                if (paper > now && paper < end) Add(paper, Kind.Paper, "Your write-up in The Daily Strum");
            }

            // Bedtime.
            int bed = GameClock.DayIndex * GameClock.MinutesPerDay + GameClock.BedtimeHour * 60;
            if (bed <= now) bed += GameClock.MinutesPerDay;
            if (bed < end) Add(bed, Kind.Bedtime, "Bedtime");

            // Soonest first; at the same time, your own plans before the town's comings and goings.
            items.Sort((a, b) => a.Minute != b.Minute ? a.Minute.CompareTo(b.Minute) : a.Kind.CompareTo(b.Kind));
            return items;
        }

        /// <summary>"Now", "2:00 pm", or with the day if it's tomorrow: "Tue 6:00 am".</summary>
        public static string WhenText(Item item)
        {
            if (item.Kind == Kind.Now) return "Now";
            int day = item.Minute / GameClock.MinutesPerDay;
            string time = GameClock.Format(item.Minute % GameClock.MinutesPerDay);
            return day == GameClock.DayIndex ? time : $"{GameClock.ShortDayNames[day % 7]} {time}";
        }
    }
}
