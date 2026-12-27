using System.Collections.Generic;
using MusicWorld.Core;

namespace MusicWorld.Music
{
    /// <summary>
    /// How each instrument plays in a set, against the guitar's 1. The bass plays slow notes that each hit everyone in a cone
    /// (see SoundCone); the keyboard quick, light ones that bounce on to a second
    /// person (see NoteProjectile). The drums and their bombs have more of their own numbers in Busker and NoteProjectile.
    /// </summary>
    public static class Instruments
    {
        /// <summary>As in "plays bass guitar".</summary>
        public static string NameOf(Instrument instrument)
        {
            switch (instrument)
            {
                case Instrument.Drums: return "drums";
                case Instrument.Bass: return "bass guitar";
                case Instrument.Keyboard: return "keyboard";
                default: return "guitar";
            }
        }

        /// <summary>Someone who plays it.</summary>
        public static string PlayerOf(Instrument instrument) =>
            instrument == Instrument.Drums ? "drummer" : instrument == Instrument.Guitar ? "guitarist" : $"{NameOf(instrument)} player";

        /// <summary>Every instrument, in the order they're shown.</summary>
        public static readonly Instrument[] All = { Instrument.Guitar, Instrument.Bass, Instrument.Keyboard, Instrument.Drums };

        /// <summary>What it's called in the hero's equipment and at the music store. (Saved by this name: don't change them.)</summary>
        public static string ItemOf(Instrument instrument)
        {
            switch (instrument)
            {
                case Instrument.Drums: return "Drum kit";
                case Instrument.Bass: return "Bass guitar";
                case Instrument.Keyboard: return "Keyboard";
                default: return "Guitar";
            }
        }

        /// <summary>The instrument an item is, or null if it's something else.</summary>
        public static Instrument? FromItem(string item)
        {
            foreach (var i in All)
                if (ItemOf(i) == item) return i;
            return null;
        }

        /// <summary>The ones the hero owns, so can play.</summary>
        public static IEnumerable<Instrument> Owned
        {
            get
            {
                foreach (var i in All)
                    if (Career.Owns(ItemOf(i))) yield return i;
            }
        }

        static float Pick(Instrument instrument, float bass, float keyboard, float drums = 1f) =>
            instrument == Instrument.Bass ? bass : instrument == Instrument.Keyboard ? keyboard : instrument == Instrument.Drums ? drums : 1f;

        /// <summary>How hard a note hits, and how long there is between notes. (A bass note
        /// loses strength on the way and to the sides: see SoundCone.)</summary>
        public static float DamageOf(Instrument instrument) => Pick(instrument, 1.35f, 0.56f);
        public static float IntervalOf(Instrument instrument) => Pick(instrument, 1.4f, 0.7f);
        /// <summary>The same for what the hero is playing.</summary>
        public static float DamageFactor => DamageOf(Career.Instrument);
        public static float IntervalFactor => IntervalOf(Career.Instrument);
        /// <summary>Why, for the breakdowns on the profile.</summary>
        public static string DamageReason => Career.Instrument == Instrument.Bass ? "Bass guitar (spread over a cone)" : "Keyboard (light notes that bounce)";
        public static string SpeedReason => Career.Instrument == Instrument.Bass ? "Bass guitar (slow notes)" : "Keyboard (quick notes)";
        /// <summary>How far the music carries: furthest for the two that can't be walked about with.</summary>
        public static float RangeOf(Instrument instrument) => Pick(instrument, 1.15f, 1.25f, Player.Busker.DrumRangeFactor);
        public static float RangeFactor => RangeOf(Career.Instrument);
        /// <summary>How big a note is drawn. (The bass's are cones of sound.)</summary>
        public static float NoteSizeOf(Instrument instrument) => Pick(instrument, 1f, 0.85f);
        /// <summary>Experience for a note that lands: more for slow notes and less for quick ones, so every instrument learns at
        /// the same pace.</summary>
        public static float XpPerHit => IntervalFactor;
        /// <summary>A drum kit and a keyboard on its stand stay where they're set up.</summary>
        public static bool CanWalk => Career.Instrument != Instrument.Drums && Career.Instrument != Instrument.Keyboard;
    }
}
