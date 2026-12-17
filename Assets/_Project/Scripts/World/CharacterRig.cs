using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// Builds a person in the flat vector style: round head with hair, rounded shirt, two dark legs
    /// and a soft shadow. About one tile tall. Handles the walk bob and hit flash.
    /// </summary>
    public class CharacterRig
    {
        public Transform Root;
        public Transform Body;          // everything above the shadow; bobs when walking
        public SpriteRenderer Shirt;
        public Transform LegLeft;
        public Transform LegRight;
        public Color ShirtColor;

        float _walkPhase;

        const float LegY = 0.17f;

        public static CharacterRig Build(Transform parent, Color shirt, Color skin, Color hair, float scale = 1f)
        {
            var rig = new CharacterRig { Root = parent, ShirtColor = shirt };

            PlaceholderArt.CreateShape("Shadow", PlaceholderArt.Circle, Palette.Shadow, parent,
                Vector3.zero, new Vector2(0.62f, 0.18f) * scale, 0);

            var body = new GameObject("Body").transform;
            body.SetParent(parent, false);
            body.localScale = Vector3.one * scale;
            rig.Body = body;

            rig.LegLeft = PlaceholderArt.CreateRounded("LegL", 0.07f, Palette.Ink, body,
                new Vector3(-0.09f, LegY, 0f), new Vector2(0.14f, 0.34f), 1).transform;
            rig.LegRight = PlaceholderArt.CreateRounded("LegR", 0.07f, Palette.Ink, body,
                new Vector3(0.09f, LegY, 0f), new Vector2(0.14f, 0.34f), 1).transform;

            rig.Shirt = PlaceholderArt.CreateRounded("Shirt", 0.14f, shirt, body,
                new Vector3(0f, 0.5f, 0f), new Vector2(0.46f, 0.42f), 2);

            PlaceholderArt.CreateShape("Head", PlaceholderArt.Circle, skin, body,
                new Vector3(0f, 0.9f, 0f), Vector2.one * 0.42f, 3);
            PlaceholderArt.CreateShape("Hair", PlaceholderArt.HalfCircle, hair, body,
                new Vector3(0f, 0.93f, 0f), new Vector2(0.45f, 0.45f), 4);
            PlaceholderArt.CreateShape("EyeL", PlaceholderArt.Circle, Palette.Ink, body,
                new Vector3(-0.07f, 0.86f, 0f), Vector2.one * 0.045f, 5);
            PlaceholderArt.CreateShape("EyeR", PlaceholderArt.Circle, Palette.Ink, body,
                new Vector3(0.07f, 0.86f, 0f), Vector2.one * 0.045f, 5);

            return rig;
        }

        /// <summary>Little walking bounce and leg swing; call every frame while walking.</summary>
        public void Walk(float speed, float deltaTime)
        {
            _walkPhase += deltaTime * (6f + speed * 3f);
            float s = Mathf.Sin(_walkPhase);
            Body.localPosition = new Vector3(0f, Mathf.Abs(s) * 0.05f, 0f);
            LegLeft.localPosition = new Vector3(-0.09f, LegY + Mathf.Max(0f, s) * 0.06f, 0f);
            LegRight.localPosition = new Vector3(0.09f, LegY + Mathf.Max(0f, -s) * 0.06f, 0f);
        }

        public void StandStill()
        {
            Body.localPosition = Vector3.zero;
            LegLeft.localPosition = new Vector3(-0.09f, LegY, 0f);
            LegRight.localPosition = new Vector3(0.09f, LegY, 0f);
        }

        /// <summary>Gentle sway in time with the music, for listeners.</summary>
        public void Sway(float time)
        {
            Body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 4f) * 4f);
        }

        public void ResetSway() => Body.localRotation = Quaternion.identity;

        public void SetFlash(bool on) => Shirt.color = on ? Color.white : ShirtColor;
    }
}
