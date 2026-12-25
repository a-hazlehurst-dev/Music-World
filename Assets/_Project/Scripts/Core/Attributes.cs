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
        Creativity
    }

    /// <summary>An attribute's name, colour and what it does, for the screens that show it.</summary>
    public sealed class AttributeDef
    {
        public HeroAttribute Id;
        public string Name;
        public Color Color;
        /// <summary>What raises it, to follow "grows by".</summary>
        public string GrowsFrom;
        /// <summary>Does finishing a set train it?</summary>
        public bool GrowsInSets = true;
        /// <summary>What it gives at a value (0..100), e.g. "+12% speed".</summary>
        public Func<int, string> Effect;

        public static readonly AttributeDef[] All =
        {
            new AttributeDef
            {
                Id = HeroAttribute.Timing, Name = "Timing", Color = Palette.Teal,
                GrowsFrom = "landing crits",
                Effect = v => $"{Career.CritChanceAt(v) * 100f:0.0}% crits" +
                    (Career.Instrument == Instrument.Drums ? $"\n{Career.BeatMissChanceAt(v) * 100f:0}% late" : "")
            },
            new AttributeDef
            {
                Id = HeroAttribute.Power, Name = "Power", Color = Palette.Coral,
                GrowsFrom = "winning people over",
                Effect = v => $"+{(Career.PowerDamageAt(v) - 1f) * 100f:0.#}% damage"
            },
            new AttributeDef
            {
                Id = HeroAttribute.Rhythm, Name = "Rhythm", Color = Palette.Lavender,
                GrowsFrom = "landing notes",
                Effect = v => $"+{(Career.RhythmSpeedAt(v) - 1f) * 100f:0}% speed"
            },
            new AttributeDef
            {
                Id = HeroAttribute.Charisma, Name = "Charisma", Color = Palette.Butter,
                GrowsFrom = "tips and fans",
                Effect = v => $"+{(Career.CharismaTipsAt(v) - 1f) * 100f:0.#}% tips\n{Career.CharmFanChanceAt(v) * 100f:0.0}% fans"
            },
            new AttributeDef
            {
                Id = HeroAttribute.Stamina, Name = "Stamina", Color = Palette.Leaf,
                GrowsFrom = "time spent playing",
                Effect = v => $"{Career.BaseGigEnergyCost * Career.StaminaEnergyAt(v):0.0} energy a set"
            },
            new AttributeDef
            {
                Id = HeroAttribute.Songwriting, Name = "Songwriting", Color = Palette.Heart, GrowsInSets = false,
                GrowsFrom = "writing and polishing",
                Effect = v => $"+{Career.SongwritingQualityAt(v):0} quality\n+{Career.SongwritingPolishAt(v)} a polish"
            },
            new AttributeDef
            {
                Id = HeroAttribute.Creativity, Name = "Creativity", Color = Palette.Wood, GrowsInSets = false,
                GrowsFrom = "writing varied songs",
                Effect = v => $"{Career.InspiredChanceAt(v) * 100f:0}% inspired songs"
            },
        };

        public static AttributeDef For(HeroAttribute id) => Array.Find(All, d => d.Id == id);
    }

    /// <summary>
    /// The hero's attributes: each 0..100, shared by every style, and raised by playing, practice and lessons.
    /// Five points are worth what one style level used to be, so the hero progresses at the same pace as before.
    /// </summary>
    public static partial class Career
    {
        public const float StartingAttribute = 5f, MaxAttribute = 100f;
        public const int PointsPerStyleLevel = 5;

        static readonly float[] AttributeValues = NewAttributes();

        static float[] NewAttributes()
        {
            var values = new float[Enum.GetValues(typeof(HeroAttribute)).Length];
            for (int i = 0; i < values.Length; i++) values[i] = StartingAttribute;
            return values;
        }

        static void SetAllAttributes(float value)
        {
            for (int i = 0; i < AttributeValues.Length; i++) AttributeValues[i] = Mathf.Clamp(value, 0f, MaxAttribute);
        }

        /// <summary>The attribute's whole points, 0..100: what's shown, and what counts.</summary>
        public static int Attribute(HeroAttribute id) => Mathf.FloorToInt(AttributeValues[(int)id]);
        /// <summary>How far it is towards the next point, 0..1.</summary>
        public static float AttributeProgress(HeroAttribute id) => AttributeValues[(int)id] - Attribute(id);
        public static bool AttributeMaxed(HeroAttribute id) => AttributeValues[(int)id] >= MaxAttribute;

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
        public static float PowerDamageAt(float value) => 1f + (Instrument == Instrument.Drums ? 0.006f : 0.01f) * Above(value);
        /// <summary>Rhythm: 1% faster a point.</summary>
        public static float RhythmSpeedAt(float value) => 1f + 0.01f * Above(value);
        /// <summary>Timing: crit chance, 10% for a new hero up to 19.5% at 100.</summary>
        public static float CritChanceAt(float value) => 0.10f + 0.001f * Above(value);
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

        /// <summary>Creativity: the chance a new song is inspired (see TryWriteSong), 5% for a new hero up to 43% at 100.</summary>
        public static float InspiredChanceAt(float value) => 0.05f + 0.004f * Above(value);

        /// <summary>A tip with charisma's bonus, in whole pounds: any part of a pound is the chance of one more.</summary>
        public static int CharmedTip(int tip)
        {
            float full = tip * CharismaTipsAt(Attribute(HeroAttribute.Charisma));
            int whole = Mathf.FloorToInt(full);
            return Mathf.Max(1, whole + (UnityEngine.Random.value < full - whole ? 1 : 0));
        }

        /// <summary>Damage and speed in a style: the hero's attributes, plus the style's own bonus if that's switched on.</summary>
        public static float DamageMultiplier(Genre genre) =>
            PowerDamageAt(Attribute(HeroAttribute.Power)) * (StyleBonuses ? GenreDamageMultiplier(genre) : 1f);
        public static float SpeedMultiplier(Genre genre) =>
            RhythmSpeedAt(Attribute(HeroAttribute.Rhythm)) * (StyleBonuses ? GenreSpeedMultiplier(genre) : 1f);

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

        // ---- How they grow ----

        /// <summary>Experience during a set. The amounts are chosen so those that grow in sets do it at about the same pace.</summary>
        public const float RhythmXpPerHit = 1f, PowerXpPerWin = 20f,
            CharismaXpPerWin = 7f, CharismaXpPerTip = 11f, CharismaXpPerFan = 18f, AttributeXpPerSet = 10f;
        /// <summary>Stamina's, for each real second of a set spent on your feet (not on the chair).</summary>
        public const float StaminaXpPerSecond = 1.8f;
        /// <summary>A crit teaches more the rarer it is (10 for a new hero, about 5 at 100), so timing keeps pace with rhythm.</summary>
        public static float TimingXpPerCrit => 1f / CritChanceAt(Attribute(HeroAttribute.Timing));

        /// <summary>Experience from this many points to the next: a fifth of what the matching style level needs.</summary>
        public static float AttributeXpToNext(int value) =>
            XpToNext(Mathf.Max(1, value / PointsPerStyleLevel)) / PointsPerStyleLevel;

        /// <summary>Adds experience to an attribute; returns how many whole points it went up.</summary>
        public static int AddAttributeXp(HeroAttribute id, float xp)
        {
            int before = Attribute(id);
            while (xp > 0f && !AttributeMaxed(id))
            {
                int value = Attribute(id);
                float cost = AttributeXpToNext(value), left = (1f - AttributeProgress(id)) * cost;
                if (xp < left)
                {
                    AttributeValues[(int)id] += xp / cost;
                    break;
                }
                AttributeValues[(int)id] = value + 1;
                xp -= left;
            }
            return Attribute(id) - before;
        }

        /// <summary>Points from an hour's practice at home (free, but tiring), and from an hour's lesson (paid).</summary>
        public const int AttributePracticePoints = 2, AttributeLessonPoints = 4;

        /// <summary>Songwriting points from finishing a song (3 hours), and from polishing one (2 hours).</summary>
        public const int WriteSongPoints = 4, PolishSongPoints = 2;

        /// <summary>Creativity points for writing in a different style from the last song, and the same for a different mood.</summary>
        public const int VarietyPoints = 2;

        static void AddAttributePoints(HeroAttribute id, int points) =>
            AttributeValues[(int)id] = Mathf.Min(MaxAttribute, AttributeValues[(int)id] + points);

        public static bool CanPractiseAttribute(HeroAttribute id) => !AttributeMaxed(id) && Energy >= PracticeEnergy;

        /// <summary>Practise an attribute at home. (The hour is spent by the caller.)</summary>
        public static bool TryPractiseAttribute(HeroAttribute id)
        {
            if (!CanPractiseAttribute(id)) return false;
            Energy -= PracticeEnergy;
            AddAttributePoints(id, AttributePracticePoints);
            return true;
        }

        /// <summary>Price of an attribute lesson: £75 for a new hero, £5 more a point.</summary>
        public static int AttributeLessonPrice(HeroAttribute id) => 50 + 5 * Attribute(id);

        /// <summary>A lesson with a teacher. (The hour is spent by the caller.)</summary>
        public static bool TryTakeAttributeLesson(HeroAttribute id)
        {
            int price = AttributeLessonPrice(id);
            if (AttributeMaxed(id) || Cash < price) return false;
            Cash -= price;
            AddAttributePoints(id, AttributeLessonPoints);
            return true;
        }

        /// <summary>
        /// The attributes in a save. Any added to the game since it was made start at the average of the others,
        /// so a well-trained hero isn't a beginner at the new one.
        /// </summary>
        static void LoadAttributes(System.Collections.Generic.List<float> saved)
        {
            if (saved == null || saved.Count == 0) { AttributesFromStyles(); return; }
            float total = 0f;
            foreach (float v in saved) total += v;
            SetAllAttributes(total / saved.Count);
            for (int i = 0; i < Mathf.Min(saved.Count, AttributeValues.Length); i++)
                AttributeValues[i] = Mathf.Clamp(saved[i], 0f, MaxAttribute);
        }

        /// <summary>For a save from before attributes: five points for each level of the best style (and part of a level).</summary>
        static void AttributesFromStyles()
        {
            float best = StartingAttribute;
            foreach (var g in Genres.All)
            {
                if (!Knows(g)) continue;
                var (have, need) = GenreProgress(g);
                best = Mathf.Max(best, PointsPerStyleLevel * (GenreLevel(g) + (need > 0f ? have / need : 0f)));
            }
            SetAllAttributes(best);
        }
    }
}
