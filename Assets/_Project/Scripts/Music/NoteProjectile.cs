using MusicWorld.Core;
using MusicWorld.Player;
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

        public static void Fire(Busker busker, PasserBy target, Genre genre)
        {
            var go = new GameObject("Note");
            go.transform.position = busker.transform.position + new Vector3(0.2f, 0.75f, 0f);
            go.transform.localScale = Vector3.one * busker.NoteScale; // a tired busker's notes come out smaller
            var note = go.AddComponent<NoteProjectile>();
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
                _busker.ResolveHit(_target, 1f, _genre);
                Destroy(gameObject);
                return;
            }
            transform.position += to.normalized * step;
            _wobble += Time.deltaTime * 12f;
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_wobble) * 15f);
        }
    }
}
