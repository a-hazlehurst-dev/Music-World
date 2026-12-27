using System.Collections.Generic;
using MusicWorld.Music;
using MusicWorld.Player;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>The hero's band at a set: where they stand, and their cut of the tips.</summary>
    public partial class BuskingSession
    {
        readonly List<BandPlayer> _band = new List<BandPlayer>();
        public IReadOnlyList<BandPlayer> BandOnStage => _band;

        /// <summary>What the band took from the last set's tips, all together, and how many of them there were.</summary>
        public decimal SetBandPay { get; private set; }
        /// <summary>What went into the band's shared cash.</summary>
        public decimal SetBandCash { get; private set; }
        public int SetBandSize { get; private set; }

        /// <summary>Places round the hero, best first: a little back on either side, then further out, by the case, and behind.</summary>
        static readonly Vector3[] BandSpots =
        {
            new Vector3(1.4f, 0.2f, 0f), new Vector3(-1.4f, 0.2f, 0f), new Vector3(2.5f, 0f, 0f), new Vector3(-2.5f, 0f, 0f),
            new Vector3(1.4f, -0.7f, 0f), new Vector3(-1.4f, -0.7f, 0f), new Vector3(0.8f, 0.75f, 0f), new Vector3(-0.8f, 0.75f, 0f),
        };
        /// <summary>How far apart they and the chair are kept (the ground is seen at an angle, so less up and down).</summary>
        const float BandGapX = 1f, BandGapY = 0.6f;

        /// <summary>Brings the band on, round where the hero is set up.</summary>
        /// <param name="everyone">The set's starting: anyone who hasn't been placed finds a place by themself.</param>
        void ShowBand(bool everyone)
        {
            HideBand();
            foreach (var member in Career.Band)
                if (member.PlaysNext) _band.Add(BandPlayer.Create(member, _busker, this));
            ArrangeBand(everyone);
            TellSynth();
        }

        // ---- Out on the map: the player can walk any of the band about, as they do the hero ----

        BandMember _controlled;

        /// <summary>Whoever the player is walking about the map (null: the hero). It lasts while they're on the map or running an
        /// errand inside a building; everything else is the hero's to do.</summary>
        public BandMember Controlled =>
            _controlled != null && (CurrentPhase == Phase.Map || CurrentPhase == Phase.TownHall || CurrentPhase == Phase.MusicStore) &&
            Career.Band.Contains(_controlled) ? _controlled : null;

        public void Control(BandMember member) => _controlled = member;

        /// <summary>Where whoever is being walked about is, and how long a walk it is from there.</summary>
        public int ControlledLocation => Controlled != null ? Controlled.Location : Career.Location;
        public int WalkTo(int location) => location == ControlledLocation ? 0 : TownMap.TravelMinutes(ControlledLocation, location);

        /// <summary>A member gets somewhere by themself: the time passes for everyone, and only they are tired by it.</summary>
        public void MemberArrives(BandMember member, int location, TrainTrip trip)
        {
            if (!Career.Band.Contains(member) || member.Location == location) return;
            bool train = trip != null && Career.PayFare(member, trip.Fare);
            int walk = TownMap.TravelMinutes(member.Location, location);
            GameClock.Advance(train ? trip.Minutes : walk);
            member.Walked(train ? trip.WalkMinutes : walk);
            member.Away = location != Career.Location;
            member.AwayAt = location;
            DropExpiredPermits();
            RefreshTimeOfDay();
        }

        /// <summary>A member on an errand goes in, with the hero still wherever they are. False if it's the hero who's going.</summary>
        bool SentInside(int location, Phase phase)
        {
            if (Controlled == null) return false;
            if (Controlled.Location == location) CurrentPhase = phase;
            return true;
        }

        /// <summary>How long till everyone who's somewhere else could be here (0: they all are).</summary>
        public int MinutesTillBandHere()
        {
            int longest = 0;
            foreach (var m in Career.Band) if (m.Away)
                longest = Mathf.Max(longest, !m.Walk.On ? TownMap.TravelMinutes(m.AwayAt, Career.Location)
                    : m.Walk.ArrivesAt - GameClock.Minutes + TownMap.TravelMinutes(m.Walk.To, Career.Location)); // (they get to where they're going first)
            return longest;
        }

        /// <summary>Everyone comes over to where the hero is, who waits for the last of them.</summary>
        public void CallBand()
        {
            var coming = Career.Band.FindAll(m => m.Away);
            var walks = coming.ConvertAll(m => TownMap.TravelMinutes(m.AwayAt, Career.Location));
            int wait = MinutesTillBandHere();
            if (Career.BandOrders)
                foreach (var m in coming)
                {
                    m.CancelOrder();
                    m.Called = true; // they walk over as the time passes
                }
            GameClock.Advance(wait);
            for (int i = 0; i < coming.Count; i++)
            {
                if (!Career.BandOrders) coming[i].Walked(walks[i]);
                coming[i].Away = false;
                coming[i].Walk = default;
            }
            DropExpiredPermits();
            RefreshTimeOfDay();
        }

        /// <summary>The backing has a part for everyone who's on stage and awake.</summary>
        void TellSynth()
        {
            if (GuitarSynth.Instance == null) return;
            int instruments = 0;
            foreach (var player in _band)
                if (!player.Asleep) instruments |= 1 << (int)player.Instrument;
            GuitarSynth.Instance.SetBand(instruments);
        }

        /// <summary>Where each member has been placed, from where the hero is, so they keep their places when the hero moves.</summary>
        readonly Dictionary<BandMember, Vector3> _bandAt = new Dictionary<BandMember, Vector3>();
        public bool IsPlaced(BandMember member) => _bandAt.ContainsKey(member);

        /// <summary>Stands everyone who's been placed in their place, or the nearest usual one if they can't be there any more.
        /// The rest wait out of sight while setting up; anyone still waiting when the set starts finds a place by themself.</summary>
        void ArrangeBand(bool everyone = false)
        {
            var taken = new List<Vector3>();
            if (ChairPlaced) taken.Add(_busker.ChairPosition);
            _toFit.Clear();
            foreach (var player in _band)
            {
                bool placed = _bandAt.TryGetValue(player.Member, out var from);
                var at = _busker.Pitch + from;
                if (placed && WhyNotForMember(player.Member, at, taken) == null)
                {
                    taken.Add(at);
                    player.StandAt(at);
                }
                else if (placed || everyone) _toFit.Add(player);
                player.gameObject.SetActive(placed || everyone);
            }
            foreach (var player in _toFit)
            {
                var at = BandSpot(taken);
                taken.Add(at);
                player.StandAt(at);
                _bandAt[player.Member] = at - _busker.Pitch;
            }
        }
        readonly List<BandPlayer> _toFit = new List<BandPlayer>();

        // ---- Setting up: a place each, one after another ----

        /// <summary>The member the next click on the ground places (null when it's something else's turn).</summary>
        public BandMember PlacingMember { get; private set; }

        public void ChooseMember(BandMember member)
        {
            if (CurrentPhase != Phase.Prep || !_band.Exists(p => p.Member == member)) return;
            Placing = PrepItem.Member;
            PlacingMember = member;
        }

        /// <summary>Something's just been placed: on to the next member still waiting. Once they all have a place, a click does nothing till
        /// the player picks someone to move. (With nobody in the band, the hero can be moved again straight away.)</summary>
        void NextToPlace()
        {
            if (_band.Count == 0) return;
            var next = _band.Find(p => !IsPlaced(p.Member));
            PlacingMember = next != null ? next.Member : null;
            Placing = next != null ? PrepItem.Member : PrepItem.Nothing;
        }

        /// <summary>How far the music of whoever is being placed reaches.</summary>
        public float PlacingRange
        {
            get
            {
                var player = Placing == PrepItem.Member ? _band.Find(p => p.Member == PlacingMember) : null;
                return player != null ? player.Range : _busker.Range;
            }
        }

        /// <summary>A member stands this close to the hero or nearer.</summary>
        const float BandFarthest = 3.5f;
        /// <summary>The crowd's room between a member and a path. (Less than the hero's, as they stand round them.)</summary>
        const float BandCrowdRoom = 0.4f;

        static bool TooClose(Vector3 a, Vector3 b) => Mathf.Abs(a.x - b.x) < BandGapX && Mathf.Abs(a.y - b.y) < BandGapY;

        /// <summary>Why this member can't stand here, in a few words for the player, or null if they can.</summary>
        string WhyNotForMember(BandMember member, Vector3 at)
        {
            if (ChairPlaced && TooClose(_busker.ChairPosition, at)) return "That's where the chair is";
            foreach (var other in _band)
                if (other.Member != member && IsPlaced(other.Member) && TooClose(other.transform.position, at)) return $"{other.Member.FirstName} is there";
            return WhyNotForMember(member, at, null);
        }

        string WhyNotForMember(BandMember member, Vector3 at, List<Vector3> taken)
        {
            if (taken != null && taken.Exists(t => TooClose(t, at))) return "Someone's there";
            if (TooClose(_busker.Pitch, at)) return $"Too close to {Career.BuskerName}";
            if (VenueScene.Indoors)
            {
                if (!OnStageHere(at)) return "You play on the stage here";
            }
            else
            {
                var area = Busker.MoveArea;
                if (at.x < area.xMin || at.x > area.xMax || at.y < area.yMin || at.y > area.yMax) return "Can't set up there";
                if (OnWalkway(at.y - ItemHalfDepth, at.y)) return "Keep the path clear for people";
                if (OnWalkway(at.y - ItemHalfDepth, at.y + BandCrowdRoom)) return "Leave room for a crowd by the path";
                if (BehindGates(at)) return "Nobody could get to them behind the gates";
                if (InTicketQueue(at)) return "People queue for tickets there";
            }
            if (Obstacles.Blocks(at, ItemHalfWidth, ItemHalfDepth)) return "Something's in the way";
            if ((at - _busker.Pitch).magnitude > BandFarthest) return $"Too far from {Career.BuskerName}";
            var fromCase = at - _busker.CasePosition;
            return Mathf.Abs(fromCase.x) < CaseHalfWidth + ItemHalfWidth && Mathf.Abs(fromCase.y) < CaseHalfDepth + ItemHalfDepth ? "That's where the case is" : null;
        }

        bool OnStageHere(Vector3 at)
        {
            var d = at - _buskerPosition;
            return Mathf.Abs(d.x) <= StageChairHalfWidth && Mathf.Abs(d.y) <= StageChairHalfDepth;
        }

        void RestoreBandSpots(VenueSpot spot)
        {
            _bandAt.Clear();
            PlacingMember = null;
            if (spot == null || spot.Band == null) return;
            foreach (var m in Career.Band)
            {
                int i = spot.Band.FindIndex(b => b.Member == m.Seed);
                if (i >= 0) _bandAt[m] = new Vector3(spot.Band[i].X, spot.Band[i].Y, 0f);
            }
        }

        /// <summary>Once everyone's in place for the set. (Someone sitting this one out keeps their old place for next time.)</summary>
        void RememberBandSpots()
        {
            var spot = Career.Spots.Find(s => s.Venue == Career.VenueIndex);
            if (spot == null) return;
            spot.Band ??= new List<BandSpotData>();
            spot.Band.RemoveAll(b => !Career.Band.Exists(m => m.Seed == b.Member) || _band.Exists(p => p.Member.Seed == b.Member));
            foreach (var player in _band)
            {
                var from = _bandAt[player.Member];
                spot.Band.Add(new BandSpotData { Member = player.Member.Seed, X = from.x, Y = from.y });
            }
        }

        Vector3 BandSpot(List<Vector3> taken)
        {
            Vector3 fallback = _busker.Pitch;
            bool any = false;
            foreach (var offset in BandSpots)
            {
                var at = _busker.Pitch + offset;
                if (taken.Exists(t => TooClose(t, at))) continue;
                if (!any) { fallback = at; any = true; }
                if (BandCanStand(at)) return at;
            }
            return fallback; // hemmed in: squeeze in beside them anyway
        }

        bool BandCanStand(Vector3 at)
        {
            if (Obstacles.Blocks(at, ItemHalfWidth, ItemHalfDepth)) return false;
            if (VenueScene.Indoors) return OnStageHere(at);
            var area = Busker.MoveArea;
            return at.x >= area.xMin && at.x <= area.xMax && at.y >= area.yMin && at.y <= area.yMax &&
                !OnWalkway(at.y - ItemHalfDepth, at.y) && !BehindGates(at) && !InTicketQueue(at);
        }

        void HideBand()
        {
            foreach (var player in _band)
                if (player != null) Destroy(player.gameObject);
            _band.Clear();
            TellSynth();
        }

        /// <summary>The set's over: everyone gets their cut of what's in the case.</summary>
        void PayBand()
        {
            SetBandSize = _band.Count;
            SetBandPay = SetBandCash = 0m;
            if (_band.Count == 0) return;
            int cuts = 0;
            foreach (var player in _band)
            {
                decimal cut = Career.BandCutOf(SetTips, player.Member);
                player.Member.Pence += (int)(cut * 100m);
                SetBandPay += cut;
                cuts += player.Member.CutPercent;
            }
            SetBandCash = System.Math.Round(SetTips * Career.BandShareAfter(cuts) / 100m, 2, System.MidpointRounding.AwayFromZero);
            Career.BandCash += SetBandCash;
            Career.Cash -= SetBandPay + SetBandCash;
        }

        // ---- What a set does to them ----

        /// <summary>Who in the band went up a level in the last set.</summary>
        public readonly List<BandMember> SetBandLevels = new List<BandMember>();
        readonly Dictionary<BandMember, int> _bandHitFrame = new Dictionary<BandMember, int>();
        readonly HashSet<BandMember> _bandStartedWornOut = new HashSet<BandMember>();

        void BandStartsSet()
        {
            SetBandLevels.Clear();
            _bandHitFrame.Clear();
            _bandStartedWornOut.Clear();
            foreach (var player in _band)
                if (player.Member.Energy < Career.WornOutBelow) _bandStartedWornOut.Add(player.Member);
        }

        /// <param name="hit">For a note that landed: only the first person it hits counts, as for the hero.</param>
        void EarnBandXp(BandMember member, float xp, bool hit = false)
        {
            if (hit)
            {
                if (_bandHitFrame.TryGetValue(member, out int frame) && frame == Time.frameCount) return;
                _bandHitFrame[member] = Time.frameCount;
            }
            if (member.AddXp(xp) > 0 && !SetBandLevels.Contains(member)) SetBandLevels.Add(member);
        }

        /// <summary>Playing tires them as it does the hero: this share of a full set went by.</summary>
        void TireBand(float share)
        {
            foreach (var player in _band)
                if (!player.Asleep) player.Member.ChangeEnergy(-player.Member.SetEnergy * share);
            TellSynth();
        }

        void BandOnStageNow(bool on)
        {
            foreach (var player in _band) player.Member.OnStage = on;
        }

        readonly List<BandMember> _played = new List<BandMember>();

        void BandAfterSet()
        {
            _played.Clear();
            foreach (var player in _band) _played.Add(player.Member);
            foreach (var member in _bandStartedWornOut) member.ChangeHealth(-Career.WornOutSetHealth);
            Career.BandAfterSet(_played, SetHappinessChange, SetInspirationChange, _setMinutes / (float)GameClock.SetMinutes);
        }

        /// <summary>Is there a band member standing just here? (The crowd keeps off their toes.)</summary>
        public Vector3 ClearOfBand(Vector3 spot)
        {
            foreach (var player in _band)
            {
                if (player == null) continue;
                var d = spot - player.transform.position;
                if (Mathf.Abs(d.x) >= 0.75f || Mathf.Abs(d.y) >= 0.5f) continue;
                spot.x = player.transform.position.x + (d.x + (player.transform.position.x - _busker.transform.position.x) * 0.01f >= 0f ? 0.75f : -0.75f);
            }
            return spot;
        }
    }
}
