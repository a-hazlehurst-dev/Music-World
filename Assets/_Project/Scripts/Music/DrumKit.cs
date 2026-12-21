using UnityEngine;

namespace MusicWorld.Music
{
    /// <summary>What the busker plays: chosen at the start of the game.</summary>
    public enum Instrument
    {
        Guitar,
        Drums
    }

    /// <summary>The drum sounds, all made in code (no samples).</summary>
    public enum Drum
    {
        Kick,
        Snare,
        GhostSnare,
        ClosedHat,
        OpenHat,
        Ride,
        Crash,
        Rim,
        Brush,
        Shaker,
        TomHigh,
        TomMid,
        TomLow
    }

    /// <summary>
    /// One drum beat per style: which drums play on each eighth note of a bar. All written for this game.
    /// Each lane is eight characters, one per eighth note: 'X' loud, 'x' normal, 'o' soft, '.' nothing.
    /// </summary>
    public sealed class DrumBeat
    {
        public (Drum drum, string hits)[] Lanes;
        /// <summary>Crash on the first beat every this many bars (0 = never).</summary>
        public int CrashEvery;
        /// <summary>A tom fill on the second half of every this many'th bar (0 = never).</summary>
        public int FillEvery;
        public string Description;

        public static DrumBeat For(Genre genre)
        {
            switch (genre)
            {
                case Genre.Pop: return Pop;
                case Genre.Rock: return Rock;
                case Genre.Blues: return Blues;
                default: return Folk;
            }
        }

        // Folk: soft brushes swishing every eighth, a gentle kick on 1 and 3, and a rim click on 2 and 4.
        public static readonly DrumBeat Folk = new DrumBeat
        {
            Description = "Soft brushes, a gentle kick and a rim click",
            Lanes = new[]
            {
                (Drum.Kick,   "x...o..."),
                (Drum.Rim,    "..x...x."),
                (Drum.Brush,  "xoxoxoxo"),
                (Drum.Shaker, ".o.o.o.o"),
            },
        };

        // Pop: a bouncy backbeat, busy closed hi-hats with an open hat to lead into the next bar.
        public static readonly DrumBeat Pop = new DrumBeat
        {
            Description = "Bouncy backbeat and bright hi-hats",
            CrashEvery = 4,
            Lanes = new[]
            {
                (Drum.Kick,      "X..xx..."),
                (Drum.Snare,     "..X...X."),
                (Drum.ClosedHat, "xoxoxox."),
                (Drum.OpenHat,   ".......x"),
            },
        };

        // Rock: driving kick and a big snare on 2 and 4, eighth-note hats, crashes and tom fills.
        public static readonly DrumBeat Rock = new DrumBeat
        {
            Description = "Driving kick, big snare, crashes and fills",
            CrashEvery = 4,
            FillEvery = 8,
            Lanes = new[]
            {
                (Drum.Kick,      "X...xx.."),
                (Drum.Snare,     "..X...X."),
                (Drum.ClosedHat, "XxXxXxXx"),
            },
        };

        // Blues: a swinging shuffle on the ride, feathered kick on every beat, backbeat snare with a ghost note.
        public static readonly DrumBeat Blues = new DrumBeat
        {
            Description = "A swinging shuffle on the ride cymbal",
            Lanes = new[]
            {
                (Drum.Ride,       "x.xxx.xx"),
                (Drum.Kick,       "o.o.o.o."),
                (Drum.Snare,      "..x...x."),
                (Drum.GhostSnare, ".....o.o"),
                (Drum.ClosedHat,  "..o...o."),
            },
        };
    }

    /// <summary>
    /// A small drum machine for the audio thread: each hit is synthesised sample by sample from sine waves and
    /// noise. Used by GuitarSynth when the busker plays drums.
    /// </summary>
    public sealed class DrumKit
    {
        sealed class Hit
        {
            public bool Active;
            public Drum Drum;
            public float T;          // seconds since the hit
            public float Delay;      // samples to wait before it starts
            public float Amp, Pan;
            public bool IsEffect;
            public float Phase, Phase2, Phase3;
            public float Lp, PrevNoise;
        }

