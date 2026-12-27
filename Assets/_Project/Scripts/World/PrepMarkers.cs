using MusicWorld.Core;
using MusicWorld.Player;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// What's drawn on the ground during the prep stage: the walkways tinted (they have to be kept clear), and under the
    /// mouse, the spot the item would take, green where it fits and red where it doesn't, with how far the music would reach.
    /// </summary>
    public class PrepMarkers : MonoBehaviour
    {
        const int Order = -1840; // on the ground, over the range ring and under everyone
        static readonly Color Fits = new Color(0.25f, 0.68f, 0.42f), Blocked = new Color(0.82f, 0.25f, 0.2f);

        BuskingSession _session;
        Busker _busker;
        SpriteRenderer _spot, _reach;

        public static PrepMarkers Create(BuskingSession session, Busker busker)
        {
            var markers = new GameObject("PrepMarkers").AddComponent<PrepMarkers>();
            markers._session = session;
            markers._busker = busker;
            foreach (var (min, max) in BuskingSession.Walkways())
                PlaceholderArt.CreateShape("Walkway", PlaceholderArt.Square, new Color(Blocked.r, Blocked.g, Blocked.b, 0.1f), markers.transform,
                    new Vector3(0f, (min + max) / 2f, 0f), new Vector2(VenueScene.HalfWidth * 2f, max - min), Order);
            markers._reach = PlaceholderArt.CreateShape("Reach", PlaceholderArt.Ring, Color.white, markers.transform, Vector3.zero, Vector2.one, Order + 1);
            markers._spot = PlaceholderArt.CreateShape("Spot", PlaceholderArt.Circle, Color.white, markers.transform, Vector3.zero, Vector2.one, Order + 2);
            markers.Aim(null, null);
            return markers;
        }

        /// <summary>Show the spot under the mouse (null: nowhere), and whether the item being placed fits there.</summary>
        public void Aim(Vector3? at, string whyNot)
        {
            bool busker = _session.Placing == PrepItem.Busker, member = _session.Placing == PrepItem.Member;
            if (_session.Placing == PrepItem.Nothing) at = null;
            _spot.enabled = at.HasValue;
            _reach.enabled = at.HasValue && whyNot == null && (busker || member) && !VenueScene.Indoors;
            if (!at.HasValue) return;
            var c = whyNot == null ? Fits : Blocked;
            _spot.color = new Color(c.r, c.g, c.b, 0.55f);
            _spot.transform.position = at.Value;
            _spot.transform.localScale = busker ? new Vector3(1.1f, 0.45f, 1f) : new Vector3(0.7f, 0.3f, 1f);
            _reach.color = new Color(c.r, c.g, c.b, 0.45f);
            _reach.transform.position = at.Value;
            _reach.transform.localScale = Vector3.one * _session.PlacingRange * 2f;
        }

        void Update()
        {
            if (_session == null || _session.CurrentPhase != BuskingSession.Phase.Prep) Destroy(gameObject);
        }
    }
}
