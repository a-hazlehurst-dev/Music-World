using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Player
{
    /// <summary>
    /// A member of the hero's band, playing beside them: the same notes as the hero's on that instrument, as hard as their
    /// own skill makes them. They stay where they set up, and go for whoever the player clicked on, or the nearest person.
    /// </summary>
    public class BandPlayer : MonoBehaviour, INotePlayer
    {
        /// <summary>The chance one of their hits is a crit (as a new hero's).</summary>
        static float CritChance => Career.CritChanceAt(Career.StartingAttribute);

        public BandMember Member { get; private set; }
        public Instrument Instrument => Member.Instrument;
        public float NoteScale => 1f;
        public float Range => VenueScene.Indoors ? Busker.IndoorRange : _busker.range * Instruments.RangeOf(Instrument);
        public float PowerShown(Genre genre) => Member.Power;

        Busker _busker;
        BuskingSession _session;
        InstrumentProp _prop;
        float _attackTimer, _stalledFor;
        int _seenSteps;

        public static BandPlayer Create(BandMember member, Busker busker, BuskingSession session)
        {
            var go = new GameObject($"Band: {member.Name}");
            var player = go.AddComponent<BandPlayer>();
            player.Member = member;
            player._busker = busker;
            player._session = session;
            player._attackTimer = Random.Range(0.3f, 1f); // (not all on the same note)
            var look = new System.Random(member.Seed);
            var skin = Palette.Skin[look.Next(Palette.Skin.Length)];
            var rig = CharacterRig.Build(go.transform, Palette.Shirts[look.Next(Palette.Shirts.Length)], skin,
                Palette.Hair[look.Next(Palette.Hair.Length)], 1.1f, (Gender)member.Gender, member.Age, member.Seed, false);
            player._prop = InstrumentProp.Build(member.Instrument, go.transform, rig, skin);
            YSort.Add(go, true);
            return player;
        }

        public void StandAt(Vector3 at)
        {
            transform.position = at;
            GetComponent<YSort>().Apply();
        }

        void Update()
        {
            bool playing = _session.MusicPlaying;
            _prop.Tick(playing);
            if (!playing) return;

            _attackTimer -= Time.deltaTime;
            float interval = _busker.baseAttackInterval * Instruments.IntervalOf(Instrument);
            if (_attackTimer < -interval) _attackTimer = -interval; // don't bank more than one note
            if (!OnStep() || _attackTimer > 0f) return;
            var target = _busker.FocusFor(this) ?? Busker.NearestTo(transform.position, Range);
            if (target == null) return;
            _attackTimer += interval;
            _prop.Bounce = 1f;
            _prop.PressKey();
            if (Instrument == Instrument.Bass) SoundCone.Fire(this, target, _busker.CurrentGenre);
            else NoteProjectile.Fire(this, target, _busker.CurrentGenre);
        }

        /// <summary>Notes leave on a step of the backing, so the band plays together (or any time, if the sound isn't running).</summary>
        bool OnStep()
        {
            int steps = GuitarSynth.Instance != null ? GuitarSynth.Instance.Steps : 0;
            if (steps == _seenSteps)
            {
                _stalledFor += Time.deltaTime;
                return _stalledFor > 1f;
            }
            _seenSteps = steps;
            _stalledFor = 0f;
            return true;
        }

        public void ResolveHit(PasserBy target, float damageScale, Genre genre, float extra = 0f, bool sameNote = false)
        {
            if (target == null || !target.CanBeHit) return;
            bool crit = Random.value < CritChance;
            float damage = _busker.baseDamage * Instruments.DamageOf(Instrument) * Member.Power * damageScale *
                Busker.TasteMultiplier(target, genre) * Career.LevelGapFactor(target.Level) * (crit ? _busker.critMultiplier : 1f);
            target.TakeHit(damage, crit, genre, byBand: true);
            if (crit && GuitarSynth.Instance != null) GuitarSynth.Instance.PlayCritAccent();
        }
    }
}
