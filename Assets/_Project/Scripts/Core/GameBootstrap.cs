using MusicWorld.Music;
using MusicWorld.Player;
using MusicWorld.UI;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MusicWorld.Core
{
    /// <summary>
    /// Builds the whole prototype at runtime: camera, street, busker, session and UI.
    /// Put this on one empty GameObject in a scene (menu: Music World > Create Busking Scene) and press Play.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        static readonly Color Background = new Color(0.22f, 0.24f, 0.22f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCareer() => Career.Reset();

        void Start()
        {
            var cam = EnsureCamera();
            EnsureGlobalLight();
            BuildStreet();

            // Code-generated acoustic guitar: no audio files needed.
            var synthGo = new GameObject("GuitarSynth");
            synthGo.AddComponent<AudioSource>();
            synthGo.AddComponent<GuitarSynth>();

            var buskerGo = new GameObject("Busker");
            buskerGo.transform.position = new Vector3(0f, -2.4f, 0f);
            var busker = buskerGo.AddComponent<Busker>();

            var session = new GameObject("BuskingSession").AddComponent<BuskingSession>();
            session.Init(busker);
            busker.Init(session);

            var hud = new GameObject("HUD").AddComponent<BuskingHUD>();
            hud.Init(session, busker, cam);
        }

        /// <summary>Finds or creates an orthographic main camera framing the street.</summary>
        public static Camera EnsureCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 5.4f;
            cam.transform.position = new Vector3(0f, 0.2f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            return cam;
        }

        /// <summary>URP 2D needs a light or lit sprites render dark; add a global one if missing.</summary>
        public static void EnsureGlobalLight()
        {
            if (FindAnyObjectByType<Light2D>() != null) return;
            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
        }

        static void BuildStreet()
        {
            var root = new GameObject("Street").transform;
            float width = BuskingSession.StreetHalfWidth * 2f + 4f;
            float roadMid = (BuskingSession.StreetMinY + BuskingSession.StreetMaxY) / 2f;
            float roadHeight = BuskingSession.StreetMaxY - BuskingSession.StreetMinY;

            // Shop fronts across the top.
            PlaceholderArt.CreateShape("Shops", PlaceholderArt.Square, new Color(0.35f, 0.3f, 0.32f), root,
                new Vector3(0f, 5f, 0f), new Vector2(width, 3.2f), -10);
            for (int i = -5; i <= 5; i++)
            {
                var c = Color.HSVToRGB((i + 5) / 11f, 0.35f, 0.6f);
                PlaceholderArt.CreateShape("ShopSign", PlaceholderArt.Square, c, root,
                    new Vector3(i * 2f, 3.75f, 0f), new Vector2(1.5f, 0.3f), -9);
            }

            // The pedestrian street people walk along.
            PlaceholderArt.CreateShape("Walkway", PlaceholderArt.Square, new Color(0.62f, 0.6f, 0.55f), root,
                new Vector3(0f, roadMid, 0f), new Vector2(width, roadHeight), -8);
            for (int i = -11; i <= 11; i++)
            {
                PlaceholderArt.CreateShape("Paving", PlaceholderArt.Square, new Color(0.57f, 0.55f, 0.5f), root,
                    new Vector3(i * 1f, roadMid, 0f), new Vector2(0.05f, roadHeight), -7);
            }

            // The square in front, where the busker and crowd stand.
            PlaceholderArt.CreateShape("Square", PlaceholderArt.Square, new Color(0.5f, 0.52f, 0.48f), root,
                new Vector3(0f, BuskingSession.StreetMinY - 3f, 0f), new Vector2(width, 6f), -8);
            PlaceholderArt.CreateShape("Kerb", PlaceholderArt.Square, new Color(0.4f, 0.4f, 0.38f), root,
                new Vector3(0f, BuskingSession.StreetMinY, 0f), new Vector2(width, 0.08f), -6);
        }
    }
}
