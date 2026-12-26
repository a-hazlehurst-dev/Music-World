namespace MusicWorld.Music
{
    /// <summary>
    /// The bass guitar's music: the line it plays for each style. (How it plays in a set is in Instruments.)
    /// </summary>
    public static class BassGuitar
    {
        const int Rest = -100;

        // One bar each, in eighth notes, as semitones above the chord's root. Only roots, fifths and octaves where a
        // style mixes major and minor chords, so a line fits every chord it's played over.
        static readonly int[] Folk = { 0, Rest, Rest, 0, 7, Rest, 7, Rest };   // root and fifth, two to the bar
        static readonly int[] Pop = { 0, Rest, 12, 0, Rest, 0, 12, 7 };        // bouncing octaves
        static readonly int[] Rock = { 0, 0, 0, 0, 0, 0, 0, 7 };               // driving eighths
        static readonly int[] Blues = { 0, Rest, 4, Rest, 7, Rest, 9, 10 };    // a walking line (every chord is a seventh)

        static int[] LineFor(Genre genre) =>
            genre == Genre.Pop ? Pop : genre == Genre.Rock ? Rock : genre == Genre.Blues ? Blues : Folk;

        /// <summary>The bass line's note on this step of the bar, over a chord whose lowest guitar note is `root`; -1 for a rest.</summary>
        public static int NoteAt(Genre genre, int step, int root)
        {
            var line = LineFor(genre);
            int above = line[step % line.Length];
            return above == Rest ? -1 : root - 12 + above; // a bass sounds an octave below the guitar
        }

        /// <summary>What each style is like on the bass, for the start screen.</summary>
        public static string Describe(Genre genre) =>
            genre == Genre.Pop ? "Bouncing octaves"
            : genre == Genre.Rock ? "Driving eighth notes"
            : genre == Genre.Blues ? "A walking bass line"
            : "Gentle roots and fifths";
    }
}
