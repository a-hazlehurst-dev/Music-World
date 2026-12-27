using System;
using System.Collections.Generic;
using MusicWorld.Music;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>What a song feels like. Each mood goes down best at one time of day.</summary>
    public enum SongMood
    {
        Cheerful,
        Rebellious,
        Romantic,
        Wistful
    }

    /// <summary>A song the busker wrote: how good it is, and how well known it has become.</summary>
    [Serializable]
    public sealed class Song
    {
        public string Name;
        public int Genre, Mood;
        /// <summary>How well written it is, 1..100. Shown to the player; polishing raises it.</summary>
        public int Quality;
        /// <summary>How big a hit it could ever be, 5..100. Never shown: playing it is how you find out.</summary>
        public int Potential;
        /// <summary>How well known it is, 0..100: grows as people are won over while it's playing.</summary>
        public float Popularity;
        /// <summary>How well the busker knows it, 0..100: rises by rehearsing it at home and by playing it in sets. It never fades.</summary>
        public float Rehearsed;
        public int Polishes;
        public bool InSet;

        public Genre Style => (Genre)Genre;
        public SongMood Feel => (SongMood)Mood;
        public int PopularityShown => Mathf.RoundToInt(Popularity);
        public int RehearsedShown => Mathf.FloorToInt(Rehearsed + 0.01f);

        /// <summary>The lowest popularity for each step up in fame, and its name.</summary>
        static readonly (float from, string name)[] Fame =
        {
            (0f, "Unknown"), (10f, "Getting noticed"), (30f, "Local favourite"), (55f, "Hit"), (80f, "Classic")
        };

        public int FameLevel
        {
            get
            {
                int level = 0;
                for (int i = 1; i < Fame.Length; i++) if (Popularity >= Fame[i].from) level = i;
                return level;
            }
        }
        public string FameName => Fame[FameLevel].name;

        /// <summary>
        /// The small lift the busker's hits get while this song plays: up to +5% each for quality, popularity
        /// and being well rehearsed.
        /// It's the same for every instrument, so it doesn't change the balance between them.
        /// </summary>
        public float PowerFactor => 1f + 0.05f * Quality / 100f + 0.05f * Popularity / 100f + RehearsedBonus;
        /// <summary>The part of that lift that comes from rehearsing.</summary>
        public float RehearsedBonus => 0.05f * Rehearsed / 100f;
    }

    /// <summary>Writing songs at home, polishing them, and which ones are in the set.</summary>
    public static partial class Career
    {
        public static readonly List<Song> Songs = new List<Song>();

        /// <summary>The most songs that can be in the set at once, over all styles.</summary>
        public const int MaxSongsInSet = 6;
        public const int MaxSongNameLength = 24;
        public const int WriteSongMinutes = 180, PolishSongMinutes = 120;
        public static float WriteSongEnergy => 15f * SleepyDrain;
        public static float PolishSongEnergy => 10f * SleepyDrain;
        /// <summary>How many times one song can be polished; each time helps less than the last.</summary>
        public const int MaxPolishes = 3;
        /// <summary>Luck when writing: quality lands this far either side of what the style level gives.</summary>
        public const int SongLuck = 12;
        /// <summary>A song can turn out this much more or less catchy than it is well written.</summary>
        const int CatchinessLuck = 25;
        /// <summary>A catchy song could be this much bigger a hit than it would have been.</summary>
        const int CatchyLeast = 20, CatchyMost = 40;

        public static readonly SongMood[] SongMoods = { SongMood.Cheerful, SongMood.Rebellious, SongMood.Romantic, SongMood.Wistful };

        /// <summary>The hours a mood goes down best (the end can run past midnight).</summary>
        public static (int from, int to) MoodHours(SongMood mood) =>
            mood == SongMood.Cheerful ? (6, 12)
            : mood == SongMood.Rebellious ? (12, 17)
            : mood == SongMood.Romantic ? (17, 21)
            : (21, 30);

        public static bool MoodSuits(SongMood mood, int hour)
        {
            var (from, to) = MoodHours(mood);
            return (hour >= from && hour < to) || hour + 24 < to;
        }

        /// <summary>What a style's level adds to a new song's quality: 1.5 a level, up to 30.</summary>
        public static float StyleSongQuality(Genre genre) => 1.5f * GenreLevel(genre);

        /// <summary>Each thing wrong with the hero makes a new song this much worse: the first as soon as it's past the mark on its meter, up to the second at the very end.</summary>
        const float SongConditionLeast = 0.05f, SongConditionMost = 0.15f;
        /// <summary>However bad things are, a song is never made worse than this by them.</summary>
        public const float SongConditionLimit = 0.4f;

        /// <summary>What's wrong with the hero that would make a song worse if it was written now, and by how much (0.1 is 10%). Happiness doesn't count.</summary>
        public static List<(string name, float worse)> SongConditions()
        {
            var list = new List<(string, float)>();
            void Add(bool wrong, string name, float howBad01)
            {
                if (wrong) list.Add((name, Mathf.Lerp(SongConditionLeast, SongConditionMost, howBad01)));
            }
            Add(LowEnergy, "low energy", 1f - Energy / TiredThreshold);
            Add(Hungry, "hungry", 1f - Fullness / HungryThreshold);
            Add(Sleepy, "very sleepy", (Sleepiness - GrumpyFrom) / (100f - GrumpyFrom));
            Add(Unwell, "unwell", 1f - Health / UnwellHealth);
            return list;
        }

        /// <summary>The share of its quality a song written now would lose to the hero's condition, 0 to SongConditionLimit.</summary>
        public static float SongConditionPenalty
        {
            get
            {
                float sum = 0f;
                foreach (var c in SongConditions()) sum += c.worse;
                return Mathf.Min(SongConditionLimit, sum);
            }
        }

        /// <summary>
        /// The middle of the range a new song's quality falls in: 20, plus up to 30 from the style's level and up to
        /// 30 from the hero's songwriting, a few more for creativity, and a few more or less for how inspired they are. 23 for a new
        /// hero, 88 with everything at the top. Writing in poor condition takes a share off all of it.
        /// </summary>
        static int SongQualityMiddle(Genre genre) =>
            Mathf.RoundToInt((1f - SongConditionPenalty) * (20f + StyleSongQuality(genre) + SongwritingQualityAt(Attribute(HeroAttribute.Songwriting)) +
                CreativityQualityAt(Attribute(HeroAttribute.Creativity)) + InspirationQuality + BandSongQuality));

        /// <summary>The range a new song in this style would fall in.</summary>
        public static (int low, int high) SongQualityRange(Genre genre)
        {
            int middle = SongQualityMiddle(genre);
            return (Mathf.Max(1, middle - SongLuck), Mathf.Min(100, middle + SongLuck));
        }

        public static bool SongNameTaken(string name)
        {
            string wanted = (name ?? "").Trim();
            return Songs.Exists(s => string.Equals(s.Name, wanted, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Why a song can't be written now, or null if it can.</summary>
        public static string WhyCantWriteSong(string name, Genre genre)
        {
            if (!Knows(genre)) return "Pick a style";
            if (string.IsNullOrWhiteSpace(name)) return "Give it a name";
            if (SongNameTaken(name)) return "Name already used";
            if (Energy < WriteSongEnergy) return "Too tired to write";
            return null;
        }

        /// <summary>
        /// Writes a song: quality comes from the style's level, the hero's songwriting, creativity and inspiration, the condition they're in, and luck. It goes straight into the set if there's
        /// room. A catchy one (creativity makes it likelier) could be a much bigger hit, but the player isn't told:
        /// playing it is how they find out. (The hours are spent by the caller.) Returns null if it couldn't be written.
        /// </summary>
        public static Song TryWriteSong(string name, Genre genre, SongMood mood)
        {
            if (WhyCantWriteSong(name, genre) != null) return null;
            Energy -= WriteSongEnergy;
            var (low, high) = SongQualityRange(genre);
            int quality = UnityEngine.Random.Range(low, high + 1);
            int catchiness = UnityEngine.Random.Range(-CatchinessLuck, CatchinessLuck + 1);
            if (UnityEngine.Random.value < CatchyChanceAt(Attribute(HeroAttribute.Creativity)))
                catchiness += UnityEngine.Random.Range(CatchyLeast, CatchyMost + 1);
            var song = new Song
            {
                Name = name.Trim(), Genre = (int)genre, Mood = (int)mood, Quality = quality,
                Potential = Mathf.Clamp(quality + catchiness, 5, 100),
                InSet = SongsInSet < MaxSongsInSet,
            };
            Songs.Add(song);
            ChangeInspiration(-WriteSongInspiration); // (after the quality's been worked out with it)
            BandHelpedWithSong();
            AddHeroXp(HeroWriteSongXp);
            return song;
        }

        /// <summary>Why a song can't be polished now, or null if it can.</summary>
        public static string WhyCantPolish(Song song) =>
            song.Polishes >= MaxPolishes || song.Quality >= 100 ? "Finished"
            : Energy < PolishSongEnergy ? "Too tired"
            : null;

        /// <summary>Works on a song some more: 5-9 better the first time, 2 less each time after, and up to 4 more
        /// from songwriting. Returns the gain.</summary>
        public static int TryPolishSong(Song song)
        {
            if (WhyCantPolish(song) != null) return 0;
            Energy -= PolishSongEnergy;
            int gain = Mathf.Min(100 - song.Quality, UnityEngine.Random.Range(5, 10) - 2 * song.Polishes
                + SongwritingPolishAt(Attribute(HeroAttribute.Songwriting)));
            song.Quality += gain;
            song.Potential = Mathf.Min(100, song.Potential + gain);
            song.Polishes++;
            AddHeroXp(HeroPolishSongXp);
            return gain;
        }

        public const int RehearseMinutes = 60;
        public static float RehearseEnergy => 5f * SleepyDrain;
        /// <summary>How much an hour's rehearsal at home adds, and how much a song gains for each second it's played in a set (3 for a full turn).</summary>
        public const float RehearseGain = 20f, RehearsePerSetSecond = 0.25f;

        /// <summary>Why a song can't be rehearsed now, or null if it can.</summary>
        public static string WhyCantRehearse(Song song) =>
            song.Rehearsed >= 100f ? "Rehearsed"
            : TooTiredToPractise ? "Too tired\n<size=15>rest first</size>"
            : null;

        /// <summary>Runs through a song at home for an hour (the time is spent by the caller). Returns the gain.</summary>
        public static float TryRehearseSong(Song song)
        {
            if (WhyCantRehearse(song) != null) return 0f;
            Energy -= RehearseEnergy;
            return AddRehearsal(song, RehearseGain);
        }

        public static float AddRehearsal(Song song, float amount)
        {
            float before = song.Rehearsed;
            song.Rehearsed = Mathf.Min(100f, before + amount);
            return song.Rehearsed - before;
        }

        public static int SongsInSet
        {
            get
            {
                int n = 0;
                foreach (var s in Songs) if (s.InSet) n++;
                return n;
            }
        }

        /// <summary>The songs in the set for one style, in the order they were written.</summary>
        public static List<Song> SetSongsFor(Genre genre) => Songs.FindAll(s => s.InSet && s.Style == genre);

        /// <summary>Puts a song in the set (if there's room) or takes it out.</summary>
        public static void ToggleInSet(Song song)
        {
            if (song.InSet) song.InSet = false;
            else if (SongsInSet < MaxSongsInSet) song.InSet = true;
        }

        /// <summary>
        /// Someone was won over while this song was playing: it gets better known. Good songs spread faster, and so do
        /// songs heard at their mood's time of day, by people who love the style and by new fans. It slows down as the
        /// song nears its potential. Returns how much it gained.
        /// </summary>
        public static float SpreadSong(Song song, bool lovedStyle, bool newFan, int hour)
        {
            float room = 1f - song.Popularity / song.Potential;
            if (room <= 0f) return 0f;
            float gain = (0.4f + song.Quality / 100f)
                * (lovedStyle ? 1.5f : 1f) * (newFan ? 2f : 1f) * (MoodSuits(song.Feel, hour) ? 1.5f : 1f) * room;
            float before = song.Popularity;
            song.Popularity = Mathf.Min(song.Potential, before + gain);
            return song.Popularity - before;
        }

        // ---- Name ideas ----

        static readonly string[][] NameStarts =
        {
            new[] { "Sunny", "Golden", "Dancing", "Happy", "Bright", "Whistling" },     // Cheerful
            new[] { "Broken", "Wild", "Burning", "Reckless", "Loud", "Runaway" },       // Rebellious
            new[] { "Sweet", "Midnight", "Tender", "Secret", "Velvet", "Moonlit" },     // Romantic
            new[] { "Lonely", "Faded", "Rainy", "Quiet", "Distant", "Empty" },          // Wistful
        };
        static readonly string[][] NameEnds =
        {
            new[] { "River", "Lane", "Harvest", "Meadow", "Footbridge", "Morning" },    // Folk
            new[] { "Hearts", "Weekend", "Summer", "Daydream", "Lights", "Radio" },     // Pop
            new[] { "Streets", "Engine", "Thunder", "Nights", "City", "Highway" },      // Rock
            new[] { "Train", "Shoes", "Whiskey", "Station", "Avenue", "Monday" },       // Blues
        };

        /// <summary>A name idea that fits the mood and style, and isn't used already.</summary>
        public static string SuggestSongName(Genre genre, SongMood mood)
        {
            var starts = NameStarts[(int)mood];
            var ends = NameEnds[(int)genre];
            int first = UnityEngine.Random.Range(0, starts.Length * ends.Length);
            string Idea(int i) => $"{starts[i / ends.Length]} {ends[i % ends.Length]}";
            for (int k = 0; k < starts.Length * ends.Length; k++)
            {
                string idea = Idea((first + k) % (starts.Length * ends.Length));
                if (!SongNameTaken(idea)) return idea;
            }
            // Every idea is used: number them ("Sunny River 2").
            for (int n = 2; ; n++)
                if (!SongNameTaken($"{Idea(first)} {n}")) return $"{Idea(first)} {n}";
        }
    }
}
