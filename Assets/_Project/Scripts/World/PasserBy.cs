using System.Collections.Generic;
using MusicWorld.Core;
using MusicWorld.Music;
using MusicWorld.Player;
using MusicWorld.UI;
using UnityEngine;

namespace MusicWorld.World
{
    /// <summary>
    /// Someone walking past the busker. The music wears down their resistance;
    /// at zero they stop to listen and tip. Beaten with a critical hit (or by the busker's charisma), they become a fan.
    /// </summary>
    public class PasserBy : MonoBehaviour
    {
        public enum State
        {
            Walking,
            Listening,
            Following, // not won over yet, but stays with friends who are listening
            Leaving,
            GoingInside, // stepping through a shop door, then gone
            Visiting,    // stopped at some scenery on the way (bench, tree, bin, shop window...)
            Reporting,   // a news reporter: straight to the busker, takes notes, then goes
            Patrolling   // a police officer on the beat: strolls by, checks the busker's permit, moves on
        }

        public static readonly List<PasserBy> All = new List<PasserBy>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => All.Clear();

        static readonly string[] InterestedLines = { "That's interesting", "Oh, nice!", "Hmm, not bad", "I'll stop a minute" };
        static readonly string[] FanLines = { "I LOVE THIS!", "AMAZING!", "WOW!!", "Best busker ever!" };
        static readonly string[] BoredLines = { "Not my thing...", "Meh.", "I'm off.", "Not my style" };
        static readonly string[] GroupBoredLines = { "I've had enough", "Let's go", "Come on, let's go", "Bored now..." };
        static readonly string[] FanStayLines = { "I'm going to stay and watch", "I'm staying!", "You go, I'm staying", "I want to hear more!" };
        static readonly string[] FriendByeLines = { "See ya!", "Suit yourself!", "Bye then!", "Catch you later!" };
        static readonly string[] HappyLeaveLines = { "Cheers!", "Lovely, thanks!", "Keep it up!" };

        // Hidden from the player: they find out by watching the hits.
        /// <summary>What they think of each style. It can be changed during a set: their border, pace and mood keep up.</summary>
        public Taste Taste { get; private set; }
        /// <summary>They like, or can't stand, the style being played.</summary>
        bool LikesThis => Taste.Likes(_busker.CurrentGenre);
        bool DislikesThis => Taste.Dislikes(_busker.CurrentGenre);

        float _nextMoan;
        static readonly string[] MoanLines = { "Ugh, not this...", "Turn it off!", "I hate this stuff", "Make it stop!", "Seriously?", "*groans*", "My ears!" };
        public State CurrentState { get; private set; } = State.Walking;
        public bool IsFan { get; private set; }

        /// <summary>Hidden from the player: name, age, gender and why they're out today.</summary>
        public PersonProfile Profile { get; private set; }
        public float Resistance { get; private set; }

        float _maxResistance;
        float _speed;

        /// <summary>How they're moving right now (units a second), so a drummer's bomb can be thrown ahead of them.</summary>
        public Vector3 Velocity { get; private set; }
        Vector3 _lastPos;
        bool _hasLastPos;

        void LateUpdate()
        {
            var pos = transform.position;
            if (_hasLastPos && Time.deltaTime > 0f) Velocity = Vector3.Lerp(Velocity, (pos - _lastPos) / Time.deltaTime, 0.5f);
            _lastPos = pos;
            _hasLastPos = true;
        }
        float _direction; // +1 walks right, -1 walks left

        // Where they were heading when they came into the scene. They remember it, and if the busker
        // stops them, they carry on there when they leave: a shop door (the group's Door), or the far
        // side of the street, back in their old lane.
        float _destinationDirection;
        float _laneY;
        bool _alreadyCounted; // stopped by the busker: the tally already has them
        float _tipBase; // what they usually give, in pounds
        float _listenTimeLeft;
        float _boredom;
        float _patience;
        float _enjoyedTime;

        /// <summary>While their favourite style is playing, listeners' time runs this much slower.</summary>
        const float EnjoyingTimeRate = 0.35f;
        /// <summary>Seconds of enjoying their style before a listener drops an extra tip on leaving.</summary>
        const float BonusTipAfter = 3f;
        /// <summary>Chance a listener tips when won over: most give a little something.</summary>
        /// <summary>Chance someone won over tips: 30% at level 1, +5% a level, up to 80% (+20% if it's their favourite
        /// style). Was a flat 70% / 90%.</summary>
        public static float TipChanceFor(int level, bool liked) =>
            Mathf.Min(liked ? 0.95f : 0.8f, 0.3f + 0.05f * (Mathf.Max(1, level) - 1) + (liked ? 0.2f : 0f));
        /// <summary>Chance a happy listener tips again on the way out.</summary>
        const float BonusTipChance = 0.08f, BonusTipChanceFan = 0.35f; // (was 15% for listeners)
        Vector3 _listenSpot;
        float _flashTimer;

        CharacterRig _rig;
        SpriteRenderer _fanMarker;
        Transform _barRoot;
        Transform _barFill;

        Busker _busker;
        BuskingSession _session;

        /// <summary>People walking together. They act as one: if one stops to listen, the rest come too, and they walk
        /// and leave together at one pace. (Only fans stay behind, to the end of the set.)</summary>
        public sealed class Group
        {
            public readonly List<PasserBy> Members = new List<PasserBy>();
            public bool HasSpot;
            public Vector3 Spot; // where the group gathers in the crowd
            public bool Moaned;  // someone has said they want to get away from the music
            public bool HasDoor;
            public Vector3 Door;  // the shop or pub door the group is heading for

            // A stop on the way, decided when they arrive.
            public bool HasVisit;
            public VenueScene.Interest Visit;
            public bool VisitStarted, VisitDone;
            public float VisitEndTime;

            // Pub patrons: they come in by the door, go between the bar, tables and standing groups, then leave.
            public bool Patrons;
            public int PubStops;      // stops still to make before heading home
            public bool PubLeaving;
            public bool LastWasBar;
        }

        static readonly string[] SandwichLines = { "Mmm, sandwich", "Lunch time!", "Nom nom", "Ahh, a sit down" };
        static readonly string[] TreeLines = { "What a lovely tree", "Beautiful!", "Look at that tree", "So green!" };
        static readonly string[] BinLines = { "Bin it!", "*drops litter in the bin*", "Keep it tidy" };
        static readonly string[] WindowLines = { "Ooh, nice", "I like that one", "Window shopping...", "How much is that?" };
        static readonly string[] VendingLines = { "Need a drink", "*clunk*", "Fizzy pop!" };
        static readonly string[] StallLines = { "Fresh fruit!", "Lovely apples", "Ooh, berries" };
        static readonly string[] TicketLines = { "A return, please", "Off-peak, is it?", "*taps card*", "How much?!" };
        static readonly string[] BarLines = { "Pint, please!", "Same again!", "Two halves, ta", "What's on tap?", "Cheers, love" };
        static readonly string[] PubChatLines = { "Ha ha ha!", "Cheers!", "No way!", "Your round!", "Get in!", "Oh, I love this one", "Another?", "*clink*", "He never!", "Ha! Classic" };
        static readonly string[] MapLines = { "Which line is it?", "We are here...", "Two stops, then change", "Is this the right way?" };

        /// <summary>How far before the stop (along the street) they turn towards it.</summary>
        const float VisitTurnDistance = 2.4f;
        SpriteRenderer _snack;
        int _seat = -1;          // bench seat taken during a stop
        bool _noSeat;            // bench was full: standing nearby instead
        bool _grumbled;
        float _queuedFor;        // seconds spent in the ticket queue
        /// <summary>Longest anyone waits in the ticket queue before giving up.</summary>
        const float MaxQueueWait = 18f;
        static readonly string[] QueueGiveUpLines = { "I'll pay on the train", "This queue's not moving", "Forget it" };
        static readonly string[] NoSeatLines = { "No room for me then...", "I'll stand, shall I?", "Budge up!", "Typical. No seats." };

        /// <summary>How far before the door (along the street) walkers start turning towards it.</summary>
        const float DoorTurnDistance = 2.2f;
        const float GoInsideTime = 0.35f;
        float _doorOffset;
        float _insideTimer;

        public Group MyGroup { get; private set; }

        const float BarWidth = 0.8f;

        /// <summary>How hard they are to win over (1-20): sets their hit points. See BuskingSession.RollLevel.</summary>
        public int Level { get; private set; }
        Transform _levelTag;

        /// <summary>Gives them a level and shows it above their head ("LV 3"); hidden once they're won over.</summary>
        public PasserBy SetLevel(int level)
        {
            Level = level;
            if (_levelTag != null) Destroy(_levelTag.gameObject);
            if (IsOfficer || IsFan) return this;
            _levelTag = new GameObject("LevelTag").transform;
            _levelTag.SetParent(transform, false);
            _levelTag.localPosition = new Vector3(0f, 1.5f, 0f);
            string text = "LV " + level;
            const float h = 0.11f;
            float w = PixelText.Width(text, h);
            PlaceholderArt.CreateRounded("Back", 0.05f, new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0.6f), _levelTag,
                Vector3.zero, new Vector2(w + 0.12f, h + 0.08f), 22);
            PixelText.Create("Level", text, Palette.Cream, _levelTag, Vector3.zero, h, 23);
            return this;
        }

        void HideLevel()
        {
            if (_levelTag != null) _levelTag.gameObject.SetActive(false);
        }
        const float CrowdSlowRadius = 1.8f;

        public static PasserBy Spawn(Busker busker, BuskingSession session, Vector3 position, float direction,
            float resistance, float speed, float tipBase, Genre preferredGenre, Group group = null)
        {
            var go = new GameObject("PasserBy");
            go.transform.position = position;
            var p = go.AddComponent<PasserBy>();
            p.Init(busker, session, direction, resistance, speed, tipBase, preferredGenre);
            p.MyGroup = group ?? new Group();
            // The first in the group decides where they're going: lunch, errands and shopping often mean a shop door.
            // (Pub patrons decide as they go: see UpdatePatron.)
            if (p.MyGroup.Members.Count == 0 && !p.MyGroup.Patrons)
            {
                p.PickDoor();
                p.PickVisit();
            }
            p.MyGroup.Members.Add(p);
            p._doorOffset = Random.Range(-0.2f, 0.2f);
            return p;
        }

