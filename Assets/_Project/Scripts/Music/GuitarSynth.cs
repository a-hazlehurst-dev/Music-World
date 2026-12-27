using System.Collections.Concurrent;
using UnityEngine;

namespace MusicWorld.Music
{
    /// <summary>
    /// A small acoustic guitar made of code. Every string is a Karplus-Strong plucked-string
    /// model, so there are no audio files and nothing copyrighted: the backing music for
    /// each genre (see GenreStyle) is played live by a step sequencer, and the busker's note
    /// attacks add melody notes on top.
    ///
    /// Audio is generated on Unity's audio thread in OnAudioFilterRead. The main thread only
    /// sets a few volatile fields and queues melody requests.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class GuitarSynth : MonoBehaviour
    {
        public static GuitarSynth Instance { get; private set; }

        [Range(0f, 1f)] public float volume = 0.6f;

        const string MusicOnKey = "MusicWorld.MusicOn";
        const string EffectsOnKey = "MusicWorld.EffectsOn";

        /// <summary>Backing music (the genre's chords and rhythm) on/off, remembered between sessions.</summary>
        public bool MusicOn
        {
            get => _musicOn;
            set
            {
                _musicOn = value;
                PlayerPrefs.SetInt(MusicOnKey, value ? 1 : 0);
            }
        }

        /// <summary>Attack sounds (melody notes, crit flourishes, Power Chord) on/off, remembered between sessions.</summary>
        public bool EffectsOn
        {
            get => _effectsOn;
            set
            {
                _effectsOn = value;
                PlayerPrefs.SetInt(EffectsOnKey, value ? 1 : 0);
            }
        }

        // ---- Each sound on or off (Options > Each sound), to pick out what's playing ----
        public enum SoundPart
        {
            BackingGuitar, BeatKick, BeatSnare, BeatHats, BeatCymbals, BeatToms, BeatPercussion,
            AttackNotes, Crits, PowerSkill, ChainSkill, Flam, Coins
        }
        public static readonly SoundPart[] AllParts = (SoundPart[])System.Enum.GetValues(typeof(SoundPart));
        readonly bool[] _partOn = BuildPartFlags();

        static bool[] BuildPartFlags()
        {
            var on = new bool[AllParts.Length];
            for (int i = 0; i < on.Length; i++) on[i] = true;
            return on;
        }

        public bool IsOn(SoundPart part) => _partOn[(int)part];

        public void SetOn(SoundPart part, bool on)
        {
            _partOn[(int)part] = on;
            PlayerPrefs.SetInt("MusicWorld.Sound." + part, on ? 1 : 0);
        }

        void LoadPartFlags()
        {
            foreach (var part in AllParts) _partOn[(int)part] = PlayerPrefs.GetInt("MusicWorld.Sound." + part, 1) == 1;
        }

        /// <summary>Which switch a drum of the backing beat belongs to.</summary>
        public static SoundPart BeatPartOf(Drum d)
        {
            switch (d)
            {
                case Drum.Kick: return SoundPart.BeatKick;
                case Drum.Snare: case Drum.GhostSnare: return SoundPart.BeatSnare;
                case Drum.ClosedHat: case Drum.OpenHat: return SoundPart.BeatHats;
                case Drum.Ride: case Drum.Crash: return SoundPart.BeatCymbals;
                case Drum.TomHigh: case Drum.TomMid: case Drum.TomLow: return SoundPart.BeatToms;
                default: return SoundPart.BeatPercussion;
            }
        }

        bool BeatDrumOn(Drum d) => IsOn(BeatPartOf(d));
        System.Func<Drum, bool> _beatDrumOn; // (cached, so the audio thread doesn't allocate)

        const string SoundOnKey = "MusicWorld.SoundOn";
        const string MasterVolumeKey = "MusicWorld.MasterVolume";
        const string MusicVolumeKey = "MusicWorld.MusicVolume";
        const string EffectsVolumeKey = "MusicWorld.EffectsVolume";

        /// <summary>All sound on/off (the master switch), remembered between sessions.</summary>
        public bool SoundOn
        {
            get => _soundOn;
            set { _soundOn = value; PlayerPrefs.SetInt(SoundOnKey, value ? 1 : 0); }
        }

        /// <summary>Master volume, 0-1, remembered between sessions.</summary>
        public float MasterVolume
        {
            get => _masterVolume;
            set { _masterVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MasterVolumeKey, _masterVolume); }
        }

