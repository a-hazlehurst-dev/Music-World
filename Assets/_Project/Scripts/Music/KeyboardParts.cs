namespace MusicWorld.Music
{
    /// <summary>
    /// The keyboard's music: what each hand plays for each style, over the style's own chords. (How it plays in a set is
    /// in Instruments.)
    /// </summary>
    public sealed class KeyboardParts
    {
        public const int Rest = -100, Chord = -1;

        /// <summary>One bar of eighth notes each. The left hand: semitones above the chord's root. The right: the whole chord,
        /// or one note of it (0 the lowest).</summary>
        public int[] Left, Right;
        /// <summary>For the start screen.</summary>
        public string Description;
        /// <summary>How long the right hand's notes are held, in seconds.</summary>
        public float Hold;

        const int R = Rest, C = Chord;

        static readonly KeyboardParts Folk = new KeyboardParts
        {
            Description = "Rippling broken chords", Hold = 0.9f,
            Left = new[] { 0, R, R, R, 7, R, R, R },
            Right = new[] { R, 0, 1, 2, R, 2, 1, 0 }
        };
        static readonly KeyboardParts Pop = new KeyboardParts
        {
            Description = "Bright chords on every beat", Hold = 0.32f,
            Left = new[] { 0, R, R, 0, 7, R, R, 7 },
            Right = new[] { C, R, C, R, C, R, C, R }
        };
        static readonly KeyboardParts Rock = new KeyboardParts
        {
            Description = "Pounding rock and roll", Hold = 0.16f,
            Left = new[] { 0, R, 7, R, 0, R, 7, R },
            Right = new[] { C, C, C, C, C, C, C, C }
        };
        static readonly KeyboardParts Blues = new KeyboardParts
        {
            Description = "Boogie-woogie", Hold = 0.2f,
            Left = new[] { 0, 4, 7, 9, 10, 9, 7, 4 }, // (every blues chord here has a major third)
            Right = new[] { R, R, R, C, R, R, C, R }
        };

        public static KeyboardParts For(Genre genre) =>
            genre == Genre.Pop ? Pop : genre == Genre.Rock ? Rock : genre == Genre.Blues ? Blues : Folk;

        /// <summary>The lowest note the right hand uses for chords; they sit within the octave above it.</summary>
        const int ChordFloor = 55;

        /// <summary>A guitar chord as the right hand plays it: each of its notes once, close together. Fills `notes` from low
        /// to high and returns how many (at most its length).</summary>
        public static int Voicing(int[] chord, int[] notes)
        {
            int count = 0;
            for (int midi = ChordFloor; midi < ChordFloor + 12 && count < notes.Length; midi++)
                foreach (int n in chord)
                    if (n >= 0 && (midi - n) % 12 == 0) { notes[count++] = midi; break; }
            // A rock power chord is only two notes: double the lower one an octave up.
            if (count == 2) notes[count++] = notes[0] + 12;
            return count;
        }
    }
}
