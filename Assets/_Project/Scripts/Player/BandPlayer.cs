using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.UI;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Player
{
    /// <summary>
    /// A member of the hero's band, playing beside them: the same notes as the hero's on that instrument, by their own
    /// attributes and condition. A drummer who has learned the Drum Roll uses it when it's charged. They stay where they set up, and go for whoever the player clicked on, or the nearest person.
    /// </summary>
    public class BandPlayer : MonoBehaviour, INotePlayer
    {
        public BandMember Member { get; private set; }
        public Instrument Instrument => Member.Instrument;
        public float NoteScale => Busker.NoteScaleAt(Member.Energy);
        /// <summary>Out of energy: they've nodded off, for the rest of the set.</summary>
        public bool Asleep { get; private set; }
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
            var (shirt, skin, hair) = LookOf(member);
            var rig = CharacterRig.Build(go.transform, shirt, skin, hair, 1.1f, (Gender)member.Gender, member.Age, member.Seed, false);
            player._prop = InstrumentProp.Build(member.Instrument, go.transform, rig, skin);
            YSort.Add(go, true);
            return player;
        }

        /// <summary>Their colours, the same every time.</summary>
        public static (Color shirt, Color skin, Color hair) LookOf(BandMember member)
        {
            var look = new System.Random(member.Seed);
            var skin = Palette.Skin[look.Next(Palette.Skin.Length)];
            return (Palette.Shirts[look.Next(Palette.Shirts.Length)], skin, Palette.Hair[look.Next(Palette.Hair.Length)]);
        }

        public void StandAt(Vector3 at)
        {
            transform.position = at;
            GetComponent<YSort>().Apply();
        }

        void Update()
        {
            if (_session.MusicPlaying && Member.Energy <= 0f) Asleep = true;
            bool playing = _session.MusicPlaying && !Asleep;
            _prop.Tick(playing);
            if (Asleep && _session.MusicPlaying) Snore();
            if (!playing) return;
            if (UpdateRoll()) return;

            _attackTimer -= Time.deltaTime;
            float interval = _busker.baseAttackInterval * Instruments.IntervalOf(Instrument) / Member.Speed;
            if (_attackTimer < -interval) _attackTimer = -interval; // don't bank more than one note
            if (!OnStep() || _attackTimer > 0f) return;
            var target = _busker.FocusFor(this) ?? Busker.NearestTo(transform.position, Range);
            if (target == null) return;
            _attackTimer += interval;
            _prop.Bounce = 1f;
            _prop.PressKey();
            if (Instrument == Instrument.Bass) SoundCone.Fire(this, target, _busker.CurrentGenre);
            else
            {
                // A drummer's hit that comes late throws a weaker bomb.
                bool late = Instrument == Instrument.Drums && Random.value < Member.LateChance;
                NoteProjectile.Fire(this, target, _busker.CurrentGenre, late ? Busker.MissedBeatDamage : 1f, late);
            }
        }

        // ---- Asleep ----

        float _nextZ;

        void Snore()
        {
            _nextZ -= Time.deltaTime;
            if (_nextZ > 0f) return;
            _nextZ = 0.7f;
            FloatingText.Zs(transform.position + new Vector3(0.25f, 0.7f, 0f), "z", 26);
        }

        // ---- Drum Roll ----

        static readonly HeroSkillDef Roll = HeroSkillDef.For(HeroSkill.DrumRoll);
        float _rollWait = Roll.Recharge * 0.4f, _rolling, _nextStroke;
        bool _leftHand;

        /// <summary>The roll as the hero plays it: the sticks first, then the bombs. True while it's going on.</summary>
        bool UpdateRoll()
        {
            if (!Member.HasSkill(Roll)) return false;
            if (_rolling <= 0f)
            {
                _rollWait -= Time.deltaTime;
                if (_rollWait > 0f || RollTarget() == null) return false;
                _rollWait = Roll.Recharge;
                _rolling = Busker.RollSeconds;
                if (GuitarSynth.Instance != null) GuitarSynth.Instance.PlayDrumRoll(_rolling, Career.RollSloppinessAt(Member.SkillValue(Roll.Id)));
                return true;
            }
            _nextStroke -= Time.deltaTime;
            if (_nextStroke <= 0f)
            {
                _nextStroke = 0.07f;
                _leftHand = !_leftHand;
                _prop.Strike(_leftHand, !_leftHand, 12f);
            }
            _rolling -= Time.deltaTime;
            if (_rolling > 0f) return true;
            _prop.Strike(true, true, 22f);
            var target = RollTarget();
            if (target == null) return false;
            int clean = Busker.ThrowRoll(this, target, target.transform.position, _busker.CurrentGenre, Member.SkillValue(Roll.Id));
            Member.ImproveSkill(Roll.Id);
            FloatingText.Popup(transform.position + Vector3.up * 1.2f, Busker.RollText(clean), clean >= 3 ? Genres.ColorOf(_busker.CurrentGenre) : new Color(0.55f, 0.56f, 0.6f), 16);
            return false;
        }

        PasserBy RollTarget() => _busker.FocusFor(this) ?? Busker.NearestTo(transform.position, Range);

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
            bool crit = Random.value < Member.CritChance;
            float damage = _busker.baseDamage * Instruments.DamageOf(Instrument) * Member.Power * damageScale *
                Busker.TasteMultiplier(target, genre) * Career.LevelGapFactor(target.Level) * (crit ? _busker.critMultiplier : 1f);
            target.TakeHit(damage, crit, genre, sameNote, Member);
            if (crit && GuitarSynth.Instance != null) GuitarSynth.Instance.PlayCritAccent();
        }
    }
}
