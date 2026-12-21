using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// A row of station ticket gates across the walkway. Passers-by line up with a lane as they reach it, and
    /// the paddles fold open for them (light green) and close again behind (light red).
    /// </summary>
    public class TicketGates : MonoBehaviour
    {
        /// <summary>Lane width (between posts) and how far either side of the gates people line up with a lane.</summary>
        const float LaneWidth = 0.8f, PostWidth = 0.3f, LineUpDistance = 1.8f, OpenDistance = 0.9f;
        const float PaddleLift = 0.32f, CabinetLength = 1.1f;

        float _x;
        float[] _postY;
        Transform[,] _paddles;   // [lane, 0 = lower half, 1 = upper half]
        SpriteRenderer[] _lights; // per post
        float[] _open;           // per lane, 0 closed .. 1 open

        static readonly Color Open = new Color(0.45f, 0.82f, 0.5f), Shut = new Color(0.9f, 0.35f, 0.32f);

        public static TicketGates Build(VenueScene scene, float x, Color trim)
        {
            var go = new GameObject("TicketGates");
            go.transform.SetParent(scene.transform, false);
            var gates = go.AddComponent<TicketGates>();
            gates._x = x;
            int posts = Mathf.RoundToInt((BuskingSession.StreetMaxY - BuskingSession.StreetMinY) / LaneWidth) + 1;
            gates._postY = new float[posts];
            gates._lights = new SpriteRenderer[posts];
            gates._paddles = new Transform[posts - 1, 2];
            gates._open = new float[posts - 1];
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
            // Paddles: two per lane, each folding back into its own post.
            for (int lane = 0; lane < posts - 1; lane++)
            {
                float mid = gates._postY[lane] + LaneWidth / 2f;
                var g = new GameObject("GateLane").transform;
                g.SetParent(go.transform, false);
                g.localPosition = new Vector3(x, mid, 0f);
                for (int half = 0; half < 2; half++)
                {
                    var paddle = PlaceholderArt.CreateShape("Paddle", PlaceholderArt.Square, new Color(0.93f, 0.95f, 0.98f, 0.8f), g,
                        Vector3.zero, new Vector2(0.07f, 0.1f), 1).transform;
                    gates._paddles[lane, half] = paddle;
                }
                YSort.Add(g.gameObject, true);
            }
            gates.PlacePaddles();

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
            float dt = Time.deltaTime;
            int lanes = _open.Length;
            var want = new bool[lanes];
            foreach (var p in PasserBy.All)
            {
                if (p == null || p.CurrentState != PasserBy.State.Walking) continue;
                var pos = p.transform.position;
                float dx = Mathf.Abs(pos.x - _x);
                if (dx > LineUpDistance) continue;
                int lane = Mathf.Clamp(Mathf.FloorToInt((pos.y - _postY[0]) / LaneWidth), 0, lanes - 1);
                // Line up with the middle of the lane, so nobody walks through a post.
                p.KeepToLane(_postY[lane] + LaneWidth / 2f);
                if (dx < OpenDistance) want[lane] = true;
            }
            for (int lane = 0; lane < lanes; lane++)
                _open[lane] = Mathf.MoveTowards(_open[lane], want[lane] ? 1f : 0f, dt * 5f);
            for (int i = 0; i < _lights.Length; i++)
            {
                bool open = (i > 0 && _open[i - 1] > 0.5f) || (i < lanes && _open[i] > 0.5f);
                _lights[i].color = open ? Open : Shut;
            }
            PlacePaddles();
        }

        /// <summary>Each paddle runs from its post's edge to the middle of the lane, shrinking back as it opens.</summary>
        void PlacePaddles()
        {
            float full = LaneWidth / 2f - PostWidth / 2f * 0.6f;
            for (int lane = 0; lane < _open.Length; lane++)
            {
                float len = Mathf.Max(0.02f, full * (1f - _open[lane]));
                for (int half = 0; half < 2; half++)
                {
                    // Lower half grows up from the lower post, upper half down from the upper post (local to the lane's middle).
                    float from = half == 0 ? -LaneWidth / 2f + PostWidth * 0.3f : LaneWidth / 2f - PostWidth * 0.3f;
                    float dir = half == 0 ? 1f : -1f;
                    var t = _paddles[lane, half];
                    t.localPosition = new Vector3(0f, from + dir * len / 2f + PaddleLift, 0f);
                    t.localScale = new Vector3(0.07f, len, 1f);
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
