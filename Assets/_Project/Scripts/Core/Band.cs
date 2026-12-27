using System;
using System.Collections.Generic;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>Somewhere with a notice board for musicians. (Saved by number.)</summary>
    public enum AdPlace { Market, MusicStore, StudentUnion }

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
        /// <summary>What someone joining expects of the tips, in percent. Less disappoints them after every set, and more pleases them.</summary>
        public const int FairCut = 15, LowestCut = 5, HighestCut = 30, CutStep = 5;
        /// <summary>Happiness after a set for each percent above or below that.</summary>
        const float HappinessPerCutPercent = 0.3f;
        /// <summary>What a member's happiness settles at with this cut (the hero's is 60): 25 at 5%, 60 at 15% and 75 at 30%.</summary>
        public static float SettledWithCut(int percent) => SettledHappiness + (percent - FairCut) * (percent < FairCut ? 3.5f : 1f);
        /// <summary>Told to sit a set out when they could have played.</summary>
        const float SatOutHappiness = -2f;
        /// <summary>Energy they get back in an hour awake with nothing to do, when the hero isn't resting.</summary>
        public const float SpareTimeEnergy = 8f;
        /// <summary>Someone who starts to feel low leaves after this many days, unless things get better.</summary>
        public const int DaysTillLeaving = 3;
        /// <summary>Happiness that changes their mind about it: a good meal alone isn't enough.</summary>
        public const float StaysAt = 40f;
        /// <summary>The inspiration a member puts into helping with a song.</summary>
        const float SongHelpInspiration = 10f;
        /// <summary>The level that has given enough points for everything a member can use.</summary>
        public static int MaxMemberLevel => 1 + (AttributeDef.General.Length + 1) * (MaxAttribute - StartingAttribute) / PointsPerLevel;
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

        /// <summary>A member plays by the hero's own sums, times this. (Hits add up fast: people are won over before they walk off.)</summary>
        public const float BandPlaying = 0.28f;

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
            var m = new BandMember
            {
                Name = who.Name, Gender = (int)who.Gender, Age = UnityEngine.Random.Range(youngest, oldest + 1), Seed = UnityEngine.Random.Range(0, 1000000),
                Instrument = instrument, AnswersAt = GameClock.Minutes + minutesFromNow,
            };
            m.StartFresh();
            m.Level = Mathf.Clamp(Mathf.RoundToInt((HeroLevel + 1) * better * UnityEngine.Random.Range(0.65f, 1.35f)), 1, MaxMemberLevel);
            // Their points so far: about half on their instrument, and the rest on whatever they like best.
            var weights = new float[AttributeDef.General.Length];
            float total = 0f;
            for (int i = 0; i < weights.Length; i++) total += weights[i] = UnityEngine.Random.Range(0.2f, 1f);
            int points = (m.Level - 1) * PointsPerLevel, own = (int)AttributeDef.For(instrument).Id;
            int onOwn = Mathf.Min(MaxAttribute - StartingAttribute, Mathf.RoundToInt(points * 0.45f));
            m.Attributes[own] += onOwn;
            for (int left = points - onOwn; left > 0;)
            {
                float pick = UnityEngine.Random.value * total;
                int i = 0;
                while (i < weights.Length - 1 && pick >= weights[i]) pick -= weights[i++];
                int id = (int)AttributeDef.General[i].Id;
                // (Full up: the next one with room.)
                for (int n = 0; n < weights.Length && m.Attributes[id] >= MaxAttribute; n++) id = (int)AttributeDef.General[(i + n) % weights.Length].Id;
                if (m.Attributes[id] >= MaxAttribute) { if (m.Attributes[own] < MaxAttribute) id = own; else break; }
                m.Attributes[id]++;
                left--;
            }
            return m;
        }

        public static void TakeDownAd(BandAd ad) => PostedAds.Remove(ad);
        public static void TurnDown(BandAd ad, BandMember who) => ad.Replies.Remove(who);

        /// <summary>They're in: ads for the same instrument come down, and all of them once the band is full.</summary>
        public static bool JoinBand(BandAd ad, BandMember who)
        {
            if (BandFull || BandHas(who.Instrument) || !ad.Answers.Contains(who)) return false;
            who.StartToday();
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

        /// <summary>What a member gets from a set's tips, to the penny.</summary>
        public static decimal BandCutOf(decimal tips, BandMember member) => Math.Round(tips * member.CutPercent / 100m, 2, MidpointRounding.AwayFromZero);

        public static void ChangeCut(BandMember member, int steps) =>
            member.CutPercent = Mathf.Clamp(member.CutPercent + steps * CutStep, LowestCut, HighestCut);

        /// <summary>What the player has called the band, or empty.</summary>
        public static string BandName = "";
        public const int MaxBandNameLength = 24;

        // ---- Money: everyone has their own, and there's the band's ----

        /// <summary>The band's shared cash: a share of every set's tips goes in, and it pays for the band's costs (permits, and
        /// playing indoors) before the hero's own does.</summary>
        public static decimal BandCash;
        /// <summary>What goes in from a set's tips, in percent (the player's choice).</summary>
        public static int BandShare = StartingBandShare;
        public const int StartingBandShare = 10, HighestBandShare = 50, BandShareStep = 5;
        /// <summary>How much the player puts in or takes out at a time.</summary>
        public const int BandCashStep = 5;

        /// <summary>The share for these players: never more than what's left after their cuts.</summary>
        public static int BandShareAfter(int cuts) => Mathf.Clamp(BandShare, 0, Mathf.Max(0, 100 - cuts));
        public static void ChangeBandShare(int steps) => BandShare = Mathf.Clamp(BandShare + steps * BandShareStep, 0, HighestBandShare);

        /// <summary>What there is to spend on the band's costs: the band's cash and the hero's.</summary>
        public static decimal CashForGigs => Cash + BandCash;
        /// <summary>Pays for one of the band's costs: from the band's cash as far as it goes, and the rest from the hero's.</summary>
        public static void PayForGig(int price)
        {
            decimal fromBand = Math.Min(BandCash, price);
            BandCash -= fromBand;
            Cash -= price - fromBand;
        }

        /// <summary>Moves money between the hero's cash and the band's: up to a step in (or out, if minus), or whatever there is.</summary>
        public static void MoveBandCash(int sign)
        {
            decimal amount = sign > 0 ? Math.Min(BandCashStep, Cash) : -Math.Min(BandCashStep, BandCash);
            Cash -= amount;
            BandCash += amount;
        }

        /// <summary>A member's own cost comes out of their own cash, and the hero helps out if they haven't enough.</summary>
        static void PayForMember(BandMember member, int price)
        {
            int own = Mathf.Min(member.Pence, price * 100);
            member.Pence -= own;
            Cash -= price - own / 100m;
        }
        public static bool CanPayForMember(BandMember member, int price) => Cash + member.Cash >= price;

        /// <summary>A train fare, for a member travelling by themself.</summary>
        public static bool PayFare(BandMember member, int fare)
        {
            if (!CanPayForMember(member, fare)) return false;
            PayForMember(member, fare);
            return true;
        }

        /// <summary>Lunch, for one of the band who's getting hungry.</summary>
        public static readonly Food BandLunch = new Food { Name = "Lunch", Price = 2, Fills = 25f, Minutes = 0 };
        public static bool CanBuyLunch(BandMember member) => CanPayForMember(member, BandLunch.Price) && member.Fullness < MaxFullness;
        public static bool BuyLunch(BandMember member)
        {
            if (!CanBuyLunch(member)) return false;
            PayForMember(member, BandLunch.Price);
            member.Eat(BandLunch);
            member.Enjoyed(BandLunch);
            return true;
        }

        // ---- The band as time passes (called along with the hero's own) ----

        /// <summary>Things to tell the player about the band, oldest first.</summary>
        public static readonly List<string> BandNews = new List<string>();

        public static void BandAwake(int from, int to, bool resting)
        {
            if (BandOrders) BandActs(from, to, resting);
            else foreach (var m in Band) m.Awake(from, to, (m.Away ? m.AwayAt == Home : resting) || (!m.OnStage && Band.Exists(b => b.OnStage)));
            BandMoods();
        }

        public static void BandSleeps(int minutes)
        {
            foreach (var m in Band)
            {
                m.Sleep(minutes);
                m.BackWithHero(); // nobody's left out overnight: they're back with the hero by the morning
            }
            BandMoods();
        }

        /// <summary>Someone who starts to feel low says so. If nothing's better after a few days they leave, and so does someone whose health gives out.</summary>
        static void BandMoods()
        {
            for (int i = Band.Count - 1; i >= 0; i--)
            {
                var m = Band[i];
                m.SettleInspiration();
                if (m.OnStage) continue;
                if (m.Health < RetireBelow)
                {
                    BandNews.Add($"<b>{m.FirstName} has left the band.</b>  They were too ill to go on.");
                    Band.RemoveAt(i);
                }
                else if (m.Happiness >= StaysAt) m.LowSince = -1;
                else if (m.LowSince < 0)
                {
                    if (!m.FeelingLow) continue;
                    m.LowSince = GameClock.Minutes;
                    BandNews.Add($"<b>{m.FirstName} is unhappy</b> and is thinking of leaving the band.");
                }
                else if (GameClock.Minutes - m.LowSince >= DaysTillLeaving * GameClock.MinutesPerDay)
                {
                    BandNews.Add($"<b>{m.FirstName} has left the band.</b>  They'd been unhappy for days.");
                    Band.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// A set's over. The ones who played feel about it as the hero does, plus how they feel about their cut; the ones told
        /// to sit it out (when they were fit to play) are a little put out.
        /// </summary>
        /// <param name="inspiration">What the set did for the hero's inspiration.</param>
        public static void BandAfterSet(List<BandMember> played, float happiness, float inspiration, float hours)
        {
            foreach (var m in Band)
            {
                m.Called = false;
                if (!played.Contains(m))
                {
                    if (m.WhyCantPlay == null && !m.LowEnergy && !m.Unwell) m.ChangeHappiness(SatOutHappiness);
                    continue;
                }
                m.GetHungry(GigHunger * hours);
                m.ChangeHappiness(happiness + (m.CutPercent - FairCut) * HappinessPerCutPercent);
                m.SettleInspiration();
                m.LastSetDay = GameClock.DayIndex;
                m.ChangeInspiration(inspiration);
            }
            BandMoods();
        }

        /// <summary>What the band adds to a new song: a third of each member's own songwriting, creativity and inspiration (nothing
        /// from anyone who's feeling low).</summary>
        public static float BandSongQuality
        {
            get
            {
                float sum = 0f;
                foreach (var m in Band)
                    if (!m.FeelingLow)
                        sum += Mathf.Max(0f, SongwritingQualityAt(m.Attribute(HeroAttribute.Songwriting)) + CreativityQualityAt(m.Attribute(HeroAttribute.Creativity)) +
                            (m.Inspiration - PlainInspiration) * QualityPerInspiration) / 3f;
                return sum;
            }
        }

        static void BandHelpedWithSong()
        {
            foreach (var m in Band)
                if (!m.FeelingLow) m.ChangeInspiration(-SongHelpInspiration);
        }

        static void ResetBand()
        {
            Band.Clear();
            BandNews.Clear();
            PostedAds.Clear();
            BandName = "";
            BandCash = 0m;
            BandShare = StartingBandShare;
            HeroWalk = default;
            OrderNews.Clear();
        }

        static void SaveBand(SaveData d)
        {
            d.Band.AddRange(Band);
            d.Ads.AddRange(Ads);
            d.BandName = BandName.Trim();
            d.BandPence = (int)(BandCash * 100m);
            d.BandShare = BandShare;
            d.HeroWalk = HeroWalk;
        }

        static void LoadBand(SaveData d)
        {
            ResetBand();
            if (d.Band != null) Band.AddRange(d.Band); // (none in a save from before bands)
            if (d.Ads != null) PostedAds.AddRange(d.Ads);
            BandName = d.BandName ?? ""; // (none in a save from before bands had names)
            BandCash = d.BandPence / 100m;
            BandShare = d.BandShare;
            HeroWalk = d.HeroWalk;
            foreach (var m in Band) m.Ready();
            foreach (var ad in PostedAds)
                foreach (var m in ad.Replies) m.Ready();
        }
    }
}
