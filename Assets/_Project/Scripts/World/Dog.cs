using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// A dog on a lead, walking at its owner's heel. Dog walkers bring one. It trots after the owner,
    /// sits when they stop to listen, and goes wherever they go (including through shop doors).
    /// Drawn from simple shapes, side-on, facing the way it's moving.
    /// </summary>
    public class Dog : MonoBehaviour
    {
        static readonly Color[] Coats =
        {
            new Color(0.62f, 0.42f, 0.27f), // brown
            new Color(0.93f, 0.86f, 0.72f), // cream
            new Color(0.25f, 0.23f, 0.28f), // black
            new Color(0.85f, 0.55f, 0.30f), // ginger
            new Color(0.70f, 0.70f, 0.74f), // grey
        };

        /// <summary>Where the lead is held, relative to the owner's feet.</summary>
        static readonly Vector3 HandOffset = new Vector3(0.26f, 0.42f, 0f);
        /// <summary>How far behind and below the owner the dog likes to be.</summary>
        const float HeelDistance = 0.55f;

        Transform _owner;
        Transform _look;     // flipped to face left or right
        Transform _body;     // bobs while trotting
        Transform[] _legs;
        Transform _tail;
        Transform _lead;
        float _facing = 1f;
        float _trot;
        Vector3 _lastOwnerPos;

        public static Dog Create(Transform owner, float scale)
        {
            var go = new GameObject("Dog");
            go.transform.position = owner.position + new Vector3(-HeelDistance, -0.12f, 0f);
            var dog = go.AddComponent<Dog>();
            dog.Build(owner, scale);
            YSort.Add(go, false);
            return dog;
        }

        void Build(Transform owner, float scale)
        {
            _owner = owner;
            _lastOwnerPos = owner.position;
            var coat = Coats[Random.Range(0, Coats.Length)];
            var dark = Color.Lerp(coat, Palette.Ink, 0.35f);

            PlaceholderArt.CreateShape("Shadow", PlaceholderArt.Circle, Palette.Shadow, transform,
                Vector3.zero, new Vector2(0.62f, 0.16f) * scale, 0);

            _look = new GameObject("Look").transform;
            _look.SetParent(transform, false);
            _look.localScale = Vector3.one * scale;

            _legs = new Transform[4];
            float[] legX = { -0.2f, -0.1f, 0.12f, 0.22f };
            for (int i = 0; i < 4; i++)
                _legs[i] = PlaceholderArt.CreateRounded("Leg", 0.03f, i % 2 == 0 ? dark : coat, _look,
                    new Vector3(legX[i], 0.1f, 0f), new Vector2(0.07f, 0.2f), 1).transform;

            _body = new GameObject("Body").transform;
            _body.SetParent(_look, false);
            PlaceholderArt.CreateRounded("Torso", 0.11f, coat, _body, new Vector3(0f, 0.26f, 0f), new Vector2(0.56f, 0.24f), 2);
            _tail = PlaceholderArt.CreateRounded("Tail", 0.03f, coat, _body, new Vector3(-0.3f, 0.36f, 0f), new Vector2(0.06f, 0.2f), 1).transform;
            PlaceholderArt.CreateShape("Head", PlaceholderArt.Circle, coat, _body, new Vector3(0.3f, 0.42f, 0f), Vector2.one * 0.24f, 3);
            PlaceholderArt.CreateRounded("Snout", 0.05f, coat, _body, new Vector3(0.42f, 0.39f, 0f), new Vector2(0.14f, 0.1f), 3);
            PlaceholderArt.CreateShape("Nose", PlaceholderArt.Circle, Palette.Ink, _body, new Vector3(0.49f, 0.4f, 0f), Vector2.one * 0.05f, 4);
            PlaceholderArt.CreateShape("Eye", PlaceholderArt.Circle, Palette.Ink, _body, new Vector3(0.33f, 0.46f, 0f), Vector2.one * 0.04f, 4);
            PlaceholderArt.CreateRounded("Ear", 0.04f, dark, _body, new Vector3(0.24f, 0.46f, 0f), new Vector2(0.08f, 0.16f), 4);
            PlaceholderArt.CreateRounded("Collar", 0.02f, Palette.AwningRed, _body, new Vector3(0.2f, 0.34f, 0f), new Vector2(0.05f, 0.16f), 4);

            // The lead: a thin strip stretched between the owner's hand and the collar each frame.
            _lead = PlaceholderArt.CreateShape("Lead", PlaceholderArt.Square, Palette.Ink, transform,
                Vector3.zero, Vector2.one, 5).transform;
        }

        void LateUpdate()
        {
            if (_owner == null)
            {
                Destroy(gameObject);
                return;
            }
            float dt = Time.deltaTime;

            // Face the way the owner is going.
            float moved = _owner.position.x - _lastOwnerPos.x;
            bool ownerMoving = (_owner.position - _lastOwnerPos).sqrMagnitude > 0.000001f;
            if (Mathf.Abs(moved) > 0.0005f) _facing = Mathf.Sign(moved);
            _lastOwnerPos = _owner.position;

            // Trot after the owner: at their heel, a little lower so it reads as beside their feet.
            var target = _owner.position + new Vector3(-_facing * HeelDistance, -0.12f, 0f);
            float dist = Vector3.Distance(transform.position, target);
            float speed = Mathf.Max(1.2f, dist * 5f);
            target = Obstacles.OutOfTheWay(target); // (beside the bench its owner is on, not under it)
            var step = Vector3.MoveTowards(transform.position, target, speed * dt);
            // Round benches and bins like its owner (unless it's fallen well behind: then straight to them).
            transform.position = dist < 1.5f ? Obstacles.Steer(transform.position, step, true, target) : step;
            bool trotting = ownerMoving || dist > 0.05f;

            // Shrink with the owner when they go through a door.
            transform.localScale = _owner.localScale;

            var face = _look.localScale;
            face.x = Mathf.Abs(face.x) * _facing;
            _look.localScale = face;

            // Legs and a bob while trotting; a wagging tail when sitting with a listening owner.
            _trot += dt * (trotting ? 14f : 6f);
            float s = Mathf.Sin(_trot);
            for (int i = 0; i < _legs.Length; i++)
            {
                var p = _legs[i].localPosition;
                p.y = 0.1f + (trotting ? Mathf.Max(0f, (i % 2 == 0 ? s : -s)) * 0.05f : 0f);
                _legs[i].localPosition = p;
            }
            _body.localPosition = new Vector3(0f, trotting ? Mathf.Abs(s) * 0.03f : 0f, 0f);
            _tail.localRotation = Quaternion.Euler(0f, 0f, 20f + s * (trotting ? 10f : 30f));

            // Lead from the owner's hand (on the dog's side) to the collar.
            var hand = _owner.position + new Vector3(-_facing * HandOffset.x, HandOffset.y, 0f) * _owner.localScale.x;
            var collar = transform.position + new Vector3(_facing * 0.2f, 0.36f, 0f) * transform.localScale.x;
            var d = hand - collar;
            _lead.position = (hand + collar) * 0.5f;
            _lead.localScale = new Vector3(Mathf.Max(0.01f, d.magnitude), 0.025f, 1f);
            _lead.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
    }
}