        /// <summary>Backing music volume, 0-1, remembered between sessions.</summary>
        public float MusicVolume
        {
            get => _musicVolume;
            set { _musicVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume); }
        }

        /// <summary>Sound effects (attack notes, crits, Power Chord) volume, 0-1, remembered between sessions.</summary>
        public float EffectsVolume
        {
            get => _effectsVolume;
            set { _effectsVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(EffectsVolumeKey, _effectsVolume); }
        }

        volatile bool _musicOn = true;
        volatile bool _effectsOn = true;
        volatile bool _soundOn = true;
        volatile float _masterVolume = 1f, _musicVolume = 0.8f, _effectsVolume = 0.8f;

        // ---- Shared with the audio thread ----
        volatile int _requestedGenre;
        volatile int _instrument; // which Instrument
        volatile bool _playing;
        readonly ConcurrentQueue<int> _melodyRequests = new ConcurrentQueue<int>(); // 0 note, 1 crit, 2 power chord

        // ---- Audio-thread state ----
        const int MaxVoices = 64;      // pool size
        const int MaxSounding = 40;    // beyond this, the oldest notes fade out
        const float AttackSeconds = 0.002f;
        const float ReleaseSeconds = 0.03f;
        const float MaxRingSeconds = 2.5f;
        const int MaxPending = 64;
        const int MaxDelay = 4096;    // (long enough for a bass's lowest string at 96 kHz)

        sealed class Voice
        {
            public readonly float[] Buffer = new float[MaxDelay];
            public int Length;
            public int Index;
            public float Decay;
            public float Gain;
            public float Pan; // 0 left .. 1 right
            public bool Active;
            public bool Releasing;
            public bool IsEffect; // attack sound rather than backing music
            public float Env;   // 0..1 envelope: short fade-in on pluck, short fade-out on release
            public float Age;
            public float Ring;  // how long it may sound before it's let go (samples)
            public bool Bass;   // a bass guitar's string
            // A keyboard note is a pair of sine waves instead of a string.
            public bool Keys;
            public float Phase, PhaseStep, Level, Fade, Bright, BrightFade;
        }

        struct PendingNote
        {
            public long Time;
            public int Midi;
            public float Velocity;
            public float Decay;
            public float Brightness;
            public float Pan;
            public bool IsEffect;
            public bool Bass;
            public float Gain;       // the part's own volume
            public float KeySeconds; // a keyboard note, held this long (0: a plucked string)
        }

        readonly Voice[] _voices = new Voice[MaxVoices];
        readonly PendingNote[] _pending = new PendingNote[MaxPending];
        int _pendingCount;

        int _sampleRate = 48000;
        DrumKit _drums;
        bool Drums => _instrument == (int)Instrument.Drums;
        bool Bass => _instrument == (int)Instrument.Bass;
        bool Keyboard => _instrument == (int)Instrument.Keyboard;
        long _sampleClock;
        long _nextStepTime;
        int _step;
        volatile int _beatStrokes;

        /// <summary>
        /// Drums: the backing beat's latest stroke, for the busker's sticks to follow. The top bits count strokes
        /// (so a change means a new one); bit 1 is the left hand, bit 2 the right.
        /// </summary>
        public int BeatStrokes => _beatStrokes;

        // ---- Drums: the busker's counted hits land on the beat of the bar ----
        // The game arms a hit when the busker is ready; the audio thread plays it on the next beat of the backing
        // bar (or the next eighth, for very fast sticks) and counts it, and the game then throws the bomb.
        volatile int _armedHit;     // 0 none, 1 on the next beat, 2 on the next eighth
        volatile int _drumHits;     // counted hits played so far
        volatile int _lastHitBeat;  // where the last one fell: 1-4, or 0 for an "and" (off-beat eighth)
        volatile int _steps;        // sequencer steps so far (to tell whether the beat is running)
        volatile int _armedLateSamples;  // a low-level drummer's slip: the armed hit lands this late
        volatile int _lastHitLate;       // 1 if the last counted hit missed the beat
        long _lateHitAt = -1;            // when a late hit sounds (audio thread)
        int _lateHitBeat;
        /// <param name="lateSeconds">0 for a hit right on the beat; more and it drags behind it (a miss).</param>
        public void ArmDrumHit(bool eighthsToo, float lateSeconds = 0f)
        {
            _armedLateSamples = Mathf.Max(0, Mathf.RoundToInt(lateSeconds * _sampleRate));
            _armedHit = eighthsToo ? 2 : 1;
        }
        /// <summary>True if the last counted hit missed the beat (it came in late).</summary>
        public bool LastDrumHitMissed => _lastHitLate == 1;
        public void DisarmDrumHit() => _armedHit = 0;
        public int DrumHits => _drumHits;
        public int LastDrumHitBeat => _lastHitBeat;
        public int Steps => _steps;

        // ---- Guitar: the busker's attack notes land in time too ----
        // The game arms a note when the busker is ready; the audio thread plays it on the next sixteenth of the
        // backing (each eighth step, or halfway through it), so the wait is short, and counts it; the game then
        // fires the note at the target. Notes that land on an eighth step pick a note of the chord playing.
        volatile int _armedNote;    // 1 while a note is waiting for the next sixteenth
        volatile int _guitarNotes;  // attack notes played so far
        long _midStepAt = -1;       // halfway through the current eighth step (audio thread)
        int[] _stepChord;           // the chord under the current step
        public void ArmGuitarNote() => _armedNote = 1;
        public void DisarmGuitarNote() => _armedNote = 0;
        public int GuitarNotes => _guitarNotes;
        int _bar;
        int _activeGenre = -1;
        GenreStyle _style;
        float _master; // smoothed play/stop fade
        int _melodyPos = 3;
        uint _rng = 22222u;

        void Awake()
        {
            Instance = this;
            LoadPartFlags();
            _musicOn = PlayerPrefs.GetInt(MusicOnKey, 1) == 1;
            _effectsOn = PlayerPrefs.GetInt(EffectsOnKey, 1) == 1;
            _soundOn = PlayerPrefs.GetInt(SoundOnKey, 1) == 1;
            _masterVolume = PlayerPrefs.GetFloat(MasterVolumeKey, 1f);
            _musicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, 0.8f);
            _effectsVolume = PlayerPrefs.GetFloat(EffectsVolumeKey, 0.8f);
            _sampleRate = AudioSettings.outputSampleRate;
            for (int i = 0; i < MaxVoices; i++) _voices[i] = new Voice();
            _drums = new DrumKit(_sampleRate);
            _drums.SetCrashSample(LoadMono(CrashSamplePath, _sampleRate));

            var source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.Play(); // no clip: OnAudioFilterRead supplies the sound
        }

        /// <summary>The recorded crash cymbal, in a Resources folder (CC0, see CREDITS.md beside it).</summary>
        const string CrashSamplePath = "crash-cymbal";

        /// <summary>
        /// Loads a 16-bit PCM WAV stored in Resources as a .bytes file (so Unity keeps the raw data) and returns it
        /// as mono samples at the given rate, or null if it's missing or not a WAV we can read.
        /// </summary>
        static float[] LoadMono(string path, int sampleRate)
        {
            var asset = Resources.Load<TextAsset>(path);
            int rate = 0;
            var mono = asset != null ? ReadWav(asset.bytes, out rate) : null;
            if (mono == null)
            {
                Debug.LogWarning($"Sound '{path}' not found or unreadable in Resources: using the synthesised one.");
                return null;
            }
            if (rate == sampleRate) return mono;
            // Resample (linear) to the output rate.
            float step = (float)rate / sampleRate;
            var output = new float[Mathf.Max(1, (int)(mono.Length / step))];
            for (int i = 0; i < output.Length; i++)
            {
                float pos = i * step;
                int a = Mathf.Min((int)pos, mono.Length - 1);
                int b = Mathf.Min(a + 1, mono.Length - 1);
                output[i] = Mathf.Lerp(mono[a], mono[b], pos - a);
            }
            return output;
        }

        /// <summary>Reads a 16-bit PCM WAV file into mono samples (channels averaged).</summary>
        static float[] ReadWav(byte[] data, out int rate)
        {
            rate = 0;
            if (data == null || data.Length < 12 || data[0] != 'R' || data[1] != 'I' || data[2] != 'F' || data[3] != 'F') return null;
            int channels = 0, bits = 0;
            int pos = 12;
            while (pos + 8 <= data.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(data, pos, 4);
                int size = System.BitConverter.ToInt32(data, pos + 4);
                int body = pos + 8;
                if (id == "fmt " && size >= 16)
                {
                    channels = System.BitConverter.ToInt16(data, body + 2);
                    rate = System.BitConverter.ToInt32(data, body + 4);
                    bits = System.BitConverter.ToInt16(data, body + 14);
                }
                else if (id == "data")
                {
                    if (channels < 1 || bits != 16 || rate <= 0) return null;
                    int frames = Mathf.Min(size, data.Length - body) / (2 * channels);
                    var mono = new float[frames];
                    for (int i = 0; i < frames; i++)
                    {
                        float sum = 0f;
                        for (int c = 0; c < channels; c++)
                            sum += System.BitConverter.ToInt16(data, body + (i * channels + c) * 2) / 32768f;
                        mono[i] = sum / channels;
                    }
                    return mono;
                }
                pos = body + size + (size & 1);
            }
            return null;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // Follow the busker's instrument (picked at the start of the game).
        void Update()
        {
            _instrument = (int)MusicWorld.Core.Career.Instrument;
            _band = _onStage & ~(1 << _instrument);
        }

        int _onStage;
        /// <summary>Who's playing with the hero: a bit for each Instrument.</summary>
        public void SetBand(int instruments) => _onStage = instruments;

        volatile int _band; // the other instruments in the band, a bit for each Instrument
        bool InBand(Instrument instrument) => (_band & 1 << (int)instrument) != 0;

        /// <summary>How loud each part of the backing is when there's a band, in the order of Instrument, so that every one can be
        /// heard: they're about as loud as each other, where on their own a strummed guitar drowns out a keyboard.</summary>
        static readonly float[] FolkMix = { 1f, 2f, 1.12f, 1.4f }, PopMix = { 0.7f, 0.9f, 1.12f, 1.35f },
            RockMix = { 0.68f, 0.78f, 1.2f, 1.25f }, BluesMix = { 1.15f, 1.3f, 1.12f, 1.45f }; // guitar, drums, bass, keyboard
        float PartGain(Instrument part)
        {
            if (_band == 0) return 1f;
            var mix = (Genre)_activeGenre == Genre.Pop ? PopMix : (Genre)_activeGenre == Genre.Rock ? RockMix : (Genre)_activeGenre == Genre.Blues ? BluesMix : FolkMix;
            return mix[(int)part];
        }
        float _partGain = 1f;  // for the notes being scheduled now
        float _drumGain = 1f;

        /// <summary>One step of the style from the rest of the band, each on their own instrument's part.</summary>
        void PlayBandStep(GenreStyle style, int[] chord, int step)
        {
            if (_band == 0) return;
            if (InBand(Instrument.Drums))
            {
                int hands = _drums.PlayStep(DrumBeat.For((Genre)_activeGenre), step, _bar, _beatDrumOn ??= BeatDrumOn);
                if (hands != 0) _beatStrokes = (((_beatStrokes >> 2) + 1) << 2) | hands;
            }
            if (!IsOn(SoundPart.BackingGuitar)) return;
            if (InBand(Instrument.Guitar)) PlayStep(style, chord, style.Pattern[step % style.Pattern.Length], step);
            if (InBand(Instrument.Bass)) PlayBassStep(chord, step);
            if (InBand(Instrument.Keyboard)) PlayKeyboardStep(chord, step);
        }

        // ---- Main-thread API ----

        public void SetGenre(Genre genre) => _requestedGenre = (int)genre;
        /// <summary>The busker's instrument: the backing beat and the attack sounds follow it.</summary>
        public void SetInstrument(Instrument instrument) => _instrument = (int)instrument;
        public void SetPlaying(bool playing) => _playing = playing;
        public void PlayAttackNote() { if (IsOn(SoundPart.AttackNotes)) _melodyRequests.Enqueue(0); }
        public void PlayCritAccent() { if (IsOn(SoundPart.Crits)) _melodyRequests.Enqueue(1); }
        public void PlayPowerChord() { if (IsOn(SoundPart.PowerSkill)) _melodyRequests.Enqueue(2); }
        /// <summary>Guitar: the Chain Chord's strum (same sound as the Power Chord, its own switch).</summary>
        public void PlayChainChord() { if (IsOn(SoundPart.ChainSkill)) _melodyRequests.Enqueue(2); }
        /// <summary>Drums: the Cymbal Crash power (just the crash, with reverb; its own switch).</summary>
        public void PlayCymbalCrash() { if (IsOn(SoundPart.ChainSkill)) _melodyRequests.Enqueue(4); }
        /// <summary>A drummer's attack on count 1-4 of the bar: closed hi-hat on 1-3, open hi-hat on 4.
        /// It lands on the next eighth note of the beat, so it stays in time.</summary>
        public void PlayDrumCount(int count) { if (IsOn(SoundPart.AttackNotes)) _melodyRequests.Enqueue(10 + Mathf.Clamp(count, 1, 4)); }
        /// <summary>One hit of a Drum Roll (a tom or snare round the kit).</summary>
        public void PlayRollHit() => _melodyRequests.Enqueue(0);
        /// <summary>Drums: a flam (a soft grace stroke just before an accented one), voiced for the style.</summary>
        public void PlayFlam() { if (IsOn(SoundPart.Flam)) _melodyRequests.Enqueue(3); }
        /// <summary>Drums: a snare roll lasting this many seconds, building up, with no closing hit. Sloppiness, 0 to 1,
        /// makes the strokes uneven.</summary>
        public void PlayDrumRoll(float seconds, float sloppiness = 0f) { _rollSloppiness = Mathf.Clamp01(sloppiness); if (IsOn(SoundPart.PowerSkill)) _melodyRequests.Enqueue(1000 + Mathf.Clamp(Mathf.RoundToInt(seconds * 100f), 10, 400)); }

        // ---- Coin drop: a bright little "clink-clink" when a tip lands in the guitar case ----

        int _coinRequests; // bumped from the game thread, taken by the audio thread
        /// <summary>A tip lands in the case. On the effects mix, and it plays even between sets.</summary>
        public void PlayCoin() { if (IsOn(SoundPart.Coins)) System.Threading.Interlocked.Increment(ref _coinRequests); }

        /// <summary>One bell-like ding: a few inharmonic partials (like struck metal) dying away fast.</summary>
        struct Ding { public bool Active; public float Delay, Freq, Amp, Decay, P1, P2, P3; }
        readonly Ding[] _dings = new Ding[12];
        readonly System.Random _coinRng = new System.Random(1234);

        void StartDing(float freq, float amp, float delaySeconds)
        {
            for (int i = 0; i < _dings.Length; i++)
            {
                if (_dings[i].Active) continue;
                _dings[i] = new Ding
                {
                    Active = true, Delay = delaySeconds * _sampleRate, Freq = freq, Amp = amp,
                    Decay = Mathf.Exp(-1f / (_sampleRate * 0.11f)), // ~0.1 s ring: crisp, not a gong
                };
                return;
            }
        }

        /// <summary>Two coins: a ding, then a higher one just after, each a touch different every time.</summary>
        void TakeCoinRequests()
        {
            int n = System.Threading.Interlocked.Exchange(ref _coinRequests, 0);
            for (int k = 0; k < Mathf.Min(n, 3); k++)
            {
                float vary = 1f + ((float)_coinRng.NextDouble() - 0.5f) * 0.06f;
                float lag = k * 0.05f;
                StartDing(1975.5f * vary, 0.2f, lag);          // B6
                StartDing(2637f * vary, 0.17f, lag + 0.07f);  // E7, a fourth up: "clink-clink"
            }
        }

        float CoinSample()
        {
            float sum = 0f;
            float w = 2f * Mathf.PI / _sampleRate;
            for (int i = 0; i < _dings.Length; i++)
            {
                if (!_dings[i].Active) continue;
                ref var d = ref _dings[i];
                if (d.Delay > 0f) { d.Delay -= 1f; continue; }
                sum += d.Amp * (Mathf.Sin(d.P1) + 0.45f * Mathf.Sin(d.P2) + 0.2f * Mathf.Sin(d.P3));
                d.P1 += w * d.Freq;
                d.P2 += w * d.Freq * 2.76f;
                d.P3 += w * d.Freq * 5.4f;
                if (d.P1 > 6.2831853f) d.P1 -= 6.2831853f;
                if (d.P2 > 6.2831853f) d.P2 -= 6.2831853f;
                if (d.P3 > 6.2831853f) d.P3 -= 6.2831853f;
                d.Amp *= d.Decay;
                if (d.Amp < 0.0005f) d.Active = false;
            }
            return sum;
        }

        // ---- Audio thread ----

        void OnAudioFilterRead(float[] data, int channels)
        {
            // After a script reload during Play mode, Awake's set-up is gone: stay silent rather than throw.
            if (_drums == null || _voices == null || _voices[0] == null) { System.Array.Clear(data, 0, data.Length); return; }
            int frames = data.Length / channels;
            // Two separate mixes: the backing music and the attack effects, each with its own switch.
            // Master switch and volume, then each mix's own switch and volume.
            float master = _soundOn ? volume * _masterVolume : 0f;
            float musicVol = _musicOn ? master * _musicVolume * 1.25f : 0f;     // 0.8 default ~ the old level
            float effectsVol = _effectsOn ? master * _effectsVolume * 1.25f : 0f;
            bool playing = _playing;
            float stepFade = 1f / (_sampleRate * 0.5f);
            float attackStep = 1f / (_sampleRate * AttackSeconds);
            float releaseStep = 1f / (_sampleRate * ReleaseSeconds);

            TakeCoinRequests();
            for (int f = 0; f < frames; f++)
            {
                if (_sampleClock >= _nextStepTime) SequencerStep(playing);
                if (_midStepAt >= 0 && _sampleClock >= _midStepAt)
                {
                    _midStepAt = -1;
                    if (playing && _armedNote != 0) GuitarAttackNote(false);
                }
                if (_lateHitAt >= 0 && _sampleClock >= _lateHitAt) LateDrumHit();
                ProcessMelodyRequests(playing);
                if (_pendingCount > 0) FirePendingNotes();
                if (_rollStrokesLeft > 0 && _sampleClock >= _rollNextStroke) RollStroke();

                _master = Mathf.MoveTowards(_master, playing ? 1f : 0f, stepFade);

                float musicL = 0f, musicR = 0f, fxL = 0f, fxR = 0f;
                _drums.Mix(ref musicL, ref musicR, ref fxL, ref fxR);
                musicL *= _drumGain;
                musicR *= _drumGain;
                for (int v = 0; v < MaxVoices; v++)
                {
                    var voice = _voices[v];
                    if (!voice.Active) continue;

                    float s;
                    if (voice.Keys) s = KeySample(voice);
                    else
                    {
                        int i = voice.Index;
                        int next = i + 1 >= voice.Length ? 0 : i + 1;
                        s = voice.Buffer[i];
                        // Karplus-Strong: average two neighbours and lose a little energy each pass.
                        voice.Buffer[i] = (s + voice.Buffer[next]) * 0.5f * voice.Decay;
                        voice.Index = next;
                    }

                    // Fade in over a couple of milliseconds (no click on the pluck), and fade
                    // out smoothly when a note is released or stolen (no click on the cut).
                    if (voice.Releasing)
                    {
                        voice.Env -= releaseStep;
                        if (voice.Env <= 0f)
                        {
                            voice.Active = false;
                            continue;
                        }
                    }
                    else if (voice.Env < 1f)
                    {
                        voice.Env = Mathf.Min(1f, voice.Env + attackStep);
                    }

                    float out1 = s * voice.Gain * voice.Env;
                    if (voice.IsEffect)
                    {
                        fxL += out1 * (1f - voice.Pan);
                        fxR += out1 * voice.Pan;
                    }
                    else
                    {
                        musicL += out1 * (1f - voice.Pan);
                        musicR += out1 * voice.Pan;
                    }

                    voice.Age += 1f;
                    if (!voice.Releasing && voice.Age > voice.Ring) voice.Releasing = true;
                }

                float coin = CoinSample() * effectsVol; // not faded with the set: a tip can land as it ends
                float left = SoftClip((musicL * musicVol + fxL * effectsVol) * _master + coin);
                float right = SoftClip((musicR * musicVol + fxR * effectsVol) * _master + coin);

                int o = f * channels;
                if (channels == 1)
                {
                    data[o] = (left + right) * 0.5f;
                }
                else
                {
                    data[o] = left;
                    data[o + 1] = right;
                    for (int c = 2; c < channels; c++) data[o + c] = 0f;
                }
                _sampleClock++;
            }
        }

        void SequencerStep(bool playing)
        {
            int requested = _requestedGenre;
            if (requested != _activeGenre)
            {
                _activeGenre = requested;
                _style = GenreStyle.For((Genre)requested);
                _step = 0;
                _bar = 0;
            }

            var style = _style;
            _drumGain = PartGain(Instrument.Drums);
            float eighth = _sampleRate * 60f / style.Bpm / 2f;
            // Swing: on-beat eighths are long, off-beat ones short.
            float length = (_step % 2 == 0) ? eighth * 2f * style.Swing : eighth * 2f * (1f - style.Swing);
            _nextStepTime = _sampleClock + (long)length;

            if (playing)
            {
                PlayBandStep(style, style.Chords[_bar % style.Chords.Length], _step);
                if (Drums)
                {
                    int hands = _drums.PlayStep(DrumBeat.For((Genre)_activeGenre), _step, _bar, _beatDrumOn ??= BeatDrumOn);
                    if (hands != 0) _beatStrokes = (((_beatStrokes >> 2) + 1) << 2) | hands;
                    // An armed counted hit lands here, on the beat (1-4 of the bar), or on an "and" if allowed.
                    bool onBeat = _step % 2 == 0;
                    int armed = _armedHit;
                    if (armed == 2 || (armed == 1 && onBeat))
                    {
                        int beat = onBeat ? (_step / 2) % 4 + 1 : 0;
                        _armedHit = 0;
                        int late = _armedLateSamples;
                        if (late > 0)
                        {
                            // Missed the beat: it comes in a little late (see LateDrumHit).
                            _lateHitAt = _sampleClock + late;
                            _lateHitBeat = beat;
                        }
                        else
                        {
                            PlayCountedHit(beat, 1f);
                            _lastHitBeat = beat;
                            _lastHitLate = 0;
                            _drumHits++;
                        }
                    }
                    if (_pendingHatCount > 0)
                    {
                        bool open = _pendingHatCount == 4;
                        _drums.Play(open ? Drum.OpenHat : Drum.ClosedHat, _pendingHatCount == 1 ? 1f : 0.8f, 0.3f, true);
                        if (_pendingHatCount == 2) _drums.Play(Drum.Snare, 0.85f, 0.45f, true); // the backbeat on 2
                        _pendingHatCount = -1;
                    }
                }
                else
                {
                    var chord = style.Chords[_bar % style.Chords.Length];
                    if (IsOn(SoundPart.BackingGuitar))
                    {
                        if (Bass) PlayBassStep(chord, _step);
                        else if (Keyboard) PlayKeyboardStep(chord, _step);
                        else PlayStep(style, chord, style.Pattern[_step % style.Pattern.Length], _step);
                    }
                    _stepChord = chord;
                    if (_armedNote != 0) GuitarAttackNote(true);
                    _midStepAt = _sampleClock + (long)(length * 0.5f);
                }
            }

            _step++;
            _steps++;
            if (_step >= style.Pattern.Length)
            {
                _step = 0;
                _bar++;
            }
        }

        /// <summary>The guitarist's attack note, played now (on a sixteenth of the backing) and counted. It wanders up
        /// and down the style's scale like a melody; on an eighth step it moves to the nearest note of the chord
        /// playing, so it never clashes, and between steps it is a little softer (a passing note).</summary>
        void GuitarAttackNote(bool onStep)
        {
            _armedNote = 0;
            _guitarNotes++;
            if (!IsOn(SoundPart.AttackNotes) || _style == null) return;
            var scale = _style.MelodyScale;
            int move = (int)(NextRandom() * 5f) - 2;
            _melodyPos = Mathf.Clamp(_melodyPos + (move == 0 ? 1 : move), 0, scale.Length - 1);
            if (onStep && _stepChord != null && !InChord(scale[_melodyPos], _stepChord))
            {
                for (int d = 1; d < scale.Length; d++)
                {
                    if (_melodyPos - d >= 0 && InChord(scale[_melodyPos - d], _stepChord)) { _melodyPos -= d; break; }
                    if (_melodyPos + d < scale.Length && InChord(scale[_melodyPos + d], _stepChord)) { _melodyPos += d; break; }
                }
            }
            if (Bass) BassNote(scale[_melodyPos] - BassMelodyDrop, onStep ? 0.85f : 0.7f, true);
            else if (Keyboard) KeyNote(0, scale[_melodyPos], onStep ? 0.5f : 0.4f, 0.6f, 0.62f, true);
            else Schedule(0, scale[_melodyPos], onStep ? 0.5f : 0.4f, 0.9993f, 0.6f, 0.65f, true);
        }

        static bool InChord(int midi, int[] chord)
        {
            foreach (int c in chord) if ((c - midi) % 12 == 0) return true;
            return false;
        }

        /// <summary>A counted hit's sound: closed hat (1 accented, a snare on 2), open hat on 4, soft hat on an "and".</summary>
        void PlayCountedHit(int beat, float gain)
        {
            if (!IsOn(SoundPart.AttackNotes)) return;
            if (beat == 0) _drums.Play(Drum.ClosedHat, 0.6f * gain, 0.3f, true);
            else
            {
                _drums.Play(beat == 4 ? Drum.OpenHat : Drum.ClosedHat, (beat == 1 ? 1f : 0.8f) * gain, 0.3f, true);
                if (beat == 2) _drums.Play(Drum.Snare, 0.85f * gain, 0.45f, true); // the backbeat on 2
            }
        }

        /// <summary>A hit that missed the beat sounds now, late and a little softer.</summary>
        void LateDrumHit()
        {
            _lateHitAt = -1;
            PlayCountedHit(_lateHitBeat, 0.8f);
            _lastHitBeat = _lateHitBeat;
            _lastHitLate = 1;
            _drumHits++;
        }

        /// <summary>How far below the guitar's melody the bass plays its own: two octaves, high up its neck, so it stands
        /// out from the line underneath.</summary>
        const int BassMelodyDrop = 24;

        /// <summary>One step of the style's bass line, with the first beat of the bar leaned on.</summary>
        void PlayBassStep(int[] chord, int step)
        {
            _partGain = PartGain(Instrument.Bass);
            int note = BassGuitar.NoteAt((Genre)_activeGenre, step, LowestNote(chord));
            if (note >= 0) BassNote(note, step == 0 ? 0.8f : step % 2 == 0 ? 0.68f : 0.58f, false);
        }

        readonly int[] _keys = new int[5]; // the right hand's chord (reused, so the audio thread doesn't allocate)

        /// <summary>One step of the style for the keyboard: the left hand's note, and the right hand's chord or single note.</summary>
        void PlayKeyboardStep(int[] chord, int step)
        {
            _partGain = PartGain(Instrument.Keyboard);
            var parts = KeyboardParts.For((Genre)_activeGenre);
            float accent = step % 4 == 0 ? 1f : 0.82f;
            int left = parts.Left[step % parts.Left.Length], right = parts.Right[step % parts.Right.Length];
            if (left != KeyboardParts.Rest) KeyNote(0, LowestNote(chord) + left, 0.36f * accent, 0.45f, 0.4f, false);
            if (right == KeyboardParts.Rest) return;
            int count = KeyboardParts.Voicing(chord, _keys);
            if (right != KeyboardParts.Chord) KeyNote(0, _keys[right % count], 0.3f, parts.Hold, 0.55f, false);
            else
                for (int k = 0; k < count; k++) // (never quite together, like real fingers)
                    KeyNote((long)(_sampleRate * 0.003f * k), _keys[k], 0.2f * accent, parts.Hold, 0.5f + 0.04f * k, false);
        }

        void KeyNote(long delaySamples, int midi, float velocity, float seconds, float pan, bool isEffect)
        {
            if (_pendingCount >= MaxPending) return;
            _pending[_pendingCount++] = new PendingNote
            {
                Time = _sampleClock + delaySamples, Midi = midi, Velocity = velocity, Pan = pan, IsEffect = isEffect, Gain = isEffect ? 1f : _partGain, KeySeconds = seconds
            };
        }

        /// <summary>An electric piano: a sine wave bent by itself, a lot as the key is struck (a bell-like ring) and less as the
        /// note dies away. Harder notes ring brighter, and high ones die sooner.</summary>
        void StrikeKey(Voice voice, PendingNote note, float freq)
        {
            voice.Keys = true;
            voice.Phase = 0f;
            voice.PhaseStep = 2f * Mathf.PI * freq / _sampleRate;
            voice.Level = 0.5f;
            voice.Fade = Mathf.Exp(-1f / (_sampleRate * Mathf.Lerp(1.1f, 0.45f, Mathf.InverseLerp(40f, 90f, note.Midi))));
            voice.Bright = 0.7f + 1.6f * note.Velocity;
            voice.BrightFade = Mathf.Exp(-1f / (_sampleRate * 0.25f));
            voice.Ring = _sampleRate * note.KeySeconds;
        }

        static float KeySample(Voice voice)
        {
            float s = Mathf.Sin(voice.Phase + voice.Bright * Mathf.Sin(voice.Phase)) + 0.18f * voice.Bright * Mathf.Sin(voice.Phase * 4f);
            voice.Phase += voice.PhaseStep;
            if (voice.Phase > 6.2831853f) voice.Phase -= 6.2831853f;
            s *= voice.Level;
            voice.Level *= voice.Fade;
            voice.Bright *= voice.BrightFade;
            return s;
        }

        /// <summary>A finger-plucked bass string: rounder than the guitar, in the middle of the mix. Only one of the line's
        /// notes sounds at a time (and one of the melody's), as low notes ringing over each other turn to mud. The rest of the
        /// band's notes ring on.</summary>
        void BassNote(int midi, float velocity, bool isEffect)
        {
            foreach (var v in _voices)
                if (v.Active && v.Bass && v.IsEffect == isEffect) v.Releasing = true;
            Schedule(0, midi, velocity, 0.996f, isEffect ? -0.06f : -0.14f, 0.5f, isEffect, true);
        }

        void PlayStep(GenreStyle style, int[] chord, StepAction action, int step)
        {
            _partGain = PartGain(Instrument.Guitar);
            float accent = step == 0 ? 1f : 0.8f;
            float bright = style.Brightness;
            int root = LowestNote(chord);

            switch (action)
            {
                case StepAction.StrumDown:
                    Strum(chord, true, 0.55f * accent, 0.9985f, bright, 0.010f, 6);
                    break;
                case StepAction.StrumUp:
                    Strum(chord, false, 0.35f, 0.998f, bright, 0.008f, 4);
                    break;
                case StepAction.MutedDown:
                    Strum(chord, true, 0.45f, 0.985f, bright * 0.5f, 0.004f, 6);
                    break;
                case StepAction.Bass:
                    Schedule(0, root, 0.6f * accent, 0.999f, bright * 0.7f, 0.4f);
                    break;
                case StepAction.Pick2:
                case StepAction.Pick3:
                case StepAction.Pick4:
                case StepAction.Pick5:
                    int stringIndex = 2 + (action - StepAction.Pick2);
                    Schedule(0, StringNote(chord, stringIndex), 0.45f, 0.999f, bright, 0.35f + stringIndex * 0.06f);
                    break;
                case StepAction.BoogieFifth:
                    Dyad(root, root + 7, accent, bright);
                    break;
                case StepAction.BoogieSixth:
                    Dyad(root, root + 9, accent, bright);
                    break;
                case StepAction.BoogieSeventh:
                    Dyad(root, root + 10, accent, bright);
                    break;
            }
        }

        void Dyad(int low, int high, float accent, float bright)
        {
            Schedule(0, low, 0.5f * accent, 0.993f, bright * 0.7f, 0.4f);
            Schedule((long)(_sampleRate * 0.006f), high, 0.4f * accent, 0.993f, bright * 0.7f, 0.5f);
        }

        void Strum(int[] chord, bool down, float velocity, float decay, float bright, float spreadSeconds, int maxStrings, bool isEffect = false)
        {
            long gap = (long)(_sampleRate * spreadSeconds);
            int played = 0;
            for (int k = 0; k < 6 && played < maxStrings; k++)
            {
                int s = down ? k : 5 - k;
                if (chord[s] < 0) continue;
                // Up strums only catch the top strings.
                if (!down && s < 2) continue;
                float pan = 0.3f + s * 0.08f;
                Schedule(gap * played, chord[s], velocity * (down ? 1f : 0.8f), decay, bright, pan, isEffect);
                played++;
            }
        }

        void ProcessMelodyRequests(bool playing)
        {
            while (_melodyRequests.TryDequeue(out int kind))
            {
                if (!playing || _style == null) continue;
                if (kind >= 1000) // a Drum Roll, the hero's or the band drummer's
                {
                    DrumEffect(kind);
                    continue;
                }
                if (Drums)
                {
                    DrumEffect(kind);
                    continue;
                }
                var scale = _style.MelodyScale;
                if (Bass)
                {
                    BassEffect(kind, scale);
                    continue;
                }
                if (Keyboard)
                {
                    KeyboardEffect(kind, scale);
                    continue;
                }
                switch (kind)
                {
                    case 0:
                        // Wander up and down the scale so attacks sound like a melody.
                        int move = (int)(NextRandom() * 5f) - 2;
                        _melodyPos = Mathf.Clamp(_melodyPos + (move == 0 ? 1 : move), 0, scale.Length - 1);
                        Schedule(0, scale[_melodyPos], 0.5f, 0.9993f, 0.6f, 0.65f, true);
                        break;
                    case 1:
                        // Crit: a bright double-stop at the top of the scale.
                        Schedule(0, scale[scale.Length - 1], 0.55f, 0.9995f, 0.7f, 0.7f, true);
                        Schedule((long)(_sampleRate * 0.012f), scale[scale.Length - 3], 0.45f, 0.9995f, 0.7f, 0.6f, true);
                        break;
                    case 2:
                        var chord = _style.Chords[_bar % _style.Chords.Length];
                        Strum(chord, true, 0.8f, 0.9992f, 0.75f, 0.006f, 6, true);
                        break;
                }
            }
        }

        /// <summary>The bass's sounds off the beat: a melody note (when the backing isn't running), and a crit's high octave pop.</summary>
        void BassEffect(int kind, int[] scale)
        {
            if (kind == 1)
            {
                // Plucked straight on top of the note that landed it, so without cutting that off.
                Schedule(0, scale[scale.Length - 1] - BassMelodyDrop, 0.75f, 0.997f, 0.05f, 0.55f, true, true);
                Schedule((long)(_sampleRate * 0.07f), scale[scale.Length - 1] - BassMelodyDrop + 12, 0.7f, 0.997f, 0.3f, 0.45f, true, true);
                return;
            }
            int move = (int)(NextRandom() * 5f) - 2;
            _melodyPos = Mathf.Clamp(_melodyPos + (move == 0 ? 1 : move), 0, scale.Length - 1);
            BassNote(scale[_melodyPos] - BassMelodyDrop, 0.85f, true);
        }

        /// <summary>The keyboard's sounds off the beat: a melody note (when the backing isn't running), and a crit's quick run up to
        /// a high note.</summary>
        void KeyboardEffect(int kind, int[] scale)
        {
            if (kind == 1)
            {
                for (int k = 0; k < 3; k++)
                    KeyNote((long)(_sampleRate * 0.055f * k), scale[scale.Length - 5 + 2 * k], 0.4f + 0.08f * k, 0.7f, 0.5f + 0.08f * k, true);
                return;
            }
            int move = (int)(NextRandom() * 5f) - 2;
            _melodyPos = Mathf.Clamp(_melodyPos + (move == 0 ? 1 : move), 0, scale.Length - 1);
            KeyNote(0, scale[_melodyPos], 0.5f, 0.6f, 0.62f, true);
        }

        /// <summary>Drummer's attacks: tom and snare hits that wander round the kit, a crash for a crit,
        /// and a big kick, snare and crash together for the power move.</summary>
        int _pendingHatCount = -1; // a counted hi-hat waiting for the next eighth note

        // ---- Drum roll (the Drum Roll power): a variant for each style ----
        // Folk: soft brushes swirling on the snare with a shaker.
        // Pop: a snare roll in double strokes (R R L L) swelling up.
        // Rock: single strokes on the snare, then down the toms (high, mid, low) over the kick.
        // Blues: a swung, shuffling roll (long-short) with the ride.
        int _rollStrokesLeft, _rollStrokes;
        long _rollNextStroke;
        Genre _rollGenre;
        volatile float _rollSloppiness; // set by the game, read by the audio thread

        static float RollStrokesPerSecond(Genre g) =>
            g == Genre.Folk ? 16f : g == Genre.Rock ? 20f : g == Genre.Blues ? 18f : 24f;

        void StartSnareRoll(float seconds)
        {
            _rollGenre = (Genre)_activeGenre;
            _rollStrokes = _rollStrokesLeft = Mathf.Max(6, Mathf.RoundToInt(seconds * RollStrokesPerSecond(_rollGenre)));
            _rollNextStroke = _sampleClock;
        }

        void RollStroke()
        {
            int done = _rollStrokes - _rollStrokesLeft;
            _rollStrokesLeft--;
            float progress = done / (float)Mathf.Max(1, _rollStrokes - 1);
            float sloppy = _rollSloppiness;
            float jitter = (0.92f + 0.16f * NextRandom()) * (1f - 0.55f * sloppy * NextRandom());
            float swell = Mathf.Lerp(0.22f, 0.75f, progress * progress);
            float hand = done % 2 == 0 ? -0.03f : 0.03f;
            float gap = _sampleRate / RollStrokesPerSecond(_rollGenre);

            switch (_rollGenre)
            {
                case Genre.Folk:
                    _drums.Play(Drum.Brush, Mathf.Lerp(0.3f, 0.75f, progress) * jitter, 0.4f + hand, true);
                    if (done % 4 == 2) _drums.Play(Drum.Shaker, 0.35f * jitter, DrumKit.PanOf(Drum.Shaker), true);
                    break;

                case Genre.Rock:
                    if (progress < 0.55f)
                        _drums.Play(Drum.Snare, Mathf.Lerp(0.35f, 0.75f, progress / 0.55f) * jitter, 0.45f + hand, true);
                    else
                    {
                        // Down the toms, a third of the way each.
                        float tomPart = (progress - 0.55f) / 0.45f;
                        var tom = tomPart < 0.34f ? Drum.TomHigh : tomPart < 0.67f ? Drum.TomMid : Drum.TomLow;
                        _drums.Play(tom, 0.8f * jitter, DrumKit.PanOf(tom), true);
                    }
                    if (done % 4 == 0) _drums.Play(Drum.Kick, 0.7f, 0.5f, true);
                    break;

                case Genre.Blues:
                    _drums.Play(Drum.GhostSnare, Mathf.Lerp(0.2f, 0.6f, progress) * (done % 2 == 0 ? 1f : 0.65f) * jitter, 0.45f + hand, true);
                    if (done % 2 == 0) _drums.Play(Drum.Ride, 0.35f, DrumKit.PanOf(Drum.Ride), true);
                    // Swung: long then short (two thirds and one third of a beat).
                    gap *= done % 2 == 0 ? 1.33f : 0.67f;
                    break;

                default: // Pop
                    bool second = done % 2 == 1;               // the bounce of each double stroke
                    _drums.Play(Drum.GhostSnare, swell * (second ? 0.78f : 1f) * jitter, 0.45f + (done % 4 < 2 ? -0.03f : 0.03f), true);
                    gap *= second ? 0.92f : 1.08f;             // slightly uneven, like real hands
                    break;
            }
            gap *= 1f + sloppy * 1.7f * (NextRandom() - 0.5f); // a beginner's strokes stumble and bunch up
            _rollNextStroke = _sampleClock + (long)gap;
        }

        void PlayFlamSound()
        {
            // Grace note, then the accent 30 ms later. Folk flams on the rim, Rock adds the kick, Blues is lighter.
            var g = (Genre)_activeGenre;
            var drum = g == Genre.Folk ? Drum.Rim : Drum.Snare;
            float grace = g == Genre.Blues ? 0.3f : 0.4f, accent = g == Genre.Blues ? 0.8f : 1f;
            _drums.Play(drum, grace, 0.42f, true);
            _drums.Play(drum, accent, 0.48f, true, 0.03f);
            if (g == Genre.Rock) _drums.Play(Drum.Kick, 0.9f, 0.5f, true, 0.03f);
            if (g == Genre.Pop) _drums.Play(Drum.OpenHat, 0.5f, DrumKit.PanOf(Drum.OpenHat), true, 0.03f);
        }

        void DrumEffect(int kind)
        {
            if (kind == 3)
            {
                PlayFlamSound();
                return;
            }
            if (kind >= 1000)
            {
                StartSnareRoll((kind - 1000) / 100f);
                return;
            }
            if (kind >= 10)
            {
                _pendingHatCount = kind - 10;
                return;
            }
            switch (kind)
            {
                case 0:
                    Drum[] kit = { Drum.TomHigh, Drum.Snare, Drum.TomMid, Drum.TomLow };
                    int move = (int)(NextRandom() * 3f) - 1;
                    _melodyPos = Mathf.Clamp(_melodyPos + (move == 0 ? 1 : move), 0, kit.Length - 1);
                    if (_melodyPos == kit.Length - 1 && move > 0) _melodyPos = 0;
                    var d = kit[_melodyPos];
                    _drums.Play(d, 0.7f, DrumKit.PanOf(d), true);
                    break;
                case 1:
                    _drums.Play(Drum.Crash, 0.8f, 0.68f, true);
                    _drums.Play(Drum.Snare, 0.8f, 0.45f, true);
                    break;
                case 2:
                    _drums.Play(Drum.Kick, 1f, 0.5f, true);
                    _drums.Play(Drum.Snare, 0.6f, 0.45f, true);
                    _drums.Play(Drum.Snare, 0.95f, 0.45f, true, 0.025f); // a flam
                    _drums.Play(Drum.Crash, 0.9f, 0.68f, true);
                    break;
                case 4:
                    // The Cymbal Crash power: just the crash, ringing out.
                    _drums.Play(Drum.Crash, 1f, 0.6f, true);
                    break;
            }
        }

        void Schedule(long delaySamples, int midi, float velocity, float decay, float brightness, float pan, bool isEffect = false, bool bass = false)
        {
            if (midi < 0 || _pendingCount >= MaxPending) return;
            _pending[_pendingCount++] = new PendingNote
            {
                Time = _sampleClock + delaySamples, Midi = midi, Velocity = velocity,
                Decay = decay, Brightness = brightness, Pan = pan, IsEffect = isEffect, Bass = bass, Gain = isEffect ? 1f : _partGain
            };
        }

        void FirePendingNotes()
        {
            for (int i = _pendingCount - 1; i >= 0; i--)
            {
                if (_pending[i].Time > _sampleClock) continue;
                Pluck(_pending[i]);
                _pending[i] = _pending[--_pendingCount];
            }
        }

        void Pluck(PendingNote note)
        {
            // Too many notes ringing: let the oldest fade out rather than cutting it dead.
            int sounding = 0;
            Voice oldestSounding = null;
            foreach (var v in _voices)
            {
                if (!v.Active || v.Releasing) continue;
                sounding++;
                if (oldestSounding == null || v.Age > oldestSounding.Age) oldestSounding = v;
            }
            if (sounding >= MaxSounding && oldestSounding != null) oldestSounding.Releasing = true;

            // Take a free voice; if none, the quietest fading one.
            Voice voice = null;
            float lowestEnv = float.MaxValue;
            foreach (var v in _voices)
            {
                if (!v.Active) { voice = v; break; }
                if (v.Releasing && v.Env < lowestEnv) { lowestEnv = v.Env; voice = v; }
            }
            if (voice == null) voice = oldestSounding;
            if (voice == null) return;

            float freq = 440f * Mathf.Pow(2f, (note.Midi - 69) / 12f);
            voice.Gain = note.Velocity * 1.5f * note.Gain;
            voice.Pan = note.Pan;
            voice.Age = 0f;
            voice.Env = 0f;
            voice.IsEffect = note.IsEffect;
            voice.Bass = note.Bass;
            voice.Releasing = false;
            voice.Active = true;
            if (note.KeySeconds > 0f) { StrikeKey(voice, note, freq); return; }
            voice.Keys = false;
            voice.Ring = _sampleRate * MaxRingSeconds;
            int length = Mathf.Clamp(Mathf.RoundToInt(_sampleRate / freq - 0.5f), 2, MaxDelay);

            // Fill the string with a burst of noise, softened by a two-pole low-pass so the
            // pluck sounds like a finger or pick rather than a hiss. Brightness sets the tone.
            float smooth = Mathf.LerpUnclamped(0.9f, 0.55f, note.Brightness); // (below 0 for a bass: rounder still)
            float p1 = 0f, p2 = 0f, sum = 0f, peak = 0f;
            for (int i = 0; i < length; i++)
            {
                float noise = NextRandom() * 2f - 1f;
                p1 = p1 * smooth + noise * (1f - smooth);
                p2 = p2 * smooth + p1 * (1f - smooth);
                voice.Buffer[i] = p2;
                sum += p2;
            }
            // Remove any DC offset (it causes thumps) and normalise the level.
            float mean = sum / length;
            for (int i = 0; i < length; i++)
            {
                voice.Buffer[i] -= mean;
                peak = Mathf.Max(peak, Mathf.Abs(voice.Buffer[i]));
            }
            float norm = peak > 0.0001f ? 0.5f / peak : 0f;
            for (int i = 0; i < length; i++) voice.Buffer[i] *= norm;

            voice.Length = length;
            voice.Index = 0;
            voice.Decay = note.Decay;
        }

        int LowestNote(int[] chord)
        {
            foreach (int n in chord)
                if (n >= 0) return n;
            return 40;
        }

        int StringNote(int[] chord, int index)
        {
            for (int i = index; i < 6; i++)
                if (chord[i] >= 0) return chord[i];
            for (int i = index - 1; i >= 0; i--)
                if (chord[i] >= 0) return chord[i];
            return -1;
        }

        float NextRandom()
        {
            // xorshift: System.Random and UnityEngine.Random aren't safe to use here.
            _rng ^= _rng << 13;
            _rng ^= _rng >> 17;
            _rng ^= _rng << 5;
            return (_rng & 0xFFFFFF) / 16777216f;
        }

        static float SoftClip(float x) => x / (1f + Mathf.Abs(x));
    }
}
