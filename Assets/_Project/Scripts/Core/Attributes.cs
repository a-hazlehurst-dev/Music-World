using System;
using MusicWorld.Music;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>What the hero is good at. Saved by number, so add new ones at the end (and to AttributeDef.All).</summary>
    public enum HeroAttribute
    {
        Timing,
        Power,
        Rhythm,
        Charisma,
        Stamina,
        Songwriting,
        Creativity,
        Guitar,
        Bass,
        Keyboard,
        Drums
    }

    /// <summary>An attribute's name, colour and what it does, for the screens that show it.</summary>
    public sealed class AttributeDef
    {
        public HeroAttribute Id;
        public string Name;
        public Color Color;
        /// <summary>What it gives at a value (0..100) to someone playing this instrument, e.g. "+12% speed".</summary>
        public Func<int, Instrument, string> Effect;
        /// <summary>The instrument it's for, which is the only one it helps with; null for the rest.</summary>
        public Instrument? Plays;

        static string InstrumentEffect(int v, Instrument playing) => $"+{(Career.InstrumentPlayingAt(v) - 1f) * 100f:0.#}% damage, speed";

        public static readonly AttributeDef[] All =
        {
            new AttributeDef
            {
                Id = HeroAttribute.Timing, Name = "Timing", Color = Palette.Teal,
                Effect = (v, playing) => $"{Career.CritChanceAt(v) * 100f:0.0}% crits" +
                    (playing == Instrument.Drums ? $"\n{Career.BeatMissChanceAt(v) * 100f:0}% late" : "")
            },
            new AttributeDef
            {
                Id = HeroAttribute.Power, Name = "Power", Color = Palette.Coral,
                Effect = (v, playing) => $"+{(Career.PowerDamageAt(v, playing) - 1f) * 100f:0.#}% damage"
            },
            new AttributeDef
            {
                Id = HeroAttribute.Rhythm, Name = "Rhythm", Color = Palette.Lavender,
                Effect = (v, playing) => $"+{(Career.RhythmSpeedAt(v) - 1f) * 100f:0}% speed"
            },
            new AttributeDef
            {
                Id = HeroAttribute.Charisma, Name = "Charisma", Color = Palette.Butter,
                Effect = (v, playing) => $"+{(Career.CharismaTipsAt(v) - 1f) * 100f:0.#}% tips\n{Career.CharmFanChanceAt(v) * 100f:0.0}% fans"
            },
            new AttributeDef
            {
                Id = HeroAttribute.Stamina, Name = "Stamina", Color = Palette.Leaf,
                Effect = (v, playing) => $"{Career.BaseGigEnergyCost * Career.StaminaEnergyAt(v):0.0} energy a set"
            },
            new AttributeDef
            {
                Id = HeroAttribute.Songwriting, Name = "Songwriting", Color = Palette.Heart,
                Effect = (v, playing) => $"+{Career.SongwritingQualityAt(v):0} quality\n+{Career.SongwritingPolishAt(v)} a polish"
            },
            new AttributeDef
            {
                Id = HeroAttribute.Creativity, Name = "Creativity", Color = Palette.Wood,
                Effect = (v, playing) => $"+{Career.CreativityQualityAt(v):0.#} quality\n{Career.CatchyChanceAt(v) * 100f:0}% catchy"
            },
            new AttributeDef
            {
                Id = HeroAttribute.Guitar, Name = "Guitar", Color = Palette.Guitar, Plays = Instrument.Guitar,
                Effect = InstrumentEffect
            },
            new AttributeDef
            {
                Id = HeroAttribute.Bass, Name = "Bass", Color = Palette.Bass, Plays = Instrument.Bass,
                Effect = InstrumentEffect
            },
            new AttributeDef
            {
                Id = HeroAttribute.Keyboard, Name = "Keyboard", Color = Palette.StallAwning, Plays = Instrument.Keyboard,
                Effect = InstrumentEffect
            },
            new AttributeDef
            {
                Id = HeroAttribute.Drums, Name = "Drums", Color = Palette.AwningRed, Plays = Instrument.Drums,
                Effect = InstrumentEffect
            },
        };

        /// <summary>The ones that help whatever's being played, and the ones for each instrument.</summary>
        public static readonly AttributeDef[] General = Array.FindAll(All, d => d.Plays == null);
        public static readonly AttributeDef[] ForInstruments = Array.FindAll(All, d => d.Plays != null);

        public static AttributeDef For(HeroAttribute id) => Array.Find(All, d => d.Id == id);
        public static AttributeDef For(Instrument instrument) => Array.Find(ForInstruments, d => d.Plays == instrument);
    }

    /// <summary>
    /// The hero's level and attributes. Playing (and practice, lessons and songs) earns experience, experience raises
    /// the level, and each level gives points to spend on attributes: each 0..100 and shared by every style. Each instrument
    /// has one of its own too, which only counts while it's the one being played.
    /// </summary>
    public static partial class Career
    {
        public const int StartingAttribute = 5, MaxAttribute = 100;

        static readonly int[] AttributeValues = NewAttributes();

        static int[] NewAttributes()
        {
            var values = new int[Enum.GetValues(typeof(HeroAttribute)).Length];
            for (int i = 0; i < values.Length; i++) values[i] = StartingAttribute;
            return values;
        }

        /// <summary>The attribute's value, 0..100.</summary>
        public static int Attribute(HeroAttribute id) => AttributeValues[(int)id];
        public static bool AttributeMaxed(HeroAttribute id) => Attribute(id) >= MaxAttribute;

        public static HeroAttribute BestAttribute
        {
            get
            {
                var best = HeroAttribute.Timing;
                foreach (var def in AttributeDef.All)
                    if (AttributeValues[(int)def.Id] > AttributeValues[(int)best]) best = def.Id;
                return best;
            }
        }

        // ---- What they do ----

        /// <summary>Points above where a new hero starts (a little below zero for anything lower).</summary>
        static float Above(float value) => value - StartingAttribute;

        /// <summary>Power: +1% damage a point (+0.6% for drums, whose bombs hit groups).</summary>
        public static float PowerDamageAt(float value) => PowerDamageAt(value, Instrument);
        public static float PowerDamageAt(float value, Instrument playing) => 1f + (playing == Instrument.Drums ? 0.006f : 0.01f) * Above(value);
        /// <summary>Rhythm: 1% faster a point.</summary>
        public static float RhythmSpeedAt(float value) => 1f + 0.01f * Above(value);
        /// <summary>An instrument's own attribute: 0.6% more damage and 0.6% faster a point, on that instrument only.</summary>
        public static float InstrumentPlayingAt(float value) => 1f + 0.006f * Above(value);
        /// <summary>How good the hero is at the instrument they're playing, 0..100.</summary>
        public static int InstrumentAttribute => Attribute(AttributeDef.For(Instrument).Id);
        /// <summary>An instrument can only be practised by someone who has one.</summary>
        public static bool CanPractise(AttributeDef def) => def.Plays == null || Owns(Instruments.ItemOf(def.Plays.Value));

        /// <summary>Timing: crit chance, 5% for a new hero up to 19.5% at 100 (about 0.15% a point).</summary>
        public static float CritChanceAt(float value) => 0.05f + 0.145f * Above(value) / (MaxAttribute - StartingAttribute);
        /// <summary>Timing, drums only: the chance a hit slips behind the beat, 40% for a new hero and never from 55.</summary>
        public static float BeatMissChanceAt(float value) => Mathf.Clamp01(0.4f - 0.008f * Above(value));
        /// <summary>Charisma: tips are 0.5% bigger a point.</summary>
        public static float CharismaTipsAt(float value) => 1f + 0.005f * Above(value);
        /// <summary>Charisma: the chance someone won over without a crit becomes a fan anyway, up to 9.5% at 100.</summary>
        public static float CharmFanChanceAt(float value) => Mathf.Max(0f, 0.001f * Above(value));

        /// <summary>Stamina: a set uses 0.4% less energy a point: 20 for a new hero, down to 12.4 at 100.</summary>
        public static float StaminaEnergyAt(float value) => 1f - 0.004f * Above(value);

        /// <summary>Songwriting: 0.3 a point towards a new song's quality (30 at 100, as much as a style at its top level).</summary>
        public static float SongwritingQualityAt(float value) => 0.3f * value;
        /// <summary>Songwriting: each polish adds one more for every 25 points.</summary>
        public static int SongwritingPolishAt(int value) => value / 25;

        /// <summary>Creativity: 0.08 a point towards a new song's quality, from nothing for a new hero to 7.6 at 100.</summary>
        public static float CreativityQualityAt(float value) => 0.08f * Above(value);
        /// <summary>Creativity: the chance a new song is a catchy one (see TryWriteSong), 5% for a new hero up to 43% at 100.</summary>
        public static float CatchyChanceAt(float value) => 0.05f + 0.004f * Above(value);

        /// <summary>A tip worth about this many pounds, plus charisma's bonus.</summary>
        public static decimal CharmedTip(float pounds) => CharmedTip(pounds, Attribute(HeroAttribute.Charisma));
        public static decimal CharmedTip(float pounds, int charisma) => Money.Tip(pounds * CharismaTipsAt(charisma));

        /// <summary>Someone of a higher level than the hero is harder to impress: hits do 20% less for each level between them
        /// (on top of their bigger hit points). Someone of the hero's level or below takes the full hit.</summary>
        public const float HitPerLevelAbove = 0.8f;
        public static float LevelGapFactor(int personLevel) => Mathf.Pow(HitPerLevelAbove, Mathf.Max(0, personLevel - HeroLevel));

        /// <summary>Damage and speed in a style: the hero's attributes, plus the style's own bonus if that's switched on.</summary>
        public static float DamageMultiplier(Genre genre) =>
            PowerDamageAt(Attribute(HeroAttribute.Power)) * InstrumentPlayingAt(InstrumentAttribute) * (StyleBonuses ? GenreDamageMultiplier(genre) : 1f);
        public static float SpeedMultiplier(Genre genre) =>
            RhythmSpeedAt(Attribute(HeroAttribute.Rhythm)) * InstrumentPlayingAt(InstrumentAttribute) * (StyleBonuses ? GenreSpeedMultiplier(genre) : 1f);

        const string StyleBonusesKey = "MusicWorld.StyleBonuses";
        /// <summary>
        /// For comparing the two ways to play: on, a style's level gives damage and speed as well as the attributes;
        /// off (the default), it only makes for better songs. Remembered between sessions, like the sound options.
        /// </summary>
        public static bool StyleBonuses
        {
            get => PlayerPrefs.GetInt(StyleBonusesKey, 0) == 1;
            set => PlayerPrefs.SetInt(StyleBonusesKey, value ? 1 : 0);
        }

        // ---- The hero's level ----

        public static int HeroLevel { get; private set; } = 1;
        /// <summary>Experience into the current level.</summary>
        public static float HeroXp { get; private set; }
        /// <summary>Points earned by levelling up and not spent yet.</summary>
        public static int AttributePoints { get; private set; }

        public const int PointsPerLevel = 5;
        /// <summary>The level that has given enough points to fill every attribute.</summary>
        public static int MaxHeroLevel => 1 + AttributeValues.Length * (MaxAttribute - StartingAttribute) / PointsPerLevel;

        /// <summary>Experience from this level to the next: 140 at first (a set or so), 500 at level 5, 950 at level 10. About
        /// level 5 after 10 sets and 10 or 11 after 40.</summary>
        public static float HeroXpToNext(int level) => 50f + 90f * level;

        /// <summary>
        /// Experience during a set: for each note or bomb that lands, each person won over, more if they become a fan,
        /// and for playing right to the end.
        /// </summary>
        public const float HeroXpPerWin = 8f, HeroXpPerFan = 5f, HeroXpPerSet = 20f;
        /// <summary>1 for a new hero. A faster player lands more, each worth less, so speed isn't the only way to level up quickly.</summary>
        public static float HeroXpPerHit => Music.Instruments.XpPerHit /
            (RhythmSpeedAt(Attribute(HeroAttribute.Rhythm)) * InstrumentPlayingAt(InstrumentAttribute));

        /// <summary>Experience from an hour's practice at home. It rises with the level, but a set always gives more.</summary>
        public static float HeroPracticeXp => 40f + 2f * HeroLevel;
        /// <summary>Experience from an hour's lesson at the music store.</summary>
        public static float HeroLessonXp => 2f * HeroPracticeXp;
        /// <summary>Experience from writing a song (3 hours) and from polishing one (2 hours).</summary>
        public static float HeroWriteSongXp => 2f * HeroPracticeXp;
        public static float HeroPolishSongXp => HeroPracticeXp;

        /// <summary>Adds experience; each level it brings gives points to spend. Returns how many levels it went up.</summary>
        public static int AddHeroXp(float xp)
        {
            int before = HeroLevel;
            HeroXp += xp;
            while (HeroLevel < MaxHeroLevel && HeroXp >= HeroXpToNext(HeroLevel))
            {
                HeroXp -= HeroXpToNext(HeroLevel);
                HeroLevel++;
                AttributePoints += PointsPerLevel;
            }
            if (HeroLevel >= MaxHeroLevel) HeroXp = 0f;
            return HeroLevel - before;
        }

        /// <summary>Each point takes half an hour of the hero's day to put into an attribute.</summary>
        public const int MinutesPerAttributePoint = 30;
        /// <summary>The energy that takes: less in the comfort of home than anywhere else.</summary>
        public const float AttributePracticeEnergyHome = 3f, AttributePracticeEnergyAway = 5f;
        public static float AttributePracticeEnergy => (Location == Home ? AttributePracticeEnergyHome : AttributePracticeEnergyAway) * SleepyDrain;

        /// <summary>Spends up to this many points on an attribute, without the time and energy it takes (see BuskingSession.TrainAttribute; fewer if there aren't as many, or it reaches 100). Returns how many.</summary>
        public static int SpendAttributePoints(HeroAttribute id, int points)
        {
            int spent = Mathf.Min(points, Mathf.Min(AttributePoints, MaxAttribute - Attribute(id)));
            AttributeValues[(int)id] += spent;
            AttributePoints -= spent;
            return spent;
        }

        /// <summary>A new hero: level 1, every attribute at the start.</summary>
        static void ResetHero()
        {
            HeroLevel = 1;
            HeroXp = 0f;
            AttributePoints = 0;
            for (int i = 0; i < AttributeValues.Length; i++) AttributeValues[i] = StartingAttribute;
            ResetSkills();
        }

        /// <summary>Test mode: the top level, with every attribute and skill at 100.</summary>
        static void MaxHero()
        {
            HeroLevel = MaxHeroLevel;
            HeroXp = 0f;
            AttributePoints = 0;
            for (int i = 0; i < AttributeValues.Length; i++) AttributeValues[i] = MaxAttribute;
            MaxSkills();
        }

        static void SaveHero(SaveData d)
        {
            foreach (int v in AttributeValues) d.Attributes.Add(v);
            d.HeroLevel = HeroLevel;
            d.HeroXp = HeroXp;
            d.AttributePoints = AttributePoints;
        }

        /// <summary>
        /// Loads the hero (after the styles). Any attribute added to the game since the save starts at the beginning.
        /// A save from before levels keeps the attributes it had, at the level that gives that many points; one from
        /// before attributes turns all its style experience into hero experience, with the points still to spend.
        /// </summary>
        static void LoadHero(SaveData d)
        {
            ResetHero();
            if (d.Attributes == null || d.Attributes.Count == 0)
            {
                float xp = 0f;
                foreach (var g in Genres.All) xp += Xp(g);
                AddHeroXp(xp);
                return;
            }
            int above = 0;
            for (int i = 0; i < Mathf.Min(d.Attributes.Count, AttributeValues.Length); i++)
            {
                AttributeValues[i] = Mathf.Clamp(Mathf.FloorToInt(d.Attributes[i]), StartingAttribute, MaxAttribute);
                above += AttributeValues[i] - StartingAttribute;
            }
            if (d.HeroLevel > 0)
            {
                HeroLevel = d.HeroLevel;
                HeroXp = d.HeroXp;
                AttributePoints = d.AttributePoints;
                return;
            }
            HeroLevel = 1 + Mathf.CeilToInt(above / (float)PointsPerLevel);
            AttributePoints = (HeroLevel - 1) * PointsPerLevel - above;
        }
    }
}
