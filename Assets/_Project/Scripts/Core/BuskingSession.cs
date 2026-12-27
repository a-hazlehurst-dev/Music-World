using MusicWorld.Music;
using MusicWorld.Player;
using MusicWorld.UI;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// Runs one busking set: the permit's time slot, spawning passers-by and the tally.
    /// Flow: ChooseStyle (once) -> Map -> TownHall (buy permits) -> Map -> venue with a permit -> Briefing (shop)
    /// -> Prep (place the busker and their things: see BuskingSession.Prep.cs) -> Playing (timed set) -> straight back to the Map, with a summary of the set...
    /// Picking a venue on the map rebuilds the busking spot for that venue.
    /// </summary>
    public partial class BuskingSession : MonoBehaviour
    {
        public enum Phase
        {
            ChooseStyle,
            Map,
            TownHall,
            JobCentre,
            MusicStore,
            Workplace,
            Home,
            Briefing,
            Prep,
            Playing
        }

        /// <summary>Passers-by spawn just beyond this x and are removed past it.</summary>
        /// <summary>The street runs well past the screen (the camera follows the busker): passers-by are
        /// removed past this x, or once they're well off-screen.</summary>
        public const float StreetHalfWidth = VenueScene.HalfWidth - 3f;

        /// <summary>Where the camera is looking (x), and half the width it shows, in world units.</summary>
        public static float CameraX { get; private set; }
        public static float ViewHalfWidth { get; private set; } = 9.6f;
        /// <summary>Passers-by walk in from just off-screen (not from the far end of the street), so the
        /// crowd around the busker is as busy as ever wherever they are.</summary>
        public static float SpawnX(float direction) =>
            Mathf.Clamp(CameraX - direction * (ViewHalfWidth + 1.2f), -StreetEdge, StreetEdge);
        /// <summary>How far along people can walk: the street, or inside the room indoors.</summary>
        public static float StreetEdge => Mathf.Min(StreetHalfWidth, VenueScene.RoomHalfWidth - 0.6f);
        /// <summary>Gone past the end of the street, or well off-screen ahead of where they're walking.</summary>
        public static bool PastView(float x, float direction) =>
            x * direction > StreetEdge || (x - CameraX) * direction > ViewHalfWidth + 6f;

        public static float CameraY { get; private set; } = CameraTopY;
        public static float ViewHalfHeight { get; private set; } = 5.4f;
        /// <summary>The camera's highest y (shows the buildings along the top, as before).</summary>
        public const float CameraTopY = 0.7f;
        /// <summary>The camera doesn't move while the busker stays inside this box around the screen's centre
        /// (half-width, half-height in world units); step outside it and the camera follows.</summary>
        public const float DeadZoneHalfWidth = 2.2f, DeadZoneHalfHeight = 1.3f;
        float _camTargetX, _camTargetY;

        /// <summary>Where the camera can go: it stops at the scene's edges (the top edge is the top of the
        /// buildings, so zoomed out the camera sits lower).</summary>
        Vector2 ClampCamera(float x, float y)
        {
            float limit = Mathf.Max(0f, VenueScene.RoomHalfWidth - 0.5f - ViewHalfWidth);
            float highest = Mathf.Min(CameraTopY, SceneTopY - ViewHalfHeight);
            float lowest = Mathf.Min(highest, VenueScene.ViewBottom + 0.3f + ViewHalfHeight);
            return new Vector2(Mathf.Clamp(x, -limit, limit), Mathf.Clamp(y, lowest, highest));
        }

        // ---- Zoom (mouse wheel, at a venue) ----
        /// <summary>The highest the view may show (just above the buildings), and the zoom range (half the view's height).</summary>
        const float SceneTopY = CameraTopY + DefaultZoom;
        public const float DefaultZoom = 5.4f, MinZoom = 3.2f, MaxZoom = 9.5f;
        /// <summary>How far the view is zoomed (kept between sets and venues).</summary>
        static float _zoom = DefaultZoom;

        /// <summary>Mouse wheel at a venue: up zooms in, down zooms out, a step at a time, eased.</summary>
        void UpdateZoom(Camera cam)
        {
            bool atVenue = CurrentPhase == Phase.Playing || CurrentPhase == Phase.Briefing || CurrentPhase == Phase.Prep;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (atVenue && Time.timeScale > 0f && mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel > 0.01f) _zoom = Mathf.Max(MinZoom, _zoom * 0.88f);
                else if (wheel < -0.01f) _zoom = Mathf.Min(MaxZoom, _zoom / 0.88f);
            }
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, _zoom, 1f - Mathf.Exp(-10f * Time.deltaTime));

            // Hold the right mouse button and drag to look around; let go and the view eases back to the busker.
            _looking = atVenue && Time.timeScale > 0f && mouse != null && mouse.rightButton.isPressed;
            if (_looking)
            {
                var d = mouse.delta.ReadValue();
                float unitsPerPixel = 2f * cam.orthographicSize / Mathf.Max(1, Screen.height);
                _lookOffset -= new Vector2(d.x, d.y) * unitsPerPixel; // the scene follows the mouse, like dragging it
            }
            else
                _lookOffset = Vector2.Lerp(_lookOffset, Vector2.zero, 1f - Mathf.Exp(-5f * Time.deltaTime));
        }

        /// <summary>How far the view has been dragged away from the busker (right mouse button).</summary>
        Vector2 _lookOffset;
        bool _looking;

        /// <summary>Put the camera straight onto the busker, centred (start of a set, new venue).</summary>
        public void SnapCamera()
        {
            var cam = Camera.main;
            if (cam == null || _busker == null) return;
            var c = ClampCamera(_busker.transform.position.x, _busker.transform.position.y);
            _camTargetX = c.x;
            _camTargetY = c.y;
            cam.transform.position = new Vector3(c.x, c.y, cam.transform.position.z);
            CameraX = c.x;
            CameraY = c.y;
        }

        /// <summary>The camera keeps the busker in the middle of the screen, with a dead zone: it only moves once
        /// they walk out of a box around the centre, and stops at the scene's edges.</summary>
        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || _busker == null) return;
            UpdateZoom(cam);
            ViewHalfHeight = cam.orthographicSize;
            ViewHalfWidth = cam.orthographicSize * cam.aspect;
            if (CurrentPhase == Phase.Prep) PanPrepCamera(); // looking for a spot: the view goes where the player takes it
            else FollowBusker(_busker.transform.position);
            var target = ClampCamera(_camTargetX, _camTargetY);
            _camTargetX = target.x;
            _camTargetY = target.y;
            // Looking around: the offset is kept within the scene (so letting go starts back from what's on screen).
            var looked = ClampCamera(target.x + _lookOffset.x, target.y + _lookOffset.y);
            _lookOffset = looked - target;
            target = looked;
            var p = cam.transform.position;
            float k = _looking ? 1f - Mathf.Exp(-25f * Time.deltaTime) : 1f - Mathf.Exp(-6f * Time.deltaTime); // dragging: keep up with the mouse
            p.x = Mathf.Lerp(p.x, target.x, k);
            p.y = Mathf.Lerp(p.y, target.y, k);
            cam.transform.position = p;
            CameraX = p.x;
            CameraY = p.y;
        }

        void FollowBusker(Vector3 b)
        {
            if (b.x > _camTargetX + DeadZoneHalfWidth) _camTargetX = b.x - DeadZoneHalfWidth;
            else if (b.x < _camTargetX - DeadZoneHalfWidth) _camTargetX = b.x + DeadZoneHalfWidth;
            if (b.y > _camTargetY + DeadZoneHalfHeight) _camTargetY = b.y - DeadZoneHalfHeight;
            else if (b.y < _camTargetY - DeadZoneHalfHeight) _camTargetY = b.y + DeadZoneHalfHeight;
        }

        /// <summary>
        /// Picks a lane for a passer-by: on the street along the top, or the lower walkway, whichever is on
        /// screen (by how much of each shows). Returns the lane and the walkway's edges.
        /// </summary>
        public static (float lane, float min, float max) PickLane()
        {
            float viewMin = CameraY - ViewHalfHeight, viewMax = CameraY + ViewHalfHeight;
            float upper = Mathf.Max(0f, Mathf.Min(viewMax, StreetMaxY) - Mathf.Max(viewMin, StreetMinY));
            float lower = !VenueScene.HasLowerPath ? 0f : Mathf.Max(0f, Mathf.Min(viewMax, VenueScene.LowerPathMaxY) - Mathf.Max(viewMin, VenueScene.LowerPathMinY));
            bool useLower = upper + lower > 0f ? Random.value * (upper + lower) < lower : false;
            return useLower
                ? (Random.Range(VenueScene.LowerPathMinY + 0.6f, VenueScene.LowerPathMaxY - 0.6f), VenueScene.LowerPathMinY, VenueScene.LowerPathMaxY)
                : (Random.Range(StreetMinY + 0.6f, StreetMaxY - 0.6f), StreetMinY, StreetMaxY);
        }
        public const float StreetMinY = -0.6f;
        public const float StreetMaxY = 3.4f;

        [Tooltip("Real seconds per set (the permit's time slot).")]
        public float setDuration = 60f;

        public Phase CurrentPhase { get; private set; } = Phase.ChooseStyle;
        public bool IsPlaying => CurrentPhase == Phase.Playing;
        public float TimeLeft { get; private set; }

        // This set's tally.
        public decimal SetTips { get; private set; }
        public int SetNewFans { get; private set; }
        /// <summary>How much the last set changed the busker's happiness.</summary>
        public float SetHappinessChange { get; private set; }
        bool _startedWornOut;
        /// <summary>Fans from earlier sets who came back to this venue this set.</summary>
        public int SetReturningFans { get; private set; }
        readonly System.Collections.Generic.HashSet<FanRecord> _fansSeenThisSet = new System.Collections.Generic.HashSet<FanRecord>();
        /// <summary>For each fan of this venue around at their usual hour, the chance per arrival that it's them
        /// (far less at other times). The total is capped.</summary>
        public const float FanReturnChance = 0.05f, MaxFanReturnChance = 0.35f;
        public int SetListeners { get; private set; }
        public int SetLikedIt { get; private set; }
        public int SetWalkedAway { get; private set; }
        public int SetPassedBy { get; private set; }
        /// <summary>Did a news reporter come and take notes this set, and were they won over?</summary>
        public bool SetReporterVisited { get; private set; }
        public bool SetReporterWon { get; private set; }

        /// <summary>
        /// Chance a news reporter turns up during a set: about 1 set in 3, or every set in test mode
        /// (until one is won over; then no more that day).
        /// </summary>
        public static float ReporterChance => Career.TestMode ? 1f : 0.33f;
        float _reporterAt = -1f;
        /// <summary>Chance a police officer on patrol comes by during a set (rare).</summary>
        public static float OfficerChance => Career.TestMode ? 0.6f : 0.25f;
        float _officerAt = -1f; // seconds left on the set when the officer arrives; below 0 = none this set
        /// <summary>A police officer was won over by the music this set: they skip the permit check.</summary>
        public bool SetOfficerWon { get; private set; }
        public void OnOfficerWonOver()
        {
            SetOfficerWon = true;
            SetOfficerChecked = true;
            SetFine = 0;
        }
        /// <summary>Did a police officer check your permit this set?</summary>
        public bool SetOfficerChecked { get; private set; }
        /// <summary>A police officer checks the permit: no permit means a fine ticket (left on the ground by the case),
        /// to be paid at the Town Hall within a week. Returns the fine (0 if all in order).</summary>
        public int OnOfficerCheck()
        {
            SetOfficerChecked = true;
            if (SetOfficerWon) return 0;
            if (CurrentPhase != Phase.Playing) return 0;
            // An overdue fine on file: the officer stops the set (see StopSetByPolice).
            if (Career.HasOverdueFine) SetStoppedByPolice = true;
            if (!PlayingWithoutPermit) return 0;
            SetFine = NoPermitFine;
            Career.Fines.Add(new Career.Fine { Base = NoPermitFine, Day = GameClock.DayIndex, Venue = CurrentVenue.Name });
            return NoPermitFine;
        } // seconds left on the set when the reporter arrives; below 0 = none this set
        /// <summary>Experience earned per style this set.</summary>
        public readonly System.Collections.Generic.Dictionary<Genre, float> SetXp = new System.Collections.Generic.Dictionary<Genre, float>();

        void EarnXp(Genre genre, float xp)
        {
            if (!Career.Knows(genre)) return;
            SetXp[genre] = (SetXp.TryGetValue(genre, out var had) ? had : 0f) + xp;
            if (Career.AddGenreXp(genre, xp) > 0)
                FloatingText.Popup(_busker.transform.position + new Vector3(0f, 2.2f, 0f),
                    $"{genre} level {Career.GenreLevel(genre)}!", Genres.ColorOf(genre), 24);
        }

        /// <summary>Hero experience earned this set, and how many levels it brought.</summary>
        public float SetHeroXp { get; private set; }
        public int SetHeroLevels { get; private set; }

        /// <summary>Skills used this set: how often, and how much better the hero got.</summary>
        public readonly System.Collections.Generic.Dictionary<HeroSkill, (int uses, float gain)> SetSkillUses = new System.Collections.Generic.Dictionary<HeroSkill, (int, float)>();

        /// <summary>The hero used a skill: they get a little better at it. Returns how much.</summary>
        public float OnSkillUsed(HeroSkill id)
        {
            float gain = Career.PractiseSkill(id);
            SetSkillUses.TryGetValue(id, out var had);
            SetSkillUses[id] = (had.uses + 1, had.gain + gain);
            return gain;
        }

        void EarnHeroXp(float xp)
        {
            SetHeroXp += xp;
            int levels = Career.AddHeroXp(xp);
            if (levels <= 0) return;
            SetHeroLevels += levels;
            FloatingText.Popup(_busker.transform.position + new Vector3(0f, 2.9f, 0f),
                $"LEVEL {Career.HeroLevel}!  +{levels * Career.PointsPerLevel} points", Palette.Coral, 26);
            foreach (var def in HeroSkillDef.All)
                if (Career.HasSkill(def) && def.Level > Career.HeroLevel - levels)
                    FloatingText.Popup(_busker.transform.position + new Vector3(0f, 3.5f, 0f), $"NEW SKILL: {def.Name}! Press {def.KeyName}", Palette.Coral, 24);
        }

        /// <summary>
        /// At home: a practice session in a known style (free, an hour, a little energy), or a lesson to learn a
        /// new style (money and an hour).
        /// </summary>
        public bool CanTakeLesson => CurrentPhase == Phase.Home;

        public bool TakeLesson(GenreLesson lesson)
        {
            if (!CanTakeLesson) return false;
            // At home you can only practise: new styles are learned in a lesson at the music store.
            if (!Career.Knows(lesson.Genre) || !Career.TryPractise(lesson.Genre)) return false;
            GameClock.Advance(60);
            RefreshTimeOfDay();
            return true;
        }

        /// <summary>
        /// A paid lesson with a teacher at the music store: in a style you know it's a big chunk of experience
        /// (twice an hour's practice at home, no energy needed); in one you don't, it teaches it (as at home).
        /// </summary>
        public bool TakeStoreLesson(Genre genre)
        {
            if (CurrentPhase != Phase.MusicStore || Controlled != null) return false;
            bool ok = Career.Knows(genre) ? Career.TryTakeLesson(genre) : Career.TryLearn(GenreLesson.For(genre));
            if (!ok) return false;
            GameClock.Advance(60);
            RefreshTimeOfDay();
            return true;
        }

        /// <summary>
        /// A power lesson at the music store: an hour with a teacher, paid, plus one of the style's skill points,
        /// adds the power (or its next level).
        /// </summary>
        public bool TakePowerLesson(UpgradeDef def, Genre genre)
        {
            if (CurrentPhase != Phase.MusicStore || Controlled != null) return false;
            int price = Career.PowerLessonPrice(def, genre);
            if (Career.Cash < price || !Career.TryUnlock(def, genre)) return false;
            Career.Cash -= price;
            GameClock.Advance(60);
            RefreshTimeOfDay();
            return true;
        }

        /// <summary>
        /// Practising a power at home: free (a skill point, no money), but it takes hours instead of the store's
        /// one-hour lesson: 3 hours for the first level and an hour more for each level after. (The caller
        /// shows the hours going by; time passing makes you hungrier and sleepier as usual, but it costs no energy.)
        /// </summary>
        public static int PowerPracticeMinutes(UpgradeDef def, Genre genre) => (3 + Career.Level(def.Id, genre)) * 60;

        public bool PractisePowerAtHome(UpgradeDef def, Genre genre)
        {
            if (CurrentPhase != Phase.Home || Career.TooTiredToPractise) return false;
            int minutes = PowerPracticeMinutes(def, genre); // (before the level goes up)
            if (!Career.TryUnlock(def, genre)) return false;
            GameClock.Advance(minutes);
            DropExpiredPermits();
            RefreshTimeOfDay();
            return true;
        }

        /// <summary>At home: write a song. It takes a few hours and some energy. Returns it, or null if it couldn't be written.</summary>
        public Song WriteSong(string name, Genre genre, SongMood mood)
        {
            if (CurrentPhase != Phase.Home) return null;
            var song = Career.TryWriteSong(name, genre, mood);
            if (song != null) SpendTimeAtHome(Career.WriteSongMinutes);
            return song;
        }

        /// <summary>At home: spend more time on a song to make it better. Returns how much its quality went up.</summary>
        public int PolishSong(Song song)
        {
            if (CurrentPhase != Phase.Home) return 0;
            int gain = Career.TryPolishSong(song);
            if (gain > 0) SpendTimeAtHome(Career.PolishSongMinutes);
            return gain;
        }

        /// <summary>At home: run through a song. Returns how much better rehearsed it is.</summary>
        public float RehearseSong(Song song)
        {
            if (CurrentPhase != Phase.Home) return 0f;
            float gain = Career.TryRehearseSong(song);
            if (gain > 0f) SpendTimeAtHome(Career.RehearseMinutes);
            return gain;
        }

        /// <summary>
        /// Anywhere but on stage, and not on low energy: put points into an attribute, half an hour each. Stopped early, only the points
        /// finished in the time that passed are spent; the rest are kept.
        /// </summary>
        public void TrainAttribute(HeroAttribute id, int minutes)
        {
            if (IsPlaying || CurrentPhase == Phase.ChooseStyle || minutes <= 0 || Career.TooTiredToPractise || !Career.CanPractise(AttributeDef.For(id))) return;
            int points = Career.SpendAttributePoints(id, minutes / Career.MinutesPerAttributePoint);
            Career.Energy = Mathf.Max(0f, Career.Energy - points * Career.AttributePracticeEnergy);
            GameClock.Advance(minutes);
            DropExpiredPermits();
            RefreshTimeOfDay();
            // Shut while you were at it: back out to the map.
            if ((CurrentPhase == Phase.TownHall && !CanVisitTownHall()) || (CurrentPhase == Phase.JobCentre && !CanVisitJobCentre()) ||
                (CurrentPhase == Phase.MusicStore && !CanVisitMusicStore())) ShowMap();
        }

        /// <summary>Eat something at home: the time goes by as they do.</summary>
        public void EatAtHome(Career.Food food)
        {
            if (!Career.TryEat(food)) return;
            DropExpiredPermits();
            RefreshTimeOfDay();
        }

        void SpendTimeAtHome(int minutes)
        {
            GameClock.Advance(minutes);
            DropExpiredPermits();
            RefreshTimeOfDay();
        }

        // ---- The busker's own songs, during a set ----

        /// <summary>Real seconds each song lasts in a set (a full set is five songs).</summary>
        public const float SongSeconds = 12f;
        /// <summary>The song of the busker's own being played, or null while it's a cover (or there's no set on).</summary>
        public Song CurrentSong { get; private set; }
        /// <summary>The busker's songs played this set, and how much popularity each gained.</summary>
        public readonly System.Collections.Generic.Dictionary<Song, float> SetSongGains = new System.Collections.Generic.Dictionary<Song, float>();
        float _songTimeLeft;
        Genre _songGenre;
        readonly int[] _nextSong = new int[Genres.All.Length]; // each style's place in its songs, so switching back carries on

        /// <summary>
        /// Moves on to the next song when one ends or the style changes: the style's songs in the set take turns.
        /// With only one, it takes turns with a cover; with none it's all covers.
        /// </summary>
        void UpdateSong(float dt)
        {
            // Playing a song in front of people rehearses it too.
            if (CurrentSong != null && _songGenre == _busker.CurrentGenre) Career.AddRehearsal(CurrentSong, Career.RehearsePerSetSecond * Mathf.Min(dt, _songTimeLeft));
            _songTimeLeft -= dt;
            if (_songTimeLeft > 0f && _songGenre == _busker.CurrentGenre) return;
            _songGenre = _busker.CurrentGenre;
            _songTimeLeft = SongSeconds;
            var songs = Career.SetSongsFor(_songGenre);
            int turn = _nextSong[(int)_songGenre]++ % Mathf.Max(2, songs.Count);
            CurrentSong = turn < songs.Count ? songs[turn] : null;
            if (CurrentSong != null && !SetSongGains.ContainsKey(CurrentSong)) SetSongGains[CurrentSong] = 0f;
        }

        /// <summary>The small lift to hits in this style from the song being played (1 for a cover).</summary>
        public float SongPower(Genre genre) => CurrentSong != null && CurrentSong.Style == genre ? CurrentSong.PowerFactor : 1f;

        /// <summary>Someone was won over: the song playing gets better known.</summary>
        void SpreadCurrentSong(bool lovedStyle, bool newFan)
        {
            var song = CurrentSong;
            if (song == null || song.Style != _busker.CurrentGenre) return;
            int fame = song.FameLevel;
            SetSongGains[song] += Career.SpreadSong(song, lovedStyle, newFan, Mathf.FloorToInt(ClockMinuteOfDay / 60f) % 24);
            if (song.FameLevel > fame)
                FloatingText.Popup(_busker.transform.position + new Vector3(0f, 2.6f, 0f), $"\"{song.Name}\": {song.FameName}!", Genres.ColorOf(song.Style), 24);
        }

        public Venue CurrentVenue => Venue.All[Mathf.Clamp(Career.VenueIndex, 0, Venue.All.Length - 1)];
        public string LocationName => NameOf(Career.Location);
        public static string NameOf(int location) => location == Career.Home ? "Home"
            : location == Career.AtTownHall ? TownHall.Name
            : location == Career.AtJobCentre ? JobCentre.Name
            : location == Career.AtMusicStore ? World.MusicStore.Name
            : Career.IsWorkplace(location) ? JobCentre.ByLocation(location).Workplace
            : Venue.All[Mathf.Clamp(location, 0, Venue.All.Length - 1)].Name;
        /// <summary>Dusk look from 6pm, following the in-game clock.</summary>
        public bool IsEvening => GameClock.IsEvening;

        /// <summary>The permit being used at the current venue (set on arrival).</summary>
        public Permit ActivePermit { get; private set; }

        /// <summary>A permit for this venue whose window is running right now, or null.</summary>
        public static Permit CurrentPermit(int venueIndex) =>
            Career.Permits.Find(p => p.VenueIndex == venueIndex && GameClock.Minutes >= p.StartMinutes && GameClock.Minutes < p.EndMinutes);

        /// <summary>The next permit for this venue that hasn't started yet (today or a later day), or null.</summary>
        public static Permit NextPermit(int venueIndex)
        {
            Permit next = null;
            foreach (var p in Career.Permits)
                if (p.VenueIndex == venueIndex && p.StartMinutes > GameClock.Minutes && (next == null || p.StartMinutes < next.StartMinutes))
                    next = p;
            return next;
        }

        /// <summary>The permit's time slot, e.g. "14:00 - 15:00".</summary>
        public string PermitSlot => ActivePermit != null
            ? ActivePermit.SlotText
            : CurrentVenue != null && CurrentVenue.Indoors ? $"open mic, {GameClock.TimeText}"
            : GameClock.TimeText;

        int _playingStartMinute;
        int _setMinutes = GameClock.SetMinutes;
        /// <summary>Real seconds this set lasts: a full hour of game time, or less at the end of a permit.</summary>
        public float SetLength => setDuration * _setMinutes / GameClock.SetMinutes;

        /// <summary>True after a set until the player dismisses the summary on the map.</summary>
        public bool ShowLastSetSummary { get; set; }

        /// <summary>In-game minute of the day during the set (for the clock face), or the current time otherwise.</summary>
        public float ClockMinuteOfDay
        {
            get
            {
                if (!IsPlaying) return GameClock.MinuteOfDay;
                float elapsed01 = 1f - Mathf.Clamp01(TimeLeft / SetLength);
                return _playingStartMinute + elapsed01 * _setMinutes;
            }
        }

        /// <summary>In-game minutes left of the set, counting the one that's running: 0 only when it's over.</summary>
        public int SetMinutesLeft => IsPlaying ? Mathf.CeilToInt(Mathf.Clamp01(TimeLeft / SetLength) * _setMinutes - 0.001f) : 0;

        /// <summary>In-game clock shown during the set, e.g. "12:35".</summary>
        public string Clock
        {
            get
            {
                if (!IsPlaying) return GameClock.TimeText;
                float elapsed01 = 1f - Mathf.Clamp01(TimeLeft / SetLength);
                return GameClock.Format(_playingStartMinute + Mathf.FloorToInt(elapsed01 * _setMinutes));
            }
        }

        /// <summary>Walking there: the time passes, and it tires you a little and makes you a bit hungry.</summary>
        /// <summary>A train journey chosen on the map for the next trip (used once, by Walk).</summary>
        public TrainTrip PlannedTrain { get; set; }

        void Walk(int location)
        {
            // By train: quicker, and only the walking legs tire you, but there's a fare.
            var trip = PlannedTrain;
            PlannedTrain = null;
            if (trip != null && trip.From == Career.Location && trip.To == location && Career.Cash >= trip.Fare)
            {
                Career.Cash -= trip.Fare;
                GameClock.Advance(trip.Minutes);
                Career.Energy = Mathf.Max(0f, Career.Energy - Career.WalkEnergyCost(trip.WalkMinutes));
                Career.GetHungry(Career.WalkHunger(trip.WalkMinutes));
                return;
            }
            int minutes = TravelTo(location);
            if (minutes <= 0) return;
            GameClock.Advance(minutes);
            Career.Energy = Mathf.Max(0f, Career.Energy - Career.WalkEnergyCost(minutes));
            Career.GetHungry(Career.WalkHunger(minutes));
        }

        /// <summary>
        /// Travel there and stop outside, on the map: the time passes and Location changes, but nothing opens
        /// until the player chooses to go in (the map's "Visit" button).
        /// </summary>
        public void ArriveAt(int location)
        {
            Walk(location);
            Career.Location = location;
            if (location >= 0 && location < Venue.All.Length) Career.VenueIndex = location;
            DropExpiredPermits();
            RefreshTimeOfDay();
        }

        /// <summary>Minutes to walk there from where we are, along the roads (further takes longer).</summary>
        public int TravelTo(int location) => location == Career.Location ? 0 : TownMap.TravelMinutes(Career.Location, location);

        /// <summary>
        /// The permit you'd use if you went to this venue now: the earliest one for today that hasn't started
        /// by the time you arrive. Arriving early is fine: the set starts at the permit's time.
        /// </summary>
        public Permit UsablePermit(int venueIndex)
        {
            int arrival = GameClock.Minutes + TravelTo(venueIndex);
            Permit best = null;
            foreach (var p in Career.Permits)
            {
                // Today's permits (including ones after midnight tonight at late venues), or one running now.
                bool today = p.StartMinutes / GameClock.MinutesPerDay == arrival / GameClock.MinutesPerDay || p.Day == arrival / GameClock.MinutesPerDay;
                bool runningNow = arrival >= p.StartMinutes && arrival < p.EndMinutes;
                if (p.VenueIndex != venueIndex || !(today || runningNow)) continue;
                if (!p.HasRoomForSetAt(arrival)) continue;
                if (best == null || p.StartMinutes < best.StartMinutes) best = p;
            }
            return best;
        }

        /// <summary>Can we go and play here now with a permit? Needs the venue unlocked and a permit for later today.
        /// (You can busk anywhere without one too, at the risk of a fine.)</summary>
        public bool CanPlayAt(int venueIndex) =>
            Venue.All[venueIndex].IsOpen(Career.Fans) && UsablePermit(venueIndex) != null;

        /// <summary>Is the Town Hall open when we'd get there?</summary>
        public bool CanVisitTownHall() =>
            TownHall.IsOpenAt(GameClock.Minutes + WalkTo(Career.AtTownHall));

        /// <summary>Go to the Town Hall to buy permits.</summary>
        public void VisitTownHall()
        {
            if (!CanVisitTownHall() || SentInside(Career.AtTownHall, Phase.TownHall)) return;
            Walk(Career.AtTownHall);
            Career.Location = Career.AtTownHall;
            RefreshTimeOfDay();
            CurrentPhase = Phase.TownHall;
        }

        /// <summary>Is the Job Centre open when we'd get there?</summary>
        public bool CanVisitJobCentre() =>
            JobCentre.IsOpenAt(GameClock.Minutes + WalkTo(Career.AtJobCentre));

        /// <summary>Go to the Job Centre to find a job.</summary>
        public void VisitJobCentre()
        {
            if (!CanVisitJobCentre()) return;
            Walk(Career.AtJobCentre);
            Career.Location = Career.AtJobCentre;
            RefreshTimeOfDay();
            CurrentPhase = Phase.JobCentre;
        }

        /// <summary>Is the music store open when we'd get there?</summary>
        public bool CanVisitMusicStore() =>
            World.MusicStore.IsOpenAt(GameClock.Minutes + WalkTo(Career.AtMusicStore));

        /// <summary>Go to the music store.</summary>
        public void VisitMusicStore()
        {
            if (!CanVisitMusicStore() || SentInside(Career.AtMusicStore, Phase.MusicStore)) return;
            Walk(Career.AtMusicStore);
            Career.Location = Career.AtMusicStore;
            RefreshTimeOfDay();
            CurrentPhase = Phase.MusicStore;
        }

        /// <summary>Why a job on the board can't be taken, or null if it can.</summary>
        public string WhyCantTakeJob(Job job)
        {
            if (Career.HasJob(job.Id)) return "Hired";
            foreach (int id in Career.Jobs)
                if (job.ClashesWith(JobCentre.All[id])) return $"Clashes with {JobCentre.All[id].Title.ToLowerInvariant()}";
            return null;
        }

        /// <summary>Sign up for a job: from now on its shifts are yours to work.</summary>
        public bool TakeJob(Job job)
        {
            if (CurrentPhase != Phase.JobCentre || WhyCantTakeJob(job) != null) return false;
            Career.Jobs.Add(job.Id);
            return true;
        }

        /// <summary>Hand in your notice.</summary>
        public bool QuitJob(Job job)
        {
            if (CurrentPhase != Phase.JobCentre) return false;
            return Career.Jobs.Remove(job.Id);
        }

        /// <summary>Walk to a job's workplace (shown on the map once you're hired).</summary>
        public void GoToWork(Job job)
        {
            if (!Career.HasJob(job.Id)) return;
            Walk(job.Location);
            Career.Location = job.Location;
            DropExpiredPermits();
            RefreshTimeOfDay();
            LastJobResult = null;
            CurrentPhase = Phase.Workplace;
        }

        /// <summary>The job whose workplace the busker is at, or null.</summary>
        public Job JobHere => JobCentre.ByLocation(Career.Location);

        /// <summary>What happened on the last shift, shown at the workplace.</summary>
        public string LastJobResult { get; private set; }

        /// <summary>Is there a shift of this job today that hasn't ended yet (and wasn't worked)?</summary>
        public static bool ShiftLeftToday(Job job) =>
            job.WorksOn(GameClock.Weekday) && GameClock.MinuteOfDay < job.EndHour * 60 && !Career.WorkedShiftToday(job.Id);

        /// <summary>Minutes of today's shift that are left to work from now (all of it if early).</summary>
        public static int ShiftMinutesLeft(Job job) =>
            Mathf.Clamp(job.EndHour * 60 - Mathf.Max(GameClock.MinuteOfDay, job.StartHour * 60), 0, job.ShiftHours * 60);

        /// <summary>Pay for working from now to the end of today's shift: the full wage, less any time you're late.</summary>
        public static int ShiftPayFromNow(Job job) =>
            Mathf.RoundToInt(job.Pay * ShiftMinutesLeft(job) / (job.ShiftHours * 60f));

        /// <summary>Energy the rest of today's shift takes, starting as sleepy as you are now.</summary>
        static float ShiftEnergy(Job job) => job.Energy * Career.SleepyDrain * ShiftMinutesLeft(job) / (job.ShiftHours * 60f);

        /// <summary>Why today's shift can't be worked from here and now, or null if it can.</summary>
        public string WhyCantWorkShift(Job job)
        {
            if (Career.Location != job.Location) return "Not at work";
            if (Career.WorkedShiftToday(job.Id)) return "Done today";
            if (!job.WorksOn(GameClock.Weekday)) return "No shift today";
            if (GameClock.MinuteOfDay >= job.EndHour * 60) return "Shift's over";
            if (Career.Starving) return "Too hungry";
            if (Career.TooIll) return "Too ill";
            if (Career.Energy < ShiftEnergy(job)) return "Too tired";
            return null;
        }

        /// <summary>
        /// Work today's shift: wait for it to start if you're early, then work to the end. Late? You're paid
        /// for the time you work. The hours pass, it tires you out and makes you hungry, and it pays.
        /// </summary>
        public bool TryWorkShift(Job job)
        {
            if (CurrentPhase != Phase.Workplace || WhyCantWorkShift(job) != null) return false;
            int minutes = ShiftMinutesLeft(job);
            int pay = ShiftPayFromNow(job);
            bool late = GameClock.MinuteOfDay > job.StartHour * 60;
            float energy = ShiftEnergy(job);
            int wait = Mathf.Max(0, job.StartHour * 60 - GameClock.MinuteOfDay);
            GameClock.Advance(wait, true);    // early: wait for the shift to start, resting meanwhile
            Career.Energy = Mathf.Min(Career.MaxEnergy, Career.Energy + Career.RestEnergyHere * wait / 60f);
            GameClock.Advance(minutes); // (the usual hunger as time passes)
            Career.GetHungry(JobCentre.HungerPerWorkHour * minutes / 60f);
            Career.Energy = Mathf.Max(0f, Career.Energy - energy);
            Career.Cash += pay;
            Career.ShiftWorkedDay[job.Id] = GameClock.DayIndex;
            DropExpiredPermits();
            RefreshTimeOfDay();
            int h = minutes / 60, m = minutes % 60;
            string hours = (h > 0 ? $"{h} hour{(h == 1 ? "" : "s")}" : "") + (h > 0 && m > 0 ? " " : "") + (m > 0 ? $"{m} minutes" : "");
            LastJobResult = $"You {job.DoneText} for {hours} and earned £{pay}{(late ? " (docked for turning up late)" : "")}. It's now {GameClock.TimeText}.";
            return true;
        }

        /// <summary>Buys a permit of 1, 2 or 4 hours from the given hour, or (allDay) the venue's whole day.</summary>
        public bool TryBuyPermit(int venueIndex, int day, int hour, int hours = 1, bool allDay = false)
        {
            var venue = Venue.All[venueIndex];
            if (allDay && !TownHall.AllDayWindow(venueIndex, day, out hour, out hours)) return false;
            if (!allDay && !TownHall.AvailableHours(venueIndex, day, hours).Contains(hour)) return false;
            if (Overlaps(venueIndex, day, hour, hours)) return false;
            if (Career.HasOverdueFine) return false; // no new permits until overdue fines are paid
            int price = TownHall.PriceFor(venue, hours, allDay);
            if (Career.CashForGigs < price) return false;
            Career.PayForGig(price);
            Career.Permits.Add(new Permit { VenueIndex = venueIndex, Day = day, StartHour = hour, Hours = hours, AllDay = allDay });
            return true;
        }

        /// <summary>Do we already hold a permit for this venue covering any of these hours?</summary>
        public static bool Overlaps(int venueIndex, int day, int hour, int hours)
        {
            // (By the clock, as a permit can run on past midnight into the next day.)
            int start = day * GameClock.MinutesPerDay + hour * 60, end = start + hours * 60;
            return Career.Permits.Exists(p => p.VenueIndex == venueIndex && start < p.EndMinutes && p.StartMinutes < end);
        }

        /// <summary>Throws away permits with no room left for a full set.</summary>
        public static void DropExpiredPermits() =>
            Career.Permits.RemoveAll(p => !p.HasRoomForSetAt(GameClock.Minutes));

        /// <summary>Kill an hour before the next gig.</summary>
        public void WaitAnHour()
        {
            GameClock.Advance(60);
            RefreshTimeOfDay();
        }

        /// <summary>Go home: rest, sleep and learn skills there.</summary>
        public void GoHome()
        {
            Walk(Career.Home);
            Career.Location = Career.Home;
            DropExpiredPermits();
            RefreshTimeOfDay();
            CurrentPhase = Phase.Home;
        }

        /// <summary>Resting passes an hour at home (handy for waiting for things to open), at any hour: when to sleep is up to you.</summary>
        public bool CanRest => true;

        /// <summary>Is there anything to go and do on the map right now (a venue to play or the Town Hall)?</summary>
        public bool AnythingToDoNow()
        {
            if (CanVisitTownHall() || CanVisitJobCentre()) return true;
            foreach (int id in Career.Jobs)
                if (ShiftLeftToday(JobCentre.All[id])) return true;
            for (int i = 0; i < Venue.All.Length; i++)
                if (CanPlayAt(i)) return true;
            return false;
        }

        /// <summary>Go home (if not there already) and rest for an hour to get some energy back.</summary>
        public void RestAtHome()
        {
            if (!CanRest) return;
            Walk(Career.Home);
            Career.Location = Career.Home;
            GameClock.Advance(60, true);
            Career.Energy = Mathf.Min(Career.MaxEnergy, Career.Energy + Career.NapEnergy);
            Career.ChangeHealth(Career.HealthPerRest);
            DropExpiredPermits();
            RefreshTimeOfDay();
        }

        /// <summary>Rest for an hour where you are: anywhere works, but it's not as good as resting at home.</summary>
        public void RestHere()
        {
            float gain = Career.RestEnergyHere;
            GameClock.Advance(60, true);
            Career.Energy = Mathf.Min(Career.MaxEnergy, Career.Energy + gain);
            Career.ChangeHealth(Career.HealthPerRest * 0.5f); // not as good as resting at home
            DropExpiredPermits();
            RefreshTimeOfDay();
        }

        /// <summary>Sleep at home until rested (energy full and sleep pressure gone, up to 8 hours): whenever you like.</summary>
        public void SleepUntilRested() => SleepFor(Career.SleepMinutesToRested);

        /// <summary>Sleep for this long (e.g. woken up early): energy comes back at the sleep rate for the time slept.</summary>
        public void SleepFor(int minutes)
        {
            Walk(Career.Home);
            Career.Location = Career.Home;
            GameClock.Sleep(minutes);
            Career.Energy = Mathf.Min(Career.MaxEnergy, Career.Energy + Career.SleepEnergyPerHour * minutes / 60f);
            DropExpiredPermits();
            RefreshTimeOfDay();
        }

        void RefreshTimeOfDay()
        {
            if (_scene != null) _scene.ApplyTimeOfDay(IsEvening);
        }

        Busker _busker;
        VenueScene _scene;
        public VenueScene Scene => _scene;
        UnityEngine.Rendering.Universal.Light2D _globalLight;
        Vector3 _buskerPosition;
        float _spawnTimer;

        public void Init(Busker busker, UnityEngine.Rendering.Universal.Light2D globalLight, Vector3 buskerPosition)
        {
            _busker = busker;
            _globalLight = globalLight;
            _buskerPosition = buskerPosition;
            if (Career.HasChosenStartingGenre)
            {
                // The town map is the main screen: no venue is built until you go to one.
                UnloadVenue();
                CurrentPhase = Phase.Map;
            }
            else
            {
                // The start screen plays in front of a street.
                LoadVenue(CurrentVenue);
                SnapCamera();
                PreviewStyle(Genre.Folk);
            }
        }

        /// <summary>
        /// Leave the venue: clear its street and take its scene down, so nothing runs behind the map or the
        /// buildings' screens. The camera then shows only its plain background (the busker is hidden with the rest).
        /// </summary>
        void UnloadVenue()
        {
            ClearStreet();
            if (_busker != null) _busker.ClearCoins();
            if (_scene != null) Destroy(_scene.gameObject);
            _scene = null;
            var cam = Camera.main;
            if (cam != null) cam.cullingMask = 0;
        }

        /// <summary>Builds the busking spot for a venue, replacing the previous one.</summary>
        void LoadVenue(Venue venue)
        {
            var cam = Camera.main;
            if (cam != null) cam.cullingMask = ~0; // show the world again
            if (_scene != null)
            {
                if (_scene.Venue == venue)
                {
                    _scene.ApplyTimeOfDay(IsEvening);
                    return;
                }
                Destroy(_scene.gameObject);
            }
            _scene = VenueScene.Create(venue, _globalLight, _buskerPosition);
            _scene.ApplyTimeOfDay(IsEvening);
        }

        /// <summary>Clicked a venue on the map: load its scene and show the permit.</summary>
        public void SelectVenue(int index)
        {
            // Any venue can be visited, permit or not; you just can't start a set without one.
            var venue = Venue.All[index];
            Walk(index);
            Career.Location = index; // (before looking for the permit, so the walk isn't counted twice)
            ActivePermit = UsablePermit(index);
            Career.VenueIndex = index;
            ClearStreet();
            _busker.ClearCoins();
            LoadVenue(venue);
            RestoreSpot(); // where they set up here last time, or the usual pitch
            SnapCamera();
            foreach (var m in Career.Band) if (!m.Away) m.Called = true; // whoever's here stays for the set
            CurrentPhase = Phase.Briefing;
        }

        public void ShowMap()
        {
            if (!IsPlaying) UnloadVenue();
            HideBand();
            CurrentPhase = Phase.Map;
            DropExpiredPermits();
            if (_scene != null) _scene.ApplyTimeOfDay(IsEvening);
        }

        /// <summary>On the start screen: play a style so the player can hear it before choosing.</summary>
        public void PreviewStyle(Genre genre)
        {
            PreviewGenre = genre;
            if (GuitarSynth.Instance != null)
            {
                GuitarSynth.Instance.SetGenre(genre);
                GuitarSynth.Instance.SetPlaying(true);
            }
        }

        /// <summary>Play another instrument the hero owns from now on. Not in the middle of a set.</summary>
        public bool SwitchInstrument(Instrument instrument)
        {
            if (!CanSwitchInstrument || instrument == Career.Instrument || !Career.Owns(Instruments.ItemOf(instrument))) return false;
            Career.Instrument = instrument;
            _busker.RebuildLook();
            if (CurrentPhase == Phase.Prep) _busker.SetPitch(_busker.Pitch); // the range goes with the instrument
            return true;
        }

        public bool CanSwitchInstrument => !IsPlaying && CurrentPhase != Phase.ChooseStyle;

        public Genre PreviewGenre { get; private set; } = Genre.Folk;

        /// <summary>Locks in the style the busker knows at the start.</summary>
        public void ChooseStartingStyle(Genre genre)
        {
            Career.ChooseStartingGenre(genre);
            Career.OwnInstrument();
            if (Career.TestMode) Career.GrantTestModeEverything(); // (after: choosing a style resets the known styles)
            _busker.SetGenre(genre);
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetPlaying(false);
            UnloadVenue();
            CurrentPhase = Phase.Map;
        }

        /// <summary>From the options: drop this game (mid-set too) and go back to the start screen.</summary>
        public void QuitToMenu()
        {
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetPlaying(false);
            ClearStreet();
            _busker.ClearCoins();
            _busker.ShowPermitTicket(false);
            _busker.ShowFineTicket(false);
            _busker.SetChairOut(false);
            HideBand();
            ActivePermit = null;
            CurrentSong = null;
            ShowLastSetSummary = false;
            Career.Reset();
            ForgetOrders();
            _busker.RebuildLook();
            _busker.SetPitch(_buskerPosition);
            LoadVenue(CurrentVenue);
            SnapCamera();
            RefreshTimeOfDay();
            CurrentPhase = Phase.ChooseStyle;
            PreviewStyle(Genre.Folk);
        }

        /// <summary>From the start screen: replace this game with the saved one. Home if you saved at home, else the map.</summary>
        public bool LoadGame()
        {
            var genre = Career.Load();
            if (genre == null) return false;
            ForgetOrders();
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetPlaying(false);
            _busker.RebuildLook();
            _busker.SetGenre(genre.Value);
            PreviewGenre = genre.Value;
            if (Career.Location >= 0 && Career.Location < Venue.All.Length)
                ActivePermit = UsablePermit(Career.Location);
            UnloadVenue(); // back to the map (or home): the venue is built when you go to it
            DropExpiredPermits();
            RefreshTimeOfDay();
            CurrentPhase = Career.Location == Career.Home && !Career.HeroWalk.On ? Phase.Home : Phase.Map;
            return true;
        }

        /// <summary>Playing this set without a valid permit (allowed, but a police officer will fine you).</summary>
        public bool PlayingWithoutPermit { get; private set; }
        /// <summary>What this set cost to play (the pub's fee), for the summary.</summary>
        public int SetEntryFee { get; private set; }
        /// <summary>The fine for being caught busking without a permit.</summary>
        public const int NoPermitFine = 10;
        /// <summary>Fined by the police this set (the amount actually paid).</summary>
        public int SetFine { get; private set; }
        /// <summary>The police found an overdue fine and ended this set early.</summary>
        public bool SetStoppedByPolice { get; private set; }

        /// <summary>The officer ends the set.</summary>
        public void StopSetByPolice()
        {
            if (IsPlaying) EndSetEarly();
        }

        /// <summary>The busker ran out of energy and fell asleep, which ends this set early.</summary>
        public bool SetFellAsleep { get; private set; }
        /// <summary>Asleep on the pitch now: no music, till the set ends.</summary>
        public bool Asleep => IsPlaying && SetFellAsleep;
        /// <summary>There's music to hear (they're playing, and awake).</summary>
        public bool MusicPlaying => IsPlaying && !SetFellAsleep;
        /// <summary>How long they doze (the Zs) before the set ends.</summary>
        public const float DozeSeconds = 4f;
        float _dozeLeft;

        void FallAsleep()
        {
            SetFellAsleep = true;
            _dozeLeft = DozeSeconds;
            CurrentSong = null;
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetPlaying(false);
        }

        /// <summary>Ends the set now: the clock only moves on by the time actually played.</summary>
        void EndSetEarly()
        {
            float played = SetLength > 0f ? 1f - TimeLeft / SetLength : 1f;
            _setMinutes = Mathf.Max(5, Mathf.RoundToInt(played * _setMinutes / 5f) * 5);
            TimeLeft = 0f;
            EndSet();
        }

        /// <summary>
        /// Start a set. With a permit (usePermit and one held here), arriving early waits for its start and the
        /// set is an hour or whatever's left of it. Without one you can still busk for an hour, right now,
        /// but a patrolling police officer will fine you.
        /// </summary>
        /// <summary>Energy back from waiting this many minutes (resting where you are).</summary>
        public static float WaitRestEnergy(int minutes) => Career.RestEnergyHere * minutes / 60f;

        public void StartSet(bool usePermit = true)
        {
            // Setting up comes first: the set is ready to go this many minutes from now.
            int prepMinutes = CurrentPhase == Phase.Prep ? PrepMinutes : 0;
            int readyAt = GameClock.Minutes + prepMinutes;
            // Too tired now, but waiting for the permit would rest you enough? That's fine.
            bool willWait = usePermit && ActivePermit != null && readyAt < ActivePermit.StartMinutes;
            float energyAtStart = Career.Energy + (willWait ? WaitRestEnergy(ActivePermit.StartMinutes - readyAt) : 0f);
            if (Career.Starving || Career.TooIll || energyAtStart < Career.MinGigEnergy) return;
            var venue = CurrentVenue;
            // Indoors (the pub): pay at the bar to play. No permit needed, and no police.
            if (!venue.IsOpen(Career.Fans)) return; // not unlocked yet
            if (venue.Indoors)
            {
                if (Career.CashForGigs < venue.EntryFee || !venue.IsOpenAt(readyAt)) return; // (closed: the door's locked)
                Career.PayForGig(venue.EntryFee);
                usePermit = false;
            }
            SetEntryFee = venue.Indoors ? venue.EntryFee : 0;
            var permit = usePermit && ActivePermit != null && ActivePermit.HasRoomForSetAt(readyAt) ? ActivePermit : null;
            GameClock.Advance(prepMinutes);
            RememberSpot();
            PlayingWithoutPermit = permit == null && venue.NeedsPermit;
            // Arrived early? Wait for the permit's start. A set is an hour, or whatever's left of the permit.
            // Waiting is resting: energy comes back at the resting rate for wherever you are.
            if (permit != null && GameClock.Minutes < permit.StartMinutes)
            {
                Career.Energy = Mathf.Min(Career.MaxEnergy, Career.Energy + WaitRestEnergy(permit.StartMinutes - GameClock.Minutes));
                GameClock.AdvanceTo(permit.StartMinutes, true);
            }
            RefreshTimeOfDay();
            ClearStreet();
            _startedWornOut = Career.WornOut;
            SetTips = 0m;
            SetNewFans = SetListeners = SetLikedIt = SetWalkedAway = SetPassedBy = SetReturningFans = 0;
            _fansSeenThisSet.Clear();
            SetXp.Clear();
            SetHeroXp = 0f;
            SetSkillUses.Clear();
            SetHeroLevels = 0;
            SetSongGains.Clear();
            System.Array.Clear(_nextSong, 0, _nextSong.Length);
            CurrentSong = null;
            _songTimeLeft = 0f; // the first song starts straight away
            SetReporterVisited = SetReporterWon = false;
            _setMinutes = permit != null ? permit.SetMinutesAt(GameClock.Minutes) : GameClock.SetMinutes;
            SetFine = 0;
            SetStoppedByPolice = SetFellAsleep = false;
            TimeLeft = SetLength;
            // Now and then the local paper sends someone along to listen.
            bool reporterDone = Career.ReporterWonDay == GameClock.DayIndex; // one story a day
            _reporterAt = _setMinutes >= 40 && !reporterDone && Random.value < ReporterChance ? SetLength * Random.Range(0.45f, 0.75f) : -1f;
            SetOfficerChecked = false;
            SetOfficerWon = false;
            _officerAt = venue.NeedsPermit && Random.value < OfficerChance ? SetLength * Random.Range(0.3f, 0.9f) : -1f;
            _playingStartMinute = GameClock.MinuteOfDay;
            _busker.ClearCoins();
            _busker.ReturnToPitch();
            SnapCamera(); // hero in the middle of the screen
            _busker.ShowPermitTicket(permit != null);
            _busker.ShowFineTicket(false);
            _busker.SetChairOut(ChairPlaced); // (only if you own one, and set it out)
            ShowBand(true);
            RememberBandSpots();
            BandStartsSet();
            if (venue.Indoors) SeatRegulars();
            else PopulateStreet();
            _spawnTimer = 0.5f;
            CurrentPhase = Phase.Playing;
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetPlaying(true);
        }

        /// <summary>A passer-by took a hit from this style: a little experience for it, and for the hero.</summary>
        /// <param name="sameNote">The note has already hit someone else (a bass's cone of sound).</param>
        /// <param name="by">The band member whose note it was (null: the hero's). The experience is theirs.</param>
        public void OnHit(Genre genre, bool sameNote = false, BandMember by = null)
        {
            if (by != null)
            {
                if (!sameNote) EarnBandXp(by, by.XpPerHit, true);
                return;
            }
            EarnXp(genre, Career.HitXp * Instruments.XpPerHit);
            // A drummer's bomb hits a whole group in one frame, and a cone of sound one after another: only the first hit counts for the hero, so every
            // instrument levels up at the same pace.
            if (sameNote || _heroHitFrame == Time.frameCount) return;
            _heroHitFrame = Time.frameCount;
            EarnHeroXp(Career.HeroXpPerHit);
        }

        int _heroHitFrame = -1;

        /// <summary>The reporter has been won over: worth the same as winning over anyone else.</summary>
        public void OnReporterWonOver()
        {
            EarnXp(_busker.CurrentGenre, Career.DefeatXp);
            EarnHeroXp(Career.HeroXpPerWin);
            SpreadCurrentSong(true, true);
        }

        /// <summary>What the last set did for the hero's inspiration, and why.</summary>
        public float SetInspirationChange { get; private set; }
        public string SetInspirationWhy { get; private set; } = "";

        void EndSet()
        {
            // Playing a set right through is worth some experience (not when it was cut short).
            if (!SetStoppedByPolice && !SetFellAsleep)
            {
                EarnXp(_busker.CurrentGenre, Career.SetCompleteXp);
                EarnHeroXp(Career.HeroXpPerSet);
                foreach (var player in _band) if (!player.Asleep) EarnBandXp(player.Member, Career.HeroXpPerSet);
            }
            Career.SetsPlayed++;
            (SetInspirationChange, SetInspirationWhy) = Career.InspireFromSet(Career.VenueIndex, _setMinutes, SetStoppedByPolice || SetFellAsleep);
            CurrentSong = null;
            BandOnStageNow(true);
            GameClock.Advance(_setMinutes);
            BandOnStageNow(false);
            Career.GetHungry(Career.GigHunger * _setMinutes / GameClock.SetMinutes);
            ActivePermit = null;
            _busker.ShowPermitTicket(false);
            _busker.ShowFineTicket(false);
            _busker.SetChairOut(false);
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetPlaying(false);
            // Anyone still on their way to the case with a tip: it counts.
            foreach (var p in PasserBy.All)
                if (p != null && p.PendingTip > 0) { OnTipDropped(p.PendingTip); p.ForgetPendingTip(); }
            ClearStreet();
            PayBand();
            // Playing a whole set worn out takes it out of you.
            if (_startedWornOut) Career.ChangeHealth(-Career.WornOutSetHealth);
            // How the set left the busker feeling.
            SetHappinessChange = Career.SetHappiness(SetListeners, SetNewFans, SetTips, SetWalkedAway, SetFine > 0, SetStoppedByPolice);
            Career.ChangeHappiness(SetHappinessChange);
            BandAfterSet();
            // A happy reporter files a story; it's in tomorrow morning's paper.
            if (SetReporterWon)
            {
                Genre genre = _busker.CurrentGenre;
                float most = -1f;
                foreach (var kv in SetXp)
                    if (kv.Value > most) { most = kv.Value; genre = kv.Key; }
                Career.PendingArticle = NewspaperArticle.Write(GameClock.DayIndex, _playingStartMinute, CurrentVenue.Name, genre,
                    SetListeners, SetNewFans, SetTips, SetLikedIt, _reporterName);
            }
            // Straight back to the map, with a short summary of how it went.
            ShowLastSetSummary = true;
            ShowMap();
        }


        void Update()
        {
            FloatingText.Tick(Time.deltaTime);
            if (!IsPlaying) return;
            if (Asleep)
            {
                // The set's clock stops while they doze, and nobody new comes along.
                _dozeLeft -= Time.deltaTime;
                if (_dozeLeft <= 0f) EndSetEarly();
                return;
            }

            TimeLeft -= Time.deltaTime;
            // Playing is tiring: a full set uses up GigEnergyCost.
            // Sitting on your chair you get some back instead.
            if (_busker.IsSitting)
                Career.Energy = Mathf.Min(Career.MaxEnergy, Career.Energy + Busker.SittingEnergyPerSet * Time.deltaTime / setDuration);
            else
                Career.Energy = Mathf.Max(0f, Career.Energy - Career.GigEnergyCost * Time.deltaTime / setDuration);
            TireBand(Time.deltaTime / setDuration);
            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                EndSet();
                return;
            }
            // Nothing left: they nod off where they stand. (Sitting on the chair gives energy back, so it never comes to that.)
            if (Career.Energy <= 0f)
            {
                FallAsleep();
                return;
            }

            UpdateSong(Time.deltaTime);

            if (_reporterAt > 0f && TimeLeft <= _reporterAt)
            {
                _reporterAt = -1f;
                // A tough crowd: a much bigger bar than an ordinary passer-by, with a taste of their own.
                int level = RollLevel(CurrentVenue);
                float resistance = HitPointsFor(level) * PasserBy.ReporterToughness;
                PasserBy.SpawnReporter(_busker, this, Random.value < 0.5f ? 1f : -1f, PickLane().lane,
                    resistance, CurrentVenue.RollPreferredGenre()).SetLevel(level);
            }

            // Now and then a police officer walks the beat past the pitch.
            if (_officerAt > 0f && TimeLeft <= _officerAt)
            {
                _officerAt = -1f;
                float lane = PickLane().lane;
                // Harder to win than anyone else here: a person of this venue's level, times the venue's toughness, times 2.5.
                int level = RollLevel(CurrentVenue);
                float resistance = HitPointsFor(level) * CurrentVenue.ResistanceMultiplier * PasserBy.OfficerToughness;
                PasserBy.SpawnOfficer(_busker, this, Random.value < 0.5f ? 1f : -1f, lane, resistance, CurrentVenue.RollPreferredGenre()).SetLevel(level);
            }

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                int groupSize = SpawnGroup();
                // Busier as the slot goes on, and a little busier each set.
                float progress = 1f - TimeLeft / SetLength;
                float interval = Mathf.Lerp(1.6f, 0.75f, progress) / (1f + 0.08f * Career.SetsPlayed) / BusyNow(CurrentVenue);
                // Bigger groups mean a longer gap before the next, so the street doesn't flood.
                _spawnTimer = interval * Random.Range(0.7f, 1.3f) * (1f + 0.6f * (groupSize - 1));
            }
        }

        /// <summary>How many people a venue draws right now, compared to an ordinary venue at an ordinary hour (1).</summary>
        public static float BusyNow(Venue venue) => venue.SpawnMultiplier * venue.CrowdAt(GameClock.Hour) * NewsCrowdFactor(venue);
        /// <summary>From this, a venue counts as busy (a gold border in the open-now list).</summary>
        public const float BusyFrom = 1.4f;

        /// <summary>Most groups already out on the street at the start of a set.</summary>
        public const int MaxGroupsAtStart = 6;

        /// <summary>
        /// At the start of an outdoor set the street is already going: groups part-way along it, walking, as many as
        /// would be about at this venue and hour (the same rate new ones arrive at the start of a set, times how long
        /// it takes to walk past), spread out evenly along the street with a little jitter so they don't overlap.
        /// Nobody is listening or tipping yet; more follow as usual.
        /// </summary>
        void PopulateStreet()
        {
            var venue = CurrentVenue;
            float busy = BusyNow(venue);
            float interval = 1.6f / (1f + 0.08f * Career.SetsPlayed) / Mathf.Max(0.05f, busy);
            float meanGap = interval * 1.6f;                          // an average group is about two people
            float walk = 2f * (ViewHalfWidth + 1.2f);                  // from one spawn point to the other side
            float crossTime = walk / (1.8f * venue.SpeedMultiplier);
            int groups = Mathf.Clamp(Mathf.RoundToInt(crossTime / meanGap), 0, MaxGroupsAtStart);
            for (int g = 0; g < groups; g++)
                SpawnGroup(walk * (g + Random.Range(0.25f, 0.75f)) / groups);
        }

        /// <summary>A newspaper story brings out people who like its style: up to this chance a group comes for it
        /// (the morning the paper's out, fading over the next days), x1.5 at the venue it was about.</summary>
        public const float NewsFanChanceMax = 0.4f, NewsCrowdBoostMax = 0.3f;
        public static float NewsFanChance(Venue venue)
        {
            var (article, buzz) = Career.NewsBuzz;
            if (article == null) return 0f;
            return Mathf.Min(0.6f, NewsFanChanceMax * buzz * (article.VenueName == venue.Name ? 1.5f : 1f));
        }
        /// <summary>...and a few more people about (up to +30%, +45% at that venue).</summary>
        public static float NewsCrowdFactor(Venue venue)
        {
            var (article, buzz) = Career.NewsBuzz;
            if (article == null) return 1f;
            return 1f + NewsCrowdBoostMax * buzz * (article.VenueName == venue.Name ? 1.5f : 1f);
        }

        /// <summary>Chance that each extra group member shares the group's favourite style.</summary>
        const float GroupSharedTasteChance = 0.75f;

        /// <summary>
        /// Spawns a group of 1-4 people walking together. Groups tend to share a taste in music:
        /// one roll sets the group's style, and each member usually has it too.
        /// Returns the group size.
        /// </summary>
        int SpawnGroup(float along = 0f)
        {
            var venue = CurrentVenue;
            bool already = along > 0f; // already out on the street when the set starts
            if (!already && TrySpawnReturningFan(venue)) return 1;
            if (venue.Indoors) return already ? 0 : SpawnPatrons();
            // Mostly singles and pairs, sometimes threes and fours.
            float r = Random.value;
            int size = r < 0.4f ? 1 : r < 0.72f ? 2 : r < 0.9f ? 3 : 4;

            float dir = Random.value < 0.5f ? 1f : -1f;
            var (laneY, laneMin, laneMax) = PickLane();
            int set = Career.SetsPlayed;
            float speed = Random.Range(1.3f, 2.3f) * venue.SpeedMultiplier; // the group walks together
            Genre groupGenre = venue.RollPreferredGenre();
            // In the paper: readers who like the style the story was about come out to hear it
            // (more so at the venue it was written about).
            if (Random.value < NewsFanChance(venue)) groupGenre = Career.NewsBuzz.article.Genre;
            var group = new PasserBy.Group();
            // Already part-way along: never right on top of the busker (step on past them).
            float leadX = SpawnX(dir) + dir * along;
            if (already && Mathf.Abs(leadX - _busker.transform.position.x) < 1.6f) leadX += dir * 3.2f;
            if (already) leadX = Mathf.Clamp(leadX, -StreetEdge + 0.5f, StreetEdge - 0.5f);

            for (int i = 0; i < size; i++)
            {
                // Bunched up: side by side in two rows, a little apart along the street.
                float back = (i / 2) * 0.75f + Random.Range(0f, 0.2f);
                float side = (i % 2 == 0 ? -0.3f : 0.3f) * (size > 1 ? 1f : 0f) + Random.Range(-0.1f, 0.1f);
                var pos = new Vector3(leadX - dir * back, Mathf.Clamp(laneY + side, laneMin + 0.2f, laneMax - 0.2f), 0f);

                Genre genre = i == 0 || Random.value < GroupSharedTasteChance ? groupGenre : venue.RollPreferredGenre();
                int level = RollLevel(venue);
                float resistance = HitPointsFor(level) * venue.ResistanceMultiplier;
                float tip = TipFor(level, venue);
                PasserBy.Spawn(_busker, this, pos, dir, resistance, speed * Random.Range(0.97f, 1.03f), tip, genre, group).SetLevel(level);
            }
            return size;
        }

        // ---- The pub: patrons come and go by the door; some are already in when you start ----

        public const int MaxPersonLevel = 20;

        /// <summary>
        /// How hard a newcomer is to win over, 1-20: they get tougher as your career goes on (about one level every
        /// five sets, so a hero who levels steadily keeps up) and at the bigger venues (a level for every 5 fans the venue needed to open), give or take one,
        /// up to the venue's cap (the Market Square's people are level 1-3).
        /// </summary>
        public static int RollLevel(Venue venue)
        {
            float level = 1f + Career.SetsPlayed * 0.2f + (venue != null ? venue.FansNeeded / 5f : 0f) + Random.Range(-1f, 1f);
            int cap = venue != null ? System.Math.Min(MaxPersonLevel, venue.MaxPersonLevel) : MaxPersonLevel;
            return System.Math.Max(1, System.Math.Min(cap, (int)System.Math.Round(level)));
        }

        /// <summary>A person's "hit points" (resistance) at a level, before the venue's multiplier: +45% a level.</summary>
        public static float HitPointsFor(int level) => Random.Range(18f, 30f) * (1f + 0.45f * (level - 1));

        /// <summary>What a person usually tips, in pounds: small change at level 1 (about 50p), climbing faster and faster
        /// (about £1 at level 5, £1.90 at level 10, £4.50 at level 20), scaled by the venue.</summary>
        public static float TipFor(int level, Venue venue)
        {
            int above = level - 1;
            return (0.5f + 0.1f * above + 0.006f * above * above) * venue.TipMultiplier; // (was about £1, +30% a level, in whole pounds)
        }

        /// <summary>A newcomer's level, toughness and tip, as for anyone passing by.</summary>
        (float resistance, float tip, int level) PersonStats(Venue venue)
        {
            int level = RollLevel(venue);
            float resistance = HitPointsFor(level) * venue.ResistanceMultiplier;
            float tip = TipFor(level, venue);
            return (resistance, tip, level);
        }

        /// <summary>The way out nearest a spot (the pub's doors).</summary>
        Vector3 NearestEntrance(Vector3 at)
        {
            var best = at;
            float bestD = float.MaxValue;
            foreach (var e in _scene.Entrances)
            {
                float d = Mathf.Abs(e.x - at.x);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        PasserBy.Group NewPatronGroup(Vector3 door, int stops) =>
            new PasserBy.Group { Patrons = true, HasDoor = true, Door = door, PubStops = stops };

        /// <summary>A group of 1-3 comes in through the door nearest the busker and heads for the bar, a table or
        /// friends standing about. Returns the group size.</summary>
        /// <summary>
        /// Sometimes the next arrival is a fan from an earlier set: someone who belongs to this venue, likeliest
        /// around the hour they became a fan. Each fan comes at most once a set.
        /// </summary>
        bool TrySpawnReturningFan(Venue venue)
        {
            int hour = GameClock.Hour;
            float total = 0f;
            var options = new System.Collections.Generic.List<(FanRecord fan, float w)>();
            foreach (var f in Career.FanBook)
            {
                // Each fan at most once a set, and someone won over today doesn't come back until another day.
                if (f.Venue != Career.VenueIndex || _fansSeenThisSet.Contains(f) || f.Day >= GameClock.DayIndex) continue;
                float w = Career.FanHourWeight(f, hour);
                options.Add((f, w));
                total += w;
            }
            if (options.Count == 0 || Random.value >= Mathf.Min(MaxFanReturnChance, total * FanReturnChance)) return false;
            float roll = Random.value * total;
            FanRecord fan = options[options.Count - 1].fan;
            foreach (var (f, w) in options) { roll -= w; if (roll <= 0f) { fan = f; break; } }
            _fansSeenThisSet.Add(fan);

            Vector3 pos;
            float dir;
            var group = new PasserBy.Group();
            float speed = Random.Range(1.4f, 2.1f) * venue.SpeedMultiplier;
            if (venue.Indoors && _scene != null && _scene.Entrances.Count > 0)
            {
                pos = NearestEntrance(new Vector3(CameraX + Random.Range(-6f, 6f), 0f, 0f)) + new Vector3(0f, -0.2f, 0f);
                dir = pos.x < CameraX ? 1f : -1f;
                group.Patrons = true;
            }
            else
            {
                dir = Random.value < 0.5f ? 1f : -1f;
                pos = new Vector3(SpawnX(dir), PickLane().lane, 0f);
            }
            Career.SetFanLevel(fan, RollLevel(venue)); // (only if it isn't known: an older save)
            float tip = TipFor(fan.Level, venue); // by their own level, like everyone
            PasserBy.SpawnReturningFan(_busker, this, pos, dir, fan, speed, tip, group);
            return true;
        }

        int SpawnPatrons()
        {
            var venue = CurrentVenue;
            if (_scene == null || _scene.Entrances.Count == 0) return 1;
            float r = Random.value;
            int size = r < 0.45f ? 1 : r < 0.8f ? 2 : 3;
            var door = NearestEntrance(new Vector3(CameraX + Random.Range(-6f, 6f), 0f, 0f));
            var group = NewPatronGroup(door, Random.Range(1, 3));
            Genre groupGenre = venue.RollPreferredGenre();
            if (Random.value < NewsFanChance(venue)) groupGenre = Career.NewsBuzz.article.Genre;
            float speed = Random.Range(1.1f, 1.6f) * venue.SpeedMultiplier;
            for (int i = 0; i < size; i++)
            {
                var pos = door + new Vector3((i - (size - 1) / 2f) * 0.45f, -0.2f - 0.15f * (i % 2), 0f);
                Genre genre = i == 0 || Random.value < GroupSharedTasteChance ? groupGenre : venue.RollPreferredGenre();
                var (resistance, tip, level) = PersonStats(venue);
                PasserBy.Spawn(_busker, this, pos, pos.x < CameraX ? 1f : -1f, resistance, speed * Random.Range(0.97f, 1.03f), tip, genre, group).SetLevel(level);
            }
            return size;
        }

        /// <summary>
        /// At the start of a set in the pub, the regulars are already in: sat at tables, stood chatting in little
        /// groups and leaning on the bar, each staying a while before moving on (or going home).
        /// </summary>
        void SeatRegulars()
        {
            var venue = CurrentVenue;
            foreach (var it in _scene.Interests)
            {
                if (it.Seats == null || Mathf.Abs(it.Stand.x) > StreetEdge) continue;
                // Packed: nearly every table and standing spot has people, and the bar's busy.
                // (Fewer in at quiet times; lunch and dinner, and Saturdays, are packed.)
                float busy = Mathf.Clamp01(0.2f + 0.4f * venue.CrowdAt(GameClock.Hour));
                float chance = it.Kind == VenueScene.InterestKind.PubTable ? busy
                    : it.Kind == VenueScene.InterestKind.Standing ? busy * 0.9f
                    : it.Kind == VenueScene.InterestKind.Bar ? Mathf.Min(1f, busy + 0.2f) : 0f;
                if (Random.value >= chance) continue;
                bool bar = it.Kind == VenueScene.InterestKind.Bar;
                // At the bar, a few on their own; elsewhere a group of friends together (fuller when it's busy).
                int people = bar ? Random.Range(busy > 0.8f ? 2 : 1, 4) : Random.Range(busy > 0.8f ? 2 : 1, it.Seats.Length + 1);
                PasserBy.Group group = null;
                Genre groupGenre = venue.RollPreferredGenre();
                float stay = Random.Range(10f, 60f);
                for (int i = 0; i < people; i++)
                {
                    int seat = -1;
                    for (int k = 0; k < it.Seats.Length; k++)
                    {
                        int s = (k + i * (bar ? 2 : 1)) % it.Seats.Length;
                        if (it.Seats[s] == null) { seat = s; break; }
                    }
                    if (seat < 0) break;
                    if (bar || group == null)
                    {
                        group = NewPatronGroup(NearestEntrance(it.Stand), Random.Range(0, 2));
                        if (bar) { group.LastWasBar = true; stay = Random.Range(3f, 12f); groupGenre = venue.RollPreferredGenre(); }
                    }
                    Genre genre = i == 0 || Random.value < GroupSharedTasteChance ? groupGenre : venue.RollPreferredGenre();
                    var (resistance, tip, level) = PersonStats(venue);
                    PasserBy.SpawnRegular(_busker, this, it, seat, stay, resistance, Random.Range(1.1f, 1.6f) * venue.SpeedMultiplier, tip, genre, group).SetLevel(level);
                }
            }
        }

        void ClearStreet()
        {
            foreach (var p in PasserBy.All.ToArray())
                if (p != null) Destroy(p.gameObject);
            // Notes in flight destroy themselves once their target is gone.
            FloatingText.Clear();
        }

        // Called by passers-by.
        /// <param name="grudging">Won over in the style they like least: they won't be humming the song.</param>
        public void OnDefeated(decimal tip, bool becameFan, bool likedGenre, bool grudging = false, BandMember by = null)
        {
            if (!grudging) SpreadCurrentSong(likedGenre, becameFan);
            if (tip > 0) _busker.AddCoin();
            SetTips += tip;
            Career.Cash += tip;
            SetListeners++;
            if (likedGenre) SetLikedIt++;
            EarnXp(_busker.CurrentGenre, Career.DefeatXp);
            EarnHeroXp(Career.HeroXpPerWin);
            if (by != null) EarnBandXp(by, Career.HeroXpPerWin + (becameFan ? Career.HeroXpPerFan : 0f));
            if (becameFan)
            {
                EarnHeroXp(Career.HeroXpPerFan);
                EarnXp(_busker.CurrentGenre, Career.FanXp);
                SetNewFans++;
                Career.Fans++;
            }
        }

        public void OnWalkedAway() => SetWalkedAway++;

        /// <summary>A fan who came back counts as a listener (their tip counts once it's in the case).</summary>
        public void OnFanReturned()
        {
            SetListeners++;
            SetReturningFans++;
        }

        /// <summary>Extra tip from a listener who enjoyed their favourite style.</summary>
        /// <summary>A listener has dropped a tip in the guitar case.</summary>
        public void OnTipDropped(decimal tip)
        {
            if (tip <= 0) return;
            SetTips += tip;
            Career.Cash += tip;
            _busker.AddCoin();
            if (GuitarSynth.Instance != null && IsPlaying) GuitarSynth.Instance.PlayCoin();
        }
        public void OnPassedBy() => SetPassedBy++;

        public void OnReporterVisited(bool won, string reporterName)
        {
            SetReporterVisited = true;
            SetReporterWon = won;
            if (won) Career.ReporterWonDay = GameClock.DayIndex;
            _reporterName = reporterName;
        }
        string _reporterName;
    }
}
