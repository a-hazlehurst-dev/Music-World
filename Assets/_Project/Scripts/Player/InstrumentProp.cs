using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Player
{
    /// <summary>
    /// An instrument in someone's hands (the hero's or a band member's): its drawing, and how it moves as they play.
    /// </summary>
    public sealed class InstrumentProp
    {
        readonly Transform _look;
        Transform _guitar; // the instrument itself, whichever it is

        /// <summary>How much it's bouncing from the last note (1: just played).</summary>
        public float Bounce;

        InstrumentProp(Transform look) => _look = look;

        /// <summary>Puts the instrument in front of the person drawn under this transform.</summary>
        public static InstrumentProp Build(Instrument instrument, Transform look, CharacterRig rig, Color skin)
        {
            var prop = new InstrumentProp(look);
            if (instrument == Instrument.Drums) prop.BuildDrumKit(rig);
            else if (instrument == Instrument.Bass) prop.BuildBass(rig);
            else if (instrument == Instrument.Keyboard) prop.BuildKeyboard(skin);
            else prop.BuildGuitar(rig);
            return prop;
        }

        /// <summary>Call every frame.</summary>
        public void Tick(bool playing)
        {
            UpdateSticks(playing);
            UpdateHands(playing);
            Bounce = Mathf.MoveTowards(Bounce, 0f, Time.deltaTime * 4f);
            _guitar.localScale = Vector3.one * (1f + Bounce * 0.15f);
        }

        void BuildGuitar(CharacterRig rig)
        {
            // Acoustic guitar held across the body.
            PlaceholderArt.CreateRounded("Neck", 0.03f, Palette.GuitarNeck, rig.Body,
                new Vector3(-0.2f, 0.62f, 0f), new Vector2(0.62f, 0.07f), 7).transform.localRotation = Quaternion.Euler(0f, 0f, -28f);
            _guitar = new GameObject("Guitar").transform;
            _guitar.SetParent(rig.Body, false);
            _guitar.localPosition = new Vector3(0.13f, 0.45f, 0f);
            PlaceholderArt.CreateShape("Lower", PlaceholderArt.Circle, Palette.Guitar, _guitar,
                Vector3.zero, Vector2.one * 0.34f, 8);
            PlaceholderArt.CreateShape("Upper", PlaceholderArt.Circle, Palette.Guitar, _guitar,
                new Vector3(-0.1f, 0.1f, 0f), Vector2.one * 0.26f, 8);
            PlaceholderArt.CreateShape("SoundHole", PlaceholderArt.Circle, Palette.Ink, _guitar,
                new Vector3(-0.04f, 0.04f, 0f), Vector2.one * 0.08f, 9);
        }

        /// <summary>
        /// A small street drum kit in front of the player: bass drum, snare and hi-hat, with sticks in hand.
        /// It goes in the "guitar" slot, so it bounces on each hit like the guitar does on a strum.
        /// </summary>
        void BuildDrumKit(CharacterRig rig)
        {
            _guitar = new GameObject("Drums").transform;
            _guitar.SetParent(_look, false);
            _guitar.localPosition = new Vector3(0.02f, 0.3f, 0f);
            var shell = new Color(0.78f, 0.24f, 0.22f);
            var chrome = new Color(0.78f, 0.8f, 0.84f);
            var brass = new Color(0.93f, 0.76f, 0.3f);
            // Bass drum: red shell, cream head facing us, with a little logo ring.
            PlaceholderArt.CreateShape("BassShell", PlaceholderArt.Circle, shell, _guitar, Vector3.zero, Vector2.one * 0.56f, 9);
            PlaceholderArt.CreateShape("BassHead", PlaceholderArt.Circle, Palette.Cream, _guitar, Vector3.zero, Vector2.one * 0.46f, 10);
            PlaceholderArt.CreateShape("Logo", PlaceholderArt.ThickRing, shell, _guitar, Vector3.zero, Vector2.one * 0.2f, 11);
            // Snare on the left: a short shell with a pale top.
            PlaceholderArt.CreateRounded("SnareStand", 0.01f, chrome, _guitar, new Vector3(-0.36f, -0.08f, 0f), new Vector2(0.03f, 0.3f), 9);
            PlaceholderArt.CreateRounded("SnareShell", 0.03f, chrome, _guitar, new Vector3(-0.36f, 0.1f, 0f), new Vector2(0.3f, 0.12f), 10);
            PlaceholderArt.CreateShape("SnareTop", PlaceholderArt.Circle, Palette.Cream, _guitar, new Vector3(-0.36f, 0.16f, 0f), new Vector2(0.3f, 0.08f), 11);
            // Hi-hat on the right: a stand and two brass cymbals.
            PlaceholderArt.CreateRounded("HatStand", 0.01f, chrome, _guitar, new Vector3(0.38f, 0.02f, 0f), new Vector2(0.03f, 0.56f), 9);
            PlaceholderArt.CreateShape("HatLow", PlaceholderArt.Circle, brass, _guitar, new Vector3(0.38f, 0.28f, 0f), new Vector2(0.32f, 0.06f), 10);
            PlaceholderArt.CreateShape("HatTop", PlaceholderArt.Circle, brass, _guitar, new Vector3(0.38f, 0.32f, 0f), new Vector2(0.32f, 0.06f), 11);
            // Sticks in both hands, angled up and out over the snare (left) and hi-hat (right). Each turns about
            // its grip, so it can lift and strike.
            _stickL = MakeStick("StickL", rig.Body, new Vector3(-0.061f, 0.4f, 0f));
            _stickR = MakeStick("StickR", rig.Body, new Vector3(0.081f, 0.42f, 0f));
            _stickTimeL = _stickTimeR = 10f;
            PoseSticks();
        }

        Transform MakeStick(string name, Transform body, Vector3 grip)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(body, false);
            pivot.localPosition = grip;
            PlaceholderArt.CreateRounded("Stick", 0.015f, Palette.GuitarNeck, pivot, new Vector3(0f, 0.17f, 0f), new Vector2(0.04f, 0.34f), 12);
            return pivot;
        }

        // ---- Drumsticks ----
        Transform _stickL, _stickR;
        float _stickTimeL, _stickTimeR; // seconds since each stick last struck
        float _stickLiftL = StickRestLift, _stickLiftR = StickRestLift; // how high each comes back up after a stroke
        int _lastBeatStrokes;

        /// <summary>Angle (degrees) each stick lies at when it's on the drum, and how far it lifts between strokes.</summary>
        const float StickStrikeAngle = 55f, StickRestLift = 22f;

        /// <summary>A stick comes down on its drum (left: snare, right: hi-hat or cymbal). Bigger lifts back higher.</summary>
        public void Strike(bool left, bool right, float lift = StickRestLift)
        {
            if (left) { _stickTimeL = 0f; _stickLiftL = lift; }
            if (right) { _stickTimeR = 0f; _stickLiftR = lift; }
        }

        /// <summary>Sticks follow the backing beat and every hit: they snap down on the stroke, then lift again.</summary>
        void UpdateSticks(bool playing)
        {
            if (_stickL == null) return;
            if (GuitarSynth.Instance != null && playing)
            {
                int strokes = GuitarSynth.Instance.BeatStrokes;
                if (strokes != _lastBeatStrokes)
                {
                    _lastBeatStrokes = strokes;
                    Strike((strokes & 1) != 0, (strokes & 2) != 0);
                }
            }
            _stickTimeL += Time.deltaTime;
            _stickTimeR += Time.deltaTime;
            PoseSticks();
        }

        void PoseSticks()
        {
            // Down at once on the stroke, then a quick bounce back up to the resting lift.
            float liftL = _stickLiftL * (1f - Mathf.Exp(-_stickTimeL / 0.06f));
            float liftR = _stickLiftR * (1f - Mathf.Exp(-_stickTimeR / 0.06f));
            _stickL.localRotation = Quaternion.Euler(0f, 0f, StickStrikeAngle - liftL);
            _stickR.localRotation = Quaternion.Euler(0f, 0f, -StickStrikeAngle + liftR);
        }

        /// <summary>An electric bass across the body: a solid body with two horns, a long neck and a headstock with four tuners.</summary>
        void BuildBass(CharacterRig rig)
        {
            // All in one tilted group, so everything lines up along the neck (which points to our left, like the guitar's).
            _guitar = new GameObject("Bass").transform;
            _guitar.SetParent(rig.Body, false);
            _guitar.localPosition = new Vector3(0.14f, 0.43f, 0f);
            _guitar.localRotation = Quaternion.Euler(0f, 0f, -28f);
            var edge = Color.Lerp(Palette.Bass, Palette.Ink, 0.45f);
            foreach (var (grow, color, order) in new[] { (0.035f, edge, 8), (0f, Palette.Bass, 9) })
            {
                PlaceholderArt.CreateRounded("Body", 0.1f, color, _guitar, new Vector3(0.02f, 0f, 0f), new Vector2(0.36f + grow, 0.24f + grow), order);
                PlaceholderArt.CreateRounded("TopHorn", 0.04f, color, _guitar, new Vector3(-0.15f, 0.09f, 0f), new Vector2(0.22f + grow, 0.08f + grow), order);
                PlaceholderArt.CreateRounded("LowHorn", 0.04f, color, _guitar, new Vector3(-0.13f, -0.09f, 0f), new Vector2(0.16f + grow, 0.08f + grow), order);
            }
            PlaceholderArt.CreateRounded("Neck", 0.02f, Palette.GuitarNeck, _guitar, new Vector3(-0.42f, 0f, 0f), new Vector2(0.72f, 0.06f), 10);
            PlaceholderArt.CreateRounded("Headstock", 0.03f, Palette.GuitarNeck, _guitar, new Vector3(-0.83f, 0.01f, 0f), new Vector2(0.17f, 0.1f), 10);
            for (int i = 0; i < 4; i++)
                PlaceholderArt.CreateShape("Tuner", PlaceholderArt.Circle, Palette.Coin, _guitar, new Vector3(-0.89f + i * 0.042f, 0.075f, 0f), Vector2.one * 0.035f, 9);
            PlaceholderArt.CreateRounded("Pickup", 0.01f, Palette.Ink, _guitar, new Vector3(0.02f, 0f, 0f), new Vector2(0.05f, 0.13f), 10);
            PlaceholderArt.CreateRounded("Bridge", 0.01f, Palette.Cream, _guitar, new Vector3(0.13f, 0f, 0f), new Vector2(0.05f, 0.1f), 10);
        }

        // ---- Keyboard ----
        Transform _handL, _handR; // on the keys
        float _handTimeL = 10f, _handTimeR = 10f; // seconds since each hand last pressed a key
        bool _leftHandNext;
        int _seenKeySteps;
        const float HandY = 0.6f, KeyPress = 0.05f, HandX = 0.24f;

        /// <summary>A keyboard on a crossed stand in front of the player, seen a little from above: the keys along the top, the
        /// back panel below them, and a hand on each half.</summary>
        void BuildKeyboard(Color skin)
        {
            var steel = new Color(0.45f, 0.48f, 0.56f);
            foreach (float lean in new[] { -38f, 38f })
                PlaceholderArt.CreateRounded("Stand", 0.02f, steel, _look, new Vector3(0f, 0.2f, 0f), new Vector2(0.05f, 0.62f), 9)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, lean);
            _guitar = new GameObject("Keyboard").transform;
            _guitar.SetParent(_look, false);
            _guitar.localPosition = new Vector3(0f, 0.48f, 0f);
            var shell = Palette.Ink;
            PlaceholderArt.CreateRounded("Shell", 0.04f, shell, _guitar, Vector3.zero, new Vector2(1.04f, 0.26f), 10);
            PlaceholderArt.CreateRounded("Trim", 0.01f, Palette.Coral, _guitar, new Vector3(0f, -0.08f, 0f), new Vector2(0.96f, 0.03f), 11);
            PlaceholderArt.CreateRounded("Keys", 0.015f, Palette.Cream, _guitar, new Vector3(0f, 0.045f, 0f), new Vector2(0.94f, 0.13f), 11);
            const int whites = 14;
            const float keyW = 0.94f / whites;
            for (int i = 1; i < whites; i++)
            {
                float x = -0.47f + i * keyW;
                PlaceholderArt.CreateRounded("Gap", 0.002f, new Color(0.7f, 0.68f, 0.66f), _guitar, new Vector3(x, 0.045f, 0f), new Vector2(0.006f, 0.13f), 12);
                // Black keys in twos and threes. (They're at the far side for the busker, so nearest us.)
                if (i % 7 != 3 && i % 7 != 0)
                    PlaceholderArt.CreateRounded("Black", 0.006f, shell, _guitar, new Vector3(x, 0.018f, 0f), new Vector2(0.034f, 0.08f), 13);
            }
            _handL = PlaceholderArt.CreateRounded("HandL", 0.05f, skin, _look, new Vector3(-HandX, HandY, 0f), new Vector2(0.15f, 0.1f), 14).transform;
            _handR = PlaceholderArt.CreateRounded("HandR", 0.05f, skin, _look, new Vector3(HandX, HandY, 0f), new Vector2(0.15f, 0.1f), 14).transform;
        }

        /// <summary>The hands take turns at the melody.</summary>
        public void PressKey()
        {
            if (_leftHandNext) _handTimeL = 0f; else _handTimeR = 0f;
            _leftHandNext = !_leftHandNext;
        }

        /// <summary>The hands dip onto the keys, for their own notes and with the backing, and wander along them a little.</summary>
        void UpdateHands(bool playing)
        {
            if (_handL == null || _handR == null) return;
            _handTimeL += Time.deltaTime;
            _handTimeR += Time.deltaTime;
            if (playing && GuitarSynth.Instance != null && GuitarSynth.Instance.Steps != _seenKeySteps)
            {
                _seenKeySteps = GuitarSynth.Instance.Steps;
                if (_seenKeySteps % 2 == 0) _handTimeL = 0f;
            }
            float drift = playing ? Mathf.Sin(Time.time * 1.7f) * 0.08f : 0f;
            _handL.localPosition = new Vector3(-HandX + drift, HandY - KeyPress * Mathf.Exp(-_handTimeL / 0.08f), 0f);
            _handR.localPosition = new Vector3(HandX + Mathf.Sin(Time.time * 2.3f + 1f) * (playing ? 0.1f : 0f), HandY - KeyPress * Mathf.Exp(-_handTimeR / 0.08f), 0f);
        }
    }
}