        /// <summary>
        /// A pub regular who's already in when the set starts: sat at a table, stood with friends or at the bar,
        /// for a while yet. The group must be a patrons' group with its Door (the way out) set.
        /// </summary>
        public static PasserBy SpawnRegular(Busker busker, BuskingSession session, VenueScene.Interest at, int seat,
            float stayFor, float resistance, float speed, float tipBase, Genre preferredGenre, Group group)
        {
            var p = Spawn(busker, session, at.SeatPosition(seat), Random.value < 0.5f ? 1f : -1f, resistance, speed, tipBase, preferredGenre, group);
            at.TakeSeat(p, seat);
            p._seat = seat;
            group.HasVisit = true;
            group.Visit = at;
            group.VisitStarted = true;
            group.VisitDone = false;
            group.VisitEndTime = Time.time + stayFor;
            p.CurrentState = State.Visiting;
            return p;
        }

        void Init(Busker busker, BuskingSession session, float direction, float resistance, float speed, float tipBase, Genre leaning)
        {
            _busker = busker;
            _session = session;
            _direction = direction;
            _destinationDirection = direction;
            _laneY = transform.position.y;
            _maxResistance = resistance;
            Resistance = resistance;
            Profile = PersonProfile.Random();
            // Some venues draw one age group (the Student Union: 18-25).
            var here = session != null ? session.CurrentVenue : null;
            if (here != null && here.MinAge > 0) Profile.Age = Random.Range(here.MinAge, here.MaxAge + 1);
            var fan = _spawningFan;
            if (fan != null)
            {
                Profile.Name = fan.Name; Profile.Age = fan.Age; Profile.Gender = (Gender)fan.Gender; Profile.Agenda = (Agenda)fan.Agenda;
                _shirt = fan.Shirt; _skin = fan.Skin; _hair = fan.Hair; _scale = fan.Scale; _lookSeed = fan.Seed;
            }
            else
            {
                _shirt = Palette.Pick(Palette.Shirts); _skin = Palette.Pick(Palette.Skin); _hair = Palette.Pick(Palette.Hair);
                _scale = Random.Range(0.92f, 1.05f); _lookSeed = Random.Range(0, int.MaxValue);
            }
            // Reporters are working adults, men or women.
            if (_spawningReporter || _spawningOfficer) { Profile.Age = Random.Range(24, 60); Profile.Agenda = Agenda.Errands; } // on the job, no dog
            gameObject.name = $"PasserBy: {Profile}";
            _speed = speed * Profile.SpeedFactor;
            _tipBase = tipBase;
            // A returning fan's taste is remembered. (A reporter is won over with the one style they like, so they always have one.)
            Taste = fan != null ? Taste.Of(fan) : Taste.Roll(leaning, _spawningReporter);
            _patience = Random.Range(1.5f, 3f) * Profile.PatienceFactor;

            // Clothes and looks are random and say nothing about their taste.
            _rig = CharacterRig.Build(transform, _shirt, _skin, _hair, _scale, Profile.Gender, Profile.Age, _lookSeed,
                allowDress: !_spawningOfficer); // officers wear uniform trousers

            // Fans wear a little heart above their head.
            _fanMarker = PlaceholderArt.CreateShape("FanHeart", PlaceholderArt.Heart, Palette.Heart, _rig.Body,
                new Vector3(0f, 1.32f, 0f), Vector2.one * 0.26f, 6);
            _fanMarker.enabled = false;

            _barRoot = new GameObject("ResistanceBar").transform;
            _barRoot.SetParent(transform, false);
            _barRoot.localPosition = new Vector3(0f, 1.3f, 0f);
            PlaceholderArt.CreateRounded("Back", 0.06f, new Color(Palette.Ink.r, Palette.Ink.g, Palette.Ink.b, 0.75f), _barRoot,
                Vector3.zero, new Vector2(BarWidth + 0.08f, 0.13f), 20);
            _barFill = new GameObject("FillPivot").transform;
            _barFill.SetParent(_barRoot, false);
            _barFill.localPosition = new Vector3(-BarWidth / 2f, 0f, 0f);
            PlaceholderArt.CreateRounded("Fill", 0.03f, Palette.Cream, _barFill,
                new Vector3(BarWidth / 2f, 0f, 0f), new Vector2(BarWidth, 0.06f), 21);
            // Hidden until the music first hits them.
            _barRoot.gameObject.SetActive(false);

            YSort.Add(gameObject, false);

            // Dog walkers bring their dog, on a lead at their heel.
            // (Not indoors: no dogs in the pub.)
            if (Profile.Agenda == Agenda.DogWalk && !(session != null && session.CurrentVenue != null && session.CurrentVenue.Indoors))
                Dog.Create(transform, Random.Range(0.85f, 1.15f));

            All.Add(this);
        }


        float _startleTimer;

        /// <summary>
        /// Stops someone on their way for a moment to look round, e.g. at a Cymbal Crash.
        /// Only people walking past (or tagging along with a friend) stop; anyone listening, sitting or queuing carries on.
        /// </summary>
        public void Startle(float seconds)
        {
            if (CurrentState != State.Walking && CurrentState != State.Following) return;
            if (_startleTimer <= 0f)
                FloatingText.Popup(transform.position + Vector3.up * 0.75f, "!", Color.white, 22);
            _startleTimer = Mathf.Max(_startleTimer, seconds);
        }

        void OnDestroy()
        {
            if (MyGroup != null && MyGroup.Visit != null) MyGroup.Visit.ReleaseSeat(this);
            All.Remove(this);
        }

        float _border; // 0..1, fades in and out
        Color _borderColor;
        static readonly Color LikeBorder = new Color(1f, 0.78f, 0.1f);     // gold
        static readonly Color DislikeBorder = new Color(0.03f, 0.03f, 0.05f); // black
        static readonly Color HateRed = new Color(0.9f, 0.16f, 0.16f);
        static readonly Color DamageGold = new Color(1f, 0.8f, 0.2f);
        static readonly Color DamageGreen = new Color(0.3f, 0.8f, 0.36f);
        static readonly Color DamageGrey = new Color(0.72f, 0.72f, 0.72f);
        /// <summary>Their taste is only shown once the music has hit them (a returning fan's is already known).</summary>
        bool _tasteRevealed;

        /// <summary>A border round them that shows what they think of the style being played: gold if they
        /// like it, black if they dislike it, none in between (fading in and out).</summary>
        void UpdateBorder(float dt)
        {
            bool active = _tasteRevealed && _busker != null && _session != null && _session.MusicPlaying && CurrentState != State.GoingInside;
            bool loves = active && LikesThis;
            bool hates = active && DislikesThis;
            if (loves || hates) _borderColor = hates ? DislikeBorder : LikeBorder;
            float was = _border;
            _border = Mathf.MoveTowards(_border, loves || hates ? 1f : 0f, dt * 5f);
            if (_border <= 0f && was <= 0f) return;
            _rig.SetBorder(new Color(_borderColor.r, _borderColor.g, _borderColor.b, _border));
        }

        // Where this frame's walking is heading (if anywhere in particular): props the goal is in are not
        // steered round (the bench they're sitting on, a stool at the table).
        bool _hasGoal;
        Vector3 _goal;

        /// <summary>A step towards a spot (steered round props at the end of the frame: see Update). At a station that's
        /// by way of the ticket gates, if they're in between.</summary>
        void MoveToward(Vector3 target, float maxStep)
        {
            var scene = _session != null ? _session.Scene : null;
            if (scene != null) target = scene.Way(transform.position, target);
            _hasGoal = true;
            _goal = target;
            transform.position = Vector3.MoveTowards(transform.position, target, maxStep);
        }

        /// <summary>
        /// On along the street the way they're going, drifting (back) into their lane, or as near to it as is clear
        /// of the props ahead.
        /// </summary>
        void WalkOn(float speed, float dt)
        {
            var p = transform.position;
            var scene = _session != null ? _session.Scene : null;
            if (scene != null && scene.HasTicketGates)
            {
                // Would the way to their lane go through the gates or the railing? Then round by the gate first.
                float along = Mathf.Max(2f, 2f * Mathf.Abs(_laneY - p.y));
                if (Mathf.Abs(p.x + _direction * along - VenueScene.GateX) < 1f) along += 2f;
                var ahead = new Vector3(p.x + _direction * along, _laneY, 0f);
                if ((scene.Way(p, ahead) - ahead).sqrMagnitude > 1e-6f)
                {
                    MoveToward(ahead, speed * dt);
                    return;
                }
            }
            bool lower = _laneY < BuskingSession.StreetMinY;
            float lane = Obstacles.ClearLane(p.x, p.y, _direction, _laneY,
                lower ? VenueScene.LowerPathMinY : BuskingSession.StreetMinY, lower ? VenueScene.LowerPathMaxY : BuskingSession.StreetMaxY);
            p.x += _direction * speed * dt;
            p.y = Mathf.MoveTowards(p.y, lane, speed * 0.5f * dt);
            transform.position = p;
        }

        // Stuck check: someone trying to walk who has hardly moved for a while slips past the props for a moment.
        Vector3 _stuckFrom;
        float _stuckTimer, _unstickTimer;
        const float StuckAfter = 1.5f, StuckDistance = 0.25f, UnstickFor = 1.2f;

