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
            public float SvLow, SvBand; // band-pass filter state (for crisp, tuned noise)
            public float SvLow2, SvBand2; // a second band-pass (the cymbal's metal)
            public readonly float[] Partials = new float[CymbalOsc.Length]; // a cymbal's oscillator phases (0-1)
        }

        // A cymbal's metal: six square waves at clashing, unrelated pitches (Hz), like classic drum machines.
        static readonly float[] CymbalOsc = { 205.3f, 304.4f, 369.6f, 522.7f, 540f, 800f };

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
            _musicVerb = new Reverb(sampleRate);
            _fxVerb = new Reverb(sampleRate);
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
            hit.SvLow = hit.SvBand = hit.SvLow2 = hit.SvBand2 = 0f;
            for (int i = 0; i < hit.Partials.Length; i++) hit.Partials[i] = (i * 0.37f) % 1f;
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
                if (h.Drum == Drum.Crash) (h.IsEffect ? _fxVerb : _musicVerb).Send += s;
            }
            // The crash's reverb tails (they keep ringing after the hit itself has ended).
            _musicVerb.Process(ref musicL, ref musicR);
            _fxVerb.Process(ref fxL, ref fxR);
        }

        readonly Reverb _musicVerb, _fxVerb;

        float[] _crashSample;

        /// <summary>
        /// Use a recorded crash cymbal (mono, already at the kit's sample rate) for every crash,
        /// in place of the synthesised one. Null goes back to the synthesised crash.
        /// </summary>
        public void SetCrashSample(float[] samples) => _crashSample = samples;

        /// <summary>
        /// A small room reverb (four damped feedback delays into two all-pass diffusers, per side), used on the crash.
        /// </summary>
        sealed class Reverb
        {
            public float Send; // input for this sample, cleared after each Process
            const float Wet = 0.55f, Feedback = 0.86f, Damping = 0.3f;
            readonly float[][] _combs, _allpasses;
            readonly int[] _combPos, _allpassPos;
            readonly float[] _combLp;

            public Reverb(int sampleRate)
            {
                // Freeverb-style delay lengths (at 44.1 kHz), the right side a little longer for width.
                int[] comb = { 1116, 1188, 1277, 1356, 1139, 1211, 1300, 1379 };
                int[] ap = { 556, 441, 579, 464 };
                float k = sampleRate / 44100f;
                _combs = new float[comb.Length][];
                for (int i = 0; i < comb.Length; i++) _combs[i] = new float[Mathf.Max(1, Mathf.RoundToInt(comb[i] * k))];
                _allpasses = new float[ap.Length][];
                for (int i = 0; i < ap.Length; i++) _allpasses[i] = new float[Mathf.Max(1, Mathf.RoundToInt(ap[i] * k))];
                _combPos = new int[comb.Length];
                _allpassPos = new int[ap.Length];
                _combLp = new float[comb.Length];
            }

            public void Process(ref float left, ref float right)
            {
                float input = Send * 0.12f;
                Send = 0f;
                left += Side(input, 0) * Wet;
                right += Side(input, 1) * Wet;
            }

            float Side(float input, int side)
            {
                float sum = 0f;
                for (int c = side * 4; c < side * 4 + 4; c++)
                {
                    var buf = _combs[c];
                    int p = _combPos[c];
                    float y = buf[p];
                    _combLp[c] = y + (_combLp[c] - y) * Damping;
                    buf[p] = input + _combLp[c] * Feedback;
                    _combPos[c] = p + 1 == buf.Length ? 0 : p + 1;
                    sum += y;
                }
                for (int a = side * 2; a < side * 2 + 2; a++)
                {
                    var buf = _allpasses[a];
                    int p = _allpassPos[a];
                    float b = buf[p];
                    float y = b - sum;
                    buf[p] = sum + b * 0.5f;
                    _allpassPos[a] = p + 1 == buf.Length ? 0 : p + 1;
                    sum = y;
                }
                return sum;
            }
        }

        float Length(Drum d)
        {
            switch (d)
            {
                case Drum.Crash: return _crashSample != null ? _crashSample.Length * _dt : 2f;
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

        /// <summary>
        /// Noise through a band-pass filter centred on `freq`: a tuned sizzle (snare wires, hats, cymbals) rather
        /// than raw white noise, which sounds like static.
        /// </summary>
        float BandNoise(Hit h, float freq, float damping) => Svf(ref h.SvLow, ref h.SvBand, Noise(), freq, damping);

        /// <summary>A band-pass filter step on any signal (state passed in).</summary>
        float Svf(ref float low, ref float band, float input, float freq, float damping)
        {
            // Run twice per sample (2x oversampled): a single pass goes unstable for high, wide bands and
            // turns into a whistle at the top of the range instead of the tuned sizzle we want.
            float f = 2f * Mathf.Sin(3.14159265f * Mathf.Min(freq, _sampleRate * 0.4f) * _dt * 0.5f);
            for (int pass = 0; pass < 2; pass++)
            {
                low += f * band;
                float high = input - low - damping * band;
                band += f * high;
            }
            return band;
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
                    // A crisp crack: the stick's click, the drum's body (a tone that drops a little in pitch) and
                    // the snare wires (noise tuned around 4.5 kHz, short, so fast rolls stay clear, not hissy).
                    bool ghost = h.Drum == Drum.GhostSnare;
                    float click = Noise() * Mathf.Exp(-t / 0.0012f) * 0.35f;
                    float body = (Sine(ref h.Phase, 180f * (1f + 0.3f * Mathf.Exp(-t / 0.008f))) + 0.4f * Sine(ref h.Phase2, 335f))
                                 * Mathf.Exp(-t / (ghost ? 0.035f : 0.06f)) * 0.5f;
                    float wires = BandNoise(h, 4500f, 0.7f) * 1.5f * Mathf.Exp(-t / (ghost ? 0.035f : 0.075f));
                    return (click + body + wires) * 0.8f;
                }
                case Drum.ClosedHat:
                    return (BandNoise(h, 9000f, 0.6f) * 1.4f + HighNoise(h) * 0.25f) * Mathf.Exp(-t / 0.02f) * 0.5f;
                case Drum.OpenHat:
                    return (BandNoise(h, 8500f, 0.6f) * 1.2f + HighNoise(h) * 0.25f) * Mathf.Exp(-t / 0.15f) * 0.42f;
                case Drum.Ride:
                {
                    // A ping (two bell-like partials) over a soft wash.
                    float ping = (Sine(ref h.Phase, 3150f) + 0.6f * Sine(ref h.Phase2, 4720f) + 0.4f * Sine(ref h.Phase3, 6890f)) * Mathf.Exp(-t / 0.35f) * 0.09f;
                    return ping + BandNoise(h, 8000f, 0.8f) * Mathf.Exp(-t / 0.4f) * 0.14f;
                }
                case Drum.Crash:
                {
                    if (_crashSample != null)
                    {
                        // A recorded crash cymbal (see Audio/SFX/Resources/CREDITS.md).
                        int i = (int)(t * _sampleRate + 0.5f);
                        return i < _crashSample.Length ? _crashSample[i] * 0.8f : 0f;
                    }
                    // A real cymbal is a dense clash of hundreds of out-of-tune overtones, so dense it's almost
                    // noise. Six square waves at clashing pitches (their harmonics pile up into that metallic
                    // hash), band-passed high, over a bright noise wash; a sharp splash at the hit, then a long
                    // shimmering decay that Mix also sends through a reverb.
                    float metal = 0f;
                    for (int i = 0; i < CymbalOsc.Length; i++)
                    {
                        h.Partials[i] += CymbalOsc[i] * _dt;
                        if (h.Partials[i] >= 1f) h.Partials[i] -= 1f;
                        metal += h.Partials[i] < 0.5f ? 1f : -1f;
                    }
                    metal = Svf(ref h.SvLow2, ref h.SvBand2, metal, 7200f, 0.9f);
                    float wash = BandNoise(h, 9500f, 1.0f);
                    float env = Mathf.Exp(-t / 0.07f) * 0.55f + Mathf.Exp(-t / 0.85f) * 0.45f;
                    float attack = 1f - Mathf.Exp(-t / 0.0005f);
                    // Two gentle low-pass poles take the harsh fizz off the very top (above about 12 kHz).
                    float x = metal * 0.16f + wash * 0.9f;
                    h.Lp += (x - h.Lp) * 0.75f;
                    h.PrevNoise += (h.Lp - h.PrevNoise) * 0.75f;
                    return h.PrevNoise * env * attack * 1.5f;
                }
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
                    return BandNoise(h, 7000f, 0.7f) * env * 0.6f;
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
        public void PlayStep(DrumBeat beat, int step, int bar, System.Func<Drum, bool> isOn = null)
        {
            bool On(Drum d) => isOn == null || isOn(d);
            foreach (var (drum, hits) in beat.Lanes)
            {
                char c = hits[step % hits.Length];
                if (c == '.' || !On(drum)) continue;
                float amp = c == 'X' ? 1f : c == 'x' ? 0.75f : 0.4f;
                Play(drum, amp, PanOf(drum), false);
            }
            if (beat.CrashEvery > 0 && step == 0 && bar % beat.CrashEvery == 0 && On(Drum.Crash)) Play(Drum.Crash, 0.8f, 0.7f, false);
            // A tom fill rolling down the kit over the last half of the bar.
            if (beat.FillEvery > 0 && bar % beat.FillEvery == beat.FillEvery - 1 && step >= 4 && On(Drum.TomHigh))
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
