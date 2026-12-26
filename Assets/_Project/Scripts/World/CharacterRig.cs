using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// Builds a person in the flat vector style: round head with hair, rounded top, two dark legs
    /// and a soft shadow. About one tile tall. Gender and age change the look:
    /// women have longer hair and sometimes a dress; men have short hair and sometimes a beard;
    /// teens are smaller; older people go grey, and the oldest are shorter and carry a walking stick.
    /// Also handles the walk bob, sway and hit flash.
    /// </summary>
    public class CharacterRig
    {
        public Transform Root;
        public Transform Body;          // everything above the shadow; bobs when walking
        public SpriteRenderer Shirt;
        /// <summary>The flared hem of a dress (null when not wearing one): it shares the shirt's colour.</summary>
        public SpriteRenderer Skirt;
        public Transform LegLeft;
        public Transform LegRight;
        public Color ShirtColor;

        float _walkPhase;

        /// <summary>The face: eyes only when neutral; angry turns the face red with lowered brows, a frown and puffs of
        /// steam from the head; happy a smile. All parts hang off the body, like the head, so they move with it.</summary>
        public enum Mood { Neutral, Angry, Happy }
        public Mood CurrentMood { get; private set; }
        SpriteRenderer _head, _browL, _browR, _frown, _smile;
        readonly SpriteRenderer[] _steam = new SpriteRenderer[4];
        Color _skin;
        float _steamTime;
        static readonly Color EyeWhite = new Color(0.98f, 0.96f, 0.92f);
        static readonly Color AngryRed = new Color(0.86f, 0.2f, 0.16f);
        static readonly Color Steam = new Color(0.84f, 0.85f, 0.9f); // a little grey, so it shows on pale paving too
        static readonly Color MouthRed = new Color(0.55f, 0.12f, 0.15f); // shows on any skin, and on a beard

        public void SetMood(Mood mood)
        {
            if (mood == CurrentMood || _frown == null) return;
            CurrentMood = mood;
            bool angry = mood == Mood.Angry;
            _browL.enabled = _browR.enabled = _frown.enabled = angry;
            _smile.enabled = mood == Mood.Happy;
            // Red in the face: the skin blended well towards red, so it shows on every skin tone.
            _head.color = angry ? Color.Lerp(_skin, AngryRed, 0.55f) : _skin;
            foreach (var puff in _steam) puff.enabled = angry;
            _steamTime = 0f;
        }

        /// <summary>Call every frame: while angry, puffs of steam rise from both sides of the head and fade.</summary>
        public void Tick(float dt)
        {
            if (CurrentMood != Mood.Angry || _steam[0] == null) return;
            _steamTime += dt;
            for (int i = 0; i < _steam.Length; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float phase = Mathf.Repeat(_steamTime * 1.3f + (i / 2) * 0.5f + (side > 0 ? 0.25f : 0f), 1f);
                var t = _steam[i].transform;
                t.localPosition = new Vector3(side * (0.25f + 0.12f * phase), 0.98f + 0.3f * phase, 0f);
                t.localScale = Vector3.one * (0.07f + 0.1f * phase);
                var c = Steam; c.a = 0.9f * (1f - phase);
                _steam[i].color = c;
            }
        }

        // ---- The border: the whole figure's outline in one colour ----

        /// <summary>How far the border shows past the figure (about 4-5 pixels at 1080p).</summary>
        const float BorderWidth = 0.045f;

        // The parts that make the figure's silhouette, with the corner radius of the rounded ones (0: another shape).
        readonly List<(SpriteRenderer part, float radius)> _edges = new List<(SpriteRenderer, float)>();
        readonly List<SpriteRenderer> _border = new List<SpriteRenderer>();
        SpriteRenderer _shadow;

        /// <summary>Counts a part (also one added later, like a hat) in the border. Returns it.</summary>
        public SpriteRenderer Edged(SpriteRenderer part, float radius = 0f)
        {
            _edges.Add((part, radius));
            return part;
        }

        /// <summary>A border all round the figure, moving with it. Alpha 0 hides it.</summary>
        public void SetBorder(Color color)
        {
            bool show = color.a > 0.001f;
            if (show && _border.Count == 0) BuildBorder(); // (only for those who ever show one)
            foreach (var b in _border)
            {
                b.enabled = show;
                b.color = color;
            }
        }

        /// <summary>A slightly bigger copy of each part, all behind the figure, so only the rim shows.</summary>
        void BuildBorder()
        {
            const float t = BorderWidth;
            _shadow.sortingOrder = -1; // under the border
            foreach (var (part, radius) in _edges)
            {
                SpriteRenderer b;
                if (radius > 0f)
                    // (On the part itself, so it follows the legs.)
                    b = PlaceholderArt.CreateRounded("Border", radius + t, Color.clear, part.transform, Vector3.zero, part.size + Vector2.one * (2f * t), 0);
                else
                {
                    Vector3 at = part.transform.localPosition, size = part.transform.localScale;
                    var grown = new Vector2(size.x + 2f * t, size.y + 2f * t);
                    if (part.sprite == PlaceholderArt.HalfCircle)
                    {
                        // Drawn up from its flat edge, at half its size: start lower to go round that edge too.
                        at.y -= t;
                        grown.y = size.y + 4f * t;
                    }
                    else if (part.sprite == PlaceholderArt.Triangle)
                    {
                        // A skirt, point up (its height is negative): the same slope, moved out by the border's width on every side.
                        float half = size.x / 2f, height = -size.y, slope = half / height;
                        float newHalf = half + t * (Mathf.Sqrt(1f + slope * slope) + slope), newHeight = newHalf / slope;
                        at.y += -height / 2f - t + newHeight / 2f;
                        grown = new Vector2(newHalf * 2f, -newHeight);
                    }
                    b = PlaceholderArt.CreateShape("Border", part.sprite, Color.clear, part.transform.parent, at, grown, 0);
                }
                PlaceholderArt.MakeUnlit(b); // as clear at dusk as by day
                _border.Add(b);
            }
        }

        const float LegY = 0.17f;

        static readonly Color[] GreyHair = { new Color(0.78f, 0.78f, 0.8f), new Color(0.92f, 0.91f, 0.9f), new Color(0.62f, 0.62f, 0.66f) };

        public static CharacterRig Build(Transform parent, Color shirt, Color skin, Color hair, float scale,
            Gender gender, int age, int seed, bool allowDress = true)
        {
            var rng = new System.Random(seed);
            var rig = new CharacterRig { Root = parent, ShirtColor = shirt };

            // Age: teens are smaller, the oldest a little shorter; hair greys from the late 50s.
            if (age < 18) scale *= 0.85f;
            else if (age >= 75) scale *= 0.94f;
            if (age >= 58 && rng.NextDouble() < Mathf.Clamp01((age - 50) / 25f))
                hair = GreyHair[rng.Next(GreyHair.Length)];

            bool female = gender == Gender.Female;
            bool dress = female && age >= 16 && rng.NextDouble() < 0.4 && allowDress; // (the roll happens either way, so looks stay the same)
            bool beard = !female && age >= 25 && rng.NextDouble() < 0.3;
            bool balding = !female && age >= 50 && rng.NextDouble() < 0.45;
            bool walkingStick = age >= 72;

            rig._shadow = PlaceholderArt.CreateShape("Shadow", PlaceholderArt.Circle, Palette.Shadow, parent,
                Vector3.zero, new Vector2(0.62f, 0.18f) * scale, 0);

            var body = new GameObject("Body").transform;
            body.SetParent(parent, false);
            body.localScale = Vector3.one * scale;
            rig.Body = body;

            rig.LegLeft = rig.Edged(PlaceholderArt.CreateRounded("LegL", 0.07f, Palette.Ink, body,
                new Vector3(-0.09f, LegY, 0f), new Vector2(0.14f, 0.34f), 1), 0.07f).transform;
            rig.LegRight = rig.Edged(PlaceholderArt.CreateRounded("LegR", 0.07f, Palette.Ink, body,
                new Vector3(0.09f, LegY, 0f), new Vector2(0.14f, 0.34f), 1), 0.07f).transform;

            if (dress)
            {
                // Longer top that flares out over the legs.
                rig.Shirt = PlaceholderArt.CreateRounded("Dress", 0.14f, shirt, body,
                    new Vector3(0f, 0.48f, 0f), new Vector2(0.48f, 0.48f), 2);
                // An A-line hem: a triangle flipped point-up, narrow under the dress and widest at the bottom.
                rig.Skirt = PlaceholderArt.CreateShape("Skirt", PlaceholderArt.Triangle, shirt, body,
                    new Vector3(0f, 0.36f, 0f), new Vector2(0.62f, -0.32f), 2);
                rig.Edged(rig.Skirt);
            }
            else
            {
                // Women's tops are a touch narrower at the shoulders.
                rig.Shirt = PlaceholderArt.CreateRounded("Shirt", 0.14f, shirt, body,
                    new Vector3(0f, 0.5f, 0f), new Vector2(female ? 0.42f : 0.48f, 0.42f), 2);
            }

            rig.Edged(rig.Shirt, 0.14f);

            // Long hair falls behind the head and over the shoulders.
            if (female)
            {
                // From the crown down to somewhere between the chin and the shoulders.
                float top = 0.96f;
                float bottom = age >= 60 ? 0.74f : 0.58f + (float)rng.NextDouble() * 0.1f;
                rig.Edged(PlaceholderArt.CreateRounded("HairBack", 0.18f, hair, body,
                    new Vector3(0f, (top + bottom) / 2f, 0f), new Vector2(0.5f, top - bottom), 2), 0.18f);
            }

            rig._skin = skin;
            rig._head = PlaceholderArt.CreateShape("Head", PlaceholderArt.Circle, skin, body,
                new Vector3(0f, 0.9f, 0f), Vector2.one * 0.42f, 3);
            rig.Edged(rig._head);

            if (balding)
            {
                // Hair only round the sides.
                rig.Edged(PlaceholderArt.CreateShape("HairL", PlaceholderArt.Circle, hair, body, new Vector3(-0.19f, 0.9f, 0f), new Vector2(0.1f, 0.2f), 4));
                rig.Edged(PlaceholderArt.CreateShape("HairR", PlaceholderArt.Circle, hair, body, new Vector3(0.19f, 0.9f, 0f), new Vector2(0.1f, 0.2f), 4));
            }
            else
            {
                rig.Edged(PlaceholderArt.CreateShape("Hair", PlaceholderArt.HalfCircle, hair, body,
                    new Vector3(0f, 0.93f, 0f), new Vector2(0.45f, female ? 0.48f : 0.42f), 4));
            }

            if (beard)
            {
                PlaceholderArt.CreateShape("Beard", PlaceholderArt.HalfCircle, hair, body,
                    new Vector3(0f, 0.84f, 0f), new Vector2(0.36f, -0.24f), 4);
            }

            // Eyes: dark pupils on little whites, so they read on every skin tone.
            PlaceholderArt.CreateShape("EyeWhiteL", PlaceholderArt.Circle, EyeWhite, body,
                new Vector3(-0.07f, 0.86f, 0f), new Vector2(0.075f, 0.07f), 5);
            PlaceholderArt.CreateShape("EyeWhiteR", PlaceholderArt.Circle, EyeWhite, body,
                new Vector3(0.07f, 0.86f, 0f), new Vector2(0.075f, 0.07f), 5);
            PlaceholderArt.CreateShape("EyeL", PlaceholderArt.Circle, Palette.Ink, body,
                new Vector3(-0.07f, 0.855f, 0f), Vector2.one * 0.045f, 6);
            PlaceholderArt.CreateShape("EyeR", PlaceholderArt.Circle, Palette.Ink, body,
                new Vector3(0.07f, 0.855f, 0f), Vector2.one * 0.045f, 6);

            // The face for moods (hidden until a mood shows; see SetMood).
            rig._browL = PlaceholderArt.CreateRounded("BrowL", 0.012f, Palette.Ink, body, new Vector3(-0.07f, 0.915f, 0f), new Vector2(0.1f, 0.03f), 7);
            rig._browR = PlaceholderArt.CreateRounded("BrowR", 0.012f, Palette.Ink, body, new Vector3(0.07f, 0.915f, 0f), new Vector2(0.1f, 0.03f), 7);
            rig._browL.transform.localRotation = Quaternion.Euler(0f, 0f, -24f); // inner ends down: a scowl
            rig._browR.transform.localRotation = Quaternion.Euler(0f, 0f, 24f);
            for (int i = 0; i < rig._steam.Length; i++)
            {
                rig._steam[i] = PlaceholderArt.CreateShape("Steam" + i, PlaceholderArt.Circle, Steam, body, new Vector3(0f, 1f, 0f), Vector2.one, 8);
                rig._steam[i].enabled = false;
            }
            rig._frown = PlaceholderArt.CreateShape("Frown", PlaceholderArt.HalfCircle, MouthRed, body, new Vector3(0f, 0.755f, 0f), new Vector2(0.13f, 0.07f), 6);
            rig._smile = PlaceholderArt.CreateShape("Smile", PlaceholderArt.HalfCircle, MouthRed, body, new Vector3(0f, 0.8f, 0f), new Vector2(0.13f, -0.09f), 6);
            rig._browL.enabled = rig._browR.enabled = rig._frown.enabled = rig._smile.enabled = false;

            if (walkingStick)
            {
                rig.Edged(PlaceholderArt.CreateRounded("Stick", 0.03f, Palette.GuitarNeck, body,
                    new Vector3(0.3f, 0.27f, 0f), new Vector2(0.06f, 0.56f), 6), 0.03f);
                rig.Edged(PlaceholderArt.CreateRounded("StickHandle", 0.03f, Palette.GuitarNeck, body,
                    new Vector3(0.25f, 0.54f, 0f), new Vector2(0.14f, 0.06f), 6), 0.03f);
            }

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

        /// <summary>Sitting down (on a bench): the body drops and the legs tuck up.</summary>
        public void Sit()
        {
            Body.localPosition = new Vector3(0f, -0.14f, 0f);
            LegLeft.localPosition = new Vector3(-0.09f, LegY + 0.1f, 0f);
            LegRight.localPosition = new Vector3(0.09f, LegY + 0.1f, 0f);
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

        public void SetFlash(bool on)
        {
            Shirt.color = on ? Color.white : ShirtColor;
            if (Skirt != null) Skirt.color = Shirt.color;
        }

        /// <summary>Change the top's colour (and a dress's hem with it).</summary>
        public void SetShirtColor(Color color)
        {
            ShirtColor = color;
            if (Shirt != null) Shirt.color = color;
            if (Skirt != null) Skirt.color = color;
        }
    }
}
