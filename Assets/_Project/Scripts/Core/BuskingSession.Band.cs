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
        public int SetBandSize { get; private set; }

        /// <summary>Places round the hero, best first: a little back on either side, then further out, by the case, and behind.</summary>
        static readonly Vector3[] BandSpots =
        {
            new Vector3(1.4f, 0.2f, 0f), new Vector3(-1.4f, 0.2f, 0f), new Vector3(2.5f, 0f, 0f), new Vector3(-2.5f, 0f, 0f),
            new Vector3(1.4f, -0.7f, 0f), new Vector3(-1.4f, -0.7f, 0f), new Vector3(0.8f, 0.75f, 0f), new Vector3(-0.8f, 0.75f, 0f),
        };
        /// <summary>How far apart they and the chair are kept (the ground is seen at an angle, so less up and down).</summary>
        const float BandGapX = 1f, BandGapY = 0.6f;

        /// <summary>Brings the band on, round where the hero is set up. Call again when anything has moved.</summary>
        void ShowBand()
        {
            HideBand();
            foreach (var member in Career.Band)
                if (member.PlaysNext) _band.Add(BandPlayer.Create(member, _busker, this));
            ArrangeBand();
            TellSynth();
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

        void ArrangeBand()
        {
            var taken = new List<Vector3>();
            if (ChairPlaced) taken.Add(_busker.ChairPosition);
            foreach (var player in _band)
            {
                var at = BandSpot(taken);
                taken.Add(at);
                player.StandAt(at);
            }
        }

        Vector3 BandSpot(List<Vector3> taken)
        {
            Vector3 fallback = _busker.Pitch;
            bool any = false;
            foreach (var offset in BandSpots)
            {
                var at = _busker.Pitch + offset;
                if (taken.Exists(t => Mathf.Abs(t.x - at.x) < BandGapX && Mathf.Abs(t.y - at.y) < BandGapY)) continue;
                if (!any) { fallback = at; any = true; }
                if (BandCanStand(at)) return at;
            }
            return fallback; // hemmed in: squeeze in beside them anyway
        }

        bool BandCanStand(Vector3 at)
        {
            if (Obstacles.Blocks(at, ItemHalfWidth, ItemHalfDepth)) return false;
            if (VenueScene.Indoors)
            {
                var d = at - _buskerPosition;
                return Mathf.Abs(d.x) <= StageChairHalfWidth && Mathf.Abs(d.y) <= StageChairHalfDepth;
            }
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
            SetBandPay = 0m;
            foreach (var player in _band) SetBandPay += Career.BandCutOf(SetTips, player.Member);
            Career.Cash -= SetBandPay;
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
