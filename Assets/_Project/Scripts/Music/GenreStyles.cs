namespace MusicWorld.Music
{
    /// <summary>What the guitar does on one eighth-note step of the pattern.</summary>
    public enum StepAction
    {
        Rest,
        StrumDown,      // all strings of the chord, low to high
        StrumUp,        // top strings, high to low, softer
        MutedDown,      // palm-muted down strum (short and chunky)
        Bass,           // lowest note of the chord
        Pick2,          // single picked string (index into the chord's strings)
        Pick3,
        Pick4,
        Pick5,
        BoogieFifth,    // root + fifth (blues shuffle)
        BoogieSixth,    // root + sixth
        BoogieSeventh   // root + flat seventh
    }

    /// <summary>
    /// The original music for each genre: tempo, chords, a one-bar rhythm and a scale for melody notes.
    /// All of it is written for this game and played by the code synth; there are no audio files.
    /// Chords are six MIDI notes, one per guitar string from low E to high E; -1 means the string isn't played.
    /// </summary>
    public sealed class GenreStyle
    {
        public string Name;
        public float Bpm;
        public float Swing;            // 0.5 = straight eighths, ~0.66 = shuffle
        public float Brightness;       // 0..1, tone of the plucked strings
        public int[][] Chords;         // one chord per bar
        public StepAction[] Pattern;   // eight steps = one bar of eighth notes
        public int[] MelodyScale;      // MIDI notes the attacks pick from

        static readonly int[] G = { 43, 47, 50, 55, 59, 67 };
        static readonly int[] C = { -1, 48, 52, 55, 60, 64 };
        static readonly int[] D = { -1, -1, 50, 57, 62, 66 };
        static readonly int[] Em = { 40, 47, 52, 55, 59, 64 };
        static readonly int[] Am = { -1, 45, 52, 57, 60, 64 };
        static readonly int[] F = { -1, -1, 53, 57, 60, 65 };
        static readonly int[] Dsus2 = { -1, -1, 50, 57, 62, 64 };
        static readonly int[] Cadd9 = { -1, 48, 52, 55, 62, 67 };

        static readonly int[] E5 = { 40, 47, 52, -1, -1, -1 };
        static readonly int[] G5 = { 43, 50, 55, -1, -1, -1 };
        static readonly int[] A5 = { -1, 45, 52, 57, -1, -1 };
        static readonly int[] D5 = { -1, -1, 50, 57, 62, -1 };
        static readonly int[] C5 = { -1, 48, 55, 60, -1, -1 };

        static readonly int[] E7 = { 40, 47, 50, 56, 59, 64 };
        static readonly int[] A7 = { -1, 45, 52, 55, 61, 64 };
        static readonly int[] B7 = { -1, 47, 51, 57, 59, 66 };

        public static GenreStyle For(Genre genre)
        {
            switch (genre)
            {
                case Genre.Pop: return Pop;
                case Genre.Rock: return Rock;
                case Genre.Blues: return Blues;
                default: return Folk;
            }
        }

        // Gentle fingerpicking with an alternating bass.
        public static readonly GenreStyle Folk = new GenreStyle
        {
            Name = "Folk", Bpm = 96f, Swing = 0.5f, Brightness = 0.55f,
            Chords = new[] { G, Cadd9, G, Dsus2, Em, Cadd9, G, D },
            Pattern = new[]
            {
                StepAction.Bass, StepAction.Pick3, StepAction.Pick4, StepAction.Pick5,
                StepAction.Pick2, StepAction.Pick4, StepAction.Pick3, StepAction.Pick5
            },
            MelodyScale = new[] { 67, 69, 71, 74, 76, 79, 81, 83 } // G major pentatonic
        };

        // Bright, bouncy strumming.
        public static readonly GenreStyle Pop = new GenreStyle
        {
            Name = "Pop", Bpm = 116f, Swing = 0.5f, Brightness = 0.65f,
            Chords = new[] { C, Am, F, G, C, Em, F, G },
            Pattern = new[]
            {
                StepAction.StrumDown, StepAction.Rest, StepAction.StrumDown, StepAction.StrumUp,
                StepAction.Rest, StepAction.StrumUp, StepAction.StrumDown, StepAction.StrumUp
            },
            MelodyScale = new[] { 64, 67, 69, 72, 74, 76, 79, 81 } // C major pentatonic
        };

        // Driving power chords, palm-muted with open accents.
        public static readonly GenreStyle Rock = new GenreStyle
        {
            Name = "Rock", Bpm = 132f, Swing = 0.5f, Brightness = 0.7f,
            Chords = new[] { E5, E5, G5, A5, E5, E5, D5, C5 },
            Pattern = new[]
            {
                StepAction.StrumDown, StepAction.MutedDown, StepAction.MutedDown, StepAction.StrumDown,
                StepAction.MutedDown, StepAction.MutedDown, StepAction.StrumDown, StepAction.MutedDown
            },
            MelodyScale = new[] { 64, 67, 69, 71, 74, 76, 79, 81 } // E minor pentatonic
        };

        // Twelve-bar shuffle with a boogie bass line.
        public static readonly GenreStyle Blues = new GenreStyle
        {
            Name = "Blues", Bpm = 88f, Swing = 0.66f, Brightness = 0.6f,
            Chords = new[] { E7, E7, E7, E7, A7, A7, E7, E7, B7, A7, E7, B7 },
            Pattern = new[]
            {
                StepAction.BoogieFifth, StepAction.BoogieFifth, StepAction.BoogieSixth, StepAction.BoogieSixth,
                StepAction.BoogieSeventh, StepAction.BoogieSixth, StepAction.BoogieFifth, StepAction.StrumUp
            },
            MelodyScale = new[] { 64, 67, 69, 70, 71, 74, 76, 79 } // E blues scale
        };
    }
}
