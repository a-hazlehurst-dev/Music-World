using UnityEngine;

namespace MusicWorld.Music
{
    public enum UpgradeId
    {
        Volume,
        Strumming,
        StagePresence,
        PowerChord,
        ChainChord,
        Flam
    }

    /// <summary>
    /// A music lesson that teaches the busker a new style. The player picks one style to know at the
    /// start; the rest are learned here. Each new style costs more than the last, and the later ones
    /// also need a following first.
    /// </summary>
    public sealed class GenreLesson
    {
        public Genre Genre;
        public string Name;
        public string Description;

        /// <summary>Price and fans needed for the 2nd, 3rd and 4th style learned.</summary>
        public static readonly (int cost, int fans)[] Tiers = { (100, 0), (200, 3), (350, 6) };

        public static readonly GenreLesson[] All =
        {
            new GenreLesson { Genre = Genre.Folk, Name = "Folk lessons", Description = "Gentle fingerpicking" },
            new GenreLesson { Genre = Genre.Pop, Name = "Pop lessons", Description = "Catchy, bouncy strumming" },
            new GenreLesson { Genre = Genre.Rock, Name = "Rock lessons", Description = "Driving power chords" },
            new GenreLesson { Genre = Genre.Blues, Name = "Blues lessons", Description = "The twelve-bar shuffle" },
        };

        public static GenreLesson For(Genre genre)
        {
            foreach (var l in All)
                if (l.Genre == genre) return l;
            return null;
        }
    }

    /// <summary>A purchasable upgrade. Paid for with tips between sets.</summary>
    public sealed class UpgradeDef
    {
        public UpgradeId Id;
        public string Name;
        public string Description;
        /// <summary>The drummer's version of this power: its own name and, for the two skills, its own area effect.</summary>
        public string DrumName, DrumDescription;
        /// <summary>Name and description for the busker's instrument.</summary>
        public string DisplayName => MusicWorld.Core.Career.Instrument == Instrument.Drums && DrumName != null ? DrumName : Name;
        public string DisplayDescription => MusicWorld.Core.Career.Instrument == Instrument.Drums && DrumDescription != null ? DrumDescription : Description;
        /// <summary>Short label for tables (Amp, Strum, ...).</summary>
        public string ShortName => MusicWorld.Core.Career.Instrument == Instrument.Drums ? DrumShort : GuitarShort;
        public string GuitarShort, DrumShort;
        public int BaseCost;
        public float CostGrowth;
        public int MaxLevel;
        /// <summary>Style skill level (best style) needed to buy the first level...</summary>
        public int UnlockSkill;
        /// <summary>...and how many more skill levels each further level needs.</summary>
        public float SkillStep = 1f;

        /// <summary>A power only the drummer has (it isn't in the guitarist's skill tree).</summary>
        public bool DrumsOnly;

        /// <summary>The powers in the busker's skill tree, for their instrument.</summary>
        public static UpgradeDef[] Available =>
            System.Array.FindAll(All, d => !d.DrumsOnly || MusicWorld.Core.Career.Instrument == Instrument.Drums);

        public static UpgradeDef For(UpgradeId id)
        {
            foreach (var d in All)
                if (d.Id == id) return d;
            return null;
        }

        /// <summary>Style level needed for the next level, given the current one: to buy it (with your best
        /// style) and for it to work while playing a style.</summary>
        public int SkillNeededFor(int currentLevel) =>
            Mathf.Min(10, UnlockSkill + Mathf.CeilToInt(currentLevel * SkillStep));

        /// <summary>Old money price; powers now cost a skill point instead (kept for reference).</summary>
        public int CostForLevel(int currentLevel)
        {
            return Mathf.RoundToInt(BaseCost * Mathf.Pow(CostGrowth, currentLevel));
        }

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef
            {
                Id = UpgradeId.Volume, Name = "Louder Amp", DrumName = "Bigger Drums", GuitarShort = "Amp", DrumShort = "Drums",
                Description = "+25% music power per level", DrumDescription = "+25% power per level", BaseCost = 15, CostGrowth = 1.6f, MaxLevel = 10,
                UnlockSkill = 2, SkillStep = 1f
            },
            new UpgradeDef
            {
                Id = UpgradeId.Strumming, Name = "Faster Strumming", DrumName = "Faster Sticks", DrumDescription = "Hit 12% faster per level", GuitarShort = "Strum", DrumShort = "Sticks",
                Description = "Play notes 12% faster per level", BaseCost = 20, CostGrowth = 1.7f, MaxLevel = 8,
                UnlockSkill = 2, SkillStep = 1f
            },
            new UpgradeDef
            {
                Id = UpgradeId.StagePresence, Name = "Stage Presence", GuitarShort = "Stage", DrumShort = "Stage",
                Description = "+5% critical chance per level (crits make fans)", BaseCost = 25, CostGrowth = 1.8f, MaxLevel = 8,
                UnlockSkill = 3, SkillStep = 1f
            },
            new UpgradeDef
            {
                Id = UpgradeId.PowerChord, Name = "Power Chord (skill)", DrumName = "Drum Roll (skill)", GuitarShort = "Chord", DrumShort = "Roll",
                DrumDescription = "Every few seconds, a fast roll of hits spread across everyone in range",
                Description = "Every few seconds, hit everyone in range at once", BaseCost = 40, CostGrowth = 2.0f, MaxLevel = 5,
                UnlockSkill = 3, SkillStep = 1.5f
            },
            new UpgradeDef
            {
                Id = UpgradeId.ChainChord, Name = "Chain Chord (skill)", DrumName = "Cymbal Crash (skill)", GuitarShort = "Chain", DrumShort = "Crash",
                DrumDescription = "Every 6 seconds, a crash lands on the biggest crowd in range and hits everyone near it (a normal hit at level 1, +20% a level); people walking nearby stop and look for 2 seconds",
                Description = "Every few seconds, a big chord hits your target, then jumps to someone nearby", BaseCost = 40, CostGrowth = 2.0f, MaxLevel = 5,
                UnlockSkill = 4, SkillStep = 1.5f
            },
            new UpgradeDef
            {
                Id = UpgradeId.Flam, Name = "Flam (skill)", DrumName = "Flam (skill)", GuitarShort = "Flam", DrumShort = "Flam", DrumsOnly = true,
                Description = "Every few seconds, two shimmering silver bombs at your target, one from each stick (faster each level)",
                DrumDescription = "Every few seconds, two shimmering silver bombs at your target, one from each stick (faster each level)",
                BaseCost = 40, CostGrowth = 2.0f, MaxLevel = 5,
                UnlockSkill = 3, SkillStep = 1.5f
            },
        };
    }
}
