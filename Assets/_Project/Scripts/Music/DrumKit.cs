using UnityEngine;

namespace MusicWorld.Music
{
    /// <summary>What the busker plays: chosen at the start of the game.</summary>
    public enum Instrument
    {
        Guitar,
        Drums,
        Bass, // (new ones go on the end, so the numbers in old saves still mean the same)
        Keyboard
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
            public readonly float[] BandLow = new float[CrashBandFreq.Length];  // the crash's band-pass filters
            public readonly float[] BandBand = new float[CrashBandFreq.Length];
            public readonly float[] BandLow2 = new float[CrashBandFreq.Length]; // a second stage, for steeper bands
            public readonly float[] BandBand2 = new float[CrashBandFreq.Length];
            public readonly float[] Partials = new float[CrashPartials.Length]; // phases of the crash's ringing tones
        }

        // The synthesised crash, modelled on a recorded crash cymbal (the CC0 sample in Audio/SFX/Resources):
        // its sound was split into twelve frequency bands and each band's level, swell and fade measured.
        // The synth plays noise through the same twelve bands with those shapes, plus the recording's strongest
        // ringing tones (the clashing, slightly-detuned pairs are what make it shimmer).
        static readonly float[] CrashBandFreq = { 229f, 495f, 877f, 1327f, 1918f, 2713f, 3709f, 4907f, 6350f, 8139f, 10419f, 13524f };
        static readonly float[] CrashBandDamping = { 0.87f, 0.71f, 0.46f, 0.38f, 0.36f, 0.33f, 0.30f, 0.26f, 0.25f, 0.25f, 0.25f, 0.27f };
        static readonly float[] CrashBandGain = { 2.711f, 0.737f, 1.370f, 0.846f, 0.977f, 0.862f, 1.523f, 0.813f, 1.282f, 0.373f, 0.506f, 0.027f };
        static readonly float[] CrashBandRise = { 0.002f, 0.013f, 0.112f, 0.021f, 0.021f, 0.017f, 0.055f, 0.029f, 0.019f, 0.004f, 0.002f, 0.001f };
        static readonly float[] CrashBandDecay = { 0.050f, 0.382f, 0.261f, 0.341f, 0.318f, 0.323f, 0.248f, 0.287f, 0.095f, 0.263f, 0.042f, 0.028f };
        static readonly float[] CrashPartials = { 1265f, 1783f, 1880f, 1897f, 1929f, 2448f, 2468f, 2617f, 3173f, 3402f, 3462f, 3725f, 3771f, 4382f, 5146f, 6243f };
        static readonly float[] CrashPartialLevel = { 0.46f, 0.36f, 0.48f, 0.43f, 0.37f, 0.33f, 0.39f, 0.45f, 0.42f, 0.51f, 0.81f, 0.49f, 0.47f, 0.54f, 0.51f, 0.39f };
        const float CrashSplash = 0.12f, CrashNoiseGain = 1f, CrashToneGain = 0.02f, CrashGain = 1f;
        readonly float[] _crashBandCoef = new float[CrashBandFreq.Length];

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
            for (int i = 0; i < CrashBandFreq.Length; i++)
                _crashBandCoef[i] = 2f * Mathf.Sin(3.14159265f * Mathf.Min(CrashBandFreq[i], sampleRate * 0.4f) / sampleRate * 0.5f);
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
            hit.SvLow = hit.SvBand = 0f;
            System.Array.Clear(hit.BandLow, 0, hit.BandLow.Length);
            System.Array.Clear(hit.BandBand, 0, hit.BandBand.Length);
            System.Array.Clear(hit.BandLow2, 0, hit.BandLow2.Length);
            System.Array.Clear(hit.BandBand2, 0, hit.BandBand2.Length);
            for (int i = 0; i < hit.Partials.Length; i++) hit.Partials[i] = i * 2.4f; // spread start phases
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
                    // Synthesised from the recording's measurements: twelve bands of noise, each swelling in and
                    // fading at its own rate (the top fizz goes first, the 3-5 kHz body rings longest), plus the
                    // recording's ringing tones.
                    float n = Noise();
                    float sum = 0f;
                    for (int i = 0; i < CrashBandFreq.Length; i++)
                    {
                        float f = _crashBandCoef[i], q = CrashBandDamping[i];
                        // Two band-pass stages in a row (each run twice per sample for stability), so each band's
                        // edges are steep and the long-ringing middle doesn't spill into the quickly-fading top.
                        for (int pass = 0; pass < 2; pass++)
                        {
                            h.BandLow[i] += f * h.BandBand[i];
                            float high = n - h.BandLow[i] - q * h.BandBand[i];
                            h.BandBand[i] += f * high;
                            float x = h.BandBand[i] * q;
                            h.BandLow2[i] += f * h.BandBand2[i];
                            float high2 = x - h.BandLow2[i] - q * h.BandBand2[i];
                            h.BandBand2[i] += f * high2;
                        }
                        float env = (1f - Mathf.Exp(-t / CrashBandRise[i])) * Mathf.Exp(-t / CrashBandDecay[i]);
                        sum += h.BandBand2[i] * q * CrashBandGain[i] * env;
                    }
                    // The stick's bright splash right at the hit (the very top of the recording, gone in a blink).
                    sum += HighNoise(h) * CrashSplash * Mathf.Exp(-t / 0.012f);
                    float tones = 0f;
                    float toneEnv = (1f - Mathf.Exp(-t / 0.02f)) * Mathf.Exp(-t / 0.35f);
                    for (int i = 0; i < CrashPartials.Length; i++)
                        tones += Sine(ref h.Partials[i], CrashPartials[i]) * CrashPartialLevel[i];
                    return (sum * CrashNoiseGain + tones * toneEnv * CrashToneGain) * CrashGain;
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

        /// <summary>Which hand plays a drum: 1 the left (snare side), 2 the right (hi-hat and cymbals), 0 a foot.</summary>
        public static int HandOf(Drum d)
        {
            switch (d)
            {
                case Drum.Kick: return 0;
                case Drum.ClosedHat: case Drum.OpenHat: case Drum.Ride: case Drum.Crash: case Drum.Shaker: return 2;
                default: return 1;
            }
        }

        /// <summary>Plays one eighth-note step of a style's beat. Returns which hands played (bit 1 left, bit 2 right).</summary>
        public int PlayStep(DrumBeat beat, int step, int bar, System.Func<Drum, bool> isOn = null)
        {
            bool On(Drum d) => isOn == null || isOn(d);
            int hands = 0;
            foreach (var (drum, hits) in beat.Lanes)
            {
                char c = hits[step % hits.Length];
                if (c == '.' || !On(drum)) continue;
                float amp = c == 'X' ? 1f : c == 'x' ? 0.75f : 0.4f;
                Play(drum, amp, PanOf(drum), false);
                hands |= HandOf(drum);
            }
            if (beat.CrashEvery > 0 && step == 0 && bar % beat.CrashEvery == 0 && On(Drum.Crash)) { Play(Drum.Crash, 0.8f, 0.7f, false); hands |= 2; }
            // A tom fill rolling down the kit over the last half of the bar.
            if (beat.FillEvery > 0 && bar % beat.FillEvery == beat.FillEvery - 1 && step >= 4 && On(Drum.TomHigh))
            {
                Drum[] fill = { Drum.TomHigh, Drum.TomMid, Drum.TomLow, Drum.TomLow };
                Play(fill[step - 4], 0.8f, PanOf(fill[step - 4]), false);
                hands |= step % 2 == 0 ? 1 : 2; // fills go hand to hand
            }
            return hands;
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
