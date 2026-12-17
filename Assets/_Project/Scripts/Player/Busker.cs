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
        public float baseDamage = 8f;
        public float baseAttackInterval = 0.7f;
        public float baseCritChance = 0.10f;
        public float critMultiplier = 2.5f;
        public float powerChordInterval = 5f;

        public Genre CurrentGenre { get; private set; } = Genre.Folk;

        // Upgrades only work as far as the current style's skill level allows (powers belong to the style).
        public float Damage => baseDamage * (1f + 0.25f * Career.ActiveLevel(UpgradeId.Volume, CurrentGenre));
        /// <summary>Faster with the Strumming upgrade; slower when the busker is tired.</summary>
        public float AttackInterval => baseAttackInterval * Mathf.Pow(0.88f, Career.ActiveLevel(UpgradeId.Strumming, CurrentGenre)) / Career.TiredFactor;
        public float CritChance => Mathf.Min(0.9f, baseCritChance + 0.05f * Career.ActiveLevel(UpgradeId.StagePresence, CurrentGenre));
        public int PowerChordLevel => Career.ActiveLevel(UpgradeId.PowerChord, CurrentGenre);

        BuskingSession _session;
        SpriteRenderer _rangeRing;
        SpriteRenderer _rangeFill;
        Transform _guitar;
        Transform _coinParent;
        readonly System.Collections.Generic.List<GameObject> _coins = new System.Collections.Generic.List<GameObject>();
        SpriteRenderer _pulse;
        float _attackTimer;
        float _chordTimer;
        float _pulseTime = -1f;
        float _strumBounce;

        public void Init(BuskingSession session)
        {
            _session = session;

            // Range indicator lives on the ground, under everyone, so it isn't a child of the busker.
            var ground = new GameObject("BuskerRange").transform;
            ground.position = transform.position;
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

            // Open guitar case in front, collecting coins.
            var guitarCase = new GameObject("GuitarCase").transform;
            guitarCase.SetParent(transform, false);
            guitarCase.localPosition = new Vector3(0f, -0.75f, 0f);
            PlaceholderArt.CreateRounded("Case", 0.2f, Palette.Ink, guitarCase, Vector3.zero, new Vector2(1.15f, 0.42f), 10);
            PlaceholderArt.CreateRounded("Lining", 0.14f, Palette.CaseLining, guitarCase, Vector3.zero, new Vector2(0.98f, 0.28f), 11);
            _coinParent = guitarCase;

            SetGenre(CurrentGenre);
        }

        Transform _look;

        /// <summary>Rebuilds the busker's body and guitar, e.g. after the player picks a gender.</summary>
        public void RebuildLook()
        {
            // The busker: same style as everyone else, in a bright yellow top with a ginger mop.
            // Gender changes the look; buskers are always 18.
            if (_look != null) Destroy(_look.gameObject);
            _look = new GameObject("Look").transform;
            _look.SetParent(transform, false);
            var rig = CharacterRig.Build(_look, Palette.BuskerShirt, Palette.Skin[0], Palette.Hair[0], 1.1f,
                Career.BuskerGender, Career.BuskerAge, 1234);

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
            YSort.Add(gameObject, true);
        }

        void Update()
        {
            ReadGenreKeys();
            if (_session != null && _session.IsPlaying) ReadMouseFocus();
            UpdateFocusMarker();

            _strumBounce = Mathf.MoveTowards(_strumBounce, 0f, Time.deltaTime * 4f);
            _guitar.localScale = Vector3.one * (1f + _strumBounce * 0.15f);
            UpdatePulse();

            if (_session == null || !_session.IsPlaying) return;

            _attackTimer -= Time.deltaTime;
            if (_attackTimer <= 0f)
            {
                var target = FindNearestTarget();
                if (target != null)
                {
                    NoteProjectile.Fire(this, target, CurrentGenre);
                    if (GuitarSynth.Instance != null) GuitarSynth.Instance.PlayAttackNote();
                    _attackTimer = AttackInterval;
                    _strumBounce = 1f;
                }
            }

            if (PowerChordLevel > 0)
            {
                _chordTimer -= Time.deltaTime;
                if (_chordTimer <= 0f && FindNearestTarget() != null)
                {
                    PowerChord();
                    _chordTimer = powerChordInterval;
                }
            }
        }

        void ReadGenreKeys()
        {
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
                             (Focus.transform.position - transform.position).sqrMagnitude <= range * range;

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
            PasserBy best = null;
            float bestSqr = range * range;
            foreach (var p in PasserBy.All)
            {
                if (!p.CanBeHit) continue;
                float sqr = (p.transform.position - transform.position).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Works out crit and genre bonus, then damages the target.</summary>
        public void ResolveHit(PasserBy target, float damageScale, Genre genre)
        {
            if (target == null || !target.CanBeHit) return;
            bool crit = Random.value < CritChance;
            float genreMult = genre == target.PreferredGenre ? Genres.MatchMultiplier : Genres.MismatchMultiplier;
            float dmg = Damage * damageScale * genreMult * Career.GenreDamageMultiplier(genre) * (crit ? critMultiplier : 1f);
            target.TakeHit(dmg, crit, genre);
            if (crit && GuitarSynth.Instance != null) GuitarSynth.Instance.PlayCritAccent();
        }

        void PowerChord()
        {
            // Copy the list: hits can change it.
            var targets = PasserBy.All.ToArray();
            float scale = 0.4f + 0.2f * PowerChordLevel;
            foreach (var p in targets)
            {
                if (p == null || !p.CanBeHit) continue;
                if ((p.transform.position - transform.position).sqrMagnitude <= range * range)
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
            _pulse.transform.localScale = Vector3.one * Mathf.Lerp(0.5f, range * 2f, t);
            Color c = Genres.ColorOf(CurrentGenre);
            _pulse.color = new Color(c.r, c.g, c.b, 1f - t);
        }
    }
}
