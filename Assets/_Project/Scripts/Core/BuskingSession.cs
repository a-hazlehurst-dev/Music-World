using MusicWorld.Music;
using MusicWorld.Player;
using MusicWorld.UI;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// Runs one busking set: the permit's time slot, spawning passers-by and the tally.
    /// Flow: ChooseStyle (once) -> Map (pick a venue) -> Briefing (read permit, shop) -> Playing (timed set)
    /// -> Results -> Map...
    /// Picking a venue on the map rebuilds the busking spot for that venue.
    /// </summary>
    public class BuskingSession : MonoBehaviour
    {
        public enum Phase
        {
            ChooseStyle,
            Map,
            Briefing,
            Playing,
            Results
        }

        /// <summary>Passers-by spawn just beyond this x and are removed past it.</summary>
        public const float StreetHalfWidth = 10.5f;
        public const float StreetMinY = -0.6f;
        public const float StreetMaxY = 3.4f;

        [Tooltip("Real seconds per set (the permit's time slot).")]
        public float setDuration = 60f;

        public Phase CurrentPhase { get; private set; } = Phase.ChooseStyle;
        public bool IsPlaying => CurrentPhase == Phase.Playing;
        public float TimeLeft { get; private set; }

        // This set's tally.
        public int SetTips { get; private set; }
        public int SetNewFans { get; private set; }
        public int SetListeners { get; private set; }
        public int SetLikedIt { get; private set; }
        public int SetWalkedAway { get; private set; }
        public int SetPassedBy { get; private set; }

        public Venue CurrentVenue => Venue.All[Mathf.Clamp(Career.VenueIndex, 0, Venue.All.Length - 1)];
        public string LocationName => CurrentVenue.Name;
        /// <summary>Dusk look from 6pm, following the in-game clock.</summary>
        public bool IsEvening => GameClock.IsEvening;

        /// <summary>The permit's time slot: the next hour from now.</summary>
        public string PermitSlot => $"{GameClock.Format(_setStartMinute)} - {GameClock.Format(_setStartMinute + GameClock.SetMinutes)}";

        int _setStartMinute => IsPlaying ? _playingStartMinute : GameClock.MinuteOfDay;
        int _playingStartMinute;

        /// <summary>In-game clock shown during the set, e.g. "12:35".</summary>
        public string Clock
        {
            get
            {
                if (!IsPlaying) return GameClock.TimeText;
                float elapsed01 = 1f - Mathf.Clamp01(TimeLeft / setDuration);
                return GameClock.Format(_playingStartMinute + Mathf.FloorToInt(elapsed01 * GameClock.SetMinutes));
            }
        }

        /// <summary>Is this venue open long enough for a set if we went there now (including travel)?</summary>
        public bool CanPlayAt(int venueIndex)
        {
            var venue = Venue.All[venueIndex];
            if (!venue.IsOpen(Career.Fans)) return false;
            int travel = venueIndex == Career.VenueIndex ? 0 : GameClock.TravelMinutes;
            int start = GameClock.Minutes + travel;
            int weekday = (start / GameClock.MinutesPerDay) % 7;
            return venue.IsOpenFor(weekday, start % GameClock.MinutesPerDay, GameClock.SetMinutes);
        }

        public bool NeedsTravel(int venueIndex) => venueIndex != Career.VenueIndex;

        /// <summary>Kill an hour before the next gig.</summary>
        public void WaitAnHour()
        {
            if (GameClock.Hour >= GameClock.BedtimeHour) return;
            GameClock.Advance(60);
            RefreshTimeOfDay();
        }

        /// <summary>Head home, sleep, and start again the next morning.</summary>
        public void GoHomeAndSleep()
        {
            GameClock.SleepUntilMorning();
            RefreshTimeOfDay();
        }

        void RefreshTimeOfDay()
        {
            if (_scene != null) _scene.ApplyTimeOfDay(IsEvening);
        }

        Busker _busker;
        VenueScene _scene;
        UnityEngine.Rendering.Universal.Light2D _globalLight;
        Vector3 _buskerPosition;
        float _spawnTimer;

        public void Init(Busker busker, UnityEngine.Rendering.Universal.Light2D globalLight, Vector3 buskerPosition)
        {
            _busker = busker;
            _globalLight = globalLight;
            _buskerPosition = buskerPosition;
            LoadVenue(CurrentVenue);
            if (Career.HasChosenStartingGenre) CurrentPhase = Phase.Map;
            else PreviewStyle(Genre.Folk);
        }

        /// <summary>Builds the busking spot for a venue, replacing the previous one.</summary>
        void LoadVenue(Venue venue)
        {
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
            var venue = Venue.All[index];
            if (!CanPlayAt(index)) return;
            if (NeedsTravel(index)) GameClock.Advance(GameClock.TravelMinutes);
            Career.VenueIndex = index;
            ClearStreet();
            _busker.ClearCoins();
            LoadVenue(venue);
            CurrentPhase = Phase.Briefing;
        }

        public void ShowMap()
        {
            CurrentPhase = Phase.Map;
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

        public Genre PreviewGenre { get; private set; } = Genre.Folk;

        /// <summary>Locks in the style the busker knows at the start.</summary>
        public void ChooseStartingStyle(Genre genre)
        {
            Career.ChooseStartingGenre(genre);
            _busker.SetGenre(genre);
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetPlaying(false);
            CurrentPhase = Phase.Map;
        }

        public void StartSet()
        {
            ClearStreet();
            SetTips = SetNewFans = SetListeners = SetLikedIt = SetWalkedAway = SetPassedBy = 0;
            TimeLeft = setDuration;
            _playingStartMinute = GameClock.MinuteOfDay;
            _busker.ClearCoins();
            _spawnTimer = 0.5f;
            CurrentPhase = Phase.Playing;
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetPlaying(true);
        }

        void EndSet()
        {
            CurrentPhase = Phase.Results;
            Career.SetsPlayed++;
            GameClock.Advance(GameClock.SetMinutes);
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetPlaying(false);
            ClearStreet();
        }


        void Update()
        {
            FloatingText.Tick(Time.deltaTime);
            if (!IsPlaying) return;

            TimeLeft -= Time.deltaTime;
            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                EndSet();
                return;
            }

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                int groupSize = SpawnGroup();
                // Busier as the slot goes on, and a little busier each set.
                float progress = 1f - TimeLeft / setDuration;
                float interval = Mathf.Lerp(1.6f, 0.75f, progress) / (1f + 0.08f * Career.SetsPlayed) / (CurrentVenue.SpawnMultiplier * CurrentVenue.CrowdAt(GameClock.Hour));
                // Bigger groups mean a longer gap before the next, so the street doesn't flood.
                _spawnTimer = interval * Random.Range(0.7f, 1.3f) * (1f + 0.6f * (groupSize - 1));
            }
        }

        /// <summary>Chance that each extra group member shares the group's favourite style.</summary>
        const float GroupSharedTasteChance = 0.75f;

        /// <summary>
        /// Spawns a group of 1-4 people walking together. Groups tend to share a taste in music:
        /// one roll sets the group's style, and each member usually has it too.
        /// Returns the group size.
        /// </summary>
        int SpawnGroup()
        {
            var venue = CurrentVenue;
            // Mostly singles and pairs, sometimes threes and fours.
            float r = Random.value;
            int size = r < 0.4f ? 1 : r < 0.72f ? 2 : r < 0.9f ? 3 : 4;

            float dir = Random.value < 0.5f ? 1f : -1f;
            float laneY = Random.Range(StreetMinY + 0.6f, StreetMaxY - 0.6f);
            int set = Career.SetsPlayed;
            float speed = Random.Range(1.3f, 2.3f) * venue.SpeedMultiplier; // the group walks together
            Genre groupGenre = venue.RollPreferredGenre();
            var group = new PasserBy.Group();

            for (int i = 0; i < size; i++)
            {
                // Bunched up: side by side in two rows, a little apart along the street.
                float back = (i / 2) * 0.75f + Random.Range(0f, 0.2f);
                float side = (i % 2 == 0 ? -0.3f : 0.3f) * (size > 1 ? 1f : 0f) + Random.Range(-0.1f, 0.1f);
                var pos = new Vector3(-dir * (StreetHalfWidth + back), Mathf.Clamp(laneY + side, StreetMinY + 0.2f, StreetMaxY - 0.2f), 0f);

                Genre genre = i == 0 || Random.value < GroupSharedTasteChance ? groupGenre : venue.RollPreferredGenre();
                float resistance = Random.Range(18f, 30f) * (1f + 0.35f * set);
                int tip = Mathf.Max(1, Mathf.RoundToInt((Random.Range(1, 4) + set) * venue.TipMultiplier));
                PasserBy.Spawn(_busker, this, pos, dir, resistance, speed * Random.Range(0.97f, 1.03f), tip, genre, group);
            }
            return size;
        }

        void ClearStreet()
        {
            foreach (var p in PasserBy.All.ToArray())
                if (p != null) Destroy(p.gameObject);
            // Notes in flight destroy themselves once their target is gone.
            FloatingText.Clear();
        }

        // Called by passers-by.
        public void OnDefeated(int tip, bool becameFan, bool likedGenre)
        {
            _busker.AddCoin();
            SetTips += tip;
            Career.Cash += tip;
            SetListeners++;
            if (likedGenre) SetLikedIt++;
            if (becameFan)
            {
                SetNewFans++;
                Career.Fans++;
            }
        }

        public void OnWalkedAway() => SetWalkedAway++;

        /// <summary>Extra tip from a listener who enjoyed their favourite style.</summary>
        public void OnBonusTip(int tip)
        {
            if (!IsPlaying) return;
            SetTips += tip;
            Career.Cash += tip;
            _busker.AddCoin();
        }
        public void OnPassedBy() => SetPassedBy++;
    }
}
