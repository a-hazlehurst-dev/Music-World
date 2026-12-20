using UnityEngine;

namespace MusicWorld.Music
{
    public enum UpgradeId
    {
        Volume,
        Strumming,
        StagePresence,
        PowerChord,
        ChainChord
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
        public int BaseCost;
        public float CostGrowth;
        public int MaxLevel;
        /// <summary>Style skill level (best style) needed to buy the first level...</summary>
        public int UnlockSkill;
        /// <summary>...and how many more skill levels each further level needs.</summary>
        public float SkillStep = 1f;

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
                Id = UpgradeId.Volume, Name = "Louder Amp",
                Description = "+25% music power per level", BaseCost = 15, CostGrowth = 1.6f, MaxLevel = 10,
                UnlockSkill = 2, SkillStep = 1f
            },
            new UpgradeDef
            {
                Id = UpgradeId.Strumming, Name = "Faster Strumming",
                Description = "Play notes 12% faster per level", BaseCost = 20, CostGrowth = 1.7f, MaxLevel = 8,
                UnlockSkill = 2, SkillStep = 1f
            },
            new UpgradeDef
            {
                Id = UpgradeId.StagePresence, Name = "Stage Presence",
                Description = "+5% critical chance per level (crits make fans)", BaseCost = 25, CostGrowth = 1.8f, MaxLevel = 8,
                UnlockSkill = 3, SkillStep = 1f
            },
            new UpgradeDef
            {
                Id = UpgradeId.PowerChord, Name = "Power Chord (skill)",
                Description = "Every few seconds, hit everyone in range at once", BaseCost = 40, CostGrowth = 2.0f, MaxLevel = 5,
                UnlockSkill = 3, SkillStep = 1.5f
            },
            new UpgradeDef
            {
                Id = UpgradeId.ChainChord, Name = "Chain Chord (skill)",
                Description = "Every few seconds, a big chord hits your target, then jumps to someone nearby", BaseCost = 40, CostGrowth = 2.0f, MaxLevel = 5,
                UnlockSkill = 4, SkillStep = 1.5f
            },
        };
    }
}
