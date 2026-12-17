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
        public float SpawnMultiplier = 1f;  // how busy it is
        public float SpeedMultiplier = 1f;  // how fast people walk past
        public Genre[] FavouredGenres = new Genre[0]; // more of the crowd likes these

        public static readonly Venue[] All =
        {
            new Venue
            {
                Name = "Market Square", Theme = VenueTheme.MarketSquare, FansNeeded = 0,
                Blurb = "Shoppers of every taste. A good place to start.",
                MapPosition = new Vector2(0.42f, 0.42f)
            },
            new Venue
            {
                Name = "Station Underpass", Theme = VenueTheme.StationUnderpass, FansNeeded = 5,
                Blurb = "Very busy, but commuters hurry. Likes Pop and Rock.",
                MapPosition = new Vector2(0.78f, 0.24f),
                SpawnMultiplier = 1.5f, SpeedMultiplier = 1.35f, TipMultiplier = 0.9f,
                FavouredGenres = new[] { Genre.Pop, Genre.Rock }
            },
            new Venue
            {
                Name = "Park Bandstand", Theme = VenueTheme.ParkBandstand, FansNeeded = 12,
                Blurb = "Relaxed strollers who take their time. Likes Folk and Blues.",
                MapPosition = new Vector2(0.18f, 0.7f),
                SpawnMultiplier = 0.85f, SpeedMultiplier = 0.75f, TipMultiplier = 1.2f,
                FavouredGenres = new[] { Genre.Folk, Genre.Blues }
            },
            new Venue
            {
                Name = "Riverside", Theme = VenueTheme.Riverside, FansNeeded = 25,
                Blurb = "Pub-goers by the river with money to spend. Likes Blues and Rock.",
                MapPosition = new Vector2(0.7f, 0.8f),
                SpawnMultiplier = 1.1f, SpeedMultiplier = 0.9f, TipMultiplier = 1.5f,
                FavouredGenres = new[] { Genre.Blues, Genre.Rock }
            },
        };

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
