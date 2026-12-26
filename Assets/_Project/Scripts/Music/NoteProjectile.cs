using System.Linq;
using MusicWorld.Core;
using MusicWorld.Player;
using MusicWorld.UI;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Music
{
    /// <summary>A musical note that flies from the busker (or one of their band) to a passer-by and hits on arrival.</summary>
    public class NoteProjectile : MonoBehaviour
    {
        const float Speed = 11f;
        const float BombSpeed = 5f;
        const float SparkSize = 0.09f;

        INotePlayer _busker;
        PasserBy _target;
        Genre _genre;
        float _wobble;
        float _damageScale = 1f;
        int _jumpsLeft;
        float _size;
        bool _bounced; // a keyboard's ordinary note that has already hit someone: no more experience for the hero
        bool _isChain;
        bool _isBomb;          // a drummer's beat: lobbed like a little bomb that bursts over an area
        float _startDist;
        Vector3 _landAt;       // a bomb flies to where its target was when thrown, not after them
        Transform _art;        // the drawn shape (lifted along the lob's arc)
        SpriteRenderer _spark;
        float _sparkTimer;
        Vector3 _sparkedFrom; // where the last of its sparks end

        /// <summary>How far a chain chord can jump from one listener to the next.</summary>
        public const float ChainReach = 3.5f;
        /// <summary>Each jump hits for this share of the hit before it.</summary>
        public const float ChainFalloff = 0.7f;
        /// <summary>How many times an ordinary keyboard note bounces on to someone else.</summary>
        public const int KeyboardBounces = 1;
        /// <summary>From this size up it's a Chain Chord's big note, not a keyboard's ordinary one.</summary>
        const float BigNote = 1.2f;

        /// <param name="dull">A drummer's hit that missed the beat: a grey, colourless bomb (and a weaker one: extraScale).</param>
        public static void Fire(INotePlayer busker, PasserBy target, Genre genre, float extraScale = 1f, bool dull = false)
        {
            // Keyboard: every note is a little chain of lightning, from the first person to someone near them.
            if (busker.Instrument == Instrument.Keyboard)
            {
                Fire(busker, target, genre, busker.transform.position + new Vector3(0.2f, 0.75f, 0f), extraScale, Instruments.NoteSizeOf(busker.Instrument), KeyboardBounces);
                return;
            }
            // Drums: a beat bomb thrown further lands a little softer.
            float scale = (busker.Instrument == Instrument.Drums ? Busker.DrumDistanceFactor(busker, target.transform.position) : 1f) * extraScale;
            Fire(busker, target, genre, busker.transform.position + new Vector3(0.2f, 0.75f, 0f), scale, 1f, 0, 0f, dull);
        }

        static readonly Color DullGrey = new Color(0.62f, 0.63f, 0.65f), DullBand = new Color(0.45f, 0.46f, 0.49f);

        /// <summary>A chain chord note: bigger, hits harder, and jumps on to someone nearby after it lands.</summary>
        public static void FireChain(INotePlayer busker, PasserBy target, Genre genre, float damageScale, int jumps)
        {
            Fire(busker, target, genre, busker.transform.position + new Vector3(0.2f, 0.75f, 0f), damageScale, 1.7f, jumps);
        }

        /// <summary>Drums: a flam, two silver-edged bombs, one from each stick a moment apart.</summary>
        public static void FireFlam(INotePlayer busker, PasserBy target, Genre genre, float damageScale)
        {
            var pos = busker.transform.position;
            FlamBomb(busker, target, genre, pos + new Vector3(-0.15f, 0.8f, 0f), damageScale, 0f, new Vector3(-0.22f, 0.05f, 0f));
            FlamBomb(busker, target, genre, pos + new Vector3(0.25f, 0.7f, 0f), damageScale, FlamAccentDelay, new Vector3(0.22f, -0.05f, 0f));
        }

        /// <summary>One flam bomb: the size of a normal beat bomb, landing just beside the other, its hit a normal
        /// bomb's give or take up to 1 point, with a shimmering silver outline.</summary>
        static void FlamBomb(INotePlayer busker, PasserBy target, Genre genre, Vector3 from, float damageScale, float delay, Vector3 landOffset)
        {
            var note = Fire(busker, target, genre, from, damageScale, 1f, 0, delay);
            note._landOffset = landOffset;
            note._landAt += landOffset;
            note._startDist = (note._landAt - note.transform.position).magnitude;
            note._extraDamage = Random.Range(-1f, 1f);
            if (note._isBomb)
            {
                note._silver = PlaceholderArt.CreateShape("SilverOutline", PlaceholderArt.ThickRing, FlamSilver, note._art, Vector3.zero, Vector2.one * 0.4f, 30000 - 1);
                note._glint = PlaceholderArt.CreateShape("SilverGlint", PlaceholderArt.Circle, Color.white, note._art, new Vector3(-0.13f, 0.13f, 0f), Vector2.one * 0.07f, 30000 + 4);
            }
        }

        static readonly Color FlamSilver = new Color(0.86f, 0.89f, 0.94f);
        bool _dull;                  // a missed-beat bomb: grey, with a grey burst
        float _extraDamage;          // a flam bomb's +/- 1
        SpriteRenderer _silver, _glint; // a flam bomb's shimmering outline and the glint running round it

        /// <summary>Drums: one of the Drum Roll's small bombs (launched one after another with a delay).</summary>
        /// <param name="landOffset">Where it lands relative to the target, so a volley spreads out around them.</param>
        /// <param name="at">Where the target was last seen: it still flies there if they've gone.</param>
        /// <param name="dull">A fumbled one: grey, like a hit that missed the beat.</param>
        public static void FireSmallBomb(INotePlayer busker, PasserBy target, Vector3 at, Genre genre, float damageScale, float delay, Vector3 landOffset = default, bool dull = false)
        {
            var note = Fire(busker, target, genre, busker.transform.position + new Vector3(Random.Range(-0.25f, 0.25f), 0.75f, 0f), damageScale, 0.65f, 0, delay, dull, at);
            note._landOffset = landOffset;
            note._landAt += landOffset;
            note._startDist = (note._landAt - note.transform.position).magnitude;
        }

        Vector3 _landOffset; // a bomb's landing spot relative to its target

        /// <summary>How far behind the first flam bomb the second leaves (seconds).</summary>
        public const float FlamAccentDelay = 0.06f;

        static NoteProjectile Fire(INotePlayer busker, PasserBy target, Genre genre, Vector3 from, float damageScale, float size, int jumps, float delay = 0f, bool dull = false, Vector3 lastSeen = default)
        {
            var go = new GameObject(jumps > 0 || size > 1.5f || busker.Instrument == Instrument.Keyboard ? "ChainNote" : busker.Instrument == Instrument.Drums ? "BeatBomb" : "Note");
            go.transform.position = from;
            go.transform.localScale = Vector3.one * busker.NoteScale * size; // a tired busker's notes come out smaller
            var note = go.AddComponent<NoteProjectile>();
            note._damageScale = damageScale;
            note._jumpsLeft = jumps;
            note._size = size;
            note._sparkedFrom = from;
            note._sparkTimer = 0.05f;
            note._isChain = jumps > 0 || size > 1.5f || busker.Instrument == Instrument.Keyboard; // (a flam's accent is big, but still a bomb)
            note._wait = delay;
            note._busker = busker;
            note._target = target;
            note._genre = genre;
            note._wobble = Random.Range(0f, 10f);

            Color c = dull ? DullGrey : Genres.ColorOf(genre);
            note._dull = dull;
            const int order = 30000;
            note._art = new GameObject("Art").transform;
            note._art.SetParent(go.transform, false);
            note._isBomb = !note._isChain && busker.Instrument == Instrument.Drums;
            if (!note._isChain) go.transform.localScale *= Instruments.NoteSizeOf(busker.Instrument);
            if (note._isBomb)
            {
                // Stronger bombs look bigger: Bigger Drums, the player's power and the power's own scale all show.
                float power = busker.PowerShown(genre) * damageScale;
                go.transform.localScale *= Mathf.Clamp(Mathf.Pow(power, 0.4f), 0.75f, 1.9f);
            }
            note._landAt = (target != null ? target.transform.position : lastSeen) + new Vector3(0f, 0.6f, 0f);
            // A bomb is thrown ahead of someone walking, to where they'll be when it lands.
            if (note._isBomb && target != null) note._landAt = note.Lead(target, from);
            note._startDist = (note._landAt - from).magnitude;
            if (note._isBomb)
            {
                // A little round bomb in the style's colour, with a dark band, a shine, a fuse and a fizzing spark.
                PlaceholderArt.CreateShape("Ball", PlaceholderArt.Circle, c, note._art, Vector3.zero, Vector2.one * 0.3f, order);
                PlaceholderArt.CreateShape("Band", PlaceholderArt.ThickRing, dull ? DullBand : Palette.Ink, note._art, Vector3.zero, Vector2.one * 0.31f, order + 1);
                PlaceholderArt.CreateShape("Shine", PlaceholderArt.Circle, new Color(1f, 1f, 1f, dull ? 0.25f : 0.7f), note._art, new Vector3(-0.06f, 0.06f, 0f), Vector2.one * 0.08f, order + 2);
                PlaceholderArt.CreateRounded("Fuse", 0.01f, Palette.GuitarNeck, note._art, new Vector3(0.05f, 0.18f, 0f), new Vector2(0.03f, 0.1f), order + 1)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, -25f);
                note._spark = PlaceholderArt.CreateShape("Spark", PlaceholderArt.Circle, dull ? new Color(0.8f, 0.8f, 0.8f) : Palette.Butter, note._art, new Vector3(0.08f, 0.24f, 0f), Vector2.one * SparkSize, order + 3);
                return note;
            }

            // A quaver: tilted oval head, stem and flag, drawn above everything else.
            go = note._art.gameObject;
            PlaceholderArt.CreateShape("Head", PlaceholderArt.Circle, c, go.transform, Vector3.zero, new Vector2(0.24f, 0.18f), order)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 20f);
            PlaceholderArt.CreateRounded("Stem", 0.02f, c, go.transform, new Vector3(0.1f, 0.2f, 0f), new Vector2(0.045f, 0.4f), order);
            PlaceholderArt.CreateShape("Flag", PlaceholderArt.Triangle, c, go.transform, new Vector3(0.18f, 0.32f, 0f), new Vector2(0.18f, 0.2f), order)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 120f);
            if (note._isChain)
            {
                // A glowing halo so the chain note stands out from ordinary notes.
                PlaceholderArt.CreateShape("Halo", PlaceholderArt.Circle, new Color(c.r, c.g, c.b, 0.35f), go.transform, new Vector3(0.06f, 0.12f, 0f), Vector2.one * 0.62f, order - 1);
                PlaceholderArt.CreateShape("HaloCore", PlaceholderArt.Circle, new Color(1f, 1f, 1f, 0.5f), go.transform, new Vector3(0.06f, 0.12f, 0f), Vector2.one * 0.34f, order - 1);
            }
            return note;
        }

        /// <summary>The chain jumps from the listener just hit to the nearest other listener in reach.</summary>
        void Jump()
        {
            Vector3 from = _target != null ? _target.transform.position : transform.position;
            PasserBy next = null;
            float bestSqr = ChainReach * ChainReach;
            foreach (var p in PasserBy.All)
            {
                if (p == null || p == _target || !p.CanBeHit || p.IsOfficer) continue; // (the police only if you aim at them)
                float sqr = (p.transform.position - from).sqrMagnitude;
                if (sqr <= bestSqr) { bestSqr = sqr; next = p; }
            }
            if (next == null) return;
            Vector3 start = from + new Vector3(0f, 0.6f, 0f);
            ChainFx.Bolt(start, next.transform.position + new Vector3(0f, 0.6f, 0f), Genres.ColorOf(_genre));
            bool big = _size >= BigNote;
            Fire(_busker, next, _genre, start, _damageScale * ChainFalloff, big ? 1.4f : _size, _jumpsLeft - 1)._bounced = !big;
            if (big) FloatingText.Popup(from + Vector3.up * 1.4f, "CHAIN!", Genres.ColorOf(_genre), 16);
        }

        /// <summary>A beat bomb bursts where it lands, hitting everyone close by: hardest in the middle,
        /// fading out to the edge. Whoever it was thrown at may have walked out of it by then.</summary>
        public const float ExplosionRadius = 1.4f, ExplosionCentre = 0.86f, ExplosionEdge = 0.38f; // (was 1.1 and 0.35 / 0.13, then 0.8 / 0.35; raised so drums keep pace with the guitar early on)

        void Explode()
        {
            var ground = _landAt - new Vector3(0f, 0.6f, 0f);
            foreach (var p in PasserBy.All.ToArray())
            {
                if (p == null || !p.CanBeHit) continue;
                float d = (p.transform.position - ground).magnitude;
                if (d <= ExplosionRadius)
                    _busker.ResolveHit(p, _damageScale * Mathf.Lerp(ExplosionCentre, ExplosionEdge, d / ExplosionRadius), _genre, _extraDamage);
            }
            ChainFx.Burst(_landAt, _dull ? DullGrey : Genres.ColorOf(_genre), ExplosionRadius * 2f);
        }

        /// <summary>How fast a bomb's landing spot can drift after its target (units a second): it follows a little,
        /// but slower than people walk, so someone walking on can still get clear.</summary>
        const float BombTracking = 0.8f;

        /// <summary>Where someone will be by the time a bomb from `from` reaches them, walking as they are now.</summary>
        Vector3 Lead(PasserBy target, Vector3 from)
        {
            var at = target.transform.position + new Vector3(0f, 0.6f, 0f);
            var v = target.Velocity; v.z = 0f;
            float t = (at - from).magnitude / BombSpeed;
            for (int i = 0; i < 3; i++) t = (at + v * t - from).magnitude / BombSpeed;
            return at + v * t;
        }

        void UpdateBomb()
        {
            if (_target != null && _target.CanBeHit)
                _landAt = Vector3.MoveTowards(_landAt, Lead(_target, transform.position) + _landOffset, BombTracking * Time.deltaTime);
            Vector3 to = _landAt - transform.position;
            float step = BombSpeed * Time.deltaTime;
            if (to.magnitude <= step + 0.05f)
            {
                Explode();
                Destroy(gameObject);
                return;
            }
            transform.position += to.normalized * step;
            _wobble += Time.deltaTime * 12f;
            // Lobbed: up and over in an arc, tumbling, with the fuse spark fizzing.
            float progress = _startDist > 0.01f ? Mathf.Clamp01(1f - to.magnitude / _startDist) : 1f;
            _art.localPosition = new Vector3(0f, Mathf.Sin(progress * Mathf.PI) * Mathf.Min(1.4f, 0.25f + _startDist * 0.25f), 0f);
            _art.localRotation = Quaternion.Euler(0f, 0f, -_wobble * 25f);
            // (The spark's scale is its size: flicker around that, not around 1, or it becomes a big yellow disc.)
            if (_spark != null) _spark.transform.localScale = Vector3.one * SparkSize * (0.7f + 0.5f * Mathf.Abs(Mathf.Sin(_wobble * 3f)));
            // A flam bomb's silver outline shimmers (brightening and pulsing) with a glint running round it.
            if (_silver != null)
            {
                float shimmer = 0.5f + 0.5f * Mathf.Sin(Time.time * 18f + _wobble);
                var sc = Color.Lerp(FlamSilver, Color.white, shimmer);
                _silver.color = new Color(sc.r, sc.g, sc.b, 0.75f + 0.25f * shimmer);
                _silver.transform.localScale = Vector3.one * 0.4f * (1f + 0.08f * shimmer);
                float a = Time.time * 9f;
                _glint.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.19f;
                _glint.color = new Color(1f, 1f, 1f, 0.6f + 0.4f * shimmer);
            }
        }

        float _wait; // seconds before it leaves the stick (a flam's accent)

        void Update()
        {
            if (_wait > 0f)
            {
                _wait -= Time.deltaTime;
                return;
            }
            if (_isBomb)
            {
                UpdateBomb();
                return;
            }
            if (_target == null || !_target.CanBeHit)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 to = _target.transform.position + new Vector3(0f, 0.6f, 0f) - transform.position;
            float step = Speed * Time.deltaTime;
            if (to.magnitude <= step + 0.15f)
            {
                _busker.ResolveHit(_target, _damageScale, _genre, 0f, _bounced);
                if (_isChain) ChainFx.Burst(_target.transform.position + new Vector3(0f, 0.6f, 0f), Genres.ColorOf(_genre), _size >= BigNote ? 1.6f : 1f);
                if (_jumpsLeft > 0) Jump();
                Destroy(gameObject);
                return;
            }
            transform.position += to.normalized * step;
            if (_isChain)
            {
                _sparkTimer -= Time.deltaTime;
                if (_sparkTimer <= 0f)
                {
                    Vector3 at = transform.position + new Vector3(0.06f, 0.12f, 0f);
                    ChainFx.Sparks(_sparkedFrom, at, Genres.ColorOf(_genre));
                    _sparkedFrom = at;
                    _sparkTimer = 0.05f;
                }
            }
            _wobble += Time.deltaTime * 12f;
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_wobble) * 15f);
        }
    }
}