        void Update()
        {
            UpdateMood();
            var before = transform.position;
            _hasGoal = false;
            UpdateMoving();
            // People walk round scenery (benches, bins, trees, stalls, tables...), never through it.
            // Other people aren't obstacles.
            if (this != null && CurrentState != State.GoingInside)
            {
                var after = transform.position;
                bool trying = after.x != before.x || after.y != before.y;
                if (_unstickTimer > 0f) _unstickTimer -= Time.deltaTime; // slipping free: no steering
                else if (trying) transform.position = Obstacles.Steer(before, after, _hasGoal, _goal);
                TrackStuck(trying);
            }
        }

        /// <summary>
        /// A safety net so nobody is ever trapped by scenery: if they've been trying to move for StuckAfter
        /// seconds but got almost nowhere, they ignore the props for a moment and walk on through.
        /// </summary>
        void TrackStuck(bool trying)
        {
            if (!trying || _unstickTimer > 0f) { _stuckTimer = 0f; _stuckFrom = transform.position; return; }
            _stuckTimer += Time.deltaTime;
            if (_stuckTimer < StuckAfter) return;
            if ((transform.position - _stuckFrom).sqrMagnitude < StuckDistance * StuckDistance) _unstickTimer = UnstickFor;
            _stuckTimer = 0f;
            _stuckFrom = transform.position;
        }

        void UpdateMoving()
        {
            float dt = Time.deltaTime;
            UpdateBorder(dt);

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                _rig.SetFlash(_flashTimer > 0f);
            }

            // Stopped in their tracks (a Cymbal Crash): stand and look until it wears off.
            if (_startleTimer > 0f)
            {
                _startleTimer -= dt;
                if (CurrentState == State.Walking || CurrentState == State.Following)
                {
                    _rig.StandStill();
                    return;
                }
                _startleTimer = 0f;
            }

