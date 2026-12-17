using MusicWorld.Music;
using MusicWorld.Player;
using MusicWorld.UI;
using MusicWorld.World;
using UnityEngine;

namespace MusicWorld.Core
{
    /// <summary>
    /// Runs one busking set: the permit's time slot, spawning passers-by and the tally.
    /// Flow: Briefing (read permit, buy upgrades) -> Playing (timed set) -> Results -> Briefing...
    /// </summary>
    public class BuskingSession : MonoBehaviour
    {
        public enum Phase
        {
            ChooseStyle,
            Briefing,
            Playing,
            Results
        }

        /// <summary>Passers-by spawn just beyond this x and are removed past it.</summary>
        public const float StreetHalfWidth = 10.5f;
        public const float StreetMinY = -0.6f;
        public const float StreetMaxY = 3.4f;

        static readonly string[] Days = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };

        [Tooltip("Real seconds per set (the permit's time slot).")]
        public float setDuration = 60f;
        public int middayStartHour = 12;
        public int eveningStartHour = 18;
        public int permitLengthHours = 1;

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

        public string LocationName => Career.Venues[0].name;
        public string DayName => Days[Career.SetsPlayed % Days.Length];
        /// <summary>Permits alternate between a midday slot and an evening slot (dusk).</summary>
        public bool IsEvening => Career.SetsPlayed % 2 == 1;
        public int StartHour => IsEvening ? eveningStartHour : middayStartHour;
        public string TimeOfDayName => IsEvening ? "Evening" : "Midday";
        public string PermitSlot => $"{StartHour:00}:00 - {StartHour + permitLengthHours:00}:00";

        /// <summary>In-game clock shown during the set, e.g. "12:35".</summary>
        public string Clock
        {
            get
            {
                float elapsed01 = 1f - Mathf.Clamp01(TimeLeft / setDuration);
                int minutes = Mathf.FloorToInt(elapsed01 * permitLengthHours * 60f);
                return $"{StartHour + minutes / 60:00}:{minutes % 60:00}";
            }
        }

        Busker _busker;
        MarketSquare _square;
        float _spawnTimer;

        public void Init(Busker busker, MarketSquare square)
        {
            _busker = busker;
            _square = square;
            _square.ApplyTimeOfDay(IsEvening);
            if (Career.HasChosenStartingGenre) CurrentPhase = Phase.Briefing;
            else PreviewStyle(Genre.Folk);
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
            CurrentPhase = Phase.Briefing;
        }

        public void StartSet()
        {
            ClearStreet();
            SetTips = SetNewFans = SetListeners = SetLikedIt = SetWalkedAway = SetPassedBy = 0;
            TimeLeft = setDuration;
            _busker.ClearCoins();
            _spawnTimer = 0.5f;
            CurrentPhase = Phase.Playing;
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetPlaying(true);
        }

        void EndSet()
        {
            CurrentPhase = Phase.Results;
            Career.SetsPlayed++;
            if (GuitarSynth.Instance != null) GuitarSynth.Instance.SetPlaying(false);
            ClearStreet();
        }

        public void BackToBriefing()
        {
            CurrentPhase = Phase.Briefing;
            // Show the next permit's time of day while planning.
            _square.ApplyTimeOfDay(IsEvening);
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
                SpawnPasserBy();
                // Busier as the slot goes on, and a little busier each set.
                float progress = 1f - TimeLeft / setDuration;
                float interval = Mathf.Lerp(1.6f, 0.75f, progress) / (1f + 0.08f * Career.SetsPlayed);
                _spawnTimer = interval * Random.Range(0.7f, 1.3f);
            }
        }

        void SpawnPasserBy()
        {
            float dir = Random.value < 0.5f ? 1f : -1f;
            var pos = new Vector3(-dir * StreetHalfWidth, Random.Range(StreetMinY + 0.3f, StreetMaxY - 0.3f), 0f);
            int set = Career.SetsPlayed;
            float resistance = Random.Range(18f, 30f) * (1f + 0.35f * set);
            float speed = Random.Range(1.3f, 2.3f);
            int tip = Random.Range(1, 4) + set;
            PasserBy.Spawn(_busker, this, pos, dir, resistance, speed, tip);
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