        const int MaxHits = 32;
        readonly Hit[] _hits = new Hit[MaxHits];
        readonly int _sampleRate;
        readonly float _dt;
        uint _rng = 987654u;

        public DrumKit(int sampleRate)
        {
            _sampleRate = sampleRate;
            _dt = 1f / sampleRate;
            for (int i = 0; i < MaxHits; i++) _hits[i] = new Hit();
        }

        /// <summary>Starts a drum hit (optionally after a delay in seconds).</summary>
        public void Play(Drum drum, float amp, float pan, bool isEffect, float delaySeconds = 0f)
        {
            Hit hit = null;
            float oldest = -1f;
            foreach (var h in _hits)
            {
                if (!h.Active) { hit = h; break; }
                if (h.T > oldest) { oldest = h.T; hit = h; }
            }
            // A new hat chokes the open one (like a real hi-hat closing).
            if (drum == Drum.ClosedHat)
                foreach (var h in _hits)
                    if (h.Active && h.Drum == Drum.OpenHat && h.Delay <= 0f) h.Amp *= 0.15f;
            hit.Active = true;
            hit.Drum = drum;
            hit.T = 0f;
            hit.Delay = delaySeconds * _sampleRate;
            hit.Amp = amp;
            hit.Pan = pan;
            hit.IsEffect = isEffect;
            hit.Phase = hit.Phase2 = hit.Phase3 = 0f;
            hit.Lp = hit.PrevNoise = 0f;
        }

        /// <summary>Adds one sample of every sounding drum to the music and effects mixes.</summary>
        public void Mix(ref float musicL, ref float musicR, ref float fxL, ref float fxR)
        {
            for (int i = 0; i < MaxHits; i++)
            {
                var h = _hits[i];
                if (!h.Active) continue;
                if (h.Delay > 0f) { h.Delay -= 1f; continue; }
                float s = Sample(h);
                h.T += _dt;
                if (h.T > Length(h.Drum)) { h.Active = false; continue; }
                s *= h.Amp;
                if (h.IsEffect) { fxL += s * (1f - h.Pan); fxR += s * h.Pan; }
                else { musicL += s * (1f - h.Pan); musicR += s * h.Pan; }
            }
        }

        static float Length(Drum d)
        {
            switch (d)
            {
                case Drum.Crash: return 1.6f;
                case Drum.Ride: return 1.0f;
                case Drum.OpenHat: return 0.45f;
                case Drum.Kick: case Drum.TomHigh: case Drum.TomMid: case Drum.TomLow: return 0.5f;
                case Drum.Snare: case Drum.GhostSnare: return 0.3f;
                case Drum.Brush: return 0.25f;
                case Drum.ClosedHat: return 0.09f;
                case Drum.Shaker: return 0.1f;
                default: return 0.06f; // rim
            }
        }

        float Noise() { _rng ^= _rng << 13; _rng ^= _rng >> 17; _rng ^= _rng << 5; return (_rng & 0xFFFFFF) / 8388608f - 1f; }

        /// <summary>Noise with the lows taken out: the sizzle of cymbals and hats.</summary>
        float HighNoise(Hit h)
        {
            float n = Noise();
            float hp = n - h.PrevNoise;
            h.PrevNoise = n;
            return hp * 0.5f;
        }

        float Sine(ref float phase, float freq)
        {
            phase += 6.2831853f * freq * _dt;
            if (phase > 6.2831853f) phase -= 6.2831853f;
            return Mathf.Sin(phase);
        }

