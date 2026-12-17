using MusicWorld.Music;
using UnityEngine;

namespace MusicWorld.World
{
    public enum VenueTheme
    {
        MarketSquare,
        StationUnderpass,
        ParkBandstand,
        Riverside
    }

    /// <summary>
    /// A place to busk, shown as a pin on the town map. Each has its own look, crowd and taste in music.
    /// </summary>
    public sealed class Venue
    {
        public string Name;
        public VenueTheme Theme;
        public int FansNeeded;
        public string Blurb;
        public Vector2 MapPosition;     // 0..1 across the town map, (0,0) top-left
        public float TipMultiplier = 1f;
        public int PermitPrice = 5;        // at the Town Hall
        public float SpawnMultiplier = 1f;  // how busy it is
        public float SpeedMultiplier = 1f;  // how fast people walk past
        public Genre[] FavouredGenres = new Genre[0]; // more of the crowd likes these

        /// <summary>Opening hours for Monday..Sunday as (open, close) hours; close 24 = midnight.
        /// A day with open == close is closed all day.</summary>
        public (int open, int close)[] Hours;

        public static readonly Venue[] All =
        {
            new Venue
            {
                Name = "Market Square", Theme = VenueTheme.MarketSquare, FansNeeded = 0,
                Blurb = "Shoppers of every taste. A good place to start.",
                MapPosition = new Vector2(0.42f, 0.42f),
                // Market days; short hours on Sunday.
                Hours = new[] { (8, 18), (8, 18), (8, 18), (8, 18), (8, 18), (8, 18), (10, 16) }
            },
            new Venue
            {
                Name = "Station Underpass", Theme = VenueTheme.StationUnderpass, FansNeeded = 5,
                Blurb = "Very busy, but commuters hurry. Likes Pop and Rock.",
                MapPosition = new Vector2(0.78f, 0.24f), PermitPrice = 8,
                // Open whenever the trains run; quieter at weekends.
                Hours = new[] { (6, 23), (6, 23), (6, 23), (6, 23), (6, 24), (8, 24), (8, 22) },
                SpawnMultiplier = 1.5f, SpeedMultiplier = 1.35f, TipMultiplier = 0.9f,
                FavouredGenres = new[] { Genre.Pop, Genre.Rock }
            },
            new Venue
            {
                Name = "Park Bandstand", Theme = VenueTheme.ParkBandstand, FansNeeded = 12,
                Blurb = "Relaxed strollers who take their time. Likes Folk and Blues.",
                MapPosition = new Vector2(0.18f, 0.7f), PermitPrice = 10,
                // Closed Mondays for upkeep; open until dusk.
                Hours = new[] { (0, 0), (10, 20), (10, 20), (10, 20), (10, 20), (9, 21), (9, 21) },
                SpawnMultiplier = 0.85f, SpeedMultiplier = 0.75f, TipMultiplier = 1.2f,
                FavouredGenres = new[] { Genre.Folk, Genre.Blues }
            },
            new Venue
            {
                Name = "Riverside", Theme = VenueTheme.Riverside, FansNeeded = 25,
                Blurb = "Pub-goers by the river with money to spend. Likes Blues and Rock.",
                MapPosition = new Vector2(0.7f, 0.82f), PermitPrice = 15,
                // Pub evenings, Wednesday to Sunday, from lunchtime at weekends.
                Hours = new[] { (0, 0), (0, 0), (16, 23), (16, 23), (16, 24), (12, 24), (12, 22) },
                SpawnMultiplier = 1.1f, SpeedMultiplier = 0.9f, TipMultiplier = 1.5f,
                FavouredGenres = new[] { Genre.Blues, Genre.Rock }
            },
        };

        public bool IsClosedAllDay(int weekday) => Hours[weekday].open == Hours[weekday].close;

        /// <summary>Can a set of the given length start at this weekday and minute of the day?</summary>
        public bool IsOpenFor(int weekday, int startMinuteOfDay, int lengthMinutes)
        {
            var (open, close) = Hours[weekday];
            if (open == close) return false;
            return startMinuteOfDay >= open * 60 && startMinuteOfDay + lengthMinutes <= close * 60;
        }

        public string HoursText(int weekday)
        {
            var (open, close) = Hours[weekday];
            return open == close ? "Closed" : $"{open:00}:00-{(close == 24 ? "00" : close.ToString("00"))}:00";
        }

        /// <summary>How busy it is at this hour compared to normal (rush hours, lunchtime, evenings).</summary>
        public float CrowdAt(int hour)
        {
            switch (Theme)
            {
                case VenueTheme.StationUnderpass:
                    return (hour >= 7 && hour < 10) || (hour >= 16 && hour < 19) ? 1.6f : 0.8f;
                case VenueTheme.MarketSquare:
                    return hour >= 11 && hour < 14 ? 1.3f : 1f;
                case VenueTheme.ParkBandstand:
                    return hour >= 12 && hour < 17 ? 1.2f : 0.9f;
                case VenueTheme.Riverside:
                    return hour >= 19 ? 1.3f : 1f;
                default:
                    return 1f;
            }
        }

        /// <summary>Opens every venue regardless of fans, for now while we try the game out.
        /// Set to false to bring the fan requirements back.</summary>
        public static bool UnlockAll = true;

        public bool IsOpen(int fans) => UnlockAll || fans >= FansNeeded;

        /// <summary>Pick a passer-by's hidden favourite: favoured styles are twice as likely.</summary>
        public Genre RollPreferredGenre()
        {
            int total = Genres.All.Length + FavouredGenres.Length;
            int roll = Random.Range(0, total);
            if (roll < Genres.All.Length) return Genres.All[roll];
            return FavouredGenres[roll - Genres.All.Length];
        }
    }
}
