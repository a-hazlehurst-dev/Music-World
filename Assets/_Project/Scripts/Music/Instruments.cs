using MusicWorld.Core;

namespace MusicWorld.Music
{
    /// <summary>
    /// How each instrument plays in a set, against the guitar's 1. The drums and their bombs have more of their own
    /// numbers in Busker and NoteProjectile.
    /// </summary>
    public static class Instruments
    {
        /// <summary>As in "plays bass guitar".</summary>
        public static string NameOf(Instrument instrument) =>
            instrument == Instrument.Drums ? "drums" : instrument == Instrument.Bass ? "bass guitar" : "guitar";

        /// <summary>The bass hits harder with each note...</summary>
        public static float DamageFactor => Career.Instrument == Instrument.Bass ? 1.45f : 1f;
        /// <summary>...but there's longer between them. (A little less than it gains, as a heavy last note is partly wasted.)</summary>
        public static float IntervalFactor => Career.Instrument == Instrument.Bass ? 1.4f : 1f;
        /// <summary>Why, for the breakdowns on the profile.</summary>
        public static string DamageReason => "Bass guitar (heavy notes)";
        public static string SpeedReason => "Bass guitar (slow notes)";
        /// <summary>How far the music carries: a lot further for drums, and a little for the low notes of a bass.</summary>
        public static float RangeFactor =>
            Career.Instrument == Instrument.Drums ? Player.Busker.DrumRangeFactor : Career.Instrument == Instrument.Bass ? 1.15f : 1f;
        /// <summary>How big a note is drawn.</summary>
        public static float NoteSize => Career.Instrument == Instrument.Bass ? 1.3f : 1f;
        /// <summary>Experience for a note that lands: more for slow notes, so every instrument learns at the same pace.</summary>
        public static float XpPerHit => IntervalFactor;
    }
}
