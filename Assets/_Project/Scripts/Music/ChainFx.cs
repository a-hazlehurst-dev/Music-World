using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.Music
{
    /// <summary>
    /// Short-lived effects that make the Chain Chord easy to follow: a lightning arc from the listener just hit
    /// to the next one, a ring burst on each chain hit, and electrical sparks trailing behind chain notes.
    /// </summary>
    public class ChainFx : MonoBehaviour
    {
        const int Order = 29990; // just under the notes

        float _life, _age;
        float _growFrom = 1f, _growTo = 1f;
        SpriteRenderer[] _parts;
        float[] _alphas;
        bool _crackles; // flickers as it fades

        /// <summary>A jagged arc of light between two points, in the style's colour with a white core.</summary>
        public static void Bolt(Vector3 from, Vector3 to, Color color)
        {
            var go = new GameObject("ChainBolt");
            go.transform.position = Vector3.zero;
            Vector3 along = to - from;
            // A short hop gets fewer, smaller zigzags, or it's a scribble.
            int segments = Mathf.Clamp(Mathf.RoundToInt(along.magnitude * 4f), 3, 6);
            float jag = Mathf.Clamp(along.magnitude / 1.5f, 0.35f, 1f);
            var points = new Vector3[segments + 1];
            Vector3 side = new Vector3(-along.y, along.x, 0f).normalized;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float jitter = i == 0 || i == segments ? 0f : (i % 2 == 0 ? 1f : -1f) * Random.Range(0.15f, 0.3f) * jag;
                points[i] = from + along * t + side * jitter;
            }
            for (int i = 0; i < segments; i++)
            {
                Streak(go, points[i], points[i + 1], 0.22f, new Color(color.r, color.g, color.b, 0.45f), Order);
                Streak(go, points[i], points[i + 1], 0.1f, color, Order + 1);
                Streak(go, points[i], points[i + 1], 0.04f, Color.white, Order + 2);
            }
            Attach(go, 0.5f, 1f, 1f);
        }

        /// <summary>An expanding, fading ring where a chain note lands.</summary>
        public static void Burst(Vector3 at, Color color) => Burst(at, color, 1.6f);

        /// <summary>An expanding, fading ring that grows to the given size (world units across).</summary>
        public static void Burst(Vector3 at, Color color, float size)
        {
            var go = new GameObject("ChainBurst");
            go.transform.position = at;
            PlaceholderArt.CreateShape("Ring", PlaceholderArt.ThickRing, color, go.transform, Vector3.zero, Vector2.one, Order);
            PlaceholderArt.CreateShape("Flash", PlaceholderArt.Circle, new Color(1f, 1f, 1f, 0.6f), go.transform, Vector3.zero, Vector2.one * 0.45f, Order + 1);
            Attach(go, 0.4f, size * 0.25f, size);
        }

        /// <summary>A stretch of the live wire a chain note leaves behind it: a thin crackling zigzag from one point to the
        /// next, with a spark or two jumping off to the sides.</summary>
        public static void Sparks(Vector3 from, Vector3 to, Color color)
        {
            var go = new GameObject("ChainSparks");
            go.transform.position = Vector3.zero;
            Vector3 along = to - from;
            Vector3 side = new Vector3(-along.y, along.x, 0f).normalized;
            var glow = new Color(color.r, color.g, color.b, 0.6f);
            var core = Color.Lerp(color, Color.white, 0.75f);
            const int segments = 3;
            float way = Random.value < 0.5f ? 1f : -1f;
            Vector3 a = from;
            for (int i = 1; i <= segments; i++)
            {
                Vector3 b = from + along * (i / (float)segments);
                if (i < segments) b += side * (way * Random.Range(0.06f, 0.16f));
                Streak(go, a, b, 0.09f, glow, Order);
                Streak(go, a, b, 0.03f, core, Order + 1);
                if (i < segments && Random.value < 0.7f)
                {
                    // A spark jumping off the corner.
                    Vector3 tip = b + side * (way * Random.Range(0.12f, 0.28f)) + along.normalized * Random.Range(-0.15f, 0.15f);
                    Streak(go, b, tip, 0.06f, glow, Order);
                    Streak(go, b, tip, 0.02f, core, Order + 1);
                }
                way = -way;
                a = b;
            }
            Attach(go, 0.26f, 1f, 1f)._crackles = true;
        }

        /// <summary>A straight streak of light from a to b.</summary>
        static void Streak(GameObject go, Vector3 a, Vector3 b, float width, Color color, int order)
        {
            Vector3 along = b - a;
            PlaceholderArt.CreateRounded("Streak", width * 0.4f, color, go.transform, (a + b) * 0.5f, new Vector2(along.magnitude + width * 0.6f, width), order)
                .transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg);
        }

        static ChainFx Attach(GameObject go, float life, float growFrom, float growTo)
        {
            var fx = go.AddComponent<ChainFx>();
            fx._life = life;
            fx._growFrom = growFrom;
            fx._growTo = growTo;
            fx._parts = go.transform.GetComponentsInChildren<SpriteRenderer>();
            fx._alphas = new float[fx._parts.Length];
            for (int i = 0; i < fx._parts.Length; i++) fx._alphas[i] = fx._parts[i].color.a;
            go.transform.localScale = Vector3.one * growFrom;
            return fx;
        }

        void Update()
        {
            _age += Time.deltaTime;
            float t = _age / _life;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            transform.localScale = Vector3.one * Mathf.Lerp(_growFrom, _growTo, t);
            float fade = 1f - t * t;
            if (_crackles && Time.timeScale > 0f) fade *= Random.Range(0.35f, 1f);
            for (int i = 0; i < _parts.Length; i++)
            {
                var c = _parts[i].color;
                _parts[i].color = new Color(c.r, c.g, c.b, _alphas[i] * fade);
            }
        }
    }
}
