using MusicWorld.Music;
using MusicWorld.Player;
using MusicWorld.UI;
using MusicWorld.World;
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
        static readonly Color Background = new Color(0.93f, 0.9f, 0.86f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCareer() => Career.Reset();

        void Start()
        {
            var cam = EnsureCamera();
            var globalLight = EnsureGlobalLight();

            // Code-generated acoustic guitar: no audio files needed.
            var synthGo = new GameObject("GuitarSynth");
            synthGo.AddComponent<AudioSource>();
            synthGo.AddComponent<GuitarSynth>();

            var buskerPosition = new Vector3(0f, -2.4f, 0f);
            var square = new GameObject("MarketSquare").AddComponent<MarketSquare>();
            square.Build(globalLight, buskerPosition);

            var buskerGo = new GameObject("Busker");
            buskerGo.transform.position = buskerPosition;
            var busker = buskerGo.AddComponent<Busker>();

            var session = new GameObject("BuskingSession").AddComponent<BuskingSession>();
            session.Init(busker, square);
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
            cam.transform.position = new Vector3(0f, 0.7f, -10f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            return cam;
        }

        /// <summary>URP 2D needs a light or lit sprites render dark; add a global one if missing.</summary>
        public static Light2D EnsureGlobalLight()
        {
            // Called before any lamps exist, so the only Light2D in the scene is the global one.
            var existing = FindAnyObjectByType<Light2D>();
            if (existing != null) return existing;
            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;
            return light;
        }
    }
}
