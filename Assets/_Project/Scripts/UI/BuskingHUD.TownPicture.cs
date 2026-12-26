using System.Collections.Generic;
using System.Linq;
using MusicWorld.Core;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.UI
{
    /// <summary>
    /// The still parts of the town map (roads, water, buildings, trees, paths) are thousands of little shapes, so they're
    /// painted once into a few pictures, and each frame only slides those about. Everything that moves or changes (cars, people,
    /// boats, the drawbridge, pins, labels) is still drawn live, between the pictures so the overlaps come out right.
    /// </summary>
    public partial class BuskingHUD
    {
        /// <summary>While set, the map's drawing helpers add to this picture instead of drawing.</summary>
        static ShapePainter _painting;
        /// <summary>Drawing only does anything in a repaint; the other events (mouse moves and clicks) needn't bother.</summary>
        static bool NothingToDraw => Event.current.type != EventType.Repaint;

        // From the bottom up: the ground; what stands on it; the railway, paths and the places' own buildings; and the
        // windows lit at night.
        ShapePainter _groundShapes, _standingShapes, _placeShapes, _windowShapes;
        Texture2D _groundPicture, _standingPicture, _placePicture, _windowPicture;
        string _paintedFor;              // the jobs held (they add workplaces) when it was painted
        int _paintedHeight = -1;         // and the screen's height
        bool _paintedWide;               // and whether the town was narrower than the screen
        float _paintedAt, _paintedScale; // when, and at how many pixels to a canvas unit
        Rect _paintedTown;               // where the town centre sits in the pictures

        // Where things are, relative to the town centre's corner, to place each frame.
        readonly List<Rect> _paintedRoads = new List<Rect>(), _paintedKeepClear = new List<Rect>(), _paintedBlocked = new List<Rect>();
        readonly List<(Rect r, float foot)> _paintedTrees = new List<(Rect, float)>();

        /// <summary>How much of the roads running off the map to paint when the screen is wider than the town.</summary>
        const float PaintedEdge = 90f;

        /// <summary>Paints the town if it hasn't been, or if something in it has changed since.</summary>
        void PaintTown()
        {
            string jobs = string.Join(",", Career.Jobs.OrderBy(j => j));
            bool wide = _w > TownW * (1f + 2f * MapMarginX);
            bool resized = _paintedHeight != Screen.height || _paintedWide != wide;
            if (_groundPicture != null && jobs == _paintedFor)
            {
                // (While the window's being resized, stretch the old pictures and repaint at most twice a second.)
                if (!resized || Time.unscaledTime - _paintedAt < 0.5f) return;
            }
            _paintedFor = jobs;
            _paintedHeight = Screen.height;
            _paintedWide = wide;
            _paintedAt = Time.unscaledTime;

            float edge = wide ? PaintedEdge : 0f;
            var size = new Vector2(TownW * (1f + 2f * MapMarginX) + 2f * edge, TownH * (1f + 2f * MapMarginY + RiverExtra));
            _paintedTown = new Rect(MapMarginX * TownW + edge, MapMarginY * TownH, TownW, TownH);
            _paintedScale = Mathf.Min(_scale, Mathf.Min(SystemInfo.maxTextureSize, 8192) / size.x);
            int width = Mathf.CeilToInt(size.x * _paintedScale), height = Mathf.CeilToInt(size.y * _paintedScale);

            _town = _townStatic = _paintedTown;
            try { CollectTown(_paintedTown, size); }
            finally { _painting = null; _districtPass = 0; }

            ForgetTownPictures();
            _groundPicture = _groundShapes.Paint(width, height, _paintedScale);
            _standingPicture = _standingShapes.Paint(width, height, _paintedScale);
            _placePicture = _placeShapes.Paint(width, height, _paintedScale);
            _groundShapes = _standingShapes = _placeShapes = null;

            Vector2 corner = _paintedTown.position;
            MoveAll(_drawnRoads, _paintedRoads, -corner);
            MoveAll(_keepClear, _paintedKeepClear, -corner);
            MoveAll(_crowdBlocked, _paintedBlocked, -corner);
            MoveAll(_treesNow, _paintedTrees, -corner);
        }

        /// <summary>Goes through everything still in the town, bottom to top, gathering its shapes.</summary>
        void CollectTown(Rect town, Vector2 size)
        {
            _litWindows.Clear();
            _litSheared.Clear();
            _keepClear.Clear();
            _treesNow.Clear();
            _crowdBlocked.Clear();

            _painting = _groundShapes = new ShapePainter();
            Line(new Rect(0f, 0f, size.x, size.y), MapGrass);
            // Roads first (the river and the bridges go over them), so the junctions join up cleanly.
            Road(Sub(town, -MapMarginX, 0.4f, 1f + 2f * MapMarginX, 0.05f));
            Road(Sub(town, 0.4f, -MapMarginY, 0.04f, 0.78f + MapMarginY));  // ends at the river road
            Road(Sub(town, 0.76f, -MapMarginY, 0.04f, 0.78f + MapMarginY)); // ends at the river road
            Road(Sub(town, 0.4f, 0.74f, 0.6f, 0.04f));
            Road(Sub(town, 0.55f, 0.74f, 0.05f, 0.26f)); // the road down to the old bridge
            DrawOutskirts(town);

            // Town centre scenery: river, park, roads and blocks of buildings.
            Pill(Sub(town, -MapMarginX - 0.06f, 0.88f, 1f + 2f * MapMarginX + 0.12f, 0.1f), MapRiver); // on past both edges
            Pill(Sub(town, 0.04f, 0.55f, 0.3f, 0.3f), MapPark);
            for (int i = 0; i < 7; i++)
            {
                // Each clump of the park's trees: two or three of different sizes.
                // (The one by the park's north gate stands a little east, clear of the path.)
                var spot = Sub(town, 0.06f + (i % 4) * 0.065f + (i == 2 ? 0.03f : 0f), 0.58f + (i / 4) * 0.12f, 0.05f, 0.08f);
                MapTree(new Vector2(spot.x + spot.width * 0.3f, spot.y + spot.height * 0.55f), 34f, 300 + i * 3);
                MapTree(new Vector2(spot.x + spot.width * 0.75f, spot.y + spot.height * 0.7f), 28f, 301 + i * 3);
                if (i % 2 == 0) MapTree(new Vector2(spot.x + spot.width * 0.5f, spot.yMax), 30f, 302 + i * 3);
            }
            DrawFixedBridges(town);
            // Keep the way in to each place clear of buildings.
            _crowdBlocked.Add(ChurchYard(town));
            foreach (int place in TownMap.Places())
            {
                bool shown = !Career.IsWorkplace(place) || Career.HasJob(Career.WorkplaceJob(place));
                bool hasCorner = TownMap.PathCorner(place, out var corner);
                bool hasPath = MapPathRects(town, TownMap.PathStart(place), hasCorner ? corner : TownMap.PathJoin(place), out var way, out var plaza);
                if (shown && hasPath) _keepClear.Add(way);
                if (shown && hasCorner && MapPathRects(town, corner, TownMap.PathJoin(place), out var way2, out _)) _keepClear.Add(way2);
                if (IsBuildingPlace(place)) { _keepClear.Add(PlaceBuildingPlot(town, place)); _crowdBlocked.Add(PlaceBuildingPlot(town, place)); }
                else if (shown) _keepClear.Add(plaza);
            }
            for (int part = 0; part < 2; part++)
            {
                _keepClear.Add(AlleyBlock(town, part));
                for (int side = -1; side <= 1; side += 2) _crowdBlocked.Add(AlleyBuildingPlot(town, part, side));
            }
            foreach (var (a, b) in TownLanes.Links) _keepClear.Add(LaneRect(town, a, b, out _));
            if (MapPathRects(town, TownMap.ParkGate, TownMap.ParkGateRoad, out var gateWay, out _)) _keepClear.Add(gateWay);
            // The districts in two passes, so people on the streets go between the ground and the buildings:
            // a building in front of someone hides them, and they show in front of one behind them.
            _districtPass = 1;
            DrawDistricts(town);

            _painting = _standingShapes = new ShapePainter();
            _districtPass = 2;
            DrawDistricts(town);
            _districtPass = 0;

            _painting = _placeShapes = new ShapePainter();
            DrawRailway(town);
            // Paths from each place to its nearest road.
            foreach (int place in TownMap.Places())
            {
                if (!Career.IsWorkplace(place) || Career.HasJob(Career.WorkplaceJob(place)))
                {
                    // Market Square's path starts at the edge of its own plaza, not in the middle of it.
                    var from = TownMap.PositionOf(place);
                    if (place == 0) from.y = 0.215f + 0.17f;
                    // The footbridge venue is on the bridge itself: no path, no square.
                    bool onBridge = place >= 0 && place < Venue.All.Length && Venue.All[place].Theme == VenueTheme.Footbridge;
                    if (place == BandstandIndex)
                    {
                        DrawMapPath(town, TownMap.ParkGate, TownMap.ParkGateRoad, false); // paved, between the buildings
                        DrawBandstandPath(town);
                        DrawParkGate(town);
                    }
                    else if (place == NeonRowIndex)
                    {
                        DrawMapPath(town, from, TownMap.PathJoin(place), false); // from the alley's mouth to the road
                        DrawAlley(town);
                    }
                    else if (IsBuildingPlace(place))
                    {
                        // From the front door: down to the road, along to one at the side, or round the corner.
                        var door = TownMap.PathStart(place);
                        if (TownMap.PathCorner(place, out var corner))
                        {
                            DrawMapPath(town, door, corner, false);
                            DrawMapPath(town, corner, TownMap.PathJoin(place), false);
                        }
                        else DrawMapPath(town, door, TownMap.PathJoin(place), false);
                    }
                    else if (!onBridge) DrawMapPath(town, from, TownMap.PathJoin(place), place != 0);
                }
                if (IsBuildingPlace(place)) DrawPlaceBuilding(town, place);
            }

            // Lit windows go over the dark (see DrawMapNight), so they're a picture of their own, painted the first evening.
            _painting = _windowShapes = new ShapePainter();
            foreach (var pane in _litWindows) Line(pane, MapLitWindow);
            foreach (var (pane, slope) in _litSheared) Sheared(pane, slope, 0f, MapLitWindow);
        }

        /// <summary>Puts the roads, buildings and trees where they are this frame, for the people walking about.</summary>
        void PlaceTown(Rect town)
        {
            MoveAll(_paintedRoads, _drawnRoads, town.position);
            MoveAll(_paintedKeepClear, _keepClear, town.position);
            MoveAll(_paintedBlocked, _crowdBlocked, town.position);
            MoveAll(_paintedTrees, _treesNow, town.position);
        }

        static void MoveAll(List<Rect> from, List<Rect> to, Vector2 by)
        {
            to.Clear();
            foreach (var r in from) to.Add(new Rect(r.position + by, r.size));
        }

        static void MoveAll(List<(Rect r, float foot)> from, List<(Rect r, float foot)> to, Vector2 by)
        {
            to.Clear();
            foreach (var (r, foot) in from) to.Add((new Rect(r.position + by, r.size), foot + by.y));
        }

        /// <summary>Draws one of the pictures where the town is now, on whole pixels so it stays sharp.</summary>
        void DrawTownPicture(Texture2D picture)
        {
            if (picture == null || NothingToDraw) return;
            var at = _town.position - _paintedTown.position;
            GUI.DrawTexture(new Rect(Mathf.Round(at.x * _scale) / _scale, Mathf.Round(at.y * _scale) / _scale,
                picture.width / _paintedScale, picture.height / _paintedScale), picture);
        }

        /// <summary>A small picture on the map, tinted; uv is the part of it to use.</summary>
        static void DrawMapPicture(Rect r, Texture2D picture, Rect uv, Color tint)
        {
            if (_painting != null) { _painting.Picture(r, picture, uv, tint); return; }
            if (NothingToDraw) return;
            var old = GUI.color;
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(r, picture, uv);
            GUI.color = old;
        }

        static readonly Rect WholePicture = new Rect(0f, 0f, 1f, 1f);

        void ForgetTownPictures()
        {
            foreach (var picture in new[] { _groundPicture, _standingPicture, _placePicture, _windowPicture })
                if (picture != null) Destroy(picture);
            _groundPicture = _standingPicture = _placePicture = _windowPicture = null;
        }

        void OnDestroy() => ForgetTownPictures();
    }
}
