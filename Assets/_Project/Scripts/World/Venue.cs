using MusicWorld.Music;
using UnityEngine;

namespace MusicWorld.World
{
    public enum VenueTheme
    {
        MarketSquare,
        StationUnderpass,
        ParkBandstand,
        Riverside,
        NightStrip,
        Pub,
        StudentUnion,
        Docks,
        Footbridge,
        SkyTower
    }

    /// <summary>
    /// A place to busk, shown as a pin on the town map. Each has its own look, crowd and taste in music.
    /// </summary>
    public sealed class Venue
    {
        public string Name;
        public VenueTheme Theme;
        public int FansNeeded;
        /// <summary>The toughest people here (their level, 1-20): the Market Square is the easy starting spot.</summary>
        public int MaxPersonLevel = 20;
        /// <summary>Stays locked until you have FansNeeded fans, even while UnlockAll is on (the pub).</summary>
        public bool AlwaysNeedsFans;
        /// <summary>Who comes here: everyone (0), or only people of these ages (the Student Union: 18-25).</summary>
        public int MinAge, MaxAge;
        public string Blurb;
        public Vector2 MapPosition;     // 0..1 across the town map, (0,0) top-left
        public float TipMultiplier = 1f;
        /// <summary>How hard the crowd is to win over (the pub regulars are a tough crowd).</summary>
        public float ResistanceMultiplier = 1f;
        public int PermitPrice = 5;        // at the Town Hall
        public float SpawnMultiplier = 1f;  // how busy it is
        public float SpeedMultiplier = 1f;  // how fast people walk past
        public Genre[] FavouredGenres = new Genre[0]; // more of the crowd likes these
        /// <summary>Indoors (the pub): no permit or police; you pay EntryFee at the bar to play instead.</summary>
        public bool Indoors;
        /// <summary>What it costs to play a set here (paid when you start). 0: busk with a permit as usual.</summary>
        public int EntryFee;
        /// <summary>Busking here needs a Town Hall permit (everywhere outdoors).</summary>
        public bool NeedsPermit => !Indoors;

        /// <summary>Outdoor and public places never close: you can play at any hour, but there are few people about off peak.</summary>
        public bool AlwaysOpen => !Indoors;

        /// <summary>Hours for Monday..Sunday as (open, close): the opening hours indoors, and the peak hours of places that never
        /// close. close 24 = midnight, and past 24 runs on into the small hours of the next day (25 = 1am). A day with
        /// open == close is closed (or off peak) all day.</summary>
        public (int open, int close)[] Hours;

