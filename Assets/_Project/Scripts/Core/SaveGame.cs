using System;
using System.Collections.Generic;
using System.IO;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>Everything about a game in progress, in a form JsonUtility can write to disk.</summary>
    [Serializable]
    public sealed class SaveData
    {
        [Serializable] public struct Power { public int Genre, Id, Level; }
        [Serializable] public struct StyleXp { public int Genre; public float Xp; public int PointsSpent; }
        [Serializable] public struct Shift { public int Job, Day; }
        [Serializable] public struct FineData { public int Base, Day; public string Venue; }
        [Serializable] public struct PermitData { public int VenueIndex, Day, StartHour, Hours; public bool AllDay; }
        [Serializable] public struct Article { public int Day, Genre; public string Headline, Standfirst, Body, Caption, Byline, VenueName; }

        public int Version = 1;
        public string SavedAt;      // real-world time, for the load button
        public string Summary;      // e.g. "Sam · Tuesday, day 3 · £42.50 · 5 fans"

        public int Minutes;
        public int Pence; // of the cash, on top of the whole pounds in Cash (0 in saves from before pence)
        public int Cash, Fans, SetsPlayed, VenueIndex, Location, ReporterWonDay;
        public float Energy, Fullness, SleepPressure;
        public float Happiness = -1f; // -1: a save from before happiness
        public float Health = -1f;    // -1: a save from before health
        public float Inspiration = -1f; // -1: a save from before inspiration
        public int InspirationDay;
        public List<VenueDay> RecentSets = new List<VenueDay>();
        public int SetsInARow;
        public bool Grumpy, TestMode, HasChosenStartingGenre;
        public int StartingGenre, CurrentGenre, Instrument, Gender;
        public string Name;
        public List<int> KnownGenres = new List<int>();
        public List<Power> Powers = new List<Power>();
        public List<StyleXp> Styles = new List<StyleXp>();
        public List<int> Jobs = new List<int>();
        public List<Shift> Shifts = new List<Shift>();
        public List<FineData> Fines = new List<FineData>();
        public List<string> Inventory = new List<string>();
        public List<VenueSpot> Spots = new List<VenueSpot>(); // empty in a save from before the prep stage
        public List<PermitData> Permits = new List<PermitData>();
        public bool HasPendingArticle;
        public Article PendingArticle;
        public List<Article> Clippings = new List<Article>();
        public List<FanRecord> FanBook = new List<FanRecord>();
        public List<int> FansByLevel = new List<int>(); // by level; empty in a save from before fans' levels
        public List<Song> Songs = new List<Song>();
        public List<float> Attributes = new List<float>(); // by HeroAttribute number; empty in a save from before attributes
        public int HeroLevel, AttributePoints; // level 0: a save from before hero levels
        public float HeroXp;
        public List<float> Skills = new List<float>(); // by HeroSkill number; empty in a save from before skills
        public List<int> SkillsTold = new List<int>();
        public List<BandMember> Band = new List<BandMember>(); // empty in a save from before bands
        public Walk HeroWalk; // on the way somewhere, with the band's orders on
        public List<BandAd> Ads = new List<BandAd>();
        public string BandName;
        public int BandPence, BandShare = Career.StartingBandShare; // (the share is this in a save from before the band had cash)
    }

    /// <summary>One save slot on disk: write the game from the options, load it from the start screen.</summary>
    public static partial class Career
    {
        static string SavePath => Path.Combine(Application.persistentDataPath, "musicworld-save.json");

        public static bool HasSave => File.Exists(SavePath);

        /// <summary>The saved game's one-line summary and when it was saved, or null if there's none.</summary>
        public static string SaveSummary()
        {
            var data = ReadSave();
            return data == null ? null : $"{data.Summary}   ·   saved {data.SavedAt}";
        }

        static SaveData ReadSave()
        {
            try { return HasSave ? JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath)) : null; }
            catch (Exception e) { Debug.LogWarning($"Couldn't read the saved game: {e.Message}"); return null; }
        }

        static SaveData.Article ToData(NewspaperArticle a) => new SaveData.Article
        {
            Day = a.Day, Genre = (int)a.Genre, Headline = a.Headline, Standfirst = a.Standfirst, Body = a.Body,
            Caption = a.Caption, Byline = a.Byline, VenueName = a.VenueName
        };

        static NewspaperArticle FromData(SaveData.Article a) => new NewspaperArticle
        {
            Day = a.Day, Genre = (Genre)a.Genre, Headline = a.Headline, Standfirst = a.Standfirst, Body = a.Body,
            Caption = a.Caption, Byline = a.Byline, VenueName = a.VenueName
        };

        /// <summary>Writes the game to the save slot (replacing any earlier save). Returns false if it couldn't.</summary>
        public static bool Save(Genre currentGenre)
        {
            var d = new SaveData
            {
                SavedAt = DateTime.Now.ToString("ddd d MMM, HH:mm"),
                Summary = $"{BuskerName}   ·   {GameClock.DateText}, {GameClock.TimeText}   ·   {Money.Text(Cash)}   ·   {Fans} fan{(Fans == 1 ? "" : "s")}",
                Minutes = GameClock.Minutes,
                Cash = (int)Cash, Pence = (int)(Cash * 100m) % 100, Fans = Fans, SetsPlayed = SetsPlayed, VenueIndex = VenueIndex, Location = Location, ReporterWonDay = ReporterWonDay,
                Energy = Energy, Fullness = Fullness, SleepPressure = SleepPressure, Happiness = Happiness, Health = Health,
                Grumpy = Grumpy, TestMode = TestMode, HasChosenStartingGenre = HasChosenStartingGenre,
                StartingGenre = (int)StartingGenre, CurrentGenre = (int)currentGenre, Instrument = (int)Instrument,
                Gender = (int)BuskerGender, Name = BuskerName,
            };
            foreach (var g in KnownGenres) d.KnownGenres.Add((int)g);
            foreach (var kv in Levels) d.Powers.Add(new SaveData.Power { Genre = (int)kv.Key.Item1, Id = (int)kv.Key.Item2, Level = kv.Value });
            foreach (var g in Genres.All)
                d.Styles.Add(new SaveData.StyleXp { Genre = (int)g, Xp = Xp(g), PointsSpent = PointsSpent.TryGetValue(g, out var p) ? p : 0 });
            d.Jobs.AddRange(Jobs);
            foreach (var kv in ShiftWorkedDay) d.Shifts.Add(new SaveData.Shift { Job = kv.Key, Day = kv.Value });
            foreach (var f in Fines) d.Fines.Add(new SaveData.FineData { Base = f.Base, Day = f.Day, Venue = f.Venue });
            d.Inventory.AddRange(Inventory);
            d.Spots.AddRange(Spots);
            foreach (var p in Permits)
                d.Permits.Add(new SaveData.PermitData { VenueIndex = p.VenueIndex, Day = p.Day, StartHour = p.StartHour, Hours = p.Hours, AllDay = p.AllDay });
            d.FanBook.AddRange(FanBook);
            d.FansByLevel.AddRange(FansByLevel);
            d.Songs.AddRange(Songs);
            SaveHero(d);
            SaveSkills(d);
            SaveInspiration(d);
            SaveBand(d);
            d.HasPendingArticle = PendingArticle != null;
            if (PendingArticle != null) d.PendingArticle = ToData(PendingArticle);
            foreach (var a in Clippings) d.Clippings.Add(ToData(a));
            try
            {
                File.WriteAllText(SavePath, JsonUtility.ToJson(d, true));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Couldn't save the game: {e.Message}");
                return false;
            }
        }

        /// <summary>Replaces the game in memory with the saved one. Returns the style to play, or null if there's no save.</summary>
        public static Genre? Load()
        {
            var d = ReadSave();
            if (d == null) return null;
            Reset();
            GameClock.LoadMinutes(d.Minutes);
            Cash = d.Cash + d.Pence / 100m; Fans = d.Fans; SetsPlayed = d.SetsPlayed; VenueIndex = d.VenueIndex; Location = d.Location;
            ReporterWonDay = d.ReporterWonDay;
            Energy = d.Energy; Fullness = d.Fullness; SleepPressure = d.SleepPressure; Grumpy = d.Grumpy;
            Happiness = d.Happiness >= 0f ? d.Happiness : StartingHappiness;
            Health = d.Health >= 0f ? d.Health : MaxHealth;
            TestMode = d.TestMode;
            HasChosenStartingGenre = d.HasChosenStartingGenre;
            StartingGenre = (Genre)d.StartingGenre;
            Instrument = (Instrument)d.Instrument;
            BuskerGender = (Gender)d.Gender;
            BuskerName = string.IsNullOrWhiteSpace(d.Name) ? "Sam" : d.Name;
            KnownGenres.Clear();
            foreach (var g in d.KnownGenres) KnownGenres.Add((Genre)g);
            foreach (var p in d.Powers) Levels[((Genre)p.Genre, (UpgradeId)p.Id)] = p.Level;
            foreach (var s in d.Styles)
            {
                GenreXp[(Genre)s.Genre] = s.Xp;
                if (s.PointsSpent > 0) PointsSpent[(Genre)s.Genre] = s.PointsSpent;
            }
            Jobs.AddRange(d.Jobs);
            foreach (var s in d.Shifts) ShiftWorkedDay[s.Job] = s.Day;
            foreach (var f in d.Fines) Fines.Add(new Fine { Base = f.Base, Day = f.Day, Venue = f.Venue });
            Inventory.AddRange(d.Inventory);
            OwnInstrument();
            if (d.Spots != null) Spots.AddRange(d.Spots);
            foreach (var p in d.Permits)
                Permits.Add(new Permit { VenueIndex = p.VenueIndex, Day = p.Day, StartHour = p.StartHour, Hours = p.Hours, AllDay = p.AllDay });
            PendingArticle = d.HasPendingArticle ? FromData(d.PendingArticle) : null;
            foreach (var a in d.Clippings) Clippings.Add(FromData(a));
            if (d.FanBook != null) FanBook.AddRange(d.FanBook);
            if (d.FansByLevel != null)
                for (int i = 0; i < Math.Min(d.FansByLevel.Count, FansByLevel.Length); i++) FansByLevel[i] = d.FansByLevel[i];
            if (d.Songs != null) Songs.AddRange(d.Songs); // (none in a save from before songwriting)
            LoadHero(d);
            LoadSkills(d);
            LoadInspiration(d);
            LoadBand(d);
            return (Genre)d.CurrentGenre;
        }
    }
}
