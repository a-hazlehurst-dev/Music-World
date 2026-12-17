using UnityEngine;

namespace MusicWorld.Music
{
    public enum UpgradeId
    {
        Volume,
        Strumming,
        StagePresence,
        PowerChord
    }

    /// <summary>
    /// A music lesson that teaches the busker a new style. The busker starts out only knowing Folk.
    /// Lessons cost tips, and the harder styles also need a following first.
    /// </summary>
    public sealed class GenreLesson
    {
        public Genre Genre;
        public string Name;
        public int Cost;
        public int FansNeeded;
        public string Description;

        public static readonly GenreLesson[] All =
        {
            new GenreLesson { Genre = Genre.Pop, Name = "Pop lessons", Cost = 30, FansNeeded = 0,
                Description = "Learn catchy Pop strumming" },
            new GenreLesson { Genre = Genre.Blues, Name = "Blues lessons", Cost = 60, FansNeeded = 3,
                Description = "Learn the twelve-bar shuffle" },
            new GenreLesson { Genre = Genre.Rock, Name = "Rock lessons", Cost = 100, FansNeeded = 6,
                Description = "Learn driving power chords" },
        };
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

        public int CostForLevel(int currentLevel)
        {
            return Mathf.RoundToInt(BaseCost * Mathf.Pow(CostGrowth, currentLevel));
        }

        public static readonly UpgradeDef[] All =
        {
            new UpgradeDef
            {
                Id = UpgradeId.Volume, Name = "Louder Amp",
                Description = "+25% music power per level", BaseCost = 15, CostGrowth = 1.6f, MaxLevel = 10
            },
            new UpgradeDef
            {
                Id = UpgradeId.Strumming, Name = "Faster Strumming",
                Description = "Play notes 12% faster per level", BaseCost = 20, CostGrowth = 1.7f, MaxLevel = 8
            },
            new UpgradeDef
            {
                Id = UpgradeId.StagePresence, Name = "Stage Presence",
                Description = "+5% critical chance per level (crits make fans)", BaseCost = 25, CostGrowth = 1.8f, MaxLevel = 8
            },
            new UpgradeDef
            {
                Id = UpgradeId.PowerChord, Name = "Power Chord (skill)",
                Description = "Every few seconds, hit everyone in range at once", BaseCost = 40, CostGrowth = 2.0f, MaxLevel = 5
            },
        };
    }
}
