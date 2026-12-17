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

        public float Damage => baseDamage * (1f + 0.25f * Career.Level(UpgradeId.Volume));
        public float AttackInterval => baseAttackInterval * Mathf.Pow(0.88f, Career.Level(UpgradeId.Strumming));
        public float CritChance => Mathf.Min(0.9f, baseCritChance + 0.05f * Career.Level(UpgradeId.StagePresence));
        public int PowerChordLevel => Career.Level(UpgradeId.PowerChord);

        BuskingSession _session;
        SpriteRenderer _rangeRing;
        SpriteRenderer _rangeFill;
        SpriteRenderer _guitar;
        SpriteRenderer _pulse;
        float _attackTimer;
        float _chordTimer;
        float _pulseTime = -1f;
        float _strumBounce;

        public void Init(BuskingSession session)
        {
            _session = session;

            _rangeFill = PlaceholderArt.CreateShape("RangeFill", PlaceholderArt.Circle, Color.white, transform,
                Vector3.zero, Vector2.one * range * 2f, 1);
            _rangeRing = PlaceholderArt.CreateShape("RangeRing", PlaceholderArt.Ring, Color.white, transform,
                Vector3.zero, Vector2.one * range * 2f, 2);
            _pulse = PlaceholderArt.CreateShape("PowerChordPulse", PlaceholderArt.Ring, Color.white, transform,
                Vector3.zero, Vector2.one, 3);
            _pulse.enabled = false;

            PlaceholderArt.CreateShape("Mat", PlaceholderArt.Square, new Color(0.55f, 0.2f, 0.2f), transform,
                new Vector3(0f, -0.1f, 0f), new Vector2(1.6f, 1.1f), 5);
            PlaceholderArt.CreateShape("GuitarCase", PlaceholderArt.Square, new Color(0.15f, 0.12f, 0.1f), transform,
                new Vector3(1.1f, -0.35f, 0f), new Vector2(0.5f, 0.3f), 6);
            PlaceholderArt.CreateShape("Body", PlaceholderArt.Circle, new Color(0.25f, 0.3f, 0.45f), transform,
                Vector3.zero, new Vector2(0.75f, 0.75f), 10);
            PlaceholderArt.CreateShape("Head", PlaceholderArt.Circle, new Color(0.96f, 0.82f, 0.68f), transform,
                new Vector3(0f, 0.1f, 0f), new Vector2(0.38f, 0.38f), 12);
            _guitar = PlaceholderArt.CreateShape("Guitar", PlaceholderArt.Circle, new Color(0.8f, 0.55f, 0.25f), transform,
                new Vector3(0.15f, -0.2f, 0f), new Vector2(0.45f, 0.35f), 11);
            PlaceholderArt.CreateShape("Neck", PlaceholderArt.Square, new Color(0.35f, 0.22f, 0.1f), transform,
                new Vector3(-0.25f, -0.05f, 0f), new Vector2(0.5f, 0.07f), 11).transform.localRotation = Quaternion.Euler(0, 0, 20f);

            SetGenre(CurrentGenre);
        }

        public void SetGenre(Genre genre)
        {
            CurrentGenre = genre;
            Color c = Genres.ColorOf(genre);
            _rangeRing.color = new Color(c.r, c.g, c.b, 0.55f);
            _rangeFill.color = new Color(c.r, c.g, c.b, 0.07f);
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetGenre(genre);
        }

        void Update()
        {
            ReadGenreKeys();

            _strumBounce = Mathf.MoveTowards(_strumBounce, 0f, Time.deltaTime * 4f);
            _guitar.transform.localScale = new Vector3(0.45f, 0.35f, 1f) * (1f + _strumBounce * 0.25f);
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
                GuitarSynth.Instance.volume = GuitarSynth.Instance.volume > 0f ? 0f : 0.6f;
        }

        PasserBy FindNearestTarget()
        {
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
            float dmg = Damage * damageScale * genreMult * (crit ? critMultiplier : 1f);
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
            FloatingText.Popup(transform.position + Vector3.up * 0.6f, "POWER CHORD!", Genres.ColorOf(CurrentGenre), 20);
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
