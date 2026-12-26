using System.Collections.Generic;
using MusicWorld.Core;
using MusicWorld.Music;
using UnityEngine;

namespace MusicWorld.World
{
    public enum Opinion { Dislikes, Neutral, Likes }

    /// <summary>
    /// What someone thinks of each style, 0-100: they like it above 70, dislike it below 30 and can take it or leave it in
    /// between. Someone can like or dislike several styles, or none. The values can change at any time, and what they do about
    /// the music follows.
    /// </summary>
    public sealed class Taste
    {
        public const float Max = 100f, LikesAbove = 70f, DislikesBelow = 30f;

        // How new people come out: nearly everyone likes the style they lean to, a few like another as well, and one in three
        // can't stand any given one of the rest. On average that's one style liked and one disliked each.
        const float LikesLeaning = 0.85f, LikesOther = 0.05f, DislikesOther = 1f / 3f;

        readonly float[] _values = new float[Genres.All.Length];

        public float this[Genre genre]
        {
            get => _values[(int)genre];
            set => _values[(int)genre] = Mathf.Clamp(value, 0f, Max);
        }

        public Opinion Of(Genre genre) => this[genre] > LikesAbove ? Opinion.Likes : this[genre] < DislikesBelow ? Opinion.Dislikes : Opinion.Neutral;
        public bool Likes(Genre genre) => Of(genre) == Opinion.Likes;
        public bool Dislikes(Genre genre) => Of(genre) == Opinion.Dislikes;

        /// <summary>The style they rate highest (they may still not like it much).</summary>
        public Genre Favourite
        {
            get
            {
                var best = Genres.All[0];
                foreach (var g in Genres.All) if (this[g] > this[best]) best = g;
                return best;
            }
        }

        static float LikedValue => Random.Range(71, 101);
        static float NeutralValue => Random.Range(30, 71);
        static float DislikedValue => Random.Range(0, 30);

        /// <summary>A new person who leans towards this style. onlyThis: they like it for certain, and nothing else.</summary>
        public static Taste Roll(Genre leaning, bool onlyThis = false)
        {
            var taste = new Taste();
            foreach (var g in Genres.All)
            {
                float r = Random.value;
                if (g == leaning) taste[g] = onlyThis || r < LikesLeaning ? LikedValue : NeutralValue;
                else taste[g] = r < DislikesOther ? DislikedValue : r < DislikesOther + LikesOther && !onlyThis ? LikedValue : NeutralValue;
            }
            return taste;
        }

        /// <summary>A returning fan's, as it was. Fans from saves made before these were kept get values that agree with the
        /// styles recorded for them, the same ones every time.</summary>
        public static Taste Of(FanRecord fan)
        {
            var taste = new Taste();
            if (fan.Tastes == null || fan.Tastes.Length != Genres.All.Length)
            {
                var rng = new System.Random(fan.Seed);
                fan.Tastes = new float[Genres.All.Length];
                foreach (var g in Genres.All)
                    fan.Tastes[(int)g] = (int)g == fan.Genre ? rng.Next(71, 101) : (int)g == fan.Hated ? rng.Next(0, 30) : rng.Next(30, 71);
            }
            foreach (var g in Genres.All) taste[g] = fan.Tastes[(int)g];
            return taste;
        }

        public float[] ToArray() => (float[])_values.Clone();

        public List<Genre> Liked => new List<Genre>(System.Array.FindAll(Genres.All, Likes));
    }
}
