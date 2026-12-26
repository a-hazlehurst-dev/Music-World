using System;
using System.Collections.Generic;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>Somewhere with a notice board for musicians. (Saved by number.)</summary>
    public enum AdPlace { Market, MusicStore, StudentUnion }

    /// <summary>A musician who has answered an ad, or joined the band.</summary>
    [Serializable]
    public sealed class BandMember
    {
        public string Name;
        public int Gender, Age, Seed;
        public Instrument Instrument;
        /// <summary>How good they are at it, 0..100, like the hero's attributes.</summary>
        public int Skill;
        /// <summary>When they answer the ad (absolute game minutes).</summary>
        public int AnswersAt;
        /// <summary>The player has seen their answer.</summary>
        public bool Seen;

        public string FirstName => Name.Split(' ')[0];
        /// <summary>How hard they hit, against a new hero's 1.</summary>
        public float Power => Career.BandPowerAt(Skill);
    }

    /// <summary>A "musician wanted" ad on a notice board. Who will answer it, and when, is settled as it goes up.</summary>
    [Serializable]
    public sealed class BandAd
    {
        public AdPlace Place;
        public Instrument Instrument;
        public int PostedAt;
        public List<BandMember> Replies = new List<BandMember>();

        public int EndsAt => PostedAt + Career.AdDays * GameClock.MinutesPerDay;
        /// <summary>The ones who have answered so far.</summary>
        public List<BandMember> Answers => Replies.FindAll(r => r.AnswersAt <= GameClock.Minutes);
    }

    /// <summary>
    /// The hero's band. An ad at the market, the music store or the student union asks for a player; musicians answer over
    /// the next few days, and the hero picks who joins. They play beside the hero in every set, for a cut of the tips.
    /// </summary>
    public static partial class Career
    {
        /// <summary>Each band member's share of a set's tips.</summary>
        public const decimal BandCut = 0.15m;
        /// <summary>Most people in the band besides the hero (one for each instrument).</summary>
        public const int MaxBandMembers = 3;
        /// <summary>How long an ad stays up.</summary>
        public const int AdDays = 7;
        /// <summary>The first answer comes within a day, and the last of them within this many.</summary>
        const int AnswerDays = 4;

        public static readonly List<BandMember> Band = new List<BandMember>();
        static readonly List<BandAd> PostedAds = new List<BandAd>();

        /// <summary>The ads that are up now (old ones come down by themselves).</summary>
        public static List<BandAd> Ads
        {
            get
            {
                PostedAds.RemoveAll(a => GameClock.Minutes >= a.EndsAt);
                return PostedAds;
            }
        }

        public static BandAd AdAt(AdPlace place) => Ads.Find(a => a.Place == place);
        public static bool BandFull => Band.Count >= MaxBandMembers;
        public static bool BandHas(Instrument instrument) => Band.Exists(m => m.Instrument == instrument);

        /// <summary>A member's hits, against a new hero's 1: 0.3 at skill 5 and 1.25 at 100. (Hits add up fast: people are won over before they walk off.)</summary>
        public static float BandPowerAt(float skill) => 0.25f + 0.01f * skill;

        /// <summary>What each board is good for: how many answer, how much better or worse they are, and their ages.</summary>
        public static (string name, string blurb, int answers, float skill, int youngest, int oldest) AdPlaceInfo(AdPlace place)
        {
            switch (place)
            {
                case AdPlace.MusicStore: return (MusicStore.Name, "Fewer answers, but better players", 2, 1.4f, 18, 60);
                case AdPlace.StudentUnion: return ("Student Union", "Lots of answers, mostly beginners", 4, 0.8f, 18, 25);
                default: return ("Market Square", "All sorts of players", 3, 1f, 18, 65);
            }
        }

        /// <summary>The notice board at a place on the map, if it has one.</summary>
        public static AdPlace? AdPlaceAt(int location)
        {
            if (location == AtMusicStore) return AdPlace.MusicStore;
            if (location < 0 || location >= Venue.All.Length) return null;
            var theme = Venue.All[location].Theme;
            return theme == VenueTheme.MarketSquare ? AdPlace.Market : theme == VenueTheme.StudentUnion ? AdPlace.StudentUnion : (AdPlace?)null;
        }

        /// <summary>Puts an ad up on a board that has none of the hero's yet, for an instrument the band is without.</summary>
        public static bool PostAd(AdPlace place, Instrument instrument)
        {
            if (BandFull || BandHas(instrument) || AdAt(place) != null) return false;
            var ad = new BandAd { Place = place, Instrument = instrument, PostedAt = GameClock.Minutes };
            var info = AdPlaceInfo(place);
            for (int i = 0; i < info.answers; i++)
            {
                // Spread out: one in each stretch of the days it takes.
                float day = (i + UnityEngine.Random.Range(0.25f, 1f)) * AnswerDays / info.answers;
                if (i == 0) day = Mathf.Min(day, 1f);
                ad.Replies.Add(NewMusician(instrument, info.skill, info.youngest, info.oldest, TestMode ? 0 : Mathf.RoundToInt(day * GameClock.MinutesPerDay)));
            }
            PostedAds.Add(ad);
            return true;
        }

        /// <summary>A player about as good as the hero's level attracts: better known heroes hear from better players.</summary>
        static BandMember NewMusician(Instrument instrument, float better, int youngest, int oldest, int minutesFromNow)
        {
            var who = PersonProfile.Random();
            float skill = (8f + 1.3f * (HeroLevel - 1)) * better * UnityEngine.Random.Range(0.65f, 1.35f);
            return new BandMember
            {
                Name = who.Name, Gender = (int)who.Gender, Age = UnityEngine.Random.Range(youngest, oldest + 1), Seed = UnityEngine.Random.Range(0, 1000000),
                Instrument = instrument, Skill = Mathf.Clamp(Mathf.RoundToInt(skill), StartingAttribute, MaxAttribute),
                AnswersAt = GameClock.Minutes + minutesFromNow,
            };
        }

        public static void TakeDownAd(BandAd ad) => PostedAds.Remove(ad);
        public static void TurnDown(BandAd ad, BandMember who) => ad.Replies.Remove(who);

        /// <summary>They're in: ads for the same instrument come down, and all of them once the band is full.</summary>
        public static bool JoinBand(BandAd ad, BandMember who)
        {
            if (BandFull || BandHas(who.Instrument) || !ad.Answers.Contains(who)) return false;
            Band.Add(who);
            PostedAds.RemoveAll(a => BandFull || a.Instrument == who.Instrument);
            return true;
        }

        public static void LeaveBand(BandMember who) => Band.Remove(who);

        /// <summary>Answers the player hasn't looked at yet.</summary>
        public static int NewAnswers
        {
            get
            {
                int n = 0;
                foreach (var ad in Ads)
                    foreach (var r in ad.Replies)
                        if (!r.Seen && r.AnswersAt <= GameClock.Minutes) n++;
                return n;
            }
        }

        /// <summary>What each member gets from a set's tips, to the penny.</summary>
        public static decimal BandCutOf(decimal tips) => Math.Round(tips * BandCut, 2, MidpointRounding.AwayFromZero);

        static void ResetBand()
        {
            Band.Clear();
            PostedAds.Clear();
        }

        static void SaveBand(SaveData d)
        {
            d.Band.AddRange(Band);
            d.Ads.AddRange(Ads);
        }

        static void LoadBand(SaveData d)
        {
            ResetBand();
            if (d.Band != null) Band.AddRange(d.Band); // (none in a save from before bands)
            if (d.Ads != null) PostedAds.AddRange(d.Ads);
        }
    }
}
