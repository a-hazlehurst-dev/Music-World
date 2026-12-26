using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// A row of station turnstiles across the walkway. People go through the middle of a lane (see
    /// VenueScene.Way), and each one who goes through turns that lane's three-armed turnstile a third of a turn (light green while it turns).
    /// </summary>
    public class TicketGates : MonoBehaviour
    {
        /// <summary>Lane width (between posts), and how near the gates someone in a lane turns its turnstile.</summary>
        const float LaneWidth = 0.8f, OpenDistance = 0.7f;
        static int Posts => Mathf.RoundToInt((BuskingSession.StreetMaxY - BuskingSession.StreetMinY) / LaneWidth) + 1;
        static int LaneAt(float y) => Mathf.Clamp(Mathf.FloorToInt((y - BuskingSession.StreetMinY) / LaneWidth), 0, Posts - 2);
        /// <summary>The middle of the lane nearest y: the way through, clear of the cabinets.</summary>
        public static float LaneMiddle(float y) => BuskingSession.StreetMinY + (LaneAt(y) + 0.5f) * LaneWidth;
        const float HubLift = 0.42f, ArmLength = 0.5f, CabinetLength = 1.1f;
        /// <summary>How fast a turnstile turns (degrees a second); each person turns it 120.</summary>
        const float TurnSpeed = 300f;

        float _x;
        float[] _postY;
        Transform[,] _arms;      // [lane, arm 0-2]
        SpriteRenderer[] _lights; // per post
        float[] _angle, _target; // per lane: the turnstile's turn now, and where it's turning to
        System.Collections.Generic.HashSet<PasserBy>[] _through; // per lane: who's in it now (each turns it once)

        static readonly Color Open = new Color(0.45f, 0.82f, 0.5f), Shut = new Color(0.9f, 0.35f, 0.32f);

        public static TicketGates Build(VenueScene scene, float x, Color trim)
        {
            var go = new GameObject("TicketGates");
            go.transform.SetParent(scene.transform, false);
            var gates = go.AddComponent<TicketGates>();
            gates._x = x;
            int posts = Posts;
            gates._postY = new float[posts];
            gates._lights = new SpriteRenderer[posts];
            gates._arms = new Transform[posts - 1, 3];
            gates._angle = new float[posts - 1];
            gates._target = new float[posts - 1];
            gates._through = new System.Collections.Generic.HashSet<PasserBy>[posts - 1];
            for (int i = 0; i < posts - 1; i++) gates._through[i] = new System.Collections.Generic.HashSet<PasserBy>();
            for (int i = 0; i < posts; i++)
            {
                float y = BuskingSession.StreetMinY + i * LaneWidth;
                gates._postY[i] = y;
                var post = new GameObject("GatePost").transform;
                post.SetParent(go.transform, false);
                post.localPosition = new Vector3(x, y, 0f);
                // A barrier cabinet, long in the walking direction, with a reader pad and a light on top.
                PlaceholderArt.CreateShape("Shadow", PlaceholderArt.Circle, Palette.Shadow, post, Vector3.zero, new Vector2(1.2f, 0.26f), 0);
                PlaceholderArt.CreateRounded("Cabinet", 0.08f, Hex("#8D93A6"), post, new Vector3(0f, 0.26f, 0f), new Vector2(CabinetLength, 0.52f), 1);
                PlaceholderArt.CreateRounded("Trim", 0.03f, trim, post, new Vector3(0f, 0.3f, 0f), new Vector2(CabinetLength, 0.07f), 2);
                PlaceholderArt.CreateRounded("Top", 0.05f, Hex("#5A607A"), post, new Vector3(0f, 0.53f, 0f), new Vector2(CabinetLength + 0.04f, 0.1f), 2);
                PlaceholderArt.CreateRounded("Reader", 0.03f, Palette.Butter, post, new Vector3(-0.3f, 0.6f, 0f), new Vector2(0.2f, 0.07f), 3);
                PlaceholderArt.CreateRounded("Reader", 0.03f, Palette.Butter, post, new Vector3(0.3f, 0.6f, 0f), new Vector2(0.2f, 0.07f), 3);
                var light = PlaceholderArt.CreateRounded("Light", 0.03f, Shut, post, new Vector3(0f, 0.6f, 0f), new Vector2(0.18f, 0.08f), 3);
                gates._lights[i] = light;
                YSort.Add(post.gameObject, true);
            }
            // Turnstiles: a hub on the side of each lane's front cabinet, with three arms; one always bars the lane.
            for (int lane = 0; lane < posts - 1; lane++)
            {
                var g = new GameObject("Turnstile").transform;
                g.SetParent(go.transform, false);
                g.localPosition = new Vector3(x, gates._postY[lane] - 0.03f, 0f); // just in front of its cabinet
                for (int arm = 0; arm < 3; arm++)
                    gates._arms[lane, arm] = PlaceholderArt.CreateShape("Arm", PlaceholderArt.Square, Hex("#E8EBF1"), g,
                        Vector3.zero, new Vector2(0.1f, ArmLength), 1).transform;
                PlaceholderArt.CreateShape("Hub", PlaceholderArt.Circle, Hex("#5A607A"), g, new Vector3(0f, HubLift, 0f), Vector2.one * 0.2f, 2);
                PlaceholderArt.CreateShape("HubCap", PlaceholderArt.Circle, Hex("#D9DDE6"), g, new Vector3(0f, HubLift, 0f), Vector2.one * 0.09f, 3);
                YSort.Add(g.gameObject, true);
            }
            gates.PlaceArms();

            // A railing from the front gate along to the end of the station: the only way to the platform
            // tunnels is through the turnstiles.
            scene.HasTicketGates = true;
            var rail = new GameObject("Railing").transform;
            rail.SetParent(go.transform, false);
            rail.localPosition = new Vector3(0f, VenueScene.FenceY, 0f);
            float start = x + CabinetLength / 2f - 0.1f, end = VenueScene.HalfWidth;
            for (float px = start; px <= end + 0.01f; px += 1.2f)
            {
                PlaceholderArt.CreateShape("Shadow", PlaceholderArt.Circle, Palette.Shadow, rail, new Vector3(px, 0f, 0f), new Vector2(0.3f, 0.1f), 0);
                PlaceholderArt.CreateRounded("RailPost", 0.03f, Hex("#5A607A"), rail, new Vector3(px, 0.42f, 0f), new Vector2(0.09f, 0.84f), 1);
            }
            foreach (float h in new[] { 0.8f, 0.45f })
                PlaceholderArt.CreateShape("Rail", PlaceholderArt.Square, Hex("#8D93A6"), rail, new Vector3((start + end) / 2f, h, 0f), new Vector2(end - start, 0.07f), 2);
            PlaceholderArt.CreateShape("RailTrim", PlaceholderArt.Square, trim, rail, new Vector3((start + end) / 2f, 0.62f, 0f), new Vector2(end - start, 0.05f), 2);
            for (float px = start + 3f; px < end - 1f; px += 7f)
            {
                PlaceholderArt.CreateRounded("RailSign", 0.04f, Palette.Cream, rail, new Vector3(px, 0.62f, 0f), new Vector2(1.5f, 0.3f), 3);
                PixelText.Create("RailSignText", "TICKETS ONLY", Palette.Ink, rail, new Vector3(px, 0.62f, 0f), 0.13f, 4);
            }
            YSort.Add(rail.gameObject, true);

            // Sign at the front end: which way is in and which is out.
            var sign = new GameObject("GateSign").transform;
            sign.SetParent(go.transform, false);
            sign.localPosition = new Vector3(x, BuskingSession.StreetMinY - 0.35f, 0f);
            PlaceholderArt.CreateRounded("Pole", 0.03f, Palette.Ink, sign, new Vector3(0f, 0.8f, 0f), new Vector2(0.08f, 1.6f), 1);
            PlaceholderArt.CreateRounded("Board", 0.06f, Palette.Ink, sign, new Vector3(0f, 1.62f, 0f), new Vector2(1.9f, 0.62f), 2);
            PixelText.Create("In", "ENTRANCE >", Open, sign, new Vector3(0f, 1.76f, 0f), 0.16f, 3);
            PixelText.Create("Out", "< EXIT", Shut, sign, new Vector3(0f, 1.48f, 0f), 0.16f, 3);
            YSort.Add(sign.gameObject, true);
            return gates;
        }

        void Update()
        {
            if (_through == null || _angle == null || _postY == null) return; // set-up lost to a script reload during Play mode
            float dt = Time.deltaTime;
            int lanes = _angle.Length;
            var busy = new bool[lanes];
            foreach (var set in _through) set.RemoveWhere(p => p == null || Mathf.Abs(p.transform.position.x - _x) > OpenDistance);
            foreach (var p in PasserBy.All)
            {
                if (p == null || p.CurrentState == PasserBy.State.GoingInside) continue;
                var pos = p.transform.position;
                if (Mathf.Abs(pos.x - _x) > OpenDistance || pos.y < _postY[0]) continue;
                int lane = LaneAt(pos.y);
                busy[lane] = true;
                // Pushing through: a third of a turn per person.
                if (_through[lane].Add(p)) _target[lane] += 120f;
            }
            for (int lane = 0; lane < lanes; lane++)
                _angle[lane] = Mathf.MoveTowards(_angle[lane], _target[lane], TurnSpeed * dt);
            for (int i = 0; i < _lights.Length; i++)
            {
                bool Turning(int lane) => lane >= 0 && lane < lanes && (busy[lane] || _angle[lane] < _target[lane]);
                _lights[i].color = Turning(i - 1) || Turning(i) ? Open : Shut;
            }
            PlaceArms();
        }

        /// <summary>
        /// The three arms seen from the side: the turnstile's wheel is tilted, so an arm at angle a points
        /// (sin a squashed, cos a) on screen; at 0 it points straight back across the lane, barring it.
        /// </summary>
        void PlaceArms()
        {
            for (int lane = 0; lane < _angle.Length; lane++)
            {
                for (int arm = 0; arm < 3; arm++)
                {
                    float a = (_angle[lane] + arm * 120f) * Mathf.Deg2Rad;
                    var dir = new Vector2(Mathf.Sin(a) * 0.55f, Mathf.Cos(a));
                    float len = ArmLength * dir.magnitude;
                    var t = _arms[lane, arm];
                    t.localPosition = new Vector3(dir.x * ArmLength / 2f, HubLift + dir.y * ArmLength / 2f, 0f);
                    t.localScale = new Vector3(0.1f, Mathf.Max(0.02f, len), 1f);
                    t.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg);
                }
            }
        }

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }
}
