using System;
using System.Collections.Generic;
using MusicWorld.Player;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>Things that can be placed before a set. The busker always is; the rest only if you have them. (Nothing: everyone's in place.)</summary>
    public enum PrepItem { Busker, Chair, Member, Nothing }

    /// <summary>Where the busker last set up at a venue, so the next set there starts from the same layout.</summary>
    [Serializable]
    public sealed class VenueSpot
    {
        public int Venue;
        public float X, Y;
        public float ChairX, ChairY;
        /// <summary>They own a chair and chose to leave it packed.</summary>
        public bool ChairPacked;
        public List<BandSpotData> Band = new List<BandSpotData>();
    }

    /// <summary>Where a band member stood at a venue, from where the busker was. They're known by their Seed.</summary>
    [Serializable]
    public struct BandSpotData { public int Member; public float X, Y; }

    public static partial class Career
    {
        /// <summary>The last set-up at each venue played.</summary>
        public static readonly List<VenueSpot> Spots = new List<VenueSpot>();
    }

    /// <summary>
    /// The prep stage, between the briefing and the set: pick where the busker plays and put out anything else they own.
    /// Each item placed takes PrepMinutesPerItem of game time, which passes when the set is started.
    /// </summary>
    public partial class BuskingSession
    {
        /// <summary>Game minutes to set up each item placed (the busker, with their instrument and case, is one).</summary>
        public const int PrepMinutesPerItem = 5;

        /// <summary>The item the next click on the ground places.</summary>
        public PrepItem Placing { get; private set; }
        /// <summary>The chair is going out this set.</summary>
        public bool ChairPlaced { get; private set; }
        /// <summary>Setting up to play on the permit held here (rather than without one).</summary>
        public bool PrepWithPermit { get; private set; }

        public int PrepMinutes => (1 + (ChairPlaced ? 1 : 0)) * PrepMinutesPerItem;

        /// <summary>When everything placed is ready, in absolute game minutes.</summary>
        public int PrepReadyAt => GameClock.Minutes + PrepMinutes;

        /// <summary>The permit the set will run on, or null: none held, not wanted, or too little of it left once set up.</summary>
        public Permit PrepPermit => PrepWithPermit && ActivePermit != null && ActivePermit.HasRoomForSetAt(PrepReadyAt) ? ActivePermit : null;

        /// <summary>When the set will start: once set up, or when the permit starts if that's later.</summary>
        public int PrepStartsAt => PrepPermit != null ? Math.Max(PrepReadyAt, PrepPermit.StartMinutes) : PrepReadyAt;

        /// <summary>How long the set will be if it's started now.</summary>
        public int PrepSetMinutes => PrepPermit != null ? PrepPermit.SetMinutesAt(PrepStartsAt) : GameClock.SetMinutes;

        /// <summary>From the briefing: start setting up.</summary>
        public void BeginPrep(bool usePermit)
        {
            if (CurrentPhase != Phase.Briefing) return;
            PrepWithPermit = usePermit;
            Placing = PrepItem.Busker;
            RestoreSpot();
            _busker.SetChairOut(ChairPlaced);
            SnapCamera();
            CurrentPhase = Phase.Prep;
            ShowBand(false);
            Markers = PrepMarkers.Create(this, _busker);
        }

        /// <summary>Back to the briefing: nothing is set up and no time has passed.</summary>
        public void LeavePrep()
        {
            if (CurrentPhase != Phase.Prep) return;
            _busker.SetChairOut(false);
            HideBand();
            RestoreSpot();
            SnapCamera();
            CurrentPhase = Phase.Briefing;
        }

        /// <summary>The bands and rings on the ground while setting up.</summary>
        public PrepMarkers Markers { get; private set; }

        /// <summary>Choose what the next click places. A packed chair comes out beside the busker, ready to be moved.</summary>
        public void ChooseItem(PrepItem item)
        {
            if (CurrentPhase != Phase.Prep || item > PrepItem.Chair || (item == PrepItem.Chair && !_busker.HasChair)) return;
            Placing = item;
            PlacingMember = null;
            if (item == PrepItem.Chair && !ChairPlaced) ShowChair(FitChair(Busker.UsualChairSpot(_busker.Pitch)));
        }

        /// <summary>Put the item being placed here. False if it can't go there (see WhyNotHere).</summary>
        public bool TryPlace(Vector3 at)
        {
            at.z = 0f;
            if (CurrentPhase != Phase.Prep || WhyNotHere(Placing, at) != null) return false;
            if (Placing == PrepItem.Chair)
            {
                _busker.MoveChair(at);
                ShowChair(true);
                NextToPlace();
                return true;
            }
            if (Placing == PrepItem.Member)
            {
                _bandAt[PlacingMember] = at - _busker.Pitch;
                ArrangeBand();
                NextToPlace();
                return true;
            }
            MoveBusker(at);
            NextToPlace();
            return true;
        }

        /// <summary>Leave the chair packed this time: quicker to set up.</summary>
        public void PackChair()
        {
            ShowChair(false);
            Placing = PrepItem.Busker;
        }

        /// <summary>Move everything to the venue's usual pitch, with the view on it.</summary>
        public void UseUsualPitch()
        {
            if (CurrentPhase != Phase.Prep) return;
            MoveBusker(_buskerPosition);
            SnapCamera();
        }

        public bool AtUsualPitch => (_busker.Pitch - _buskerPosition).sqrMagnitude < 0.0001f;

        void ShowChair(bool placed)
        {
            ChairPlaced = placed && _busker.HasChair;
            _busker.SetChairOut(ChairPlaced);
            ArrangeBand();
        }

        /// <summary>The busker moves, and the chair keeps its place beside them (or the nearest that fits; if none does, it's packed).</summary>
        void MoveBusker(Vector3 at)
        {
            var beside = _busker.ChairPosition - _busker.Pitch;
            _busker.SetPitch(at);
            if (ChairPlaced) ShowChair(FitChair(at + beside));
            else ArrangeBand();
        }

        /// <summary>Stand the chair at this spot, or failing that at one of the usual places beside the busker.</summary>
        bool FitChair(Vector3 wanted)
        {
            var pitch = _busker.Pitch;
            var usual = Busker.UsualChairSpot(pitch) - pitch;
            foreach (var spot in new[] { wanted, pitch + usual, pitch + new Vector3(-usual.x, usual.y, 0f),
                                         pitch + new Vector3(usual.x, 0f, 0f), pitch + new Vector3(-usual.x, 0f, 0f) })
            {
                if (WhyNotHere(PrepItem.Chair, spot) != null) continue;
                _busker.MoveChair(spot);
                return true;
            }
            return false;
        }

        // ---- Where things can go ----

        /// <summary>Indoors you play on the stage: how far from its middle the busker and the chair can go.</summary>
        const float StageHalfWidth = 1.5f, StageHalfDepth = 0.5f, StageChairHalfWidth = 1.9f, StageChairHalfDepth = 0.8f;
        /// <summary>The busker and the case need this much clear space (half sizes); so does the chair.</summary>
        const float ItemHalfWidth = 0.3f, ItemHalfDepth = 0.15f, CaseHalfWidth = 0.6f, CaseHalfDepth = 0.21f;
        /// <summary>
        /// The crowd gathers behind the busker, so the pitch keeps this far below a path. It also keeps spots fair: right up
        /// against the lower path a drummer won over about twice as many people as at the usual pitch (simulated).
        /// </summary>
        const float CrowdRoom = 1.2f;
        /// <summary>The chair goes within reach (a drummer can't walk over to it) but not on top of the busker.</summary>
        const float ChairFarthest = Busker.SitReach - 0.1f, ChairNearest = 0.7f;

        /// <summary>Why this item can't go here, in a few words for the player, or null if it can.</summary>
        public string WhyNotHere(PrepItem item, Vector3 at)
        {
            if (item == PrepItem.Nothing) return "Pick someone below to move them";
            if (item == PrepItem.Member) return WhyNotForMember(PlacingMember, at);
            bool chair = item == PrepItem.Chair;
            if (VenueScene.Indoors)
            {
                var d = at - _buskerPosition;
                if (Mathf.Abs(d.x) > (chair ? StageChairHalfWidth : StageHalfWidth) || Mathf.Abs(d.y) > (chair ? StageChairHalfDepth : StageHalfDepth))
                    return "You play on the stage here";
            }
            else
            {
                var area = Busker.MoveArea;
                if (at.x < area.xMin || at.x > area.xMax || at.y < area.yMin || at.y > area.yMax) return "Can't set up there";
                // The busker takes up the ground down to the front of the guitar case.
                float front = at.y - (chair ? ItemHalfDepth : CaseHalfDepth - Busker.CaseOffset.y);
                if (OnWalkway(front, at.y)) return "Keep the path clear for people";
                if (!chair && OnWalkway(front, at.y + CrowdRoom)) return "Leave room for a crowd by the path";
                if (BehindGates(at)) return "Nobody could get to you behind the gates";
                if (InTicketQueue(at)) return "People queue for tickets there";
            }
            if (Obstacles.Blocks(at, ItemHalfWidth, ItemHalfDepth)) return "Something's in the way";
            if (!chair) return Obstacles.Blocks(at + Busker.CaseOffset, CaseHalfWidth, CaseHalfDepth) ? "No room for the case in front" : null;

            float away = (at - _busker.Pitch).magnitude;
            if (away > ChairFarthest) return $"Too far from {Career.BuskerName}";
            if (away < ChairNearest) return $"Too close to {Career.BuskerName}";
            foreach (var player in _band)
                if (IsPlaced(player.Member) && TooClose(player.transform.position, at) && Placing == PrepItem.Chair) return $"{player.Member.FirstName} is there";
            var fromCase = at - _busker.CasePosition;
            return Mathf.Abs(fromCase.x) < CaseHalfWidth + ItemHalfWidth && Mathf.Abs(fromCase.y) < CaseHalfDepth + ItemHalfDepth ? "That's where the case is" : null;
        }

        /// <summary>The bands people walk along (y from, y to): the street, and the lower path if the venue has one.</summary>
        public static IEnumerable<(float min, float max)> Walkways()
        {
            if (VenueScene.Indoors) yield break;
            yield return (StreetMinY, StreetMaxY);
            if (VenueScene.HasLowerPath) yield return (VenueScene.LowerPathMinY, VenueScene.LowerPathMaxY);
        }

        static bool OnWalkway(float bottom, float top)
        {
            foreach (var (min, max) in Walkways())
                if (top > min && bottom < max) return true;
            return false;
        }

        /// <summary>At a station: by the ticket gates, or along the railing beyond them, which cuts that side off from the street.</summary>
        bool BehindGates(Vector3 at) =>
            _scene != null && _scene.HasTicketGates && at.x > VenueScene.GateX - 1f && at.y > VenueScene.LowerPathMaxY;

        bool InTicketQueue(Vector3 at)
        {
            if (_scene == null) return false;
            foreach (var it in _scene.Interests)
                if (it.Queue != null && Mathf.Abs(at.x - it.Stand.x) < 0.9f && at.y < it.Stand.y + 0.3f &&
                    at.y > it.QueueSpot(VenueScene.Interest.MaxQueue).y) return true;
            return false;
        }

        // ---- The last spot at each venue ----

        /// <summary>Put the busker (and the chair and band) where they set up here last time, or at the usual pitch.</summary>
        void RestoreSpot()
        {
            var spot = Career.Spots.Find(s => s.Venue == Career.VenueIndex);
            var at = spot != null ? new Vector3(spot.X, spot.Y, 0f) : _buskerPosition;
            if (WhyNotHere(PrepItem.Busker, at) != null) at = _buskerPosition; // (the scene has changed since the save)
            _busker.SetPitch(at);
            bool remembered = spot != null && (spot.ChairX != 0f || spot.ChairY != 0f);
            ChairPlaced = _busker.HasChair && !(spot != null && spot.ChairPacked) &&
                FitChair(remembered ? new Vector3(spot.ChairX, spot.ChairY, 0f) : Busker.UsualChairSpot(at));
            RestoreBandSpots(spot);
        }

        void RememberSpot()
        {
            var spot = Career.Spots.Find(s => s.Venue == Career.VenueIndex);
            if (spot == null) Career.Spots.Add(spot = new VenueSpot { Venue = Career.VenueIndex });
            spot.X = _busker.Pitch.x;
            spot.Y = _busker.Pitch.y;
            spot.ChairPacked = _busker.HasChair && !ChairPlaced;
            spot.ChairX = ChairPlaced ? _busker.ChairPosition.x : 0f;
            spot.ChairY = ChairPlaced ? _busker.ChairPosition.y : 0f;
        }

        // ---- Looking round for a spot ----

        const float PrepPanSpeed = 12f; // world units a second

        /// <summary>While setting up the view stays where it's taken: drag with the right mouse button, or WASD / the arrow keys.</summary>
        void PanPrepCamera()
        {
            _camTargetX += _lookOffset.x;
            _camTargetY += _lookOffset.y;
            _lookOffset = Vector2.zero;
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            float step = PrepPanSpeed * Time.deltaTime;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) _camTargetX -= step;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) _camTargetX += step;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) _camTargetY -= step;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) _camTargetY += step;
        }
    }
}