        float Sample(Hit h)
        {
            float t = h.T;
            switch (h.Drum)
            {
                case Drum.Kick:
                {
                    // A thump: a sine that drops quickly in pitch, plus a tiny click at the start.
                    float f = 48f + 110f * Mathf.Exp(-t / 0.03f);
                    return Sine(ref h.Phase, f) * Mathf.Exp(-t / 0.22f) * 0.95f + Noise() * Mathf.Exp(-t / 0.002f) * 0.2f;
                }
                case Drum.Snare:
                case Drum.GhostSnare:
                {
                    // The drum's body (two tones) and the rattle of the snares (bright noise).
                    float body = (Sine(ref h.Phase, 185f) + 0.5f * Sine(ref h.Phase2, 330f)) * Mathf.Exp(-t / 0.05f) * 0.4f;
                    float rattle = (HighNoise(h) * 1.3f + Noise() * 0.25f) * Mathf.Exp(-t / 0.11f);
                    return (body + rattle) * 0.75f;
                }
                case Drum.ClosedHat:
                    return HighNoise(h) * Mathf.Exp(-t / 0.022f) * 0.55f;
                case Drum.OpenHat:
                    return HighNoise(h) * Mathf.Exp(-t / 0.16f) * 0.45f;
                case Drum.Ride:
                {
                    // A ping (two bell-like partials) over a soft wash.
                    float ping = (Sine(ref h.Phase, 3150f) + 0.6f * Sine(ref h.Phase2, 4720f) + 0.4f * Sine(ref h.Phase3, 6890f)) * Mathf.Exp(-t / 0.35f) * 0.09f;
                    return ping + HighNoise(h) * Mathf.Exp(-t / 0.4f) * 0.16f;
                }
                case Drum.Crash:
                    return (HighNoise(h) * 0.8f + Noise() * 0.12f) * Mathf.Exp(-t / 0.55f) * (1f - Mathf.Exp(-t / 0.003f)) * 0.55f;
                case Drum.Rim:
                    return (Sine(ref h.Phase, 1650f) * 0.7f + HighNoise(h) * 0.5f) * Mathf.Exp(-t / 0.009f) * 0.6f;
                case Drum.Brush:
                {
                    // A soft swish: filtered noise that swells briefly, then fades.
                    float n = Noise();
                    h.Lp += (n - h.Lp) * 0.35f;
                    float env = (1f - Mathf.Exp(-t / 0.012f)) * Mathf.Exp(-t / 0.08f);
                    return (h.Lp - HighNoise(h) * 0.3f) * env * 0.45f;
                }
                case Drum.Shaker:
                {
                    float env = (1f - Mathf.Exp(-t / 0.01f)) * Mathf.Exp(-t / 0.03f);
                    return HighNoise(h) * env * 0.5f;
                }
                default:
                {
                    // Toms: a sine with a little pitch bend down and some skin noise.
                    float baseF = h.Drum == Drum.TomHigh ? 210f : h.Drum == Drum.TomMid ? 160f : 115f;
                    float f = baseF * (1f + 0.45f * Mathf.Exp(-t / 0.025f));
                    return (Sine(ref h.Phase, f) * Mathf.Exp(-t / 0.2f) + Noise() * Mathf.Exp(-t / 0.01f) * 0.15f) * 0.8f;
                }
            }
        }

        /// <summary>Plays one eighth-note step of a style's beat.</summary>
        public void PlayStep(DrumBeat beat, int step, int bar)
        {
            foreach (var (drum, hits) in beat.Lanes)
            {
                char c = hits[step % hits.Length];
                if (c == '.') continue;
                float amp = c == 'X' ? 1f : c == 'x' ? 0.75f : 0.4f;
                Play(drum, amp, PanOf(drum), false);
            }
            if (beat.CrashEvery > 0 && step == 0 && bar % beat.CrashEvery == 0) Play(Drum.Crash, 0.8f, 0.7f, false);
            // A tom fill rolling down the kit over the last half of the bar.
            if (beat.FillEvery > 0 && bar % beat.FillEvery == beat.FillEvery - 1 && step >= 4)
            {
                Drum[] fill = { Drum.TomHigh, Drum.TomMid, Drum.TomLow, Drum.TomLow };
                Play(fill[step - 4], 0.8f, PanOf(fill[step - 4]), false);
            }
        }

        public static float PanOf(Drum d)
        {
            switch (d)
            {
                case Drum.ClosedHat: case Drum.OpenHat: case Drum.Shaker: return 0.35f;
                case Drum.Ride: case Drum.Crash: return 0.68f;
                case Drum.TomHigh: return 0.42f;
                case Drum.TomMid: return 0.55f;
                case Drum.TomLow: return 0.68f;
                case Drum.Snare: case Drum.GhostSnare: case Drum.Rim: case Drum.Brush: return 0.45f;
                default: return 0.5f;
            }
        }
    }
}