        public static readonly Venue[] All =
        {
            new Venue
            {
                Name = "Market Square", Theme = VenueTheme.MarketSquare, FansNeeded = 0, MaxPersonLevel = 3,
                SpeedMultiplier = 0.65f, // shoppers browse the stalls: an easy, slow-moving crowd
                Blurb = "Shoppers of every taste. A good place to start.",
                MapPosition = new Vector2(0.2825f, 0.3f), // the middle of the market square in the town centre
                // Market days; short hours on Sunday.
                Hours = new[] { (8, 18), (8, 18), (8, 18), (8, 18), (8, 18), (8, 18), (10, 16) }
            },
            new Venue
            {
                Name = "Central Station Underpass", Theme = VenueTheme.StationUnderpass, FansNeeded = 5,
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
                Blurb = "Relaxed strollers who take their time: slow walkers, easy targets for a drummer's bombs. Likes Folk and Blues.",
                MapPosition = new Vector2(0.18f, 0.7f), PermitPrice = 10,
                // Closed Mondays for upkeep; open until dusk.
                Hours = new[] { (0, 0), (10, 20), (10, 20), (10, 20), (10, 20), (9, 21), (9, 21) },
                // The slowest walkers in town (was 0.75): a good spot for drums, as slow people are easier to hit.
                SpawnMultiplier = 0.85f, SpeedMultiplier = 0.5f, TipMultiplier = 1.2f,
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
            // More station underpasses around the town: same look, each with its own crowd.
            new Venue
            {
                Name = "Old Quarter Underpass", Theme = VenueTheme.StationUnderpass, FansNeeded = 3,
                Blurb = "A small local station. Steady, older commuters. Likes Folk and Blues.",
                MapPosition = new Vector2(-0.24f, 0.2f), PermitPrice = 6,
                Hours = new[] { (6, 22), (6, 22), (6, 22), (6, 22), (6, 22), (8, 20), (0, 0) },
                SpawnMultiplier = 1.15f, SpeedMultiplier = 1.15f, TipMultiplier = 1f,
                FavouredGenres = new[] { Genre.Folk, Genre.Blues }
            },
            new Venue
            {
                Name = "University Underpass", Theme = VenueTheme.StationUnderpass, FansNeeded = 8,
                Blurb = "Students between lectures: busy, skint, and they love Pop and Rock.",
                MapPosition = new Vector2(1.24f, 0.22f), PermitPrice = 6,
                Hours = new[] { (7, 23), (7, 23), (7, 23), (7, 23), (7, 24), (10, 24), (10, 22) },
                SpawnMultiplier = 1.4f, SpeedMultiplier = 1.25f, TipMultiplier = 0.75f,
                FavouredGenres = new[] { Genre.Pop, Genre.Rock }
            },
            new Venue
            {
                Name = "Southbank Underpass", Theme = VenueTheme.StationUnderpass, FansNeeded = 15,
                Blurb = "Under the river line, near the theatres. Late crowds. Likes Blues and Pop.",
                MapPosition = new Vector2(0.575f, 1.08f), PermitPrice = 9,
                Hours = new[] { (6, 24), (6, 24), (6, 24), (6, 24), (6, 24), (8, 24), (8, 23) },
                SpawnMultiplier = 1.25f, SpeedMultiplier = 1.2f, TipMultiplier = 1.05f,
                FavouredGenres = new[] { Genre.Blues, Genre.Pop }
            },
            // The night-time spot: bars and clubs, open every evening until 1am.
            new Venue
            {
                Name = "Neon Row", Theme = VenueTheme.NightStrip, FansNeeded = 20,
                Blurb = "An alley of bars and clubs, busy late. A rowdy crowd that tips well. Likes Rock and Pop.",
                MapPosition = new Vector2(-0.037f, 0.56f), PermitPrice = 12, // in the alley between the buildings beside the park
                Hours = new[] { (18, 25), (18, 25), (18, 25), (18, 25), (18, 25), (18, 25), (18, 25) },
                SpawnMultiplier = 1.2f, SpeedMultiplier = 0.95f, TipMultiplier = 1.4f,
                FavouredGenres = new[] { Genre.Rock, Genre.Pop }
            },
            // The local pub: indoors. Pay at the bar to play; no permit needed, and no police.
            new Venue
            {
                Name = "The Local", Theme = VenueTheme.Pub, FansNeeded = 25, AlwaysNeedsFans = true, Indoors = true, EntryFee = 10,
                Blurb = "Your local pub: open mic, 11am-11pm (till 1am on Saturdays, closed on Sundays), £10 to play. The regulars are already in, drinks in hand: the whole room hears you, but they are a tough crowd. Likes Folk and Rock.",
                MapPosition = new Vector2(0.22f, 1.065f), // like Home beside it: clear of the promenade behind, its door on the south ring
                // 11am-11pm, and till 1am on Saturday night. Closed means locked: you can't play.
                Hours = new[] { (11, 23), (11, 23), (11, 23), (11, 23), (11, 23), (11, 25), (0, 0) }, // closed on Sunday (Saturday night still runs till 1am)
                SpawnMultiplier = 0.9f, SpeedMultiplier = 0.8f, TipMultiplier = 1.4f,
                // The whole room hears you, so the regulars take more winning over.
                ResistanceMultiplier = 1.8f,
                FavouredGenres = new[] { Genre.Folk, Genre.Rock }
            },
            // The students' union bar on the university campus: indoors like The Local, £10 to play, a young crowd.
            new Venue
            {
                Name = "Student Union", Theme = VenueTheme.StudentUnion, FansNeeded = 15, Indoors = true, EntryFee = 10,
                MinAge = 18, MaxAge = 25,
                Blurb = "The students' union bar on campus: cheap beer, open mic (closed on Sundays), £10 to play. A young crowd (18-25), packed in the evenings, quiet in the day. Students are skint, so tips are smaller. Likes Pop and Rock.",
                MapPosition = new Vector2(1.08f, 0.26f),
                // Noon till midnight; till 2am on Friday and Saturday nights; closed on Sunday.
                Hours = new[] { (12, 24), (12, 24), (12, 24), (12, 24), (12, 26), (12, 26), (0, 0) }, // closed on Sunday (Saturday night still runs till 2am)
                SpawnMultiplier = 1.1f, SpeedMultiplier = 0.85f, TipMultiplier = 0.8f,
                // The whole room hears you, but they're a friendlier crowd than the pub's regulars.
                ResistanceMultiplier = 1.3f,
                FavouredGenres = new[] { Genre.Pop, Genre.Rock }
            },
            // On Southbank's quay, by the cranes: dock workers on their breaks and people watching the ships.
            new Venue
            {
                Name = "The Docks", Theme = VenueTheme.Docks, FansNeeded = 10,
                Blurb = "On the Southbank quay, among the cranes and containers. Dead quiet until a cargo ship ties up, then busy with dock workers and people watching it unload. Ships come in through the drawbridge at 9am and 3pm (only 9am on Sunday) and stay till the next opening. A tough crowd, but they tip well once you win them over. Likes Folk and Blues.",
                MapPosition = new Vector2(1.0f, 0.997f), PermitPrice = 8, // on the south bank's quay (it joins the promenade)
                // Early starts with the shifts; short hours on Sunday.
                Hours = new[] { (6, 20), (6, 20), (6, 20), (6, 20), (6, 20), (6, 20), (8, 16) },
                SpawnMultiplier = 0.9f, SpeedMultiplier = 0.9f, TipMultiplier = 1.3f, ResistanceMultiplier = 1.2f,
                FavouredGenres = new[] { Genre.Folk, Genre.Blues }
            },
            // The old wooden footbridge over the river.
            new Venue
            {
                Name = "The Footbridge", Theme = VenueTheme.Footbridge, FansNeeded = 6,
                Blurb = "The old wooden footbridge over the river: walkers, joggers and couples out for the view. Quieter than the streets, but people slow down to listen. Likes Folk and Pop.",
                MapPosition = new Vector2(-0.075f, 0.93f), PermitPrice = 7,
                Hours = new[] { (7, 22), (7, 22), (7, 22), (7, 22), (7, 22), (7, 22), (7, 22) },
                SpawnMultiplier = 0.9f, SpeedMultiplier = 0.8f, TipMultiplier = 1.1f,
                FavouredGenres = new[] { Genre.Folk, Genre.Pop }
            },
            // The rooftop bar on top of the town centre's glass office tower: the late-game goal.
            new Venue
            {
                Name = "The Sky Tower", Theme = VenueTheme.SkyTower, FansNeeded = 40, AlwaysNeedsFans = true, Indoors = true, EntryFee = 20,
                Blurb = "The rooftop bar at the top of the glass tower: a smart crowd with a view over the whole town. Evenings only, 5pm-midnight (till 1am on Fridays and Saturdays, closed on Sundays), £20 to play. Slow to win over, but they tip the best in town. Likes Blues and Pop.",
                MapPosition = new Vector2(0.62f, -0.06f), // its door clear of the Town Hall below
                Hours = new[] { (17, 24), (17, 24), (17, 24), (17, 24), (17, 25), (17, 25), (0, 0) }, // closed on Sunday (Saturday night till 1am)
                SpawnMultiplier = 1f, SpeedMultiplier = 0.8f, TipMultiplier = 2.2f,
                // Everyone on the terrace hears you, and they've heard it all before.
                ResistanceMultiplier = 1.6f,
                FavouredGenres = new[] { Genre.Blues, Genre.Pop }
            },
        };

        /// <summary>Is it open at this moment (absolute game minutes)?</summary>
        public bool IsOpenAt(int absoluteMinutes) => AlwaysOpen || IsPeakAt(absoluteMinutes);

        /// <summary>Is this moment in its Hours: open (indoors), or peak time (places that never close)?</summary>
        public bool IsPeakAt(int absoluteMinutes)
        {
            if (MusicWorld.Core.Career.TestMode) return true; // test mode: everywhere is open all the time
            int weekday = (absoluteMinutes / MusicWorld.Core.GameClock.MinutesPerDay) % 7;
            int minute = absoluteMinutes % MusicWorld.Core.GameClock.MinutesPerDay;
            var (open, close) = Hours[weekday];
            if (open != close && minute >= open * 60 && minute < close * 60) return true;
            // Still open from last night (hours past midnight)?
            var (_, lastClose) = Hours[(weekday + 6) % 7];
            return lastClose > 24 && minute < (lastClose - 24) * 60;
        }

        /// <summary>When it next closes (or its peak hours end), as an hour of the day (0-23), if it's in its Hours at this moment;
        /// -1 if not.</summary>
        public int ClosingHour(int absoluteMinutes)
        {
            if (!IsPeakAt(absoluteMinutes)) return -1;
            if (MusicWorld.Core.Career.TestMode) return 24;
            int weekday = (absoluteMinutes / MusicWorld.Core.GameClock.MinutesPerDay) % 7;
            int minute = absoluteMinutes % MusicWorld.Core.GameClock.MinutesPerDay;
            var (open, close) = Hours[weekday];
            if (open != close && minute >= open * 60 && minute < close * 60) return close % 24;
            return Hours[(weekday + 6) % 7].close - 24; // still open from last night
        }

        public bool IsClosedAllDay(int weekday) => !AlwaysOpen && NoHours(weekday);
        /// <summary>A place that never closes, on a day with no peak hours.</summary>
        public bool IsOffPeakAllDay(int weekday) => AlwaysOpen && NoHours(weekday);
        bool NoHours(int weekday) => !MusicWorld.Core.Career.TestMode && Hours[weekday].open == Hours[weekday].close;

        /// <summary>Can a set of the given length start at this weekday and minute of the day?</summary>
        public bool IsOpenFor(int weekday, int startMinuteOfDay, int lengthMinutes)
        {
            if (AlwaysOpen) return startMinuteOfDay < MusicWorld.Core.GameClock.MinutesPerDay; // (it can run on past midnight)
            var (open, close) = OpenHours(weekday);
            if (open == close) return false;
            return startMinuteOfDay >= open * 60 && startMinuteOfDay + lengthMinutes <= close * 60;
        }

        /// <summary>Opening (or peak) hours for a weekday: in test mode, round the clock.</summary>
        public (int open, int close) OpenHours(int weekday) => MusicWorld.Core.Career.TestMode ? (0, 24) : Hours[weekday];

        public string HoursText(int weekday)
        {
            if (MusicWorld.Core.Career.TestMode) return "Open 24h (test)";
            var (open, close) = Hours[weekday];
            return open == close ? AlwaysOpen ? "Off peak" : "Closed" : MusicWorld.Core.GameClock.FormatHours(open, close);
        }

        /// <summary>The same, saying what they are for a place that never closes: "Peak 8am-6pm" or "Off peak all day".</summary>
        public string HoursLabel(int weekday) =>
            !AlwaysOpen || MusicWorld.Core.Career.TestMode ? HoursText(weekday)
            : IsOffPeakAllDay(weekday) ? "Off peak all day" : $"Peak {HoursText(weekday)}";

        /// <summary>Off peak, a place that never closes has this much of its ordinary crowd; from midnight to 5am, far less.</summary>
        public const float OffPeakCrowd = 0.3f, OvernightCrowd = 0.12f;
        const float LeastCrowd = 0.1f; // always somebody
        const int OvernightEnds = 5;

        /// <summary>How busy it is at this hour compared to normal (rush hours, lunchtime, evenings, off peak).</summary>
        /// <param name="weekday">0 = Monday; -1 for today.</param>
        public float CrowdAt(int hour, int weekday = -1)
        {
            if (weekday < 0) weekday = MusicWorld.Core.GameClock.Weekday;
            float crowd = BusyTimes(hour, weekday);
            if (!AlwaysOpen || IsPeakAt((weekday * 24 + hour) * 60)) return crowd;
            // (No rush hour or evening crowd off peak: those count as an ordinary hour.)
            return Mathf.Max(LeastCrowd, Mathf.Min(1f, crowd) * (hour < OvernightEnds ? OvernightCrowd : OffPeakCrowd));
        }

        float BusyTimes(int hour, int weekday)
        {
            switch (Theme)
            {
                case VenueTheme.StationUnderpass:
                    // Commuters: rush hour 7-10am and 4-6pm, much busier than the rest of the day.
                    return (hour >= 7 && hour < 10) || (hour >= 16 && hour < 18) ? 2.2f : 0.7f;
                case VenueTheme.MarketSquare:
                    return hour >= 11 && hour < 15 ? 1.8f : 0.85f; // busy 11am-3pm (lunch and shopping)
                case VenueTheme.ParkBandstand:
                    return hour >= 12 && hour < 17 ? 1.2f : 0.9f;
                case VenueTheme.Riverside:
                    return hour >= 19 ? 1.3f : 1f;
                case VenueTheme.NightStrip:
                    return hour >= 21 || hour < 2 ? 1.5f : 0.8f; // dead early on, packed late
                case VenueTheme.Docks:
                {
                    // Busy only while a ship is in (see Harbour); this hour, to the minute, or else the half hour.
                    bool now = weekday == MusicWorld.Core.GameClock.Weekday && hour == MusicWorld.Core.GameClock.Hour;
                    int minute = now ? MusicWorld.Core.GameClock.MinuteOfDay : hour * 60 + 30;
                    return Harbour.ShipIn(weekday, minute) ? Harbour.ShipInCrowd : Harbour.NoShipCrowd;
                }
                case VenueTheme.Footbridge:
                {
                    // Evening strolls, and busier all day at the weekend.
                    float crowd = hour >= 17 && hour < 21 ? 1.4f : 0.9f;
                    return weekday >= 5 ? crowd * 1.25f : crowd;
                }
                case VenueTheme.StudentUnion:
                {
                    // Students: a lunchtime crowd, then packed from 7pm, busiest on Wednesday, Friday and Saturday nights.
                    float crowd = hour >= 19 || hour < 2 ? 2.2f : hour >= 12 && hour < 14 ? 1.3f : 0.6f;
                    return weekday == 2 || weekday == 4 || weekday == 5 ? crowd * 1.3f : crowd;
                }
                case VenueTheme.SkyTower:
                    // After-work drinks from 5pm, busiest from 9pm, and packed on Friday and Saturday nights.
                    return (hour >= 21 || hour < 2 ? 1.6f : 1f) * (weekday == 4 || weekday == 5 ? 1.3f : 1f);
                case VenueTheme.Pub:
                {
                    // Packed at lunch (12-2pm) and dinner (5-8pm), quiet the rest of the time; Saturdays busier still.
                    float crowd = hour >= 17 && hour < 20 ? 2.2f : hour >= 12 && hour < 14 ? 1.8f : 0.7f;
                    return weekday == 5 ? crowd * 1.4f : crowd;
                }
                default:
                    return 1f;
            }
        }

        /// <summary>Opens every venue regardless of fans, for now while we try the game out.
        /// Set to false to bring the fan requirements back.</summary>
        public static bool UnlockAll = true;

        public bool IsOpen(int fans) => (UnlockAll && !AlwaysNeedsFans) || fans >= FansNeeded;

        /// <summary>Pick the style a passer-by leans towards (see Taste.Roll): favoured styles are twice as likely.</summary>
        public Genre RollPreferredGenre()
        {
            int total = Genres.All.Length + FavouredGenres.Length;
            int roll = Random.Range(0, total);
            if (roll < Genres.All.Length) return Genres.All[roll];
            return FavouredGenres[roll - Genres.All.Length];
        }
    }
}
