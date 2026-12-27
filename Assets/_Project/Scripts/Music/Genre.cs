using UnityEngine;

namespace MusicWorld.Music
{
    /// <summary>The styles the busker can play. Every passer-by has their own opinion of each (see Taste).</summary>
    public enum Genre
    {
        Folk,
        Pop,
        Rock,
        Blues
    }

    public static class Genres
    {
        public static readonly Genre[] All = { Genre.Folk, Genre.Pop, Genre.Rock, Genre.Blues };

        /// <summary>Damage multiplier when the busker plays a style the passer-by likes.</summary>
        public const float MatchMultiplier = 1.5f;

        /// <summary>Damage multiplier for a style they're neutral about.</summary>
        public const float MismatchMultiplier = 0.7f;

        /// <summary>Damage multiplier for a style the passer-by dislikes: it barely gets through (and they moan).</summary>
        public const float HatedMultiplier = 0.35f;

        public static Color ColorOf(Genre genre)
        {
            switch (genre)
            {
                case Genre.Folk: return new Color(0.45f, 0.80f, 0.35f);
                case Genre.Pop: return new Color(1.00f, 0.45f, 0.75f);
                case Genre.Rock: return new Color(0.95f, 0.30f, 0.25f);
                case Genre.Blues: return new Color(0.30f, 0.55f, 1.00f);
                default: return Color.white;
            }
        }
    }
}
