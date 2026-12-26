using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.Music
{
    /// <summary>
    /// Short-lived effects that make the Chain Chord easy to follow: a lightning arc from the listener just hit
    /// to the next one, a ring burst on each chain hit, and a glowing trail behind chain notes.
    /// </summary>
    public class ChainFx : MonoBehaviour
    {
        const int Order = 29990; // just under the notes

        float _life, _age;
        float _growFrom = 1f, _growTo = 1f;
        SpriteRenderer[] _parts;
        float[] _alphas;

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
                Vector3 a = points[i], b = points[i + 1];
                Vector3 mid = (a + b) * 0.5f;
                float len = (b - a).magnitude + 0.08f;
                float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                PlaceholderArt.CreateRounded("Glow", 0.07f, new Color(color.r, color.g, color.b, 0.45f), go.transform, mid, new Vector2(len, 0.22f), Order)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                PlaceholderArt.CreateRounded("Arc", 0.04f, color, go.transform, mid, new Vector2(len, 0.1f), Order + 1)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                PlaceholderArt.CreateRounded("Core", 0.02f, Color.white, go.transform, mid, new Vector2(len, 0.04f), Order + 2)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, angle);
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

        /// <summary>One glowing speck of a chain note's trail.</summary>
        public static void Speck(Vector3 at, Color color, float size)
        {
            var go = new GameObject("ChainSpeck");
            go.transform.position = at;
            PlaceholderArt.CreateShape("Speck", PlaceholderArt.Circle, new Color(color.r, color.g, color.b, 0.7f), go.transform, Vector3.zero, Vector2.one * size, Order);
            Attach(go, 0.3f, 1f, 0.3f);
        }

        static void Attach(GameObject go, float life, float growFrom, float growTo)
        {
            var fx = go.AddComponent<ChainFx>();
            fx._life = life;
            fx._growFrom = growFrom;
            fx._growTo = growTo;
            fx._parts = go.transform.GetComponentsInChildren<SpriteRenderer>();
            fx._alphas = new float[fx._parts.Length];
            for (int i = 0; i < fx._parts.Length; i++) fx._alphas[i] = fx._parts[i].color.a;
            go.transform.localScale = Vector3.one * growFrom;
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
            for (int i = 0; i < _parts.Length; i++)
            {
                var c = _parts[i].color;
                _parts[i].color = new Color(c.r, c.g, c.b, _alphas[i] * fade);
            }
        }
    }
}
