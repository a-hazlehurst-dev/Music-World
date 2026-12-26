using System.Collections.Generic;
using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.UI;
using MusicWorld.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MusicWorld.Player
{
    /// <summary>
    /// The hero: a static busker with an acoustic guitar. Can't move; plays notes
    /// at the nearest passer-by in range, plus a Power Chord area skill once unlocked.
    /// </summary>
    public class Busker : MonoBehaviour
    {
        [Header("Base stats (before upgrades)")]
        public float range = 5.2f;
        public float baseDamage = 6f; // (was 8: cut by a quarter for both instruments)
        public float baseAttackInterval = 0.7f;
        public float critMultiplier = 2.5f;
        public float powerChordInterval = 5f;

        public Genre CurrentGenre { get; private set; } = Genre.Folk;

        [Header("Moving about")]
        [Tooltip("Walking speed while playing (world units a second): a slow shuffle.")]
        public float moveSpeed = 1.1f;
        [Tooltip("While moving, powers are multiplied by this (damage, strumming speed, crit chance, Power Chord).")]
        public float movingPowerFactor = 0.8f;
        /// <summary>How far the busker can wander from their pitch.</summary>
        public static Rect MoveArea => Rect.MinMaxRect(-BuskingSession.StreetEdge + 0.4f, VenueScene.RoomBottom + (VenueScene.RoomBottom > VenueScene.Bottom ? 1.2f : 3.5f),
            BuskingSession.StreetEdge - 0.4f, 2.6f);

        /// <summary>True while the busker is walking (and for a moment after), when their powers are a little weaker.</summary>
        public bool IsMoving => _movingFor > 0f;
        float PowerFactor => (IsMoving ? movingPowerFactor : 1f) * Career.GrumpyFactor * Career.WornOutFactor * Career.HappinessFactor * Career.HealthFactor; // walking, grumpy from too little sleep, and playing worn out

        // Powers belong to the style being played: each style has its own skill tree.
        public float Damage => baseDamage * Instruments.DamageFactor * (1f + 0.25f * Career.Level(UpgradeId.Volume, CurrentGenre)) * PowerFactor;
        /// <summary>Faster with the Strumming upgrade; slower when the busker is tired or moving.</summary>
        public float AttackInterval => baseAttackInterval * Instruments.IntervalFactor * Mathf.Pow(0.88f, Career.Level(UpgradeId.Strumming, CurrentGenre)) / Career.SpeedMultiplier(CurrentGenre) / Career.ConditionFactor / PowerFactor;
        /// <summary>From the hero's timing.</summary>
        static float BaseCritChance => Career.CritChanceAt(Career.Attribute(HeroAttribute.Timing));
        public float CritChance => Mathf.Min(0.9f, BaseCritChance + 0.05f * Career.Level(UpgradeId.StagePresence, CurrentGenre)) * PowerFactor;
        public int PowerChordLevel => Career.Level(UpgradeId.PowerChord, CurrentGenre);
        public int ChainChordLevel => Career.Level(UpgradeId.ChainChord, CurrentGenre);
        /// <summary>Drums only: the Flam power's level for the style being played.</summary>
        public int FlamLevel => Career.Instrument == Instrument.Drums ? Career.Level(UpgradeId.Flam, CurrentGenre) : 0;
        /// <summary>Seconds between flams, and the accent's share of a hit (plus a bit more per level).</summary>
        /// <summary>Seconds between flams: 5 at level 1, half a second less each level (3 at level 5).</summary>
        /// <summary>Each flam bomb: a normal bomb's damage at level 1, +10% a flam level (+40% at level 5).</summary>
        public static float FlamPower(int level) => 1f + 0.1f * Mathf.Max(0, level - 1);
        public static float FlamIntervalFor(int level) => 5f - 0.5f * Mathf.Max(0, level - 1);
        float FlamInterval => FlamIntervalFor(FlamLevel);

        /// <summary>
        /// How charged a power is, from 0 (just used) to 1 (ready: it goes off at the next chance).
        /// Covers the Power Chord, Chain Chord / Cymbal Crash and Flam slots.
        /// </summary>
        public float PowerCharge(UpgradeId power)
        {
            switch (power)
            {
                case UpgradeId.PowerChord: return 1f - Mathf.Clamp01(_chordTimer / Mathf.Max(0.01f, powerChordInterval));
                case UpgradeId.ChainChord: return 1f - Mathf.Clamp01(_chainTimer / Mathf.Max(0.01f, chainChordInterval));
                case UpgradeId.Flam: return 1f - Mathf.Clamp01(_flamTimer / FlamInterval);
                default: return 1f;
            }
        }

        /// <summary>Seconds until a power is charged (allowing for walking, tiredness and so on slowing it).</summary>
        public float PowerSecondsLeft(UpgradeId power)
        {
            float t = power == UpgradeId.PowerChord ? _chordTimer : power == UpgradeId.ChainChord ? _chainTimer : power == UpgradeId.Flam ? _flamTimer : 0f;
            return Mathf.Max(0f, t) / Mathf.Max(0.05f, PowerFactor);
        }

        float _flamTimer = 1.5f;

        /// <summary>
        /// A style's powers for the profile page, standing still: damage per note (with the hero's attributes),
        /// seconds between notes and crit chance. With condition, tiredness, hunger, grumpiness and playing worn
        /// out are included (as they would be if a set started now); without, it's the busker at their best.
        /// </summary>
        public (float damage, float interval, float crit) StatsFor(Genre genre, bool withCondition)
        {
            float power = withCondition ? Career.GrumpyFactor * Career.WornOutFactor * Career.HappinessFactor * Career.HealthFactor : 1f;
            float condition = withCondition ? Career.ConditionFactor : 1f;
            float damage = baseDamage * Instruments.DamageFactor * (1f + 0.25f * Career.Level(UpgradeId.Volume, genre)) * Career.DamageMultiplier(genre) * power;
            float interval = baseAttackInterval * Instruments.IntervalFactor * Mathf.Pow(0.88f, Career.Level(UpgradeId.Strumming, genre)) / Career.SpeedMultiplier(genre) / condition / power;
            float crit = Mathf.Min(0.9f, BaseCritChance + 0.05f * Career.Level(UpgradeId.StagePresence, genre)) * power;
            return (damage, interval, crit);
        }

        /// <summary>A power in a set, for the profile and its breakdowns.</summary>
        public enum SetStat { Damage, Speed, Crit }

        /// <summary>
        /// One line of what a power is made of: a multiplier, or (crit chance) points added to it. Condition lines are how
        /// the hero is right now; the rest is what they can do at their best. Lines that change nothing explain why.
        /// </summary>
        public struct StatPart
        {
            public string Label;
            public float Factor, Add;
            public bool Condition;
            public bool Changes => Mathf.Abs(Factor - 1f) > 0.0001f || Mathf.Abs(Add) > 0.0001f;
        }

        /// <summary>Everything that goes into a power, in the order it's applied. The same sums as StatsFor: applying each
        /// line to the starting value gives its damage, notes a second or crit chance.</summary>
        public (float start, System.Collections.Generic.List<StatPart> parts) StatBreakdown(SetStat stat, Genre genre)
        {
            var parts = new System.Collections.Generic.List<StatPart>();
            void Times(string label, float factor, bool condition = false) => parts.Add(new StatPart { Label = label, Factor = factor, Condition = condition });
            void Plus(string label, float add) => parts.Add(new StatPart { Label = label, Factor = 1f, Add = add });
            void Upgrade(UpgradeId id, System.Action<int> add) { int level = Career.Level(id, genre); if (level > 0) add(level); }

            float start;
            int value;
            switch (stat)
            {
                case SetStat.Damage:
                    start = baseDamage;
                    if (Instruments.DamageFactor != 1f) Times(Instruments.DamageReason, Instruments.DamageFactor);
                    value = Career.Attribute(HeroAttribute.Power);
                    Times($"Power {value}", Career.PowerDamageAt(value));
                    Times($"{AttributeDef.For(Career.Instrument).Name} attribute {Career.InstrumentAttribute}", Career.InstrumentPlayingAt(Career.InstrumentAttribute));
                    if (Career.StyleBonuses) Times($"{genre} level {Career.GenreLevel(genre)}", Career.GenreDamageMultiplier(genre));
                    Upgrade(UpgradeId.Volume, level => Times("Upgrades", 1f + 0.25f * level));
                    break;
                case SetStat.Speed:
                    start = 1f / baseAttackInterval;
                    if (Instruments.IntervalFactor != 1f) Times(Instruments.SpeedReason, 1f / Instruments.IntervalFactor);
                    value = Career.Attribute(HeroAttribute.Rhythm);
                    Times($"Rhythm {value}", Career.RhythmSpeedAt(value));
                    Times($"{AttributeDef.For(Career.Instrument).Name} attribute {Career.InstrumentAttribute}", Career.InstrumentPlayingAt(Career.InstrumentAttribute));
                    if (Career.StyleBonuses) Times($"{genre} level {Career.GenreLevel(genre)}", Career.GenreSpeedMultiplier(genre));
                    Upgrade(UpgradeId.Strumming, level => Times("Upgrades", 1f / Mathf.Pow(0.88f, level)));
                    break;
                default:
                    start = Career.CritChanceAt(Career.StartingAttribute);
                    value = Career.Attribute(HeroAttribute.Timing);
                    Plus($"Timing {value}", Career.CritChanceAt(value) - start);
                    Upgrade(UpgradeId.StagePresence, level => Plus("Upgrades", Mathf.Min(0.9f, BaseCritChance + 0.05f * level) - BaseCritChance));
                    break;
            }

            Times($"Mood: {Career.MoodText}", Career.HappinessFactor, true);
            // Low energy slows the playing first, and only weakens everything once the hero is worn out.
            string energy = $"energy {Career.EnergyShown}";
            bool tired = Career.Energy < Career.TiredThreshold;
            if (stat == SetStat.Speed && tired) Times($"Tired ({energy})", Career.TiredFactor, true);
            if (Career.WornOut) Times($"Worn out ({energy})", Career.WornOutFactor, true);
            else if (stat != SetStat.Speed || !tired)
                Times($"Energy {Career.EnergyShown} (only matters under {(stat == SetStat.Speed ? Career.TiredThreshold : Career.WornOutBelow):0})", 1f, true);
            if (stat == SetStat.Speed && Career.Hungry) Times($"Hungry (food {Career.FullnessShown})", Career.HungerFactor, true);
            if (Career.Grumpy) Times("Grumpy from lack of sleep", Career.GrumpyFactor, true);
            if (Career.Unwell) Times($"Unwell (health {Career.HealthShown})", Career.HealthFactor, true);
            return (start, parts);
        }

        BuskingSession _session;
        SpriteRenderer _rangeRing;
        SpriteRenderer _rangeFill;
        Transform _guitar;
        Transform _coinParent;
        readonly System.Collections.Generic.List<GameObject> _coins = new System.Collections.Generic.List<GameObject>();
        SpriteRenderer _pulse;
        float _attackTimer;
        float _chordTimer;
        float _chainTimer = 2.5f;
        public float chainChordInterval = 6f;
        float _pulseTime = -1f;
        float _strumBounce;
        Transform _ground;
        Vector3 _pitch;
        float _movingFor, _walkPhase;

        public void Init(BuskingSession session)
        {
            _session = session;

            // Range indicator lives on the ground, under everyone, so it isn't a child of the busker.
            var ground = new GameObject("BuskerRange").transform;
            ground.position = transform.position;
            _ground = ground;
            _pitch = transform.position;
            _rangeFill = PlaceholderArt.CreateShape("RangeFill", PlaceholderArt.Circle, Color.white, ground,
                Vector3.zero, Vector2.one * range * 2f, -1880);
            _rangeRing = PlaceholderArt.CreateShape("RangeRing", PlaceholderArt.Ring, Color.white, ground,
                Vector3.zero, Vector2.one * range * 2f, -1870);
            _pulse = PlaceholderArt.CreateShape("PowerChordPulse", PlaceholderArt.ThickRing, Color.white, ground,
                Vector3.zero, Vector2.one, -1860);
            _pulse.enabled = false;

            // Marks the clicked passer-by: a ring on the ground and an arrow above their head.
            _focusMarker = PlaceholderArt.CreateShape("FocusRing", PlaceholderArt.ThickRing, Palette.Coral, null,
                Vector3.zero, new Vector2(0.95f, 0.38f), -1850);
            _focusArrow = PlaceholderArt.CreateShape("FocusArrow", PlaceholderArt.Triangle, Palette.Coral, null,
                Vector3.zero, new Vector2(0.26f, 0.2f), 29000);
            _focusMarker.enabled = _focusArrow.enabled = false;

            RebuildLook();
            BuildChair();

            // Open guitar case in front, collecting coins. It stays put on the pitch when the busker walks about
            // (it isn't a child of the busker), and sorts by its own height on the pavement.
            var guitarCase = new GameObject("GuitarCase").transform;
            guitarCase.position = transform.position + CaseOffset;
            YSort.Add(guitarCase.gameObject, true);
            PlaceholderArt.CreateRounded("Case", 0.2f, Palette.Ink, guitarCase, Vector3.zero, new Vector2(1.15f, 0.42f), 10);
            PlaceholderArt.CreateRounded("Lining", 0.14f, Palette.CaseLining, guitarCase, Vector3.zero, new Vector2(0.98f, 0.28f), 11);
            _coinParent = guitarCase;

            // The busking permit, propped on the pavement beside the case: only there when playing with one.
            var ticket = new GameObject("PermitTicket").transform;
            ticket.position = guitarCase.position + TicketOffset;
            YSort.Add(ticket.gameObject, true);
            PlaceholderArt.CreateRounded("TicketShadow", 0.03f, new Color(0f, 0f, 0f, 0.25f), ticket, new Vector3(0.02f, -0.03f, 0f), new Vector2(0.34f, 0.24f), 9);
            PlaceholderArt.CreateRounded("Ticket", 0.03f, Palette.Cream, ticket, Vector3.zero, new Vector2(0.34f, 0.24f), 10);
            PlaceholderArt.CreateRounded("TicketStripe", 0.01f, Palette.Coral, ticket, new Vector3(0f, 0.07f, 0f), new Vector2(0.34f, 0.07f), 11);
            PlaceholderArt.CreateRounded("TicketLine1", 0.005f, new Color(0.45f, 0.42f, 0.4f), ticket, new Vector3(-0.03f, -0.02f, 0f), new Vector2(0.2f, 0.025f), 11);
            PlaceholderArt.CreateRounded("TicketLine2", 0.005f, new Color(0.45f, 0.42f, 0.4f), ticket, new Vector3(-0.05f, -0.07f, 0f), new Vector2(0.16f, 0.025f), 11);
            PlaceholderArt.CreateRounded("TicketStamp", 0.03f, Palette.Leaf, ticket, new Vector3(0.11f, -0.05f, 0f), new Vector2(0.07f, 0.07f), 11);
            _permitTicket = ticket;
            _permitTicket.gameObject.SetActive(false);

            // A police fine ticket: yellow with a red band, left on the pavement on the other side of the case.
            var fine = new GameObject("FineTicket").transform;
            fine.position = guitarCase.position + new Vector3(-TicketOffset.x, TicketOffset.y, 0f);
            YSort.Add(fine.gameObject, true);
            PlaceholderArt.CreateRounded("FineShadow", 0.03f, new Color(0f, 0f, 0f, 0.25f), fine, new Vector3(0.02f, -0.03f, 0f), new Vector2(0.3f, 0.36f), 9);
            PlaceholderArt.CreateRounded("Fine", 0.03f, new Color(1f, 0.86f, 0.3f), fine, Vector3.zero, new Vector2(0.3f, 0.36f), 10);
            PlaceholderArt.CreateRounded("FineBand", 0.01f, new Color(0.82f, 0.2f, 0.18f), fine, new Vector3(0f, 0.11f, 0f), new Vector2(0.3f, 0.08f), 11);
            PlaceholderArt.CreateRounded("FineLine1", 0.005f, Palette.Ink, fine, new Vector3(0f, -0.01f, 0f), new Vector2(0.2f, 0.025f), 11);
            PlaceholderArt.CreateRounded("FineLine2", 0.005f, Palette.Ink, fine, new Vector3(0f, -0.07f, 0f), new Vector2(0.2f, 0.025f), 11);
            PlaceholderArt.CreateRounded("FineLine3", 0.005f, Palette.Ink, fine, new Vector3(-0.03f, -0.13f, 0f), new Vector2(0.14f, 0.025f), 11);
            fine.localRotation = Quaternion.Euler(0f, 0f, 12f);
            _fineTicket = fine;
            _fineTicket.gameObject.SetActive(false);

            SetGenre(CurrentGenre);
        }

        Transform _look;
        CharacterRig _rig;

        // ---- The chair (bought at the music store) ----

        /// <summary>The store item that gives the busker a chair at every set.</summary>
        public const string ChairItem = "Folding chair";
        /// <summary>Sitting shrinks the music's reach to this share of the range.</summary>
        public const float SittingRangeFactor = 0.75f;
        /// <summary>Energy recovered per set (one game hour) while sitting, instead of the set's usual drain.</summary>
        public const float SittingEnergyPerSet = 15f;
        /// <summary>How close to the chair you need to be to sit down (press C).</summary>
        public const float SitReach = 1.6f;
        /// <summary>Where the chair stands, relative to the pitch: just behind and left of the busker's spot.</summary>
        static readonly Vector3 ChairOffset = new Vector3(-1.25f, 0.3f, 0f);
        const float SitDrop = 0.2f;
        Transform _chair;
        public bool IsSitting { get; private set; }
        public bool HasChair => Career.Inventory.Contains(ChairItem);
        public bool ChairOut => _chair != null && _chair.gameObject.activeSelf;
        public bool NearChair => ChairOut && (transform.position - (_chair.position - new Vector3(0f, 0.05f, 0f))).sqrMagnitude <= SitReach * SitReach;
        /// <summary>How far the music reaches right now: less while sitting.</summary>
        public float Range => VenueScene.Indoors ? IndoorRange : range * InstrumentRangeFactor * (IsSitting ? SittingRangeFactor : 1f);
        /// <summary>Indoors the music fills the room: everyone inside is in range.</summary>
        public const float IndoorRange = 1000f;

        /// <summary>Drums carry further than an acoustic guitar: a bigger range (the drummer can't walk about).</summary>
        public const float DrumRangeFactor = 1.4f;
        /// <summary>A beat bomb thrown to the very edge of the range hits this hard (full strength up close).</summary>
        public const float DrumFarDamage = 0.8f;
        public static float InstrumentRangeFactor => Instruments.RangeFactor;

        /// <summary>Drums: the further the bomb is thrown, the softer it lands (1 up close, DrumFarDamage at the edge).</summary>
        public float DrumDistanceFactor(Vector3 at)
        {
            var d = at - transform.position;
            d.z = 0f;
            return Mathf.Lerp(1f, DrumFarDamage, Mathf.Clamp01(d.magnitude / Mathf.Max(0.01f, Range)));
        }

        void BuildChair()
        {
            var chair = new GameObject("Chair").transform;
            chair.position = _pitch + ChairOffset;
            YSort.Add(chair.gameObject, true);
            var wood = Palette.Wood;
            var dark = Color.Lerp(Palette.Wood, Palette.Ink, 0.35f);
            PlaceholderArt.CreateShape("ChairShadow", PlaceholderArt.Circle, Palette.Shadow, chair, Vector3.zero, new Vector2(0.7f, 0.18f), 0);
            PlaceholderArt.CreateRounded("BackLegL", 0.02f, dark, chair, new Vector3(-0.22f, 0.55f, 0f), new Vector2(0.06f, 1.1f), 1);
            PlaceholderArt.CreateRounded("BackLegR", 0.02f, dark, chair, new Vector3(0.22f, 0.55f, 0f), new Vector2(0.06f, 1.1f), 1);
            PlaceholderArt.CreateRounded("BackRest", 0.05f, wood, chair, new Vector3(0f, 0.92f, 0f), new Vector2(0.52f, 0.2f), 2);
            PlaceholderArt.CreateRounded("BackRail", 0.02f, wood, chair, new Vector3(0f, 0.7f, 0f), new Vector2(0.48f, 0.06f), 2);
            PlaceholderArt.CreateRounded("FrontLegL", 0.02f, dark, chair, new Vector3(-0.2f, 0.17f, 0f), new Vector2(0.06f, 0.34f), 3);
            PlaceholderArt.CreateRounded("FrontLegR", 0.02f, dark, chair, new Vector3(0.2f, 0.17f, 0f), new Vector2(0.06f, 0.34f), 3);
            PlaceholderArt.CreateRounded("Seat", 0.04f, wood, chair, new Vector3(0f, 0.38f, 0f), new Vector2(0.56f, 0.12f), 4);
            _chair = chair;
            _chair.gameObject.SetActive(false);
        }

        /// <summary>Put the chair out at the start of a set (if you own one), or away.</summary>
        public void SetChairOut(bool show)
        {
            StandUp();
            if (_chair != null) _chair.gameObject.SetActive(show && HasChair);
        }

        /// <summary>Where the chair goes unless you put it somewhere else, for a busker playing at this spot.</summary>
        public static Vector3 UsualChairSpot(Vector3 pitch) => pitch + ChairOffset;
        public Vector3 ChairPosition => _chair != null ? _chair.position : UsualChairSpot(_pitch);

        /// <summary>Stand the chair here (on show or not).</summary>
        public void MoveChair(Vector3 at)
        {
            if (_chair == null) return;
            _chair.position = at;
            _chair.GetComponent<YSort>().Apply(); // it doesn't sort itself every frame
        }

        void SitDown()
        {
            if (!NearChair || IsSitting) return;
            IsSitting = true;
            transform.position = _chair.position - new Vector3(0f, 0.05f, 0f); // just in front of the backrest
            if (_ground != null) _ground.position = transform.position;
            if (_rig != null)
            {
                _rig.LegLeft.localScale = new Vector3(1f, 0.45f, 1f);
                _rig.LegRight.localScale = new Vector3(1f, 0.45f, 1f);
            }
        }

        void StandUp()
        {
            if (!IsSitting) return;
            IsSitting = false;
            if (_rig != null)
            {
                _rig.LegLeft.localScale = Vector3.one;
                _rig.LegRight.localScale = Vector3.one;
            }
            if (_look != null) _look.localPosition = Vector3.zero;
        }

        /// <summary>
        /// A small street drum kit in front of the busker: bass drum, snare and hi-hat, with sticks in hand.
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
        void Strike(bool left, bool right, float lift = StickRestLift)
        {
            if (left) { _stickTimeL = 0f; _stickLiftL = lift; }
            if (right) { _stickTimeR = 0f; _stickLiftR = lift; }
        }

        /// <summary>Sticks follow the backing beat and every hit: they snap down on the stroke, then lift again.</summary>
        void UpdateSticks()
        {
            if (_stickL == null) return;
            if (GuitarSynth.Instance != null && _session != null && _session.IsPlaying)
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

        /// <summary>A keyboard on a crossed stand in front of the busker, seen a little from above: the keys along the top, the
        /// back panel below them, and a hand on each half.</summary>
        void BuildKeyboard()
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
            _handL = PlaceholderArt.CreateRounded("HandL", 0.05f, Palette.Skin[0], _look, new Vector3(-HandX, HandY, 0f), new Vector2(0.15f, 0.1f), 14).transform;
            _handR = PlaceholderArt.CreateRounded("HandR", 0.05f, Palette.Skin[0], _look, new Vector3(HandX, HandY, 0f), new Vector2(0.15f, 0.1f), 14).transform;
        }

        /// <summary>The hands take turns at the melody.</summary>
        void PressKey()
        {
            if (_leftHandNext) _handTimeL = 0f; else _handTimeR = 0f;
            _leftHandNext = !_leftHandNext;
        }

        /// <summary>The hands dip onto the keys, for their own notes and with the backing, and wander along them a little.</summary>
        void UpdateHands()
        {
            if (_handL == null || _handR == null) return;
            _handTimeL += Time.deltaTime;
            _handTimeR += Time.deltaTime;
            bool playing = _session != null && _session.IsPlaying && !_session.Asleep;
            if (playing && GuitarSynth.Instance != null && GuitarSynth.Instance.Steps != _seenKeySteps)
            {
                _seenKeySteps = GuitarSynth.Instance.Steps;
                if (_seenKeySteps % 2 == 0) _handTimeL = 0f;
            }
            float drift = playing ? Mathf.Sin(Time.time * 1.7f) * 0.08f : 0f;
            _handL.localPosition = new Vector3(-HandX + drift, HandY - KeyPress * Mathf.Exp(-_handTimeL / 0.08f), 0f);
            _handR.localPosition = new Vector3(HandX + Mathf.Sin(Time.time * 2.3f + 1f) * (playing ? 0.1f : 0f), HandY - KeyPress * Mathf.Exp(-_handTimeR / 0.08f), 0f);
        }

        /// <summary>Rebuilds the busker's body and instrument, e.g. after the player picks a gender or instrument.</summary>
        public void RebuildLook()
        {
            // The busker: same style as everyone else, in a bright yellow top with a ginger mop.
            // Gender changes the look; buskers are always 18.
            if (_look != null) Destroy(_look.gameObject);
            _look = new GameObject("Look").transform;
            _look.SetParent(transform, false);
            var rig = CharacterRig.Build(_look, Palette.BuskerShirt, Palette.Skin[0], Palette.Hair[0], 1.1f,
                Career.BuskerGender, Career.BuskerAge, 1234);
            _rig = rig;

            if (Career.Instrument == Instrument.Drums) BuildDrumKit(rig);
            else if (Career.Instrument == Instrument.Bass) BuildBass(rig);
            else if (Career.Instrument == Instrument.Keyboard) BuildKeyboard();
            else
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

            // A little grey storm cloud over their head while they're grumpy (from too little sleep).
            _grumpyCloud = new GameObject("GrumpyCloud").transform;
            _grumpyCloud.SetParent(_look, false);
            _grumpyCloud.localPosition = new Vector3(0f, 2.05f, 0f);
            var cloudGrey = new Color(0.52f, 0.54f, 0.6f);
            PlaceholderArt.CreateShape("Puff", PlaceholderArt.Circle, cloudGrey, _grumpyCloud, new Vector3(-0.16f, 0f, 0f), new Vector2(0.3f, 0.22f), 40);
            PlaceholderArt.CreateShape("Puff", PlaceholderArt.Circle, cloudGrey, _grumpyCloud, new Vector3(0.02f, 0.07f, 0f), new Vector2(0.34f, 0.28f), 40);
            PlaceholderArt.CreateShape("Puff", PlaceholderArt.Circle, cloudGrey, _grumpyCloud, new Vector3(0.18f, 0f, 0f), new Vector2(0.28f, 0.2f), 40);
            PlaceholderArt.CreateRounded("Drop", 0.02f, Palette.Teal, _grumpyCloud, new Vector3(-0.08f, -0.17f, 0f), new Vector2(0.04f, 0.1f), 39);
            PlaceholderArt.CreateRounded("Drop", 0.02f, Palette.Teal, _grumpyCloud, new Vector3(0.1f, -0.2f, 0f), new Vector2(0.04f, 0.1f), 39);
            _grumpyCloud.gameObject.SetActive(Career.Grumpy);

            // Remember the true colours, so tiredness can grey them out and back again.
            _lookRenderers = _look.GetComponentsInChildren<SpriteRenderer>(true);
            _lookColors = new Color[_lookRenderers.Length];
            for (int i = 0; i < _lookRenderers.Length; i++) _lookColors[i] = _lookRenderers[i].color;
            _tiredShown = -1f; // re-apply the current tiredness to the new look
        }

        // ---- Looking tired ----

        Transform _grumpyCloud;
        SpriteRenderer[] _lookRenderers;
        Color[] _lookColors;
        float _tiredShown = -1f;

        /// <summary>0 while the busker has energy to spare; rises to 1 as energy runs out below the tired line.</summary>
        public static float Tiredness => Mathf.Clamp01((Career.TiredThreshold - Career.Energy) / Career.TiredThreshold);

        /// <summary>Notes shrink as the busker tires: full size when fresh, 60% when exhausted.</summary>
        public float NoteScale => Mathf.Lerp(1f, 0.6f, Tiredness);

        /// <summary>
        /// Worn out, the busker hunches (shorter, a little wider, leaning over) and looks grey and faded.
        /// Eases in and out as energy changes.
        /// </summary>
        void UpdateTiredLook()
        {
            if (_look == null) return;
            if (_grumpyCloud != null)
            {
                _grumpyCloud.gameObject.SetActive(Career.Grumpy);
                if (Career.Grumpy) _grumpyCloud.localPosition = new Vector3(Mathf.Sin(Time.time * 1.3f) * 0.05f, 2.05f, 0f);
            }
            float target = Tiredness;
            float t = _tiredShown < 0f ? target : Mathf.MoveTowards(_tiredShown, target, Time.deltaTime * 0.8f);
            if (Mathf.Abs(t - _tiredShown) < 0.002f) return;
            _tiredShown = t;

            _look.localScale = new Vector3(1f + 0.04f * t, 1f - 0.1f * t, 1f);
            _look.localRotation = Quaternion.Euler(0f, 0f, 6f * t);
            if (_lookRenderers == null) return;
            for (int i = 0; i < _lookRenderers.Length; i++)
            {
                if (_lookRenderers[i] == null) continue;
                var c = _lookColors[i];
                float grey = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                var faded = Color.Lerp(c, new Color(grey, grey, grey, c.a), 0.65f * t);
                faded.a = c.a * (1f - 0.25f * t);
                _lookRenderers[i].color = faded;
            }
        }

        /// <summary>Where the open guitar case sits on the pitch (it doesn't move with the busker).</summary>
        /// <summary>Where the permit ticket sits, relative to the guitar case (on the pavement, just to its right).</summary>
        static readonly Vector3 TicketOffset = new Vector3(0.82f, -0.08f, 0f);
        Transform _permitTicket;
        Transform _fineTicket;
        /// <summary>Show the police fine ticket on the ground by the case (given this set) or take it away.</summary>
        public void ShowFineTicket(bool show) { if (_fineTicket != null) _fineTicket.gameObject.SetActive(show); }
        /// <summary>Show the permit ticket by the case (playing with a permit) or take it away.</summary>
        public void ShowPermitTicket(bool show) { if (_permitTicket != null) _permitTicket.gameObject.SetActive(show); }
        public bool PermitTicketShown => _permitTicket != null && _permitTicket.gameObject.activeSelf;
        /// <summary>Where the ticket is (or would be): the police officer goes there to check it.</summary>
        public Vector3 TicketPosition => CasePosition + TicketOffset;
        public Vector3 CasePosition => _coinParent != null ? _coinParent.position : transform.position + new Vector3(0f, -0.75f, 0f);

        /// <summary>A coin lands in the guitar case for each tip (up to a handful).</summary>
        public void AddCoin()
        {
            if (_coins.Count >= 16) return;
            var coin = PlaceholderArt.CreateShape("Coin", PlaceholderArt.Circle, Palette.Coin, _coinParent,
                new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(-0.08f, 0.08f), 0f), Vector2.one * 0.1f, 12);
            _coins.Add(coin.gameObject);
        }

        public void ClearCoins()
        {
            foreach (var c in _coins) Destroy(c);
            _coins.Clear();
        }

        public void SetGenre(Genre genre)
        {
            if (!Career.Knows(genre)) return; // not learned yet
            CurrentGenre = genre;
            Color c = Genres.ColorOf(genre);
            _rangeRing.color = new Color(c.r, c.g, c.b, 0.3f);
            _rangeFill.color = new Color(c.r, c.g, c.b, 0.05f);
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetGenre(genre);
        }

        void Start()
        {
            YSort.Add(gameObject, false); // the busker can walk about, so keep sorting by height
        }

        void Update()
        {
            ReadGenreKeys();
            UpdateTiredLook();
            if (_session != null && _session.IsPlaying) ReadMouseFocus();
            UpdateFocusMarker();

            UpdateSticks();
            UpdateHands();
            _strumBounce = Mathf.MoveTowards(_strumBounce, 0f, Time.deltaTime * 4f);
            _guitar.localScale = Vector3.one * (1f + _strumBounce * 0.15f);
            UpdatePulse();

            if (_session == null || !_session.IsPlaying) return;
            if (_session.Asleep) { UpdateAsleep(); return; }
            _nextZ = 0f;

            ReadMovement();
            UpdateSkills();
            UpdateFlam();

            _attackTimer -= Time.deltaTime;
            if (DrumBeatRunning())
            {
                // The backing is running: attacks land in time with it.
                if (Career.Instrument == Instrument.Drums) UpdateDrumBeatHits();
                else UpdateGuitarBeatNotes();
            }
            else if (_attackTimer <= 0f)
            {
                var target = FindNearestTarget();
                if (target != null)
                {
                    Attack(target);
                    if (Career.Instrument == Instrument.Drums)
                    {
                        // Drummers count each hit as part of a four-beat bar: hat, hat, hat, open hat.
                        _beatCount = _beatCount % 4 + 1;
                        Strike(_beatCount == 4, true, _beatCount == 4 ? 32f : 26f); // hat; the open hat on 4 gets both
                        if (GuitarSynth.Instance != null) GuitarSynth.Instance.PlayDrumCount(_beatCount);
                        FloatingText.Popup(transform.position + new Vector3(0.45f, 1.55f, 0f), _beatCount.ToString(),
                            _beatCount == 4 ? Palette.Coral : Palette.Ink, _beatCount == 4 ? 22 : 17);
                    }
                    else
                    {
                        if (GuitarSynth.Instance != null) GuitarSynth.Instance.PlayAttackNote();
                        PressKey();
                    }
                    _attackTimer = AttackInterval;
                    _strumBounce = 1f;
                }
            }

            if (PowerChordLevel > 0 && Career.Instrument != Instrument.Drums) // (the drummer's Drum Roll is a skill now)
            {
                _chordTimer -= Time.deltaTime * PowerFactor;
                if (_chordTimer <= 0f && FindNearestTarget() != null)
                {
                    PowerChord();
                    _chordTimer = powerChordInterval;
                }
            }

            if (ChainChordLevel > 0)
            {
                _chainTimer -= Time.deltaTime * PowerFactor;
                if (_chainTimer <= 0f)
                {
                    var target = FindNearestTarget();
                    if (target != null)
                    {
                        if (Career.Instrument == Instrument.Drums) CymbalCrash();
                        else ChainChord(target);
                        _chainTimer = chainChordInterval;
                    }
                }
            }
        }

        float _nextZ;
        int _zs;

        /// <summary>Out of energy: no playing or walking, just slow breathing and Zs drifting up from their head ("z", "zz", "z").</summary>
        void UpdateAsleep()
        {
            _movingFor = 0f;
            if (_look != null) _look.localPosition = new Vector3(0f, (Mathf.Sin(Time.time * 2.5f) - 1f) * 0.02f, 0f);
            _nextZ -= Time.deltaTime;
            if (_nextZ > 0f) return;
            _nextZ = 0.55f;
            bool two = _zs++ % 3 == 1;
            FloatingText.Zs(transform.position + new Vector3(0.25f, 0.7f, 0f), two ? "zz" : "z", two ? 34 : 28);
        }

        /// <summary>Flam: two silver-edged bombs, one from each stick a moment apart, at the target (or nearest person).</summary>
        void UpdateFlam()
        {
            if (_flamAccentStick >= 0f)
            {
                _flamAccentStick -= Time.deltaTime;
                if (_flamAccentStick < 0f) Strike(false, true, 34f);
            }
            if (FlamLevel <= 0) return;
            _flamTimer -= Time.deltaTime * PowerFactor;
            if (_flamTimer > 0f) return;
            var target = FindNearestTarget();
            if (target == null) return;
            _flamTimer = FlamInterval;
            // Two silver-edged bombs, one from each stick a moment apart, each hitting like a normal beat bomb (+/- 1).
            NoteProjectile.FireFlam(this, target, CurrentGenre, FlamPower(FlamLevel) * DrumDistanceFactor(target.transform.position));
            Strike(true, false, 26f);   // the first stick
            _flamAccentStick = FlamAccentDelay; // then the other
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.PlayFlam();
            FloatingText.Popup(transform.position + Vector3.up * 0.8f, "FLAM!", Genres.ColorOf(CurrentGenre), 20);
            _strumBounce = 1.3f;
        }

        // ---- Drum skills: area-based ----

        bool _rolling; // the Drum Roll is playing (before its bombs fly)
        int _beatCount; // 1-4: where the drummer's last hit fell in the bar
        int _seenDrumHits, _seenSteps;
        bool _slipDecided;
        float _slipSeconds;

        /// <summary>
        /// Tiredness makes you sloppier, whatever your timing: +15% chance to miss a beat when tired (energy under 40),
        /// rising to +30% as you run out of energy; +10% more when sleepy.
        /// </summary>
        public static float TiredMissExtra()
        {
            float extra = 0f;
            if (Career.Energy < Career.TiredThreshold)
                extra += 0.15f + 0.15f * (1f - Mathf.Clamp01(Career.Energy / Career.TiredThreshold));
            if (Career.Sleepy) extra += 0.1f;
            return extra;
        }

        /// <summary>The chance to miss this beat: from the hero's timing, plus tiredness (at most 75%).</summary>
        public static float BeatMissChanceNow() =>
            Mathf.Min(0.75f, Career.BeatMissChanceAt(Career.Attribute(HeroAttribute.Timing)) + TiredMissExtra());
        /// <summary>A bomb from a hit that missed the beat does this share of the damage.</summary>
        public const float MissedBeatDamage = 0.6f;
        float _stepsStalledFor;

        /// <summary>Is the backing beat ticking (so hits can land on it)? If the audio isn't running, the drummer
        /// falls back to hitting on their own timer.</summary>
        bool DrumBeatRunning()
        {
            var synth = GuitarSynth.Instance;
            if (synth == null) return false;
            int steps = synth.Steps;
            if (steps != _seenSteps) { _seenSteps = steps; _stepsStalledFor = 0f; }
            else _stepsStalledFor += Time.deltaTime;
            return _stepsStalledFor < 1f;
        }

        /// <summary>
        /// Drums: hits land on the beat of the backing bar, counted 1-2-3-4 (1 accented, a snare on 2, an open hat on
        /// 4). When the sticks are ready, a hit is armed and plays on the next beat; then the bomb is thrown. Faster
        /// sticks bank their speed, so the average rate is the same, only lined up with the beat; sticks faster than
        /// three-quarters of a beat may also hit the "and" between beats.
        /// </summary>
        /// <summary>
        /// Guitar: when the busker is ready, a note is armed and plays on the next sixteenth of the backing (a short
        /// wait), then flies at the target. Like the drums, the timer banks its speed, so the average rate is still the
        /// profile's notes a second, only lined up with the music.
        /// </summary>
        void UpdateGuitarBeatNotes()
        {
            var synth = GuitarSynth.Instance;
            if (_attackTimer < -AttackInterval) _attackTimer = -AttackInterval; // don't bank more than one note
            if (_attackTimer <= 0f && FindNearestTarget() != null) synth.ArmGuitarNote();
            else synth.DisarmGuitarNote();

            int notes = synth.GuitarNotes;
            if (notes == _seenGuitarNotes) return;
            _seenGuitarNotes = notes;
            var target = FindNearestTarget();
            if (target == null) return; // they went: no note flies, and the next one is still to come
            Attack(target);
            PressKey();
            _attackTimer += AttackInterval;
            _strumBounce = 1f;
        }
        int _seenGuitarNotes;

        /// <summary>Plays one ordinary note at someone: a cone of sound from the bass, or a note (or beat bomb) that flies to them.</summary>
        void Attack(PasserBy target)
        {
            if (Career.Instrument == Instrument.Bass) SoundCone.Fire(this, target, CurrentGenre);
            else NoteProjectile.Fire(this, target, CurrentGenre);
        }

        void UpdateDrumBeatHits()
        {
            var synth = GuitarSynth.Instance;
            float beatSeconds = 60f / GenreStyle.For(CurrentGenre).Bpm;
            if (_attackTimer < -AttackInterval) _attackTimer = -AttackInterval; // don't bank more than one hit
            if (_attackTimer <= 0f && FindNearestTarget() != null)
            {
                // Drummers with low timing sometimes slip behind the beat: decided once per hit.
                if (!_slipDecided)
                {
                    _slipDecided = true;
                    _slipSeconds = Random.value < BeatMissChanceNow() ? Random.Range(0.05f, 0.11f) : 0f;
                }
                synth.ArmDrumHit(AttackInterval < beatSeconds, _slipSeconds); // faster than the beat: the "and"s too, so every level's speed counts
            }
            else synth.DisarmDrumHit();

            int hits = synth.DrumHits;
            if (hits == _seenDrumHits) return;
            _seenDrumHits = hits;
            var target = FindNearestTarget();
            if (target == null) return; // they went: no bomb, and the hit is still to come
            _slipDecided = false;
            bool missed = synth.LastDrumHitMissed;
            // A hit that missed the beat throws a weaker bomb.
            NoteProjectile.Fire(this, target, CurrentGenre, missed ? MissedBeatDamage : 1f, missed);
            int beat = synth.LastDrumHitBeat;
            _beatCount = beat == 0 ? _beatCount : beat;
            Strike(beat == 4, true, beat == 4 ? 32f : beat == 0 ? 18f : 26f);
            string count = beat == 0 ? "&" : beat.ToString();
            FloatingText.Popup(transform.position + new Vector3(0.45f, 1.55f, 0f), missed ? count + " late" : count,
                missed ? new Color(0.55f, 0.56f, 0.6f) : beat == 4 ? Palette.Coral : Palette.Ink, missed ? 15 : beat == 4 ? 22 : beat == 0 ? 14 : 17);
            _attackTimer += AttackInterval;
            _strumBounce = 1f;
        }
        float _rollTimer;
        PasserBy _rollTarget;
        Vector3 _rollSpot; // where the target was last seen
        const float RollSeconds = 0.8f;
        /// <summary>Where the Drum Roll's bomb i of n lands, around the target: spread round a small oval.</summary>
        static Vector3 RollBombSpread(int i, int n)
        {
            float a = (i / (float)n) * Mathf.PI * 2f + 0.4f;
            return new Vector3(Mathf.Cos(a) * 0.45f, Mathf.Sin(a) * 0.3f, 0f);
        }
        /// <summary>A fumbled bomb lands wide: usually too far off to catch whoever it was meant for.</summary>
        static Vector3 FumbledSpot()
        {
            float a = Random.Range(0f, Mathf.PI * 2f), far = Random.Range(1.2f, 2.4f);
            return new Vector3(Mathf.Cos(a) * far, Mathf.Sin(a) * far, 0f);
        }
        /// <summary>Cymbal Crash hits everyone this close to the spot it lands on.</summary>
        public const float CrashRadius = 2.2f;
        /// <summary>Cymbal Crash: people walking this close to it (or in the busker's range) stop and look for this long.</summary>
        public const float CrashStartleRadius = 4f;
        /// <summary>How long they stop: 2 seconds at level 1, half a second more each level (4 s at level 5).</summary>
        public static float CrashPauseFor(int level) => 2f + 0.5f * Mathf.Max(0, level - 1);
        /// <summary>Cymbal Crash's damage to everyone near it: minor (a third of a hit), the same at every level.</summary>
        public const float CrashDamage = 0.35f;

        // ---- Skills: set off by the player (see HeroSkillDef) ----

        readonly float[] _skillTimers = new float[System.Enum.GetValues(typeof(HeroSkill)).Length];

        /// <summary>Seconds before a skill can be used again (0: charged).</summary>
        public float SkillSecondsLeft(HeroSkill id) => Mathf.Max(0f, _skillTimers[(int)id]);
        /// <summary>It's going on right now.</summary>
        public bool UsingSkill(HeroSkill id) => id == HeroSkill.DrumRoll && _rolling;

        /// <summary>Learned, charged and with someone in range to use it on.</summary>
        public bool CanUseSkill(HeroSkill id) => _session != null && _session.IsPlaying && !_session.Asleep && Time.timeScale > 0f &&
            Career.HasSkill(HeroSkillDef.For(id)) && !UsingSkill(id) && SkillSecondsLeft(id) <= 0f && FindNearestTarget() != null;

        /// <summary>The player clicked a skill's button or pressed its key.</summary>
        public void UseSkill(HeroSkill id)
        {
            if (!CanUseSkill(id)) return;
            _skillTimers[(int)id] = HeroSkillDef.For(id).Recharge;
            if (id == HeroSkill.DrumRoll) StartDrumRoll();
        }

        void UpdateSkills()
        {
            for (int i = 0; i < _skillTimers.Length; i++) _skillTimers[i] = Mathf.Max(0f, _skillTimers[i] - Time.deltaTime);
            var kb = Keyboard.current;
            if (kb != null)
                foreach (var def in HeroSkillDef.All)
                    if (Career.HasSkill(def) && kb[def.Key].wasPressedThisFrame) UseSkill(def.Id);
            UpdateDrumRoll();
        }

        /// <summary>Drum Roll: the roll plays first, then four small bombs fly out. How well depends on the hero's skill at it.</summary>
        void StartDrumRoll()
        {
            _rolling = true;
            _rollTimer = RollSeconds;
            _rollTarget = FindNearestTarget();
            _rollSpot = _rollTarget.transform.position;
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.PlayDrumRoll(_rollTimer, Career.RollSloppinessAt(Career.Skill(HeroSkill.DrumRoll)));
            _strumBounce = 1.5f;
            FloatingText.Popup(transform.position + Vector3.up * 0.8f, "DRUM ROLL!", Genres.ColorOf(CurrentGenre), 20);
        }

        float _rollStrokeTimer;
        bool _rollLeftHand;
        const float RollStrokeGap = 0.05f; // how often the sticks alternate on screen during a roll
        float _flamAccentStick = -1f;      // seconds until the flam's accent stick comes down
        const float FlamAccentDelay = 0.06f;

        void UpdateDrumRoll()
        {
            if (!_rolling) return;
            _strumBounce = Mathf.Max(_strumBounce, 0.6f); // the sticks keep going through the roll
            // Hand to hand, low and fast.
            _rollStrokeTimer -= Time.deltaTime;
            if (_rollStrokeTimer <= 0f)
            {
                _rollStrokeTimer = RollStrokeGap * (1f + Random.Range(0f, 2f) * Career.RollSloppinessAt(Career.Skill(HeroSkill.DrumRoll)));
                _rollLeftHand = !_rollLeftHand;
                Strike(_rollLeftHand, !_rollLeftHand, 12f);
            }
            _rollTimer -= Time.deltaTime;
            if (_rollTimer > 0f) return;
            _rolling = false;
            Strike(true, true, 22f); // both sticks lift as the bombs fly
            // Four small bombs, all thrown at one person (the focus, or whoever's nearest). Good ones land close round
            // them; fumbled ones come out late, grey and weak, and land wide. A beginner fumbles most of them.
            var target = FindNearestTarget();
            if (target != null) { _rollTarget = target; _rollSpot = target.transform.position; }
            float skill = Career.Skill(HeroSkill.DrumRoll), sloppiness = Career.RollSloppinessAt(skill);
            float scale = Career.RollBombDamageAt(skill) * DrumDistanceFactor(_rollSpot), delay = 0f;
            int clean = 0;
            for (int i = 0; i < Career.RollBombs; i++)
            {
                bool good = Random.value < Career.RollCleanChanceAt(skill);
                if (good) clean++;
                NoteProjectile.FireSmallBomb(this, _rollTarget, _rollSpot, CurrentGenre, scale * (good ? 1f : Career.RollFumbleDamage), delay,
                    good ? RollBombSpread(i, Career.RollBombs) : FumbledSpot(), !good);
                delay += 0.07f + Random.Range(0f, 0.35f) * sloppiness;
            }
            float gain = _session.OnSkillUsed(HeroSkill.DrumRoll);
            string how = clean == Career.RollBombs ? "Perfect roll!" : clean == 3 ? "Good roll" : clean == 2 ? "Rough roll" : "Messy roll";
            FloatingText.Popup(transform.position + Vector3.up * 1.2f, how + (gain > 0f ? $"  +{gain:0.0} skill" : ""),
                clean >= 3 ? Genres.ColorOf(CurrentGenre) : new Color(0.55f, 0.56f, 0.6f), 18);
            _strumBounce = 1.5f;
        }

        /// <summary>Cymbal Crash: lands on the biggest bunch of people in range and hits everyone around that spot.</summary>
        void CymbalCrash()
        {
            PasserBy centre = null;
            int most = -1;
            foreach (var p in PasserBy.All)
            {
                if (p == null || !p.CanBeHit || (p.transform.position - transform.position).sqrMagnitude > Range * Range) continue;
                int near = 0;
                foreach (var q in PasserBy.All)
                    if (q != null && q.CanBeHit && (q.transform.position - p.transform.position).sqrMagnitude <= CrashRadius * CrashRadius) near++;
                if (near > most) { most = near; centre = p; }
            }
            if (centre == null) return;
            var at = centre.transform.position;
            // Everyone near the crash takes a little damage...
            foreach (var q in PasserBy.All.ToArray())
                if (q != null && q.CanBeHit && (q.transform.position - at).sqrMagnitude <= CrashStartleRadius * CrashStartleRadius)
                    ResolveHit(q, CrashDamage, CurrentGenre);
            // ...and the crash rings out: everyone walking near it (or in range) stops to look, longer each level.
            float pause = CrashPauseFor(ChainChordLevel);
            foreach (var q in PasserBy.All.ToArray())
                if (q != null && ((q.transform.position - at).sqrMagnitude <= CrashStartleRadius * CrashStartleRadius
                    || (q.transform.position - transform.position).sqrMagnitude <= Range * Range))
                    q.Startle(pause);
            ChainFx.Burst(at + new Vector3(0f, 0.5f, 0f), Genres.ColorOf(CurrentGenre), CrashStartleRadius * 2f);
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.PlayCymbalCrash();
            Strike(false, true, 45f); // a big swing at the cymbal
            _strumBounce = 1.5f;
            FloatingText.Popup(at + Vector3.up * 1.6f, "CYMBAL CRASH!", Genres.ColorOf(CurrentGenre), 20);
        }

        /// <summary>A big note at the nearest listener that jumps on to a second one nearby.</summary>
        void ChainChord(PasserBy target)
        {
            float scale = 0.8f + 0.2f * ChainChordLevel;
            NoteProjectile.FireChain(this, target, CurrentGenre, scale, 1);
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.PlayChainChord();
            _strumBounce = 1.5f;
            FloatingText.Popup(transform.position + Vector3.up * 0.8f, "CHAIN CHORD!", Genres.ColorOf(CurrentGenre), 20);
        }

        /// <summary>The spot the busker plays from, with the guitar case in front of it.</summary>
        public Vector3 Pitch => _pitch;
        /// <summary>From the pitch to the guitar case.</summary>
        public static readonly Vector3 CaseOffset = new Vector3(0f, -0.75f, 0f);

        /// <summary>Set up here from now on: the busker, the guitar case and the tickets beside it all move.</summary>
        public void SetPitch(Vector3 at)
        {
            _pitch = at;
            Vector3 atCase = at + CaseOffset;
            _coinParent.position = atCase;
            _permitTicket.position = atCase + TicketOffset;
            _fineTicket.position = atCase + new Vector3(-TicketOffset.x, TicketOffset.y, 0f);
            foreach (var t in new[] { _coinParent, _permitTicket, _fineTicket }) t.GetComponent<YSort>().Apply();
            ReturnToPitch();
        }

        /// <summary>Back to the pitch (start of each set).</summary>
        public void ReturnToPitch()
        {
            StandUp();
            _beatCount = 0; _rolling = false; // each set's count starts again on 1
            System.Array.Clear(_skillTimers, 0, _skillTimers.Length); // and skills start charged
            transform.position = _pitch;
            if (_ground != null) { _ground.position = _pitch; _ground.localScale = Vector3.one * InstrumentRangeFactor; }
            if (_rangeRing != null) _rangeRing.enabled = _rangeFill.enabled = !VenueScene.Indoors;
            _movingFor = 0f;
            if (_look != null) _look.localPosition = Vector3.zero;
        }

        /// <summary>WASD or the arrow keys walk the busker slowly about the scene; the range ring goes with them.</summary>
        void ReadMovement()
        {
            var kb = Keyboard.current;
            Vector2 dir = Vector2.zero;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir.x += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) dir.y -= 1f;
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) dir.y += 1f;
            }
            // A drummer or keyboard player is set up behind their instrument: they play from one spot and can't walk about.
            if (!Instruments.CanWalk) dir = Vector2.zero;
            // C sits down on the chair when you're beside it, or stands up again. You can't walk while
            // sitting: the movement keys do nothing until you stand (press C).
            if (kb != null && kb.cKey.wasPressedThisFrame)
            {
                if (IsSitting) StandUp();
                else SitDown();
            }
            if (IsSitting)
            {
                _movingFor = 0f;
                if (_look != null) _look.localPosition = new Vector3(0f, -SitDrop, 0f);
                if (_ground != null)
                    _ground.localScale = Vector3.one * Mathf.MoveTowards(_ground.localScale.x, InstrumentRangeFactor * SittingRangeFactor, Time.deltaTime * 2f);
                return;
            }
            if (_ground != null && _ground.localScale.x != InstrumentRangeFactor)
                _ground.localScale = Vector3.one * Mathf.MoveTowards(_ground.localScale.x, InstrumentRangeFactor, Time.deltaTime * 2f);
            if (dir != Vector2.zero)
            {
                dir = dir.normalized;
                var p = transform.position;
                // Up and down the street is a bit slower, like the passers-by (it's further in perspective).
                p.x = Mathf.Clamp(p.x + dir.x * moveSpeed * Time.deltaTime, MoveArea.xMin, MoveArea.xMax);
                p.y = Mathf.Clamp(p.y + dir.y * moveSpeed * 0.7f * Time.deltaTime, MoveArea.yMin, MoveArea.yMax);
                transform.position = p;
                _movingFor = 0.3f; // the debuff lingers a moment after stopping
                _walkPhase += Time.deltaTime * 9f;
            }
            else
            {
                _movingFor = Mathf.Max(0f, _movingFor - Time.deltaTime);
                _walkPhase = 0f;
            }
            if (_ground != null) _ground.position = transform.position;
            // A little bob while walking.
            if (_look != null) _look.localPosition = new Vector3(0f, dir != Vector2.zero ? Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.06f : 0f, 0f);
            // The range ring fades a little while moving, to show the powers are weaker.
            Color c = Genres.ColorOf(CurrentGenre);
            _rangeRing.color = new Color(c.r, c.g, c.b, IsMoving ? 0.16f : 0.3f);
            // Indoors there's no edge to show: the whole room hears you.
            _rangeRing.enabled = _rangeFill.enabled = !VenueScene.Indoors;
        }

        /// <summary>Set while the player is typing a name, so letters and numbers don't switch the style, music or effects.</summary>
        public static bool TypingName;

        void ReadGenreKeys()
        {
            if (TypingName) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) SetGenre(Genre.Folk);
            if (kb.digit2Key.wasPressedThisFrame) SetGenre(Genre.Pop);
            if (kb.digit3Key.wasPressedThisFrame) SetGenre(Genre.Rock);
            if (kb.digit4Key.wasPressedThisFrame) SetGenre(Genre.Blues);
            if (kb.mKey.wasPressedThisFrame && GuitarSynth.Instance != null)
                GuitarSynth.Instance.MusicOn = !GuitarSynth.Instance.MusicOn;
            if (kb.nKey.wasPressedThisFrame && GuitarSynth.Instance != null)
                GuitarSynth.Instance.EffectsOn = !GuitarSynth.Instance.EffectsOn;
        }

        /// <summary>The passer-by the player clicked on; attacks go to them while they're in range.</summary>
        public PasserBy Focus { get; private set; }

        SpriteRenderer _focusMarker;
        SpriteRenderer _focusArrow;

        bool FocusInRange => Focus != null && Focus.CanBeHit &&
                             (Focus.transform.position - transform.position).sqrMagnitude <= Range * Range;

        /// <summary>Click a passer-by to focus attacks on them; click empty ground to go back to automatic.</summary>
        void ReadMouseFocus()
        {
            var mouse = Mouse.current;
            var cam = Camera.main;
            if (mouse == null || cam == null || !mouse.leftButton.wasPressedThisFrame) return;

            // Ignore clicks on the top bar and the genre buttons at the bottom.
            Vector2 screen = mouse.position.ReadValue();
            float uiScale = Screen.height / 1080f;
            if (screen.y > Screen.height - 90f * uiScale || screen.y < 170f * uiScale) return;

            Vector3 world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
            PasserBy best = null;
            float bestSqr = 0.65f * 0.65f; // how close to a person's body the click must be
            foreach (var p in PasserBy.All)
            {
                if (!p.CanBeHit) continue;
                // Aim at the middle of the body, not the feet.
                Vector3 body = p.transform.position + new Vector3(0f, 0.55f, 0f);
                float dx = body.x - world.x, dy = (body.y - world.y) * 0.8f;
                float sqr = dx * dx + dy * dy;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = p;
                }
            }
            Focus = best;
        }

        void UpdateFocusMarker()
        {
            if (Focus != null && !Focus.CanBeHit) Focus = null; // won over or gone
            bool show = Focus != null && _session != null && _session.IsPlaying;
            _focusMarker.enabled = show;
            _focusArrow.enabled = show;
            if (!show) return;

            _focusMarker.transform.position = Focus.transform.position;
            _focusArrow.transform.position = Focus.transform.position + new Vector3(0f, 1.65f + Mathf.Sin(Time.time * 6f) * 0.05f, 0f);
            // Bright while in range, faded while out of range.
            float alpha = FocusInRange ? 1f : 0.35f;
            var c = new Color(Palette.Coral.r, Palette.Coral.g, Palette.Coral.b, alpha);
            _focusMarker.color = c;
            _focusArrow.color = c;
        }

        PasserBy FindNearestTarget()
        {
            if (FocusInRange) return Focus;
            // Nearest first, but anyone angry at this style only when nobody else is in range (they won't tip or
            // become fans). The police only if you click them.
            PasserBy best = null, angry = null;
            float bestSqr = Range * Range, angrySqr = Range * Range;
            foreach (var p in PasserBy.All)
            {
                if (!p.CanBeHit || p.IsOfficer) continue;
                float sqr = (p.transform.position - transform.position).sqrMagnitude;
                if (p.IsAngry) { if (sqr <= angrySqr) { angrySqr = sqr; angry = p; } }
                else if (sqr <= bestSqr) { bestSqr = sqr; best = p; }
            }
            return best != null ? best : angry;
        }

        /// <summary>Works out crit and genre bonus, then damages the target.</summary>
        /// <param name="extra">Flat damage added (or taken off) after everything else, e.g. a flam bomb's +/- 1.</param>
        /// <param name="sameNote">The same note has already hit someone else: no more experience for the hero.</param>
        public void ResolveHit(PasserBy target, float damageScale, Genre genre, float extra = 0f, bool sameNote = false)
        {
            if (target == null || !target.CanBeHit) return;
            bool crit = Random.value < CritChance;
            float genreMult = target.Taste.Likes(genre) ? Genres.MatchMultiplier
                : target.Taste.Dislikes(genre) ? Genres.HatedMultiplier : Genres.MismatchMultiplier;
            float dmg = Damage * damageScale * genreMult * Career.DamageMultiplier(genre) * Career.LevelGapFactor(target.Level)
                * (_session != null ? _session.SongPower(genre) : 1f) * (crit ? critMultiplier : 1f);
            if (extra != 0f) dmg = Mathf.Max(0.5f, dmg + extra);
            target.TakeHit(dmg, crit, genre, sameNote);
            if (crit && GuitarSynth.Instance != null) GuitarSynth.Instance.PlayCritAccent();
        }

        void PowerChord()
        {
            // Copy the list: hits can change it.
            var targets = PasserBy.All.ToArray();
            // Nerfed (was 0.4 + 0.2 a level): about 30% softer, since it hits everyone in range (the whole pub indoors).
            float scale = 0.3f + 0.14f * PowerChordLevel;
            foreach (var p in targets)
            {
                if (p == null || !p.CanBeHit) continue;
                if ((p.transform.position - transform.position).sqrMagnitude <= Range * Range)
                    ResolveHit(p, scale, CurrentGenre);
            }
            _pulseTime = 0f;
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.PlayPowerChord();
            _strumBounce = 1.5f;
            FloatingText.Popup(transform.position + Vector3.up * 0.8f, "POWER CHORD!", Genres.ColorOf(CurrentGenre), 20);
        }

        void UpdatePulse()
        {
            if (_pulseTime < 0f) return;
            _pulseTime += Time.deltaTime;
            const float duration = 0.45f;
            float t = _pulseTime / duration;
            if (t >= 1f)
            {
                _pulse.enabled = false;
                _pulseTime = -1f;
                return;
            }
            _pulse.enabled = true;
            _pulse.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, (VenueScene.Indoors ? VenueScene.RoomHalfWidth * 2f : range) * 2f, t);
            Color c = Genres.ColorOf(CurrentGenre);
            _pulse.color = new Color(c.r, c.g, c.b, 1f - t);
        }
    }
}