            switch (CurrentState)
            {
                case State.Walking:
                    if (MyGroup.Patrons) { UpdatePatron(dt); break; }
                    bool hurrying = GroupUpset;
                    float speed = GroupWalkSpeed() * (hurrying ? HurryFactor : GroupLikesThis ? LikesItFactor : 1f);
                    // A stop on the way: a bench, a tree, a bin, a shop window...
                    if (!hurrying && MyGroup.HasVisit && !MyGroup.VisitDone && (MyGroup.Visit.Stand.x - transform.position.x) * _direction < VisitTurnDistance)
                    {
                        CurrentState = State.Visiting;
                        break;
                    }
                    if (TurnsInAtDoor())
                    {
                        // Turn off the street towards the door.
                        var doorstep = MyGroup.Door + new Vector3(_doorOffset, -0.05f, 0f);
                        MoveToward(doorstep, speed * dt);
                        if ((transform.position - doorstep).sqrMagnitude < 0.0025f)
                        {
                            CurrentState = State.GoingInside;
                            _barRoot.gameObject.SetActive(false);
                            _insideTimer = GoInsideTime;
                        }
                    }
                    else
                    {
                        WalkOn(speed, dt);
                    }
                    _rig.Walk(speed, dt);
                    if (BuskingSession.PastView(transform.position.x, _direction))
                    {
                        _session.OnPassedBy();
                        Destroy(gameObject);
                    }
                    break;

                case State.Listening:
                    // A tip to drop? Over to the guitar case first.
                    if (_tipToDrop > 0)
                    {
                        WalkToCase(dt);
                        break;
                    }
                    KeepNearBusker();
                    MoveToward(_listenSpot, 2.5f * dt);
                    if ((transform.position - _listenSpot).sqrMagnitude > 0.0004f)
                    {
                        _rig.Walk(2.5f, dt);
                    }
                    else
                    {
                        _rig.StandStill();
                        _rig.Sway(Time.time + _patience);
                    }
                    // Enjoying a style they like: they stay much longer.
                    bool enjoying = LikesThis;
                    // Fans stay until the end of the set, whatever is playing.
                    if (!IsFan) _listenTimeLeft -= dt * (enjoying ? EnjoyingTimeRate : 1f);
                    if (enjoying) _enjoyedTime += dt;

                    // Listeners who don't like the current style get bored and drift off.
                    if (!enjoying && !IsFan)
                    {
                        bool dislikes = DislikesThis;
                        _boredom += dt * (dislikes ? DislikeBoredomRate : 1f);
                        // The group goes as one, unless a friend is loving this: then they wait for them.
                        if (_boredom > _patience && !FriendWantsToStay())
                        {
                            FloatingText.Bubble(transform, Pick(GroupSize() > 1 ? GroupBoredLines : BoredLines),
                                new Color(0.45f, 0.47f, 0.55f), 1.6f, 15);
                            GoTogether(true);
                            break;
                        }
                    }
                    else
                    {
                        _boredom = Mathf.Max(0f, _boredom - dt);
                    }

                    if (_listenTimeLeft <= 0f && !_heardEnough)
                    {
                        _heardEnough = true;
                        // Happy listeners who enjoyed their style throw in an extra tip on the way out.
                        if (_enjoyedTime >= BonusTipAfter && Random.value < (IsFan ? BonusTipChanceFan : BonusTipChance))
                        {
                            // They pop a coin in the case on their way out.
                            FloatingText.Bubble(transform, Pick(HappyLeaveLines), new Color(0.2f, 0.55f, 0.38f), 1.5f, 15);
                            _tipToDrop = Money.Tip(_tipBase);
                            break;
                        }
                        if (Random.value < 0.5f)
                            FloatingText.Bubble(transform, Pick(HappyLeaveLines), new Color(0.2f, 0.55f, 0.38f), 1.5f, 15);
                    }
                    // Off once all the friends who stopped have heard enough.
                    if (_heardEnough && !FriendStillListening()) GoTogether(false);
                    break;

                case State.Following:
                    // Waiting with friends who are listening; can still be won over.
                    KeepNearBusker();
                    MoveToward(_listenSpot, 2.5f * dt);
                    if ((transform.position - _listenSpot).sqrMagnitude > 0.0004f) _rig.Walk(2.5f, dt);
                    else _rig.StandStill();

                    if (!AnyGroupMemberListening())
                    {
                        // Their friends have gone, so they go too, without being won over.
                        _barRoot.gameObject.SetActive(false);
                        _session.OnPassedBy();
                        Leave();
                    }
                    else if (IsAngry && !MyGroup.Patrons && !FriendWantsToStay()) GoTogether(true);
                    break;

                case State.Visiting:
                    if (!MyGroup.Patrons && GroupUpset)
                    {
                        // Never mind that: the whole group gets going.
                        MyGroup.VisitDone = true;
                        EndVisitProps();
                        CurrentState = State.Walking;
                        break;
                    }
                    UpdateVisit(dt);
                    break;

                case State.Reporting:
                    UpdateReporter(dt);
                    break;

                case State.Patrolling:
                    UpdatePatrol(dt);
                    break;

                case State.GoingInside:
                    // Shrink into the doorway, then they're gone (counted as walking past).
                    _insideTimer -= dt;
                    float s = Mathf.Clamp01(_insideTimer / GoInsideTime);
                    transform.localScale = new Vector3(s, s, 1f);
                    if (_insideTimer <= 0f)
                    {
                        if (!_alreadyCounted) _session.OnPassedBy();
                        Destroy(gameObject);
                    }
                    break;

                case State.Leaving:
                {
                    // Back on their way to where they were going before the busker stopped them.
                    float leaveSpeed = GroupLeaveSpeed();
                    _rig.ResetSway();
                    _rig.Walk(leaveSpeed, dt);
                    if (MyGroup.HasDoor)
                    {
                        var doorstep = MyGroup.Door + new Vector3(_doorOffset, -0.05f, 0f);
                        MoveToward(doorstep, leaveSpeed * dt);
                        if ((transform.position - doorstep).sqrMagnitude < 0.0025f)
                        {
                            CurrentState = State.GoingInside;
                            _insideTimer = GoInsideTime;
                        }
                    }
                    else
                    {
                        // On along the street the way they were going.
                        WalkOn(leaveSpeed, dt);
                        if (BuskingSession.PastView(transform.position.x, _direction)) Destroy(gameObject);
                    }
                    break;
                }
            }
        }

        /// <summary>
        /// A pub patron between stops: the group's first member picks the next (the bar, a table or a group
        /// standing about), or once they've done enough, the group heads for the door and out.
        /// </summary>
        void UpdatePatron(float dt)
        {
            var g = MyGroup;
            if (g.HasVisit && !g.VisitDone) { CurrentState = State.Visiting; return; }
            PasserBy leader = null;
            foreach (var m in g.Members)
                if (m != null && (m.CurrentState == State.Walking || m.CurrentState == State.Visiting)) { leader = m; break; }
            if (leader == this && !g.PubLeaving)
            {
                if (_wonOver)
                {
                    // Won over: they stay for the music, going between the bar and the tables (no room? wait a moment).
                    _repickTimer -= dt;
                    if (_repickTimer <= 0f && PickPubVisit())
                    {
                        CurrentState = State.Visiting;
                        return;
                    }
                    if (_repickTimer <= 0f) _repickTimer = 0.5f;
                    _rig.StandStill();
                    return;
                }
                if (g.PubStops > 0 && PickPubVisit())
                {
                    g.PubStops--;
                    CurrentState = State.Visiting;
                    return;
                }
                g.PubLeaving = true;
            }
            if (!g.PubLeaving)
            {
                _rig.StandStill(); // waiting for the others to decide
                return;
            }
            // Home time: out through the door.
            float speed = _speed;
            var doorstep = g.Door + new Vector3(_doorOffset, -0.05f, 0f);
            MoveToward(doorstep, speed * dt);
            _rig.Walk(speed, dt);
            if ((transform.position - doorstep).sqrMagnitude < 0.0025f)
            {
                CurrentState = State.GoingInside; // (through the door and gone)
                _barRoot.gameObject.SetActive(false);
                _insideTimer = GoInsideTime;
            }
        }

        /// <summary>The next stop in the pub, with room for the whole group: somewhere nearby, not the bar twice running.</summary>
        bool PickPubVisit(bool toTheBar = false)
        {
            var scene = _session != null ? _session.Scene : null;
            if (scene == null) return false;
            int size = 0;
            foreach (var m in MyGroup.Members) if (m != null && (m.CurrentState == State.Walking || m.CurrentState == State.Visiting)) size++;
            float total = 0f;
            var options = new List<(VenueScene.Interest it, float w)>();
            foreach (var it in scene.Interests)
            {
                if (it == MyGroup.Visit || it.Seats == null) continue;
                if (it.Kind != VenueScene.InterestKind.PubTable && it.Kind != VenueScene.InterestKind.Bar && it.Kind != VenueScene.InterestKind.Standing) continue;
                if (it.FreeSeats < Mathf.Max(1, size)) continue;
                float dx = Mathf.Abs(it.Stand.x - transform.position.x);
                if (dx > 12f || Mathf.Abs(it.Stand.x) > BuskingSession.StreetEdge) continue;
                float w = it.Kind == VenueScene.InterestKind.Bar ? (MyGroup.LastWasBar ? 0f : toTheBar ? 1000f : 3f)
                    : it.Kind == VenueScene.InterestKind.PubTable ? 2.5f : 2f;
                w *= 1f / (1f + dx * 0.15f); // nearer is likelier
                if (w <= 0f) continue;
                options.Add((it, w));
                total += w;
            }
            if (options.Count == 0) return false;
            float roll = Random.value * total;
            foreach (var (it, w) in options)
            {
                roll -= w;
                if (roll > 0f) continue;
                // Everyone leaves their old place (and puts down their drink) before moving on together.
                foreach (var m in MyGroup.Members) if (m != null) { m.EndVisitProps(); m._grumbled = false; }
                MyGroup.HasVisit = true;
                MyGroup.Visit = it;
                MyGroup.VisitStarted = MyGroup.VisitDone = false;
                MyGroup.LastWasBar = it.Kind == VenueScene.InterestKind.Bar;
                return true;
            }
            return false;
        }

        /// <summary>Maybe plan a stop at some scenery further along the street, depending on their agenda.</summary>
        void PickVisit()
        {
            var scene = _session != null ? _session.Scene : null;
            if (scene == null || scene.Interests.Count == 0 || Random.value >= Profile.StopChance) return;
            float doorAlong = MyGroup.HasDoor ? (MyGroup.Door.x - transform.position.x) * _direction : float.MaxValue;
            float total = 0f;
            var options = new List<VenueScene.Interest>();
            foreach (var it in scene.Interests)
            {
                float along = (it.Stand.x - transform.position.x) * _direction;
                // Ahead of them, on screen, clear of the busker's pitch, and before their door.
                if (along < 3f || along > doorAlong - 1.5f) continue;
                if (Mathf.Abs(it.Stand.x) > BuskingSession.StreetHalfWidth - 1.5f || Mathf.Abs(it.Stand.x) < 1.8f) continue;
                if (Mathf.Abs(it.Stand.y - _laneY) > 5f) continue; // near their walkway, not across the whole scene
                if (scene.BehindRailing(_laneY, it.Stand)) continue; // across the station's railing
                options.Add(it);
                total += Profile.StopWeight(it.Kind);
            }
            if (options.Count == 0) return;
            float roll = Random.value * total;
            foreach (var it in options)
            {
                roll -= Profile.StopWeight(it.Kind);
                if (roll > 0f) continue;
                MyGroup.HasVisit = true;
                MyGroup.Visit = it;
                return;
            }
        }

        /// <summary>Walk to the stop, do the thing for a few seconds (together with the group), then carry on.</summary>
        void UpdateVisit(float dt)
        {
            var visit = MyGroup.Visit;
            bool bench = visit.Seats != null; // a place each: benches, and the pub's tables, bar and standing groups
            bool sits = visit.Kind == VenueScene.InterestKind.Bench || visit.Kind == VenueScene.InterestKind.PubTable;
            bool pubSocial = visit.Kind == VenueScene.InterestKind.PubTable || visit.Kind == VenueScene.InterestKind.Standing;
            int index = Mathf.Max(0, MyGroup.Members.IndexOf(this));
            Vector3 spot;
            if (bench)
            {
                // Benches seat 3, one per seat. Anyone left over stands at the end and grumbles.
                if (_seat < 0 && !_noSeat)
                {
                    _seat = visit.ClaimSeat(this, transform.position);
                    _noSeat = _seat < 0;
                }
                spot = _seat >= 0 ? visit.SeatPosition(_seat)
                    : visit.Stand + new Vector3((transform.position.x < visit.Stand.x ? -1f : 1f) * (0.9f + 0.4f * (index % 2)), -0.55f, 0f);
            }
            else
            {
                // A little apart from each other.
                spot = visit.Stand + new Vector3((index % 2 == 0 ? -1f : 1f) * ((index + 1) / 2) * 0.38f, index >= 2 ? -0.3f : 0f, 0f);
                if (MyGroup.Members.Count == 1) spot = visit.Stand;
            }
            // Ticket booth: the group's first member joins the queue (the others wait beside them); only the
            // one at the front gets served. A long wait and they give up.
            bool queue = visit.Queue != null;
            PasserBy queuer = null;
            if (queue)
            {
                if (MyGroup.VisitDone)
                {
                    // Whoever was queuing for the group gave up: walk on with them.
                    EndVisitProps();
                    CurrentState = State.Walking;
                    return;
                }
                queuer = MyGroup.Members.Count > 0 && MyGroup.Members[0] != null ? MyGroup.Members[0] : this;
                if (queuer == this && !visit.Queue.Contains(this))
                {
                    if (visit.Queue.Count >= VenueScene.Interest.MaxQueue || _queuedFor > 0f)
                    {
                        // Too long a queue: walk on.
                        MyGroup.VisitDone = true;
                        CurrentState = State.Walking;
                        return;
                    }
                    visit.Queue.Add(this);
                }
                int place = Mathf.Max(0, visit.Queue.IndexOf(queuer));
                spot = visit.QueueSpot(place);
                if (queuer != this) spot += new Vector3((index % 2 == 0 ? -1f : 1f) * 0.42f, -0.05f * index, 0f);
                _queuedFor += dt;
                if (!MyGroup.VisitStarted && _queuedFor > MaxQueueWait && queuer == this)
                {
                    FloatingText.Bubble(transform, Pick(QueueGiveUpLines), new Color(0.6f, 0.38f, 0.3f), 2f, 15, false, 0.2f);
                    MyGroup.VisitDone = true;
                    EndVisitProps();
                    CurrentState = State.Walking;
                    return;
                }
            }
            bool sitting = bench && _seat >= 0;

            float speed = _speed * CrowdSlowFactor();
            if ((transform.position - spot).sqrMagnitude > 0.0025f)
            {
                MoveToward(spot, speed * dt);
                _rig.Walk(speed, dt);
                return;
            }

            // In a queue: wait until the group's queuer is at the front, then they're served.
            if (queue && !MyGroup.VisitStarted && (queuer != this || visit.Queue.IndexOf(this) != 0))
            {
                _rig.StandStill();
                return;
            }

            if (!MyGroup.VisitStarted)
            {
                MyGroup.VisitStarted = true;
                float length;
                string[] lines;
                switch (visit.Kind)
                {
                    case VenueScene.InterestKind.Bench: length = Random.Range(5f, 8f); lines = SandwichLines; break;
                    case VenueScene.InterestKind.Tree: length = Random.Range(2.5f, 4f); lines = TreeLines; break;
                    case VenueScene.InterestKind.Bin: length = Random.Range(0.8f, 1.4f); lines = BinLines; break;
                    case VenueScene.InterestKind.Vending: length = Random.Range(1.5f, 2.5f); lines = VendingLines; break;
                    case VenueScene.InterestKind.Stall: length = Random.Range(2.5f, 4f); lines = StallLines; break;
                    case VenueScene.InterestKind.Tickets: length = Random.Range(2f, 3.5f); lines = TicketLines; break;
                    case VenueScene.InterestKind.Map: length = Random.Range(2f, 4f); lines = MapLines; break;
                    case VenueScene.InterestKind.Bar: length = Random.Range(3f, 5f); lines = BarLines; break;
                    case VenueScene.InterestKind.PubTable: length = Random.Range(15f, 35f); lines = PubChatLines; break;
                    case VenueScene.InterestKind.Standing: length = Random.Range(12f, 28f); lines = PubChatLines; break;
                    default: length = Random.Range(2.5f, 4.5f); lines = WindowLines; break;
                }
                MyGroup.VisitEndTime = Time.time + length;
                if (Random.value < 0.55f && (!bench || sitting))
                    FloatingText.Bubble(transform, Pick(lines), new Color(0.42f, 0.44f, 0.52f), Mathf.Min(2f, length), 15);
            }

            if (bench && !sitting && !_grumbled)
            {
                _grumbled = true;
                FloatingText.Bubble(transform, Pick(NoSeatLines), new Color(0.6f, 0.38f, 0.3f), 2f, 15, false, 0.4f);
            }

            if (pubSocial && (_seat >= 0))
            {
                // Down the pub: a drink in hand, and now and then a laugh or a "cheers!".
                if (sits) _rig.Sit(); else _rig.StandStill();
                if (_snack == null)
                {
                    _snack = PlaceholderArt.CreateRounded("Pint", 0.03f, Random.value < 0.7f ? new Color(0.88f, 0.64f, 0.23f) : new Color(0.48f, 0.12f, 0.17f),
                        _rig.Body, new Vector3(0.22f, 0.5f, 0f), new Vector2(0.13f, 0.2f), 7);
                }
                if (Random.value < dt * 0.05f)
                    FloatingText.Bubble(transform, Pick(PubChatLines), new Color(0.42f, 0.44f, 0.52f), 1.6f, 15);
            }
            else if (sitting && sits)
            {
                _rig.Sit();
                // Out comes a sandwich.
                if (_snack == null)
                    _snack = PlaceholderArt.CreateRounded("Sandwich", 0.04f, Palette.Butter, _rig.Body,
                        new Vector3(0.2f, 0.5f, 0f), new Vector2(0.2f, 0.12f), 7);
            }
            else
            {
                _rig.StandStill();
            }

            if (Time.time >= MyGroup.VisitEndTime)
            {
                MyGroup.VisitDone = true;
                EndVisitProps();
                CurrentState = State.Walking;
            }
        }

        void EndVisitProps()
        {
            if (MyGroup != null && MyGroup.Visit != null) MyGroup.Visit.ReleaseSeat(this); // (and leaves any queue)
            _seat = -1;
            _noSeat = false;
            if (_snack != null)
            {
                Destroy(_snack.gameObject);
                _snack = null;
            }
        }

        bool _turnedToDoor;

        /// <summary>Close enough to their door to turn towards it? Once they have, they keep to it, even if going round
        /// something in the way takes them back a step.</summary>
        bool TurnsInAtDoor()
        {
            if (!MyGroup.HasDoor) return _turnedToDoor = false;
            return _turnedToDoor |= (MyGroup.Door.x - transform.position.x) * _direction < DoorTurnDistance;
        }

        /// <summary>Maybe head for a shop or pub door further along the street, depending on their agenda.</summary>
        void PickDoor()
        {
            var scene = _session != null ? _session.Scene : null;
            if (scene == null || scene.Doors.Count == 0 || Random.value >= Profile.GoesIndoorsChance) return;
            // Only doors ahead of them, far enough in that the busker gets a chance to play to them.
            var ahead = new List<Vector3>();
            foreach (var d in scene.Doors)
            {
                float along = (d.x - transform.position.x) * _direction;
                if (along > 5f && Mathf.Abs(d.x) < BuskingSession.StreetHalfWidth - 1f && Mathf.Abs(d.y - _laneY) < 5f &&
                    !scene.BehindRailing(_laneY, d)) ahead.Add(d);
            }
            if (ahead.Count == 0) return;
            MyGroup.HasDoor = true;
            MyGroup.Door = ahead[Random.Range(0, ahead.Count)];
        }

        /// <summary>
        /// Groups stick together: everyone still walking goes at the pace of the slowest member
        /// (including anyone held up by the crowd).
        /// </summary>
        float GroupWalkSpeed()
        {
            float slowest = _speed * CrowdSlowFactor();
            foreach (var m in MyGroup.Members)
            {
                if (m == null || m == this || m.CurrentState != State.Walking) continue;
                slowest = Mathf.Min(slowest, m._speed * m.CrowdSlowFactor());
            }
            return slowest;
        }

        /// <summary>Leaving the busker they go a little quicker, still at the slowest one's pace.</summary>
        float GroupLeaveSpeed()
        {
            float slowest = _speed;
            foreach (var m in MyGroup.Members)
                if (m != null && m.CurrentState == State.Leaving) slowest = Mathf.Min(slowest, m._speed);
            return slowest * (_hurriesOff ? HurryFactor : 1.2f);
        }

        /// <summary>The crowd gets in the way: walkers near listeners slow down.</summary>
        float CrowdSlowFactor()
        {
            int nearby = 0;
            foreach (var other in All)
            {
                if (other.CurrentState != State.Listening && other.CurrentState != State.Following) continue;
                if ((other.transform.position - transform.position).sqrMagnitude < CrowdSlowRadius * CrowdSlowRadius)
                    nearby++;
            }
            return Mathf.Max(0.35f, 1f / (1f + 0.2f * nearby));
        }

        public bool CanBeHit => IsReporter ? CurrentState == State.Reporting && !ReporterWon
            : IsOfficer ? CurrentState == State.Patrolling && !OfficerWon && !_officerVerdict
            : !_wonOver && (CurrentState == State.Walking || CurrentState == State.Following || CurrentState == State.Visiting);

        /// <summary>Angry: they've been hit this set with a style they dislike, and it's still playing.
        /// An angry person can still be won over, but never tips or becomes a fan.</summary>
        public bool IsAngry => _hitWith != 0 && _busker != null && _session != null && _session.MusicPlaying && CanBeHit
            && (_hitWith & 1 << (int)_busker.CurrentGenre) != 0 && DislikesThis;
        int _hitWith; // the styles they've been hit with this set, a bit for each
        bool _wonWhileAngry;

        /// <summary>The face shows the mood: angry (red cheeks, scowl, frown) while a style they dislike is
        /// playing and they can hear it; a smile once won over (not if they were won over grudgingly, while angry).</summary>
        void UpdateMood()
        {
            if (_rig == null) return;
            bool happy = (OfficerWon || CurrentState == State.Listening || IsFan) && !_wonWhileAngry;
            _rig.SetMood(IsAngry ? CharacterRig.Mood.Angry : happy ? CharacterRig.Mood.Happy : CharacterRig.Mood.Neutral);
            _rig.Tick(Time.deltaTime);
        }

        public void TakeHit(float damage, bool critical, Genre genre, bool sameNote = false, BandMember by = null)
        {
            if (!CanBeHit) return;

            // The reporter is a mini boss: hard to impress, and only a style they like really gets through.
            if (IsReporter && !Taste.Likes(genre)) damage *= ReporterOffStyleFactor;
            _lastHitTime = Time.time;
            _tasteRevealed = true; // the hit shows what they like
            _hitWith |= 1 << (int)genre; // if they dislike it they look angry (while it keeps playing)
            Resistance -= damage;
            if (_session != null) _session.OnHit(genre, sameNote, by);
            _barRoot.gameObject.SetActive(true);
            _flashTimer = 0.08f;

            bool liked = Taste.Likes(genre), hated = Taste.Dislikes(genre);
            // A style they dislike: a moan (not every hit).
            if (hated && Time.time >= _nextMoan && Resistance > 0f)
            {
                FloatingText.Bubble(transform, Pick(MoanLines), new Color(0.45f, 0.47f, 0.55f), 1.6f, 15);
                _nextMoan = Time.time + 4f;
            }
            string label = damage.ToString("0.0"); // one decimal place, so a style level's +5% shows
            if (critical) label = "CRIT " + label;
            // Damage numbers: gold for a crit, green when they like the style, red when they dislike it, grey otherwise.
            Color color = critical ? DamageGold : liked ? DamageGreen : hated ? HateRed : DamageGrey;
            FloatingText.Popup(transform.position, label, color, critical ? 20 : liked ? 17 : 13);

            if (Resistance <= 0f)
            {
                Resistance = 0f;
                if (IsReporter) WinOverReporter();
                else if (IsOfficer) WinOverOfficer(genre);
                else Defeat(critical, liked, hated, by);
            }
            else if (IsAngry && !MyGroup.Patrons && !IsReporter && !IsOfficer && !MyGroup.Moaned && GroupSize() > 1)
            {
                MyGroup.Moaned = true;
                FloatingText.Bubble(transform, Pick(GroupBoredLines), new Color(0.45f, 0.47f, 0.55f), 1.6f, 15, false, 0.8f);
            }
            UpdateBar();
        }

        static readonly string[] GrudgingLines = { "Hmph. Not bad, I suppose.", "Still not my thing...", "Fine. I'll listen. Briefly." };

        void Defeat(bool critical, bool liked, bool hated = false, BandMember by = null)
        {
            EndVisitProps();
            CurrentState = State.Listening;
            _barRoot.gameObject.SetActive(false);

            // Most who stop to listen give a small tip. A style they like makes them likelier to, and a bit more
            // generous; new fans always tip.
            // A crit makes a fan, and now and then the busker's charisma does without one.
            // (One of the band won them over: it's that member's charisma.)
            int charisma = by != null ? by.Attribute(HeroAttribute.Charisma) : Career.Attribute(HeroAttribute.Charisma);
            bool charmed = critical || Random.value < Career.CharmFanChanceAt(charisma);
            float tipChance = charmed ? 1f : TipChanceFor(Level, liked);
            decimal tipAmount = Random.value < tipChance
                ? Career.CharmedTip(_tipBase * (liked ? 1.5f : 1f) * (critical ? 1.5f : 1f), charisma)
                : 0m;
            IsFan = charmed && !hated;
            // Won over in a style they dislike: they'll listen, grudgingly, but never tip or become a fan.
            if (hated) { tipAmount = 0; _wonWhileAngry = true; }

            if (IsFan)
            {
                _fanMarker.enabled = true;
                HideLevel();
                FloatingText.Bubble(transform, Pick(FanLines), Palette.Heart, 2.6f, 22, true);
                // They belong to this venue now, and may come back (around this time of day).
                Career.AddFan(new FanRecord
                {
                    Venue = Career.VenueIndex, Hour = GameClock.Hour, Day = GameClock.DayIndex, Name = Profile.Name, Age = Profile.Age,
                    Gender = (int)Profile.Gender, Agenda = (int)Profile.Agenda, Genre = (int)Taste.Favourite, Tastes = Taste.ToArray(), Seed = _lookSeed,
                    Level = Level, Scale = _scale, Shirt = _shirt, Skin = _skin, Hair = _hair,
                });
            }
            else
            {
                FloatingText.Bubble(transform, hated ? Pick(GrudgingLines) : Pick(InterestedLines), hated ? new Color(0.45f, 0.47f, 0.55f) : Palette.Ink, 2f, 16);
            }
            // A tip goes in the guitar case: they walk over and drop it in before settling down to listen.
            _tipToDrop = tipAmount;
            _caseSide = transform.position.x < _busker.CasePosition.x ? -1f : 1f;

            JoinCrowd();
            _listenTimeLeft = Random.Range(6f, 10f) * (IsFan ? 1.5f : 1f) * (liked ? 1.5f : 1f);

            _session.OnDefeated(0, IsFan, liked, hated, by); // the tip counts once it's in the case
        }

        /// <summary>
        /// Gather around the busker's pitch: mostly behind (towards the street, where the crowd slows walkers
        /// down), some at the front sides. The front centre stays clear so the busker can be seen. A group gathers
        /// together in one spot, and the rest of the group follows them over, still to be won over one by one.
        /// </summary>
        void JoinCrowd()
        {
            var group = MyGroup;
            if (!group.HasSpot)
            {
                float angle = (Random.value < 0.65f ? Random.Range(15f, 165f)
                    : Random.value < 0.5f ? Random.Range(195f, 245f) : Random.Range(295f, 345f)) * Mathf.Deg2Rad;
                float radius = Random.Range(1.5f, 2.4f);
                group.Spot = _busker.transform.position + new Vector3(Mathf.Cos(angle) * radius * 1.4f, Mathf.Sin(angle) * radius * 0.8f, 0f);
                // Don't let the crowd wander too far in front (e.g. into the river at Riverside).
                group.Spot.y = Mathf.Max(group.Spot.y, _busker.transform.position.y - 1.4f);
                group.Spot.y = Mathf.Max(group.Spot.y, VenueScene.RoomBottom + 1f); // and not off the edge (the footbridge)
                group.HasSpot = true;
            }
            _listenSpot = SpotInGroup();

            // The rest of the group follows them over, still to be won over one by one.
            foreach (var friend in group.Members)
            {
                if (friend == null || friend == this || (friend.CurrentState != State.Walking && friend.CurrentState != State.Visiting)) continue;
                friend.EndVisitProps();
                friend.CurrentState = State.Following;
                friend._listenSpot = friend.SpotInGroup();
            }
        }

        // ---- Fans coming back ----

        Color _shirt, _skin, _hair;
        float _scale;
        int _lookSeed;
        static FanRecord _spawningFan;
        /// <summary>A fan from an earlier set who came back to see the busker (null for anyone else).</summary>
        public FanRecord ReturningFan { get; private set; }
        /// <summary>A returning fan's hello, by the busker's name ({0}).</summary>
        static readonly string[] WelcomeBackLines = { "{0}! You're back!", "It's {0}!", "Hoped you'd be here, {0}!", "Hello again, {0}!", "Play my song, {0}!", "Wouldn't miss {0}!" };

        /// <summary>A fan who belongs to this venue turns up again: same person, same look, and they come straight
        /// over, happy to see you, to tip and listen for the rest of the set.</summary>
        public static PasserBy SpawnReturningFan(Busker busker, BuskingSession session, Vector3 position, float direction,
            FanRecord fan, float speed, float tip, Group group)
        {
            _spawningFan = fan;
            var p = Spawn(busker, session, position, direction, 1f, speed, tip, (Genre)fan.Genre, group);
            _spawningFan = null;
            group.HasDoor = false;
            group.HasVisit = false;
            p.WelcomeBack(fan);
            return p;
        }

        void WelcomeBack(FanRecord fan)
        {
            ReturningFan = fan;
            _tasteRevealed = true;
            gameObject.name = $"Fan: {Profile.Name}";
            IsFan = true;
            Resistance = 0f;
            _fanMarker.enabled = true;
            CurrentState = State.Listening;
            _barRoot.gameObject.SetActive(false);
            FloatingText.Bubble(transform, string.Format(Pick(WelcomeBackLines), Career.BuskerName), Palette.Heart, 2.6f, 20, true);
            // Always a tip, and a generous one.
            _tipToDrop = Career.CharmedTip(_tipBase * 1.5f);
            _caseSide = transform.position.x < _busker.CasePosition.x ? -1f : 1f;
            JoinCrowd();
            _listenTimeLeft = 999f; // fans stay to the end of the set
            _session.OnFanReturned();
        }

        // ---- Tipping at the guitar case, and keeping near the busker ----

        decimal _tipToDrop;
        float _caseSide = 1f, _dropPause;

        /// <summary>A tip still on its way to the case (counted at the end of the set if they don't get there).</summary>
        public decimal PendingTip => _tipToDrop;
        public void ForgetPendingTip() => _tipToDrop = 0;

        /// <summary>Walk to the side of the guitar case, pause, drop the coins in, then go back to the others.</summary>
        void WalkToCase(float dt)
        {
            var spot = _busker.CasePosition + new Vector3(_caseSide * 0.85f, 0.1f, 0f);
            if ((transform.position - spot).sqrMagnitude > 0.0025f)
            {
                MoveToward(spot, 2.5f * dt);
                _rig.Walk(2.5f, dt);
                _dropPause = 0.45f;
                return;
            }
            _rig.StandStill();
            _dropPause -= dt;
            if (_dropPause > 0f) return;
            decimal tip = _tipToDrop;
            _tipToDrop = 0;
            FloatingText.Popup(_busker.CasePosition + Vector3.up * 0.3f, "+" + Money.Text(tip), Palette.Leaf, 18);
            _session.OnTipDropped(tip);
        }

        /// <summary>Furthest a listening group stands from the busker (across; less up and down), well inside the range.</summary>
        const float CrowdMaxRadius = 2.6f;

        /// <summary>
        /// When the busker walks off, the crowd shuffles after them a little: just enough to stay within
        /// earshot (inside the busker's range), keeping their place around them.
        /// </summary>
        void KeepNearBusker()
        {
            var group = MyGroup;
            if (!group.HasSpot) return;
            var busker = _busker.transform.position;
            var d = group.Spot - busker;
            float r = Mathf.Sqrt((d.x / 1.4f) * (d.x / 1.4f) + (d.y / 0.8f) * (d.y / 0.8f));
            bool moved = false;
            if (r > CrowdMaxRadius)
            {
                group.Spot = busker + d * (CrowdMaxRadius / r);
                moved = true;
            }
            float floor = Mathf.Max(busker.y - 1.4f, VenueScene.RoomBottom + 1f);
            if (group.Spot.y < floor) { group.Spot.y = floor; moved = true; }
            if (moved || (_listenSpot - SpotInGroup()).sqrMagnitude > 0.0001f) _listenSpot = SpotInGroup();
        }

        Vector3 SpotInGroup()
        {
            int index = Mathf.Max(0, MyGroup.Members.IndexOf(this));
            var offset = new Vector3((index % 2 == 0 ? -0.35f : 0.35f) * (MyGroup.Members.Count > 1 ? 1f : 0f), (index / 2) * -0.45f, 0f);
            var spot = Obstacles.OutOfTheWay(MyGroup.Spot + offset);
            if (_session != null) spot = _session.ClearOfBand(spot);
            return _session != null && _session.Scene != null ? _session.Scene.ClearOfGates(spot, _busker.transform.position) : spot;
        }

        int GroupSize()
        {
            int n = 0;
            foreach (var m in MyGroup.Members)
                if (m != null && m.CurrentState != State.Leaving) n++;
            return n + (CurrentState == State.Leaving ? 1 : 0);
        }

        // ---- Leaving together, and getting away from music they can't stand ----

        /// <summary>How much faster someone on their own walks to get away from their least favourite style, and how much
        /// faster a whole group does when one of them can't stand it.</summary>
        const float HurryFactorAlone = 1.6f, HurryFactorGroup = 1.3f;
        /// <summary>How much sooner a listener gives up on their least favourite style.</summary>
        const float DislikeBoredomRate = 3f;

        float HurryFactor
        {
            get
            {
                foreach (var m in MyGroup.Members)
                    if (m != null && m != this && m.CurrentState == CurrentState) return HurryFactorGroup;
                return HurryFactorAlone;
            }
        }

        bool _hurriesOff;   // left the busker with someone who can't stand this style
        bool _heardEnough;  // listened for as long as they wanted to; waiting for any friends who haven't

        /// <summary>Someone in the group has been hit with the style they can't stand, and it's still playing.</summary>
        bool GroupUpset
        {
            get
            {
                foreach (var m in MyGroup.Members) if (m != null && m.IsAngry) return true;
                return false;
            }
        }

        /// <summary>Walking past music they like, someone slows down a little to hear more, and their group with them.</summary>
        const float LikesItFactor = 0.8f;

        /// <summary>Someone walking likes the style playing in the group, and they've heard it (the gold
        /// border). Anyone who can't stand it wins: see GroupUpset.</summary>
        bool GroupLikesThis
        {
            get
            {
                if (_session == null || !_session.IsPlaying) return false;
                foreach (var m in MyGroup.Members)
                    if (m != null && m.CurrentState == State.Walking && m._tasteRevealed && m.LikesThis) return true;
                return false;
            }
        }

        /// <summary>A friend who has stopped to listen is loving this style, or still has a tip to drop off: the group waits.</summary>
        bool FriendWantsToStay()
        {
            foreach (var m in MyGroup.Members)
                if (m != null && m != this && !m.IsFan && m.CurrentState == State.Listening &&
                    (m._tipToDrop > 0 || (!m._heardEnough && m.LikesThis))) return true;
            return false;
        }

        bool FriendStillListening()
        {
            foreach (var m in MyGroup.Members)
                if (m != null && m != this && !m.IsFan && m.CurrentState == State.Listening && (m._tipToDrop > 0 || !m._heardEnough)) return true;
            return false;
        }

        /// <summary>
        /// Everyone from the group who's at the busker goes, won over or not. Only fans stay (and say so). Fed up, anyone
        /// who hadn't heard enough counts as walking out.
        /// </summary>
        void GoTogether(bool fedUp)
        {
            SayGoodbyeToFans(this, fedUp ? 1.4f : 0.8f);
            var going = new List<PasserBy>();
            bool hurry = false;
            foreach (var m in MyGroup.Members)
            {
                if (m == null || m.IsFan || (m.CurrentState != State.Listening && m.CurrentState != State.Following)) continue;
                going.Add(m);
                hurry |= m.DislikesThis;
            }
            foreach (var m in going)
            {
                m._hurriesOff = hurry;
                if (m.CurrentState == State.Following) _session.OnPassedBy();
                else if (fedUp && !m._heardEnough) _session.OnWalkedAway();
                m.Leave();
            }
        }

        /// <summary>
        /// When friends leave a fan behind: the fan says they're staying, and a leaving friend says bye.
        /// </summary>
        void SayGoodbyeToFans(PasserBy leaver, float delay)
        {
            PasserBy fan = null;
            foreach (var m in MyGroup.Members)
                if (m != null && m != leaver && m.IsFan && m.CurrentState == State.Listening) { fan = m; break; }
            if (fan == null) return;
            FloatingText.Bubble(fan.transform, Pick(FanStayLines), Palette.Heart, 2.2f, 15, false, delay);
            FloatingText.Bubble(leaver.transform, Pick(FriendByeLines), new Color(0.2f, 0.55f, 0.38f), 1.8f, 15, false, delay + 1.3f);
        }

        bool AnyGroupMemberListening()
        {
            foreach (var m in MyGroup.Members)
                if (m != null && m.CurrentState == State.Listening) return true;
            return false;
        }

        // ---- News reporter ----

        /// <summary>
        /// A news reporter: comes straight over to listen, takes notes, then walks on. They're a tough
        /// crowd (a much bigger bar). Win them over while they're here and they go away happy;
        /// if not, they go away disappointed.
        /// </summary>
        public bool IsReporter { get; private set; }
        public bool ReporterWon { get; private set; }
        /// <summary>A reporter's bar compared with an ordinary passer-by's.</summary>
        /// <summary>The reporter is a mini boss: this many times tougher than an ordinary passer-by.</summary>
        public const float ReporterToughness = 8f;
        /// <summary>Damage from a style the reporter doesn't care for is cut to this (on top of the usual mismatch).</summary>
        public const float ReporterOffStyleFactor = 0.5f;
        /// <summary>Left alone for this long, they lose interest: their bar fills back up at this share per second.</summary>
        public const float ReporterRecoverDelay = 1.5f, ReporterRecoverPerSecond = 0.04f;
        /// <summary>How long they stay and listen, in seconds.</summary>
        public const float ReporterStayMin = 20f, ReporterStayMax = 24f;
        float _lastHitTime = -999f;

        /// <summary>The reporter has arrived and is listening (for the boss bar on screen).</summary>
        public bool ReporterListening => IsReporter && _reporterArrived && CurrentState == State.Reporting && !ReporterWon;
        public float Resistance01 => _maxResistance > 0f ? Resistance / _maxResistance : 0f;
        public float ReportTimeLeft => _reportTimeLeft;

        static readonly string[] ReporterHelloLines = { "Local press! Don't mind me", "Daily Strum, just listening", "Keep playing, I'm writing" };
        static readonly string[] ReporterNoteLines = { "*scribble scribble*", "Hmm, interesting...", "Local talent...", "*taps pen*", "Noted.", "Catchy..." };
        static readonly string[] ReporterWonLines = { "Now THAT'S a story!", "Front page material!", "Wow. Just wow." };
        static readonly string[] ReporterHappyByeLines = { "Watch this week's paper!", "Great stuff, thank you!", "You'll be in the paper!" };
        static readonly string[] ReporterDisappointedLines = { "Hmm. Not much of a story.", "I expected more...", "Shame. Nothing to write." };
        static readonly Color ReporterInk = new Color(0.32f, 0.36f, 0.5f);
        static readonly Color TrenchCoat = new Color(0.78f, 0.66f, 0.48f);

        static bool _spawningReporter;
        bool _reporterArrived;
        float _reportTimeLeft;
        float _noteTimer;
        Transform _notepad;
        Transform _pen;

        public static PasserBy SpawnReporter(Busker busker, BuskingSession session, float direction, float laneY,
            float resistance, Genre preferredGenre)
        {
            var pos = new Vector3(BuskingSession.SpawnX(direction), laneY, 0f);
            var group = new Group();
            _spawningReporter = true;
            var p = Spawn(busker, session, pos, direction, resistance, 2.2f, 0, preferredGenre, group);
            _spawningReporter = false;
            group.HasDoor = false; // they're here for the busker, not the shops
            group.HasVisit = false;
            p.MakeReporter();
            return p;
        }

        void MakeReporter()
        {
            IsReporter = true;
            CurrentState = State.Reporting;
            _speed = Mathf.Max(_speed, 1.8f);
            gameObject.name = $"Reporter: {Profile.Name}";
            // A trench coat, a hat with a press card in the band, and a notepad.
            _rig.SetShirtColor(TrenchCoat); // (a dress's hem too)
            _rig.Edged(PlaceholderArt.CreateRounded("HatBrim", 0.03f, Palette.Ink, _rig.Body, new Vector3(0f, 1.07f, 0f), new Vector2(0.54f, 0.06f), 5), 0.03f);
            _rig.Edged(PlaceholderArt.CreateRounded("HatCrown", 0.06f, Palette.Ink, _rig.Body, new Vector3(0f, 1.16f, 0f), new Vector2(0.32f, 0.16f), 5), 0.06f);
            PlaceholderArt.CreateRounded("PressCard", 0.01f, Palette.Cream, _rig.Body, new Vector3(0.08f, 1.14f, 0f), new Vector2(0.1f, 0.07f), 6);
            // They stand a little to the busker's front side, on the side they came from.
            _listenSpot = _busker.transform.position + new Vector3(-_direction * 2.4f, -0.7f, 0f);
        }

        void UpdateReporter(float dt)
        {
            if (!_reporterArrived)
            {
                float speed = _speed;
                MoveToward(_listenSpot, speed * dt);
                _rig.Walk(speed, dt);
                if ((transform.position - _listenSpot).sqrMagnitude > 0.0025f) return;
                _reporterArrived = true;
                _reportTimeLeft = Random.Range(ReporterStayMin, ReporterStayMax);
                _noteTimer = 2.4f;
                FloatingText.Bubble(transform, Pick(ReporterHelloLines), ReporterInk, 2f, 15);
                // Out comes the notepad.
                _notepad = PlaceholderArt.CreateRounded("Notepad", 0.02f, Palette.Cream, _rig.Body,
                    new Vector3(0.22f, 0.52f, 0f), new Vector2(0.16f, 0.2f), 7).transform;
                PlaceholderArt.CreateRounded("NotepadLines", 0.005f, new Color(0.6f, 0.68f, 0.82f), _notepad,
                    new Vector3(0f, 0.02f, 0f), new Vector2(0.11f, 0.02f), 8);
                PlaceholderArt.CreateRounded("NotepadLines2", 0.005f, new Color(0.6f, 0.68f, 0.82f), _notepad,
                    new Vector3(0f, -0.04f, 0f), new Vector2(0.11f, 0.02f), 8);
                _pen = PlaceholderArt.CreateRounded("Pen", 0.01f, Palette.Ink, _rig.Body,
                    new Vector3(0.16f, 0.56f, 0f), new Vector2(0.03f, 0.16f), 9).transform;
                _pen.localRotation = Quaternion.Euler(0f, 0f, -30f);
            }

            // Face the busker and scribble away.
            _rig.StandStill();
            // Not being played to? Their interest drifts back.
            if (!ReporterWon && Time.time - _lastHitTime > ReporterRecoverDelay && Resistance < _maxResistance)
            {
                Resistance = Mathf.Min(_maxResistance, Resistance + _maxResistance * ReporterRecoverPerSecond * dt);
                UpdateBar();
            }
            if (_pen != null)
                _pen.localPosition = new Vector3(0.2f + Mathf.Sin(Time.time * 9f) * 0.03f, 0.55f + Mathf.Sin(Time.time * 5f) * 0.015f, 0f);
            _noteTimer -= dt;
            if (_noteTimer <= 0f)
            {
                _noteTimer = Random.Range(2.2f, 3.2f);
                FloatingText.Bubble(transform, Pick(ReporterNoteLines), ReporterInk, 1.6f, 14);
            }
            _reportTimeLeft -= dt;
            if (_reportTimeLeft > 0f) return;

            if (ReporterWon)
                FloatingText.Bubble(transform, Pick(ReporterHappyByeLines), new Color(0.2f, 0.55f, 0.38f), 2f, 15);
            else
                FloatingText.Bubble(transform, Pick(ReporterDisappointedLines), new Color(0.45f, 0.47f, 0.55f), 2.2f, 15);
            if (_notepad != null) Destroy(_notepad.gameObject);
            if (_pen != null) Destroy(_pen.gameObject);
            _session.OnReporterVisited(ReporterWon, Profile.Name);
            Leave();
        }

        /// <summary>Their bar hit zero while they were here: they love it.</summary>
        void WinOverReporter()
        {
            ReporterWon = true;
            if (_session != null) _session.OnReporterWonOver();
            _barRoot.gameObject.SetActive(false);
            _fanMarker.enabled = true;
            HideLevel();
            FloatingText.Bubble(transform, Pick(ReporterWonLines), Palette.Heart, 2.4f, 20, true);
            _noteTimer = 2.6f;
            // Stay a little longer to get it all down.
            _reportTimeLeft = Mathf.Max(_reportTimeLeft, 3.5f);
        }

        // ---- Police officer ----

        /// <summary>
        /// A police officer on patrol: rare. They stroll along the street at a steady beat, stop by the
        /// busker to check the permit ("All in order, carry on", or a £10 fine if you're busking without one), then walk on.
        /// You can play at them (click them: auto-aim leaves them alone, though drum blasts still catch them). They're
        /// much harder to win than anyone else there (OfficerToughness), and if you win them before they give their
        /// verdict, they enjoyed it so much they skip the check: no fine, and no end to the set for an overdue one.
        /// They never tip or become fans.
        /// </summary>
        public const float OfficerToughness = 2.5f;
        /// <summary>Won over by the music: they skip the permit check.</summary>
        public bool OfficerWon { get; private set; }
        bool _officerVerdict; // the verdict is given: too late to win them over
        float _officerDanceLeft;
        static readonly string[] OfficerWonLines = { "Lovely tune, carry on!", "I didn't see any permit. Or not see one.", "Cracking set. As you were!" };
        public bool IsOfficer { get; private set; }
        /// <summary>How long they stand and check the permit, in seconds.</summary>
        public const float OfficerCheckTime = 4f;
        static readonly string[] OfficerHelloLines = { "Let's see this permit...", "*checks the ticket*", "Just a routine check." };
        static readonly string[] OfficerNoTicketLines = { "Where's your permit?", "No ticket on show?", "Got a permit, have you?" };
        static readonly string[] OfficerOkLines = { "All in order. Carry on!", "Lovely. Keep it down-ish.", "That's fine. Nice tune." };
        static readonly string[] OfficerOverdueLines = { "You've an overdue fine. Pack it up!", "Unpaid fine on file. That's your set over.", "Pay your fine first. Off you go." };
        static readonly string[] OfficerFineLines = { "No permit? Here's a £10 ticket.", "That's a £10 fine. Pay at the Town Hall.", "Ticket for you: £10, within the week." };
        static readonly string[] OfficerPatrolLines = { "*whistles*", "Mind how you go.", "Evening all." };
        static readonly Color Uniform = new Color(0.16f, 0.2f, 0.34f);
        static readonly Color OfficerInk = new Color(0.16f, 0.22f, 0.42f);
        static bool _spawningOfficer;
        bool _permitChecked;
        bool _fined;
        bool _ticketWasThere;
        float _checkTimeLeft;
        Vector3 _patrolStop;

        public static PasserBy SpawnOfficer(Busker busker, BuskingSession session, float direction, float laneY,
            float resistance, Genre preferredGenre)
        {
            var pos = new Vector3(BuskingSession.SpawnX(direction), laneY, 0f);
            var group = new Group();
            _spawningOfficer = true;
            var p = Spawn(busker, session, pos, direction, resistance, 1f, 0, preferredGenre, group);
            _spawningOfficer = false;
            group.HasDoor = false; // on the beat: they walk the whole street
            group.HasVisit = false;
            p.MakeOfficer();
            return p;
        }

        void MakeOfficer()
        {
            IsOfficer = true;
            CurrentState = State.Patrolling;
            _alreadyCounted = true; // not part of the crowd tally
            _speed = 0.95f;          // a slow, steady beat
            gameObject.name = $"Police officer: {Profile.Name}";
            _rig.SetShirtColor(Uniform);
            if (_barRoot != null) _barRoot.gameObject.SetActive(false);
            // A peaked cap with a silver badge, and a hi-vis stripe on the jacket.
            PlaceholderArt.CreateRounded("CapPeak", 0.02f, Palette.Ink, _rig.Body, new Vector3(0.05f, 1.06f, 0f), new Vector2(0.4f, 0.05f), 5);
            PlaceholderArt.CreateRounded("Cap", 0.06f, Uniform, _rig.Body, new Vector3(0f, 1.14f, 0f), new Vector2(0.38f, 0.14f), 5);
            PlaceholderArt.CreateRounded("CapBand", 0.01f, Palette.Ink, _rig.Body, new Vector3(0f, 1.09f, 0f), new Vector2(0.38f, 0.035f), 6);
            PlaceholderArt.CreateRounded("CapBadge", 0.02f, new Color(0.85f, 0.87f, 0.9f), _rig.Body, new Vector3(0f, 1.15f, 0f), new Vector2(0.08f, 0.08f), 7);
            PlaceholderArt.CreateRounded("HiVis", 0.01f, new Color(0.85f, 0.95f, 0.2f), _rig.Body, new Vector3(0f, 0.6f, 0f), new Vector2(0.34f, 0.06f), 7);
            // They head for the permit ticket by the guitar case (or where it should be) to check it.
            _patrolStop = _busker.TicketPosition + new Vector3(-_direction * 0.42f, -0.12f, 0f);
            _noteTimer = Random.Range(3f, 5f);
        }

        void WinOverOfficer(Genre genre)
        {
            OfficerWon = true;
            _barRoot.gameObject.SetActive(false);
            _session.OnOfficerWonOver();
            _rig.Body.localRotation = Quaternion.identity;
            FloatingText.Bubble(transform, Pick(OfficerWonLines), new Color(0.2f, 0.55f, 0.38f), 2.4f, 18, true);
            _officerDanceLeft = 3f;
        }

        void UpdatePatrol(float dt)
        {
            if (OfficerWon)
            {
                // A little dance on the spot, then on with the beat.
                if (_officerDanceLeft > 0f)
                {
                    _officerDanceLeft -= dt;
                    _rig.StandStill();
                    _rig.Sway(Time.time * 1.5f);
                    _rig.Body.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.06f, 0f);
                    if (_officerDanceLeft <= 0f) { _rig.ResetSway(); Leave(); }
                    return;
                }
                return;
            }
            if (!_permitChecked)
            {
                // Strolling along the beat, then over to the ticket by the case.
                if ((transform.position - _patrolStop).sqrMagnitude > 0.0025f)
                {
                    // Keep to their lane until nearly there, then cut across to the case.
                    var target = Mathf.Abs(transform.position.x - _patrolStop.x) > 2.5f
                        ? new Vector3(_patrolStop.x - _direction * 2.5f, transform.position.y, 0f) : _patrolStop;
                    MoveToward(target, _speed * dt);
                    _rig.Walk(_speed, dt);
                    _noteTimer -= dt;
                    if (_noteTimer <= 0f)
                    {
                        _noteTimer = Random.Range(5f, 8f);
                        FloatingText.Bubble(transform, Pick(OfficerPatrolLines), OfficerInk, 1.6f, 14);
                    }
                    return;
                }
                // Stop, bend down and look at the ticket (or for one).
                _permitChecked = true;
                _checkTimeLeft = OfficerCheckTime;
                _ticketWasThere = _busker.PermitTicketShown;
                FloatingText.Bubble(transform, _ticketWasThere ? Pick(OfficerHelloLines) : Pick(OfficerNoTicketLines), OfficerInk, 1.8f, 15);
                _fined = _session.OnOfficerCheck() > 0;
            }
            _rig.StandStill();
            // Lean over the ticket for the first part of the check, then straighten up.
            float lean = _checkTimeLeft > OfficerCheckTime * 0.45f ? 1f : Mathf.Clamp01((_checkTimeLeft - OfficerCheckTime * 0.3f) / (OfficerCheckTime * 0.15f));
            _rig.Body.localRotation = Quaternion.Euler(0f, 0f, -_direction * 14f * lean);
            float before = _checkTimeLeft;
            _checkTimeLeft -= dt;
            if (before > OfficerCheckTime * 0.45f && _checkTimeLeft <= OfficerCheckTime * 0.45f)
            {
                _officerVerdict = true;
                if (_barRoot != null) _barRoot.gameObject.SetActive(false);
                if (_session.SetStoppedByPolice)
                {
                    FloatingText.Bubble(transform, Pick(OfficerOverdueLines), new Color(0.69f, 0.23f, 0.18f), 2.4f, 17, true);
                    if (_fined) _busker.ShowFineTicket(true);
                }
                else if (_fined)
                {
                    FloatingText.Bubble(transform, Pick(OfficerFineLines), new Color(0.69f, 0.23f, 0.18f), 2.2f, 16, true);
                    _busker.ShowFineTicket(true); // the ticket goes down by the case
                }
                else FloatingText.Bubble(transform, Pick(OfficerOkLines), new Color(0.2f, 0.55f, 0.38f), 1.8f, 15);
            }
            if (_checkTimeLeft > 0f) return;
            _rig.Body.localRotation = Quaternion.identity;
            if (_session.SetStoppedByPolice)
            {
                _session.StopSetByPolice(); // the set ends here (this clears the street, officer included)
                return;
            }
            Leave(); // on with the beat
        }

        void Leave()
        {
            // In the pub, nobody leaves because of the busker: they go back to their evening instead.
            if (MyGroup != null && MyGroup.Patrons) { BackToThePub(); return; }
            CurrentState = State.Leaving;
            _alreadyCounted = true; // as a listener, someone who wandered off, or a friend tagging along
            _direction = _destinationDirection;
            if (_barRoot != null) _barRoot.gameObject.SetActive(false);
        }

        static readonly string[] WonBarLines = { "Round on me!", "That deserves a pint", "Drinks all round!", "Same again, love!", "One for the band too!" };
        /// <summary>A patron the busker won over: they stay in the pub and are spending at the bar, never leave.</summary>
        bool _wonOver;
        float _repickTimer;

        /// <summary>
        /// Done listening (or their friends are): back to the pub on their own. Someone the busker won over heads
        /// straight to the bar to spend some money and then stays for the rest of the set; anyone else carries on
        /// their night as before.
        /// </summary>
        void BackToThePub()
        {
            var old = MyGroup;
            EndVisitProps();
            old.Members.Remove(this);
            _wonOver |= Resistance <= 0f;
            var g = new Group
            {
                Patrons = true,
                PubStops = Random.Range(1, 3),
                HasDoor = old.HasDoor,
                Door = old.Door,
            };
            g.Members.Add(this);
            MyGroup = g;
            _alreadyCounted = true;
            _heardEnough = false;
            _boredom = 0f;
            _rig.ResetSway();
            if (_barRoot != null) _barRoot.gameObject.SetActive(!_wonOver && Resistance < _maxResistance);
            if (_wonOver) HideLevel();
            CurrentState = State.Walking;
            if (_wonOver)
            {
                if (PickPubVisit(true)) CurrentState = State.Visiting;
                FloatingText.Bubble(transform, Pick(WonBarLines), new Color(0.55f, 0.35f, 0.15f), 1.8f, 15);
            }
        }

        void UpdateBar()
        {
            float pct = _maxResistance > 0f ? Resistance / _maxResistance : 0f;
            // The fill is pinned at its left end, so scaling shrinks it towards the left.
            _barFill.localScale = new Vector3(Mathf.Max(0.001f, pct), 1f, 1f);
        }

        static string Pick(string[] lines) => lines[Random.Range(0, lines.Length)];
    }
}
