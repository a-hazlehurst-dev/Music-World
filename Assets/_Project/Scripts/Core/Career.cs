using System.Collections.Generic;
using MusicWorld.Music;

namespace MusicWorld.Core
{
    /// <summary>
    /// Everything that carries over between sets: cash, fans and upgrades.
    /// Lives in memory only for the prototype (resets when Play mode stops).
    /// </summary>
    public static class Career
    {
        public static int Cash = StartingCash;
        public static int Fans;
        public static int SetsPlayed;

        static readonly Dictionary<UpgradeId, int> Levels = new Dictionary<UpgradeId, int>();

        /// <summary>
        /// The busker knows one style, picked by the player at the start; lessons teach the others.
        /// Folk is the fallback until a choice is made.
        /// </summary>
        static readonly HashSet<Genre> KnownGenres = new HashSet<Genre> { Genre.Folk };

        public static bool HasChosenStartingGenre { get; private set; }
        public static Genre StartingGenre { get; private set; } = Genre.Folk;

        public static bool Knows(Genre genre) => KnownGenres.Contains(genre);

        public static void ChooseStartingGenre(Genre genre)
        {
            StartingGenre = genre;
            HasChosenStartingGenre = true;
            KnownGenres.Clear();
            KnownGenres.Add(genre);
        }

        /// <summary>Cost and fans needed for the next style to learn (null once all are known).</summary>
        public static (int cost, int fans)? NextLessonPrice()
        {
            int tier = KnownGenres.Count - 1;
            if (tier < 0 || tier >= GenreLesson.Tiers.Length) return null;
            return GenreLesson.Tiers[tier];
        }

        public static bool TryLearn(GenreLesson lesson)
        {
            var price = NextLessonPrice();
            if (Knows(lesson.Genre) || price == null) return false;
            if (Cash < price.Value.cost || Fans < price.Value.fans) return false;
            Cash -= price.Value.cost;
            KnownGenres.Add(lesson.Genre);
            return true;
        }

        /// <summary>Index into Venue.All of where the next permit is for.</summary>
        public static int VenueIndex;

        /// <summary>Where the busker is: a venue index, or Home / AtTownHall.</summary>
        public const int Home = -2;
        public const int AtTownHall = -1;
        public static int Location = Home;

        /// <summary>Permits bought at the Town Hall and not used yet.</summary>
        public static readonly List<World.Permit> Permits = new List<World.Permit>();

        /// <summary>Enough to buy a first permit.</summary>
        public const int StartingCash = 20;

        // Fatigue: each gig tires the busker out; resting at home brings the energy back.
        public const float MaxEnergy = 100f;
        /// <summary>Energy a full set uses up. You need this much to start one.</summary>
        public const float GigEnergyCost = 35f;
        /// <summary>Energy back from an hour's rest at home. A night's sleep fills it up.</summary>
        public const float NapEnergy = 20f;
        /// <summary>Below this the busker is worn out and strums more slowly.</summary>
        public const float TiredThreshold = 40f;
        public static float Energy = MaxEnergy;
        public static bool CanGig => Energy >= GigEnergyCost;
        public static int EnergyShown => UnityEngine.Mathf.RoundToInt(Energy);
        /// <summary>1 when fresh; down to 0.7 when exhausted (attacks come more slowly).</summary>
        public static float TiredFactor => Energy >= TiredThreshold ? 1f : UnityEngine.Mathf.Lerp(0.7f, 1f, Energy / TiredThreshold);

        // The busker. Everyone starts out at 18.
        public const int BuskerAge = 18;
        public static string BuskerName = "Sam";
        public static World.Gender BuskerGender = World.Gender.Male;

        public static int Level(UpgradeId id)
        {
            return Levels.TryGetValue(id, out var level) ? level : 0;
        }

        public static bool TryBuy(UpgradeDef def)
        {
            int level = Level(def.Id);
            if (level >= def.MaxLevel) return false;
            int cost = def.CostForLevel(level);
            if (Cash < cost) return false;
            Cash -= cost;
            Levels[def.Id] = level + 1;
            return true;
        }

        public static void Reset()
        {
            Cash = StartingCash;
            Location = Home;
            Energy = MaxEnergy;
            Permits.Clear();
            Fans = 0;
            SetsPlayed = 0;
            VenueIndex = 0;
            GameClock.Reset();
            BuskerName = "Sam";
            BuskerGender = World.Gender.Male;
            Levels.Clear();
            KnownGenres.Clear();
            KnownGenres.Add(Genre.Folk);
            StartingGenre = Genre.Folk;
            HasChosenStartingGenre = false;
        }
    }
}
