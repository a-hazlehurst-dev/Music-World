using System.Collections.Generic;
using MusicWorld.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace MusicWorld.World
{
    /// <summary>
    /// Builds the Market Square in the flat pastel style: shop fronts, paving, trees, a market stall,
    /// a bench and street lamps. Switches between a bright day look and a purple dusk with lit
    /// windows and glowing lamps.
    /// 1 unit = 1 tile (128 px at PPU 128).
    /// </summary>
    public class MarketSquare : MonoBehaviour
    {
        public const float KerbY = 3.5f;
        const float HalfWidth = 14f;

        // Background layers sit far behind anything y-sorted.
        const int PavingOrder = -2000;
        const int GroundMarkOrder = -1900;
        const int BuildingOrder = -1500;

        readonly List<SpriteRenderer> _windows = new List<SpriteRenderer>();
        readonly List<Light2D> _lampLights = new List<Light2D>();
        Light2D _globalLight;

        public bool IsEvening { get; private set; }

        public void Build(Light2D globalLight, Vector3 buskerPosition)
        {
            _globalLight = globalLight;
            BuildPaving();
            BuildShops();

            // The busker's pitch, marked on the paving.
            PlaceholderArt.CreateShape("PitchRing", PlaceholderArt.ThickRing, Palette.PitchRing, transform,
                buskerPosition + new Vector3(0f, -0.35f, 0f), new Vector2(4.8f, 2.9f), GroundMarkOrder);

            BuildTree(new Vector3(-4.6f, 3.0f, 0f), 0.85f);
            BuildTree(new Vector3(8.6f, -3.9f, 0f), 0.8f);
            BuildTree(new Vector3(-10.4f, 3.0f, 0f), 0.75f);
            BuildStall(new Vector3(-7.0f, -2.6f, 0f));
            BuildBench(new Vector3(6.4f, -1.6f, 0f));
            BuildLamp(new Vector3(5.0f, -3.5f, 0f));
            BuildLamp(new Vector3(-3.6f, -3.9f, 0f));
            BuildLamp(new Vector3(7.8f, 3.2f, 0f));

            ApplyTimeOfDay(false);
        }

        public void ApplyTimeOfDay(bool evening)
        {
            IsEvening = evening;
            if (_globalLight != null)
            {
                _globalLight.color = evening ? Palette.DuskAmbient : Color.white;
                _globalLight.intensity = evening ? 0.95f : 1f;
            }
            foreach (var w in _windows) w.color = evening ? Palette.WindowLit : Palette.Cream;
            foreach (var l in _lampLights) l.enabled = evening;
        }

        void BuildPaving()
        {
            float top = KerbY;
            float bottom = -7f;
            PlaceholderArt.CreateShape("Paving", PlaceholderArt.Square, Palette.Paving, transform,
                new Vector3(0f, (top + bottom) / 2f, 0f), new Vector2(HalfWidth * 2f, top - bottom), PavingOrder);

            // A loose pattern of slightly darker flagstones, one per tile.
            var rng = new System.Random(7);
            for (int x = -(int)HalfWidth; x < (int)HalfWidth; x++)
            {
                for (int y = (int)bottom; y < (int)top; y++)
                {
                    if (rng.NextDouble() < 0.45) continue;
                    PlaceholderArt.CreateRounded("Flagstone", 0.08f, Palette.PavingTile, transform,
                        new Vector3(x + 0.5f, y + 0.5f, 0f), new Vector2(0.9f, 0.9f), PavingOrder + 1);
                }
            }

            PlaceholderArt.CreateShape("Kerb", PlaceholderArt.Square, Palette.Kerb, transform,
                new Vector3(0f, KerbY - 0.06f, 0f), new Vector2(HalfWidth * 2f, 0.14f), PavingOrder + 2);
        }

        void BuildShops()
        {
            Color[] colors = { Palette.Lavender, Palette.Teal, Palette.Coral, Palette.Butter, Palette.Teal, Palette.Lavender, Palette.Coral };
            const float width = 4.2f;
            float x = -HalfWidth;
            int i = 0;
            while (x < HalfWidth)
            {
                BuildShop(new Vector3(x + width / 2f, KerbY, 0f), width, colors[i % colors.Length], i % 2 == 1);
                x += width;
                i++;
            }
        }

        void BuildShop(Vector3 basePos, float width, Color color, bool awning)
        {
            var shop = new GameObject("Shop").transform;
            shop.SetParent(transform, false);
            shop.localPosition = basePos;
            const float height = 2.8f;

            PlaceholderArt.CreateShape("Facade", PlaceholderArt.Square, color, shop,
                new Vector3(0f, height / 2f, 0f), new Vector2(width, height), BuildingOrder);

            // Upper floor windows.
            int count = Mathf.FloorToInt(width / 1.05f);
            float spacing = width / count;
            for (int w = 0; w < count; w++)
            {
                var win = PlaceholderArt.CreateRounded("Window", 0.08f, Palette.Cream, shop,
                    new Vector3(-width / 2f + spacing * (w + 0.5f), 2.0f, 0f), new Vector2(0.44f, 0.55f), BuildingOrder + 2);
                PlaceholderArt.MakeUnlit(win);
                _windows.Add(win);
            }

            // Ground floor: shop window and door.
            var shopWindow = PlaceholderArt.CreateRounded("ShopWindow", 0.1f, Palette.Cream, shop,
                new Vector3(-width * 0.22f, 0.62f, 0f), new Vector2(width * 0.34f, 0.6f), BuildingOrder + 2);
            PlaceholderArt.MakeUnlit(shopWindow);
            _windows.Add(shopWindow);
            PlaceholderArt.CreateRounded("Door", 0.07f, Palette.Ink, shop,
                new Vector3(width * 0.12f, 0.55f, 0f), new Vector2(0.55f, 1.1f), BuildingOrder + 2);

            if (awning)
            {
                const float stripe = 0.32f;
                int stripes = Mathf.FloorToInt(width / stripe);
                float start = -stripes * stripe / 2f + stripe / 2f;
                for (int s = 0; s < stripes; s++)
                {
                    Color c = s % 2 == 0 ? Palette.AwningRed : Palette.Cream;
                    var pos = new Vector3(start + s * stripe, 1.42f, 0f);
                    PlaceholderArt.CreateShape("Awning", PlaceholderArt.Square, c, shop, pos, new Vector2(stripe, 0.2f), BuildingOrder + 3);
                    // Scalloped edge: half circles hanging below the stripe.
                    PlaceholderArt.CreateShape("Scallop", PlaceholderArt.HalfCircle, c, shop,
                        pos + new Vector3(0f, -0.1f, 0f), new Vector2(stripe, -stripe), BuildingOrder + 3);
                }
            }
        }

        GameObject Prop(string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            return go;
        }

        void Shadow(Transform parent, float width)
        {
            PlaceholderArt.CreateShape("Shadow", PlaceholderArt.Circle, Palette.Shadow, parent,
                Vector3.zero, new Vector2(width, width * 0.3f), 0);
        }

        void BuildTree(Vector3 position, float radius)
        {
            var tree = Prop("Tree", position);
            Shadow(tree.transform, radius * 1.6f);
            PlaceholderArt.CreateShape("Leaves", PlaceholderArt.Circle, Palette.Leaf, tree.transform,
                new Vector3(0f, radius * 0.9f, 0f), Vector2.one * radius * 2f, 1);
            PlaceholderArt.CreateShape("Highlight", PlaceholderArt.Circle, Palette.LeafLight, tree.transform,
                new Vector3(-radius * 0.05f, radius * 1.25f, 0f), new Vector2(radius * 0.95f, radius * 0.75f), 2);
            YSort.Add(tree, true);
        }

        void BuildStall(Vector3 position)
        {
            var stall = Prop("MarketStall", position);
            var t = stall.transform;
            Shadow(t, 2.2f);
            PlaceholderArt.CreateRounded("Crate", 0.08f, Palette.Wood, t, new Vector3(0f, 0.5f, 0f), new Vector2(1.9f, 1.0f), 1);
            Color[] fruit = { Palette.AwningRed, Palette.Butter, Palette.Leaf, Palette.Lavender, Palette.Coral };
            for (int i = 0; i < 9; i++)
            {
                PlaceholderArt.CreateShape("Fruit", PlaceholderArt.Circle, fruit[i % fruit.Length], t,
                    new Vector3(-0.8f + i * 0.2f, 1.02f + (i % 2) * 0.05f, 0f), Vector2.one * 0.24f, 2);
            }
            PlaceholderArt.CreateRounded("Awning", 0.2f, Palette.StallAwning, t, new Vector3(0f, 1.45f, 0f), new Vector2(2.3f, 0.55f), 3);
            for (int i = 0; i < 2; i++)
            {
                PlaceholderArt.CreateShape("AwningSpot", PlaceholderArt.Circle, Palette.Cream, t,
                    new Vector3(-0.55f + i * 0.75f, 1.32f, 0f), new Vector2(0.42f, 0.32f), 4);
            }
            YSort.Add(stall, true);
        }

        void BuildBench(Vector3 position)
        {
            var bench = Prop("Bench", position);
            var t = bench.transform;
            Shadow(t, 2f);
            PlaceholderArt.CreateRounded("LegL", 0.04f, Palette.Ink, t, new Vector3(-0.7f, 0.15f, 0f), new Vector2(0.1f, 0.3f), 1);
            PlaceholderArt.CreateRounded("LegR", 0.04f, Palette.Ink, t, new Vector3(0.7f, 0.15f, 0f), new Vector2(0.1f, 0.3f), 1);
            PlaceholderArt.CreateRounded("Seat", 0.1f, Palette.Wood, t, new Vector3(0f, 0.42f, 0f), new Vector2(1.9f, 0.42f), 2);
            YSort.Add(bench, true);
        }

        void BuildLamp(Vector3 position)
        {
            var lamp = Prop("StreetLamp", position);
            var t = lamp.transform;
            Shadow(t, 0.5f);
            PlaceholderArt.CreateRounded("Post", 0.06f, Palette.Ink, t, new Vector3(0f, 1.0f, 0f), new Vector2(0.13f, 2.0f), 1);
            var globe = PlaceholderArt.CreateShape("Globe", PlaceholderArt.Circle, Palette.LampGlobe, t,
                new Vector3(0f, 2.15f, 0f), Vector2.one * 0.55f, 2);
            PlaceholderArt.MakeUnlit(globe);

            var lightGo = new GameObject("LampLight");
            lightGo.transform.SetParent(t, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var light = lightGo.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = Palette.LampLight;
            light.intensity = 0.75f;
            light.pointLightInnerRadius = 0.3f;
            light.pointLightOuterRadius = 3.2f;
            light.enabled = false;
            _lampLights.Add(light);

            YSort.Add(lamp, true);
        }
    }
}
