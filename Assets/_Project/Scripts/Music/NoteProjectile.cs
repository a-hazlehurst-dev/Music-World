using MusicWorld.Core;
using MusicWorld.Player;
using MusicWorld.UI;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Music
{
    /// <summary>A musical note that flies from the busker to a passer-by and hits on arrival.</summary>
    public class NoteProjectile : MonoBehaviour
    {
        const float Speed = 11f;

        Busker _busker;
        PasserBy _target;
        Genre _genre;
        float _wobble;
        float _damageScale = 1f;
        int _jumpsLeft;
        bool _isChain;
        float _speckTimer;

        /// <summary>How far a chain chord can jump from one listener to the next.</summary>
        public const float ChainReach = 3.5f;
        /// <summary>Each jump hits for this share of the hit before it.</summary>
        public const float ChainFalloff = 0.7f;

        public static void Fire(Busker busker, PasserBy target, Genre genre)
        {
            Fire(busker, target, genre, busker.transform.position + new Vector3(0.2f, 0.75f, 0f), 1f, 1f, 0);
        }

        /// <summary>A chain chord note: bigger, hits harder, and jumps on to someone nearby after it lands.</summary>
        public static void FireChain(Busker busker, PasserBy target, Genre genre, float damageScale, int jumps)
        {
            Fire(busker, target, genre, busker.transform.position + new Vector3(0.2f, 0.75f, 0f), damageScale, 1.7f, jumps);
        }

        static void Fire(Busker busker, PasserBy target, Genre genre, Vector3 from, float damageScale, float size, int jumps)
        {
            var go = new GameObject(jumps > 0 || size > 1f ? "ChainNote" : "Note");
            go.transform.position = from;
            go.transform.localScale = Vector3.one * busker.NoteScale * size; // a tired busker's notes come out smaller
            var note = go.AddComponent<NoteProjectile>();
            note._damageScale = damageScale;
            note._jumpsLeft = jumps;
            note._isChain = size > 1f;
            note._busker = busker;
            note._target = target;
            note._genre = genre;
            note._wobble = Random.Range(0f, 10f);

            // A quaver: tilted oval head, stem and flag, drawn above everything else.
            Color c = Genres.ColorOf(genre);
            const int order = 30000;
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
        }

        /// <summary>The chain jumps from the listener just hit to the nearest other listener in reach.</summary>
        void Jump()
        {
            Vector3 from = _target != null ? _target.transform.position : transform.position;
            PasserBy next = null;
            float bestSqr = ChainReach * ChainReach;
            foreach (var p in PasserBy.All)
            {
                if (p == null || p == _target || !p.CanBeHit) continue;
                float sqr = (p.transform.position - from).sqrMagnitude;
                if (sqr <= bestSqr) { bestSqr = sqr; next = p; }
            }
            if (next == null) return;
            Vector3 start = from + new Vector3(0f, 0.6f, 0f);
            ChainFx.Bolt(start, next.transform.position + new Vector3(0f, 0.6f, 0f), Genres.ColorOf(_genre));
            Fire(_busker, next, _genre, start, _damageScale * ChainFalloff, 1.4f, _jumpsLeft - 1);
            FloatingText.Popup(from + Vector3.up * 1.4f, "CHAIN!", Genres.ColorOf(_genre), 16);
        }

        void Update()
        {
            if (_target == null || !_target.CanBeHit)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 to = _target.transform.position + new Vector3(0f, 0.6f, 0f) - transform.position;
            float step = Speed * Time.deltaTime;
            if (to.magnitude <= step + 0.15f)
            {
                _busker.ResolveHit(_target, _damageScale, _genre);
                if (_isChain) ChainFx.Burst(_target.transform.position + new Vector3(0f, 0.6f, 0f), Genres.ColorOf(_genre));
                if (_jumpsLeft > 0) Jump();
                Destroy(gameObject);
                return;
            }
            transform.position += to.normalized * step;
            if (_isChain)
            {
                _speckTimer -= Time.deltaTime;
                if (_speckTimer <= 0f)
                {
                    ChainFx.Speck(transform.position + new Vector3(0.06f, 0.12f, 0f), Genres.ColorOf(_genre), 0.3f);
                    _speckTimer = 0.03f;
                }
            }
            _wobble += Time.deltaTime * 12f;
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_wobble) * 15f);
        }
    }
}
