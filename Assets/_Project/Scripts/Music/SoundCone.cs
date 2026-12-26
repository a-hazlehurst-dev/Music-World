using System.Collections.Generic;
using System.Linq;
using MusicWorld.Core;
using MusicWorld.Player;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Music
{
    /// <summary>
    /// A bass guitar's note: a cone of sound that spreads out from the busker towards their target. Everyone in the cone is
    /// hit as the front of the sound reaches them, harder the nearer they are to the line down its middle and to the busker.
    /// </summary>
    public class SoundCone : MonoBehaviour
    {
        /// <summary>From the middle line to either side of the cone (degrees).</summary>
        public const float HalfAngle = 18f;
        /// <summary>The share of a full hit on the middle line, and at the very edge.</summary>
        public const float CentreHit = 1f, EdgeHit = 0.3f;
        /// <summary>The share of that left by the time the sound gets to the end of its reach (all of it right beside the busker).</summary>
        public const float FarHit = 0.4f;
        /// <summary>How fast the sound spreads (units a second).</summary>
        const float Speed = 9f;
        /// <summary>The furthest it goes in a room, where the busker's range has no end.</summary>
        const float RoomReach = 12f;
        /// <summary>How deep the front is: someone further behind it than this walked in too late to be hit.</summary>
        const float FrontDepth = 0.8f;
        const float FadeSeconds = 0.25f, FillAlpha = 0.34f, WaveAlpha = 0.85f, WaveGap = 0.7f;
        const int Waves = 3, Order = 29980; // under the notes and bursts

        INotePlayer _busker;
        PasserBy _target;
        Genre _genre;
        Vector3 _from;      // where the busker stood, on the ground
        Vector2 _along;     // the middle line
        float _reach, _front, _fade = 1f;
        readonly HashSet<PasserBy> _hit = new HashSet<PasserBy>();
        SpriteRenderer _fill;
        readonly SpriteRenderer[] _waves = new SpriteRenderer[Waves];

        public static void Fire(INotePlayer busker, PasserBy target, Genre genre)
        {
            var go = new GameObject("SoundCone");
            var cone = go.AddComponent<SoundCone>();
            cone._busker = busker;
            cone._target = target;
            cone._genre = genre;
            cone._from = busker.transform.position;
            // Aimed at where they'll be when the sound gets to them.
            Vector2 to = target.transform.position - cone._from;
            Vector2 aim = to + (Vector2)target.Velocity * (to.magnitude / Speed);
            cone._along = aim.sqrMagnitude > 0.0001f ? aim.normalized : Vector2.down;
            cone._reach = Mathf.Min(busker.Range, RoomReach);

            go.transform.position = cone._from + new Vector3(0f, 0.3f, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(cone._along.y, cone._along.x) * Mathf.Rad2Deg);
            var c = Genres.ColorOf(genre);
            cone._fill = PlaceholderArt.CreateShape("Fill", PlaceholderArt.ConeFill, c, go.transform, Vector3.zero, Vector2.zero, Order);
            for (int i = 0; i < Waves; i++)
                cone._waves[i] = PlaceholderArt.CreateShape("Wave", PlaceholderArt.ConeWave, c, go.transform, Vector3.zero, Vector2.zero, Order + 1);
            cone.Draw();
        }

        /// <summary>The share of a full hit someone takes, this many degrees off the middle line (0 outside the cone) and this
        /// far along its reach (0 to 1).</summary>
        public static float HitAt(float degreesOff, float far) =>
            degreesOff > HalfAngle ? 0f : Mathf.Lerp(CentreHit, EdgeHit, degreesOff / HalfAngle) * Mathf.Lerp(1f, FarHit, far);

        void Update()
        {
            if (_front < _reach)
            {
                _front = Mathf.Min(_reach, _front + Speed * Time.deltaTime);
                HitFront();
            }
            else
            {
                _fade -= Time.deltaTime / FadeSeconds;
                if (_fade <= 0f)
                {
                    Destroy(gameObject);
                    return;
                }
            }
            Draw();
        }

        void HitFront()
        {
            foreach (var p in PasserBy.All.ToArray()) // (hits can change the list)
            {
                if (p == null || !p.CanBeHit || _hit.Contains(p)) continue;
                if (p.IsOfficer && p != _target) continue; // the police only if you aim at them
                Vector2 to = p.transform.position - _from;
                float away = to.magnitude;
                if (away > _front || away < _front - FrontDepth) continue;
                float share = HitAt(Vector2.Angle(_along, to), away / _reach);
                if (share <= 0f) continue;
                _busker.ResolveHit(p, share, _genre, 0f, _hit.Count > 0);
                _hit.Add(p);
            }
        }

        /// <summary>The cone fills in behind its front, brightest along the middle, with waves running up it that fade as
        /// they go, like the hit.</summary>
        void Draw()
        {
            var c = Genres.ColorOf(_genre);
            _fill.transform.localScale = Vector3.one * (_front * 2f);
            _fill.color = new Color(c.r, c.g, c.b, FillAlpha * _fade);
            for (int i = 0; i < Waves; i++)
            {
                float r = Mathf.Max(0f, _front - i * WaveGap);
                _waves[i].transform.localScale = Vector3.one * (r * 2f);
                _waves[i].color = new Color(c.r, c.g, c.b, WaveAlpha * _fade * (1f - i * 0.28f) * Mathf.Lerp(1f, FarHit, r / _reach));
            }
        }
    }
}
