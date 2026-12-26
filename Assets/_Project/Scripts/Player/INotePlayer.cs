using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Player
{
    /// <summary>Someone whose notes fly at passers-by: the hero, or a member of their band.</summary>
    public interface INotePlayer
    {
        Transform transform { get; }
        Instrument Instrument { get; }
        /// <summary>How far their music reaches.</summary>
        float Range { get; }
        /// <summary>How big their notes are drawn (1: normal).</summary>
        float NoteScale { get; }
        /// <summary>How hard they hit in this style, for how big a drummer's bombs are drawn (1: a new hero).</summary>
        float PowerShown(Genre genre);
        /// <summary>A note has reached someone: work out the hit.</summary>
        void ResolveHit(PasserBy target, float damageScale, Genre genre, float extra = 0f, bool sameNote = false);
    }
}
