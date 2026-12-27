using System.Collections.Generic;
using System.Linq;
using MusicWorld.Music;

namespace MusicWorld.Core
{
    /// <summary>
    /// Everything that carries over between sets: cash, fans and upgrades.
    /// Lives in memory only for the prototype (resets when Play mode stops).
    /// </summary>
    public static partial class Career
    {
        public static decimal Cash = StartingCash; // pounds and pence (see Money)
        public static int Fans;
        public static int SetsPlayed;

        /// <summary>Powers are bought per style: each style has its own skill tree.</summary>
        static readonly Dictionary<(Genre, UpgradeId), int> Levels = new Dictionary<(Genre, UpgradeId), int>();

        /// <summary>
        /// The busker knows one style, picked by the player at the start; lessons teach the others.
        /// Folk is the fallback until a choice is made.
        /// </summary>
        static readonly HashSet<Genre> KnownGenres = new HashSet<Genre> { Genre.Folk };

        public static bool HasChosenStartingGenre { get; private set; }
        public static Genre StartingGenre { get; private set; } = Genre.Folk;

        public static bool Knows(Genre genre) => KnownGenres.Contains(genre);

        public static void ChooseStartingGenre(Genre genre)
        {
            StartingGenre = genre;
            HasChosenStartingGenre = true;
            KnownGenres.Clear();
            KnownGenres.Add(genre);
        }

        /// <summary>Cost and fans needed for the next style to learn (null once all are known).</summary>
        public static (int cost, int fans)? NextLessonPrice()
        {
            int tier = KnownGenres.Count - 1;
            if (tier < 0 || tier >= GenreLesson.Tiers.Length) return null;
            return GenreLesson.Tiers[tier];
        }

        public static bool TryLearn(GenreLesson lesson)
        {
            var price = NextLessonPrice();
            if (Knows(lesson.Genre) || price == null) return false;
            if (Cash < price.Value.cost || Fans < price.Value.fans) return false;
            Cash -= price.Value.cost;
            KnownGenres.Add(lesson.Genre);
            AddHeroXp(HeroLessonXp);
            return true;
        }

        // ---------- Style skill levels ----------
        // Each known style has experience. Playing it earns experience; lessons at home earn more, faster.

        static readonly Dictionary<Genre, float> GenreXp = new Dictionary<Genre, float>();
        public const int MaxGenreLevel = 20;
        /// <summary>Experience for playing a set right to the end (not when the police stop it).</summary>
        public const float SetCompleteXp = 10f;
        /// <summary>Experience each time a note (or bomb, chain or power) hits a passer-by.</summary>
        public const float HitXp = 1f;
        /// <summary>Experience for winning a passer-by over (their bar runs out).</summary>
        public const float DefeatXp = 2f;
        /// <summary>Experience when a passer-by you win over becomes a fan (on top of DefeatXp).</summary>
        public const float FanXp = 3f;
        /// <summary>Experience to go from this level to the next: every level needs more than the one before
        /// (160, 260, 400, 580, 800 ... 2500 for Lv 10 to 11 ... 8080 for Lv 19 to 20; about 59,000 in all).</summary>
        public static float XpToNext(int level)
        {
            int k = UnityEngine.Mathf.Max(0, level - 1);
            return 2f * (80f + 40f * k + 10f * k * k);
        }

        /// <summary>Experience from one lesson (an hour at home): more than a set's worth, and it keeps pace with the level.</summary>
        public static float LessonXp(Genre genre) => UnityEngine.Mathf.Max(100f, UnityEngine.Mathf.Round(XpToNext(UnityEngine.Mathf.Max(1, GenreLevel(genre))) * 0.6f));

        /// <summary>The busker's best style level: upgrades unlock as this goes up.</summary>
        public static int BestGenreLevel
        {
            get
            {
                int best = 0;
                foreach (var g in Genres.All) best = UnityEngine.Mathf.Max(best, GenreLevel(g));
                return best;
            }
        }

        public static float Xp(Genre genre) => GenreXp.TryGetValue(genre, out var xp) ? xp : 0f;

        /// <summary>0 if the style isn't known yet; otherwise 1..MaxGenreLevel.</summary>
        public static int GenreLevel(Genre genre)
        {
            if (!Knows(genre)) return 0;
            float xp = Xp(genre);
            int level = 1;
            while (level < MaxGenreLevel && xp >= XpToNext(level))
            {
                xp -= XpToNext(level);
                level++;
            }
            return level;
        }

        /// <summary>Progress into the current level: (experience so far, experience needed). Needed is 0 at max level.</summary>
        public static (float have, float need) GenreProgress(Genre genre)
        {
            float xp = Xp(genre);
            int level = 1;
            while (level < MaxGenreLevel && xp >= XpToNext(level))
            {
                xp -= XpToNext(level);
                level++;
            }
            return level >= MaxGenreLevel ? (0f, 0f) : (xp, XpToNext(level));
        }

        /// <summary>Adds experience to a known style; returns how many levels it went up.</summary>
        public static int AddGenreXp(Genre genre, float xp)
        {
            if (!Knows(genre) || GenreLevel(genre) >= MaxGenreLevel) return 0;
            int before = GenreLevel(genre);
            GenreXp[genre] = Xp(genre) + xp;
            return GenreLevel(genre) - before;
        }

        // These two only count while StyleBonuses is on: the hero's attributes (Attributes.cs) do this job now.
        /// <summary>Each level above 1 makes that style hit 5% harder (and play 5% faster: GenreSpeedMultiplier).</summary>
        /// Drums grow a little slower (+3% a level): their bombs hit groups, so they'd race ahead later on.
        public static float GenreDamageMultiplier(Genre genre) => 1f + (Instrument == Instrument.Drums ? 0.03f : 0.05f) * UnityEngine.Mathf.Max(0, GenreLevel(genre) - 1);

        /// <summary>Each level above 1 makes that style play 5% faster (more notes or bombs a second), so every level
        /// counts even when it doesn't save a hit.</summary>
        public static float GenreSpeedMultiplier(Genre genre) => 1f + 0.05f * UnityEngine.Mathf.Max(0, GenreLevel(genre) - 1);

        /// <summary>Price of a lesson in a style you already know; goes up with your level.</summary>
        public static int LessonPrice(Genre genre) => 50 + 25 * GenreLevel(genre);

        /// <summary>A lesson in a known style: costs money, gives a chunk of experience in the style (until it's mastered) and to the hero. (The hour is spent by the caller.)</summary>
        public static bool TryTakeLesson(Genre genre)
        {
            if (!Knows(genre) || Cash < LessonPrice(genre)) return false;
            float xp = LessonXp(genre);
            Cash -= LessonPrice(genre);
            AddGenreXp(genre, xp);
            AddHeroXp(HeroLessonXp);
            return true;
        }

        /// <summary>Experience from an hour's practice session at home: half a lesson's worth, but free.</summary>
        public static float PracticeXp(Genre genre) => UnityEngine.Mathf.Round(LessonXp(genre) * 0.5f);
        /// <summary>Energy an hour's practice uses.</summary>
        public static float PracticeEnergy => 10f * SleepyDrain;

        /// <summary>A practice session in a known style: free, tires you a little, gives some experience in the style (until it's mastered) and to the hero. (The hour is spent by the caller.)</summary>
        public static bool TryPractise(Genre genre)
        {
            if (!Knows(genre) || TooTiredToPractise) return false;
            Energy -= PracticeEnergy;
            AddGenreXp(genre, PracticeXp(genre));
            AddHeroXp(HeroPracticeXp);
            return true;
        }

        /// <summary>Index into Venue.All of where the next permit is for.</summary>
        public static int VenueIndex;

        /// <summary>Where the busker is: a venue index, or Home / AtTownHall / AtJobCentre / AtMusicStore.</summary>
        public const int Home = -2;
        public const int AtTownHall = -1;
        public const int AtJobCentre = -3;
        public const int AtMusicStore = -4;

        /// <summary>Workplaces have location ids from -10 down: job 0 is -10, job 1 is -11, and so on.</summary>
        public const int FirstWorkplace = -10;
        public static int WorkplaceLocation(int jobId) => FirstWorkplace - jobId;
        public static bool IsWorkplace(int location) => location <= FirstWorkplace;
        public static int WorkplaceJob(int location) => FirstWorkplace - location;

        /// <summary>Jobs the busker has been hired for (ids into JobCentre.All).</summary>
        public static readonly List<int> Jobs = new List<int>();
        /// <summary>Job id -> the day its last shift was worked (one shift a day).</summary>
        public static readonly Dictionary<int, int> ShiftWorkedDay = new Dictionary<int, int>();
        public static bool HasJob(int jobId) => Jobs.Contains(jobId);
        public static bool WorkedShiftToday(int jobId) => ShiftWorkedDay.TryGetValue(jobId, out int d) && d == GameClock.DayIndex;
        static int _location = Home;
        public static int Location
        {
            get => _location;
            set
            {
                if (value != _location && !HeroWalk.On) HeroLeaves();
                _location = value;
                HeroWalk = default;
                foreach (var m in Band) if (m.AwayAt == value && !m.Walk.On) m.Away = false; // the band members who are there join them
            }
        }

        /// <summary>Permits bought at the Town Hall and not used yet.</summary>
        /// <summary>A fine ticket from the police: pay it at the Town Hall within FineDays.</summary>
        public sealed class Fine
        {
            public int Base;         // the fine as given
            public int Day;          // the day it was given
            /// <summary>What's owed now: the fine plus £1 for every day it's gone unpaid past the deadline.</summary>
            public int Amount => Base + LateFee;
            public int LateFee => Overdue ? (GameClock.DayIndex - DueDay) * LateFeePerDay : 0;
            public string Venue;
            public int DueDay => Day + FineDays; // pay by the end of this day
            public bool Overdue => GameClock.DayIndex > DueDay;
            public int DaysLeft => DueDay - GameClock.DayIndex;
        }
        public const int FineDays = 7;
        /// <summary>An overdue fine goes up by this much each day.</summary>
        public const int LateFeePerDay = 1;
        /// <summary>Unpaid fines, oldest first.</summary>
        public static readonly List<Fine> Fines = new List<Fine>();
        public static int FinesOwed => Fines.Sum(f => f.Amount);
        public static bool HasOverdueFine => Fines.Any(f => f.Overdue);
        public static bool CanPay(Fine fine) => Cash >= fine.Amount;
        public static bool CanPayAllFines => Cash >= FinesOwed;

        /// <summary>Pay one fine, late fee and all. False if there isn't the cash.</summary>
        public static bool PayFine(Fine fine)
        {
            if (!Fines.Contains(fine) || !CanPay(fine)) return false;
            Cash -= fine.Amount;
            Fines.Remove(fine);
            return true;
        }

        /// <summary>Pay the lot at once. False if there isn't the cash for all of them.</summary>
        public static bool PayAllFines()
        {
            if (Fines.Count == 0 || !CanPayAllFines) return false;
            Cash -= FinesOwed;
            Fines.Clear();
            return true;
        }

        /// <summary>The hero's inventory, instruments too: names of what they carry, in InventorySlots slots.</summary>
        public static readonly List<string> Inventory = new List<string>();
        public const int InventorySlots = 8;
        public static bool Owns(string item) => Inventory.Contains(item);
        /// <summary>Buy an item into the inventory (one of each, while there's a free slot).</summary>
        public static bool TryBuyItem(string item, int price)
        {
            if (Owns(item) || Cash < price || Inventory.Count >= InventorySlots) return false;
            Cash -= price;
            Inventory.Add(item);
            return true;
        }

        public static readonly List<World.Permit> Permits = new List<World.Permit>();

        /// <summary>Enough to buy a first permit.</summary>
        public const int StartingCash = 20;

        /// <summary>
        /// Test mode (a tick box on the start screen): the music store is free, a news reporter comes every set
        /// (until one is won over that day), the police patrol more often, and you start with TestModeCash extra.
        /// </summary>
        public static bool TestMode;
        /// <summary>Test mode starts you with this much cash.</summary>
        public const int TestModeCash = 1000;

        /// <summary>Test mode: £1000, every style known at the top level, every attribute at 100, and every upgrade maxed for every style.</summary>
        public static void GrantTestModeEverything()
        {
            Cash = TestModeCash;
            MaxHero();
            foreach (var g in Genres.All)
            {
                KnownGenres.Add(g);
                float xp = 0f;
                for (int level = 1; level < MaxGenreLevel; level++) xp += XpToNext(level);
                GenreXp[g] = xp;
                // Only Chain Chord comes levelled up, so it can be tried on its own; the other powers start at 0
                // and can still be unlocked with the style's skill points.
                foreach (var def in UpgradeDef.All)
                    Levels[(g, def.Id)] = def.Id == UpgradeId.ChainChord ? def.MaxLevel : 0;
                PointsSpent[g] = UpgradeDef.For(UpgradeId.ChainChord).MaxLevel;
            }
        }

        // Fatigue: each gig tires the busker out; resting at home brings the energy back.
        public const float MaxEnergy = 100f;
        /// <summary>Energy a full set uses up. You need this much to start one.</summary>
        public static float GigEnergyCost => BaseGigEnergyCost * StaminaEnergyAt(Attribute(HeroAttribute.Stamina)) * SleepyDrain;
        /// <summary>What a set uses for a new hero, before stamina brings it down.</summary>
        public const float BaseGigEnergyCost = 20f;
        /// <summary>Energy back from an hour's rest at home. A night's sleep fills it up.</summary>
        public const float NapEnergy = 35f;
        /// <summary>Resting for an hour anywhere but home (a bench, a doorway) gets back less energy than at home.</summary>
        public const float RestAwayEnergy = 20f;
        /// <summary>Energy an hour's rest gets back where you are now.</summary>
        public static float RestEnergyHere => RestEnergyAt(Location);
        public static float RestEnergyAt(int location) => location == Home ? NapEnergy : RestAwayEnergy;
        /// <summary>Below this the busker is worn out and strums more slowly.</summary>
        public const float TiredThreshold = 40f;
        public static bool LowEnergy => Energy < TiredThreshold;
        /// <summary>No practising of any kind (attributes, styles, songs) on low energy: rest first.</summary>
        public static bool TooTiredToPractise => LowEnergy;
        public static float Energy = MaxEnergy;
        /// <summary>You can still play with less than a set's worth of energy, just less well: only completely spent stops you.</summary>
        public const float MinGigEnergy = 5f;
        public static bool CanGig => Energy >= MinGigEnergy && !Starving && !TooIll;
        /// <summary>Playing with little energy left: powers weaken (down to WornOutPowerMin at 0 energy).</summary>
        public static bool WornOut => Energy < WornOutBelow;
        /// <summary>The same for every hero: stamina only changes how fast energy drains.</summary>
        public const float WornOutBelow = 20f;
        public const float WornOutPowerMin = 0.6f;
        public static float WornOutFactor => WornOut ? UnityEngine.Mathf.Lerp(WornOutPowerMin, 1f, Energy / WornOutBelow) : 1f;

        // Hunger: fullness drops as time passes (more while playing); food is bought with tips.
        public const float MaxFullness = 100f;
        /// <summary>Fullness lost per in-game hour awake.</summary>
        public const float HungerPerHour = 4f;
        /// <summary>Extra fullness a set uses up (playing is hungry work).</summary>
        public const float GigHunger = 6f;
        /// <summary>Fullness lost overnight.</summary>
        public const float NightHunger = 15f;
        /// <summary>Energy back per hour asleep (the same as a rest): from empty to full in about 3 hours.</summary>
        public const float SleepEnergyPerHour = NapEnergy;
        /// <summary>The longest a "sleep till rested" lasts (a good night).</summary>
        public const int MaxSleepMinutes = 8 * 60;

        /// <summary>
        /// How long a sleep until rested takes, in minutes (to the next quarter hour): until energy is full
        /// (quick) and the sleep pressure built up from being awake has drained (slow), up to a good night's 8 hours.
        /// </summary>
        public static int SleepMinutesToRested
        {
            get
            {
                float energyHours = Energy >= MaxEnergy ? 0f : (MaxEnergy - Energy) / SleepEnergyPerHour;
                float pressureHours = SleepPressure / PressurePerHourAsleep;
                float hours = UnityEngine.Mathf.Max(energyHours, UnityEngine.Mathf.Min(pressureHours, MaxSleepMinutes / 60f));
                return UnityEngine.Mathf.CeilToInt(hours * 4f - 0.001f) * 15;
            }
        }
        /// <summary>Below this the busker is hungry and plays more slowly.</summary>
        public const float HungryThreshold = 30f;
        public static float Fullness = MaxFullness;
        public static int FullnessShown => UnityEngine.Mathf.RoundToInt(Fullness);
        public static bool Hungry => Fullness < HungryThreshold;
        public static bool Starving => Fullness <= 0f;
        /// <summary>1 when fed; down to 0.75 when starving.</summary>
        public static float HungerFactor => Fullness >= HungryThreshold ? 1f : UnityEngine.Mathf.Lerp(0.75f, 1f, Fullness / HungryThreshold);
        /// <summary>Tiredness and hunger together: slows the strumming.</summary>
        public static float ConditionFactor => TiredFactor * HungerFactor;

        /// <summary>Walking costs energy and a little extra hunger (on top of the usual hunger as time passes).</summary>
        public const float WalkEnergyPerHour = 15f, WalkHungerPerHour = 4f;
        public static float WalkEnergyCost(int minutes) => WalkEnergyPerHour * minutes / 60f * SleepyDrain;
        public static float WalkHunger(int minutes) => WalkHungerPerHour * minutes / 60f;

        /// <summary>Food used up: more while very sleepy, unless they're asleep.</summary>
        public static void GetHungry(float amount, bool asleep = false) =>
            Fullness = UnityEngine.Mathf.Clamp(Fullness - amount * (asleep ? 1f : SleepyDrain), 0f, MaxFullness);

        /// <summary>Food you can buy: at home, and a snack from a kiosk at the venue.</summary>
        public sealed class Food
        {
            public string Name;
            public int Price;
            public float Fills;
            public int Minutes;
            public bool Hot; // a proper meal: better for happiness and health
        }

        public static readonly Food Sandwich = new Food { Name = "Sandwich", Price = 0, Fills = 25f, Minutes = 30 };
        public static readonly Food HotMeal = new Food { Name = "Hot meal", Price = 0, Fills = 60f, Minutes = 60, Hot = true };
        public static readonly Food Snack = new Food { Name = "Snack", Price = 2, Fills = 15f, Minutes = 0 };
        /// <summary>The Market Square's stalls: cheaper than anywhere else, and more to choose from.</summary>
        public static readonly Food[] MarketFoods =
        {
            new Food { Name = "Fruit", Price = 1, Fills = 10f, Minutes = 0 },
            new Food { Name = "Pastry", Price = 1, Fills = 15f, Minutes = 0 },
            new Food { Name = "Market roll", Price = 2, Fills = 25f, Minutes = 0 },
            new Food { Name = "Hot pie", Price = 5, Fills = 50f, Minutes = 20, Hot = true },
        };

        public static bool CanBuy(Food food) => Cash >= food.Price && Fullness < MaxFullness;

        public static bool TryEat(Food food)
        {
            if (!CanBuy(food)) return false;
            Cash -= food.Price;
            // The food first, then the time it takes, sitting down: the meal's never lost to going hungry while eating it.
            Fullness = UnityEngine.Mathf.Min(MaxFullness, Fullness + food.Fills);
            bool everyone = food == Sandwich || food == HotMeal; // at home there's enough for the band too
            if (everyone) foreach (var m in Band) if (!m.Away) m.Eat(food);
            if (food.Minutes > 0) GameClock.Advance(food.Minutes, true);
            if (everyone) foreach (var m in Band) if (!m.Away) m.Enjoyed(food);
            ChangeHappiness(food.Hot ? 6f : 2f); // a hot meal cheers you up more than a sandwich
            if (food.Hot) ChangeHealth(HealthPerHotMeal);
            return true;
        }
        public static int EnergyShown => UnityEngine.Mathf.RoundToInt(Energy);
        /// <summary>1 when fresh; down to 0.7 when exhausted (attacks come more slowly).</summary>
        public static float TiredFactor => Energy >= TiredThreshold ? 1f : UnityEngine.Mathf.Lerp(0.7f, 1f, Energy / TiredThreshold);

        // The busker. Everyone starts out at 18.
        public const int BuskerAge = 18;
        public static string BuskerName = "Sam";
        public static World.Gender BuskerGender = World.Gender.Male;

        /// <summary>
        /// A power's level in one style's skill tree. Every power can be had in every style, but each is
        /// bought separately: Power Chord for Rock once Rock is high enough, and again for Pop later.
        /// </summary>
        public static int Level(UpgradeId id, Genre genre)
        {
            // Powers and skills are switched off: only each instrument's main attack is left. Levels already
            // learned stay in the save (so old saves load, and they can come back), but count for nothing.
            if (PowersRemoved) return 0;
            return Levels.TryGetValue((genre, id), out var level) ? level : 0;
        }

        /// <summary>All powers and skill points are gone from the game for now (see Level and SkillPoints).</summary>
        public static readonly bool PowersRemoved = true;

        /// <summary>Can the next level of this power be bought for this style (level reached, not maxed)?</summary>
        public static bool CanUnlock(UpgradeDef def, Genre genre)
        {
            int level = Level(def.Id, genre);
            return Knows(genre) && level < def.MaxLevel && GenreLevel(genre) >= def.SkillNeededFor(level);
        }

        // Powers cost no money: each level a style gains gives it one skill point to spend in its tree.
        static readonly Dictionary<Genre, int> PointsSpent = new Dictionary<Genre, int>();

        /// <summary>Unspent skill points for a style: one per level above 1, minus what's been spent.</summary>
        public static int SkillPoints(Genre genre)
        {
            if (PowersRemoved) return 0;
            int earned = UnityEngine.Mathf.Max(0, GenreLevel(genre) - 1);
            return earned - (PointsSpent.TryGetValue(genre, out var spent) ? spent : 0);
        }

        /// <summary>Unlocks the next level of a power for a style with one of its skill points.</summary>
        public static bool TryUnlock(UpgradeDef def, Genre genre)
        {
            if (!CanUnlock(def, genre) || SkillPoints(genre) < 1) return false;
            Levels[(genre, def.Id)] = Level(def.Id, genre) + 1;
            PointsSpent[genre] = (PointsSpent.TryGetValue(genre, out var spent) ? spent : 0) + 1;
            return true;
        }

        /// <summary>
        /// A power lesson at the music store: cheap to start, each level dearer than the last by £10 more each time:
        /// £10, £20, £40, £70, £110, £160, £220, £290.
        /// </summary>
        public static int PowerLessonPrice(UpgradeDef def, Genre genre)
        {
            int owned = Level(def.Id, genre);
            return 10 + 5 * owned * (owned + 1);
        }

        /// <summary>A newspaper story waiting to be read the morning after a reporter was won over.</summary>
        public static NewspaperArticle PendingArticle;
        /// <summary>The day a reporter was last won over (no more reporters come that day).</summary>
        public static int ReporterWonDay = -1;
        /// <summary>Stories already read, newest last.</summary>
        public static readonly List<NewspaperArticle> Clippings = new List<NewspaperArticle>();
        /// <summary>The paper comes out at this hour the morning after the set.</summary>
        public const int PaperOutHour = 6;
        public static bool HasNewspaperToRead => PendingArticle != null &&
            GameClock.Minutes >= (PendingArticle.Day + 1) * GameClock.MinutesPerDay + PaperOutHour * 60;

        /// <summary>The story in the news right now (the strongest still drawing a crowd), and how strongly; null if none.</summary>
        public static (NewspaperArticle article, float buzz) NewsBuzz
        {
            get
            {
                NewspaperArticle best = null;
                float most = 0f;
                foreach (var a in Clippings.Concat(PendingArticle != null ? new[] { PendingArticle } : new NewspaperArticle[0]))
                {
                    float b = a.BuzzOn(GameClock.DayIndex);
                    if (b > most) { most = b; best = a; }
                }
                return (best, most);
            }
        }

        public static void ReadNewspaper()
        {
            if (PendingArticle == null) return;
            Clippings.Add(PendingArticle);
            PendingArticle = null;
        }

        // ---- Sleepiness (a body clock) and grumpiness ----
        //
        // Sleepiness follows a natural sleep-wake cycle, made of two parts:
        //  - sleep pressure builds the longer you're awake and drains while you sleep;
        //  - the body clock (circadian rhythm) adds to it at night (sleepiest around 2-6am, with a smaller
        //    dip after lunch) and takes away from it in the early evening, when you're most alert.
        // High sleepiness risks the busker turning grumpy.

        /// <summary>Sleep pressure gained per hour awake, and lost per hour asleep.</summary>
        public const float PressurePerHourAwake = 1.5f, PressurePerHourAsleep = 3f;
        /// <summary>How much the body clock swings sleepiness up and down over the day.</summary>
        public const float BodyClockSwing = 10f, AfternoonDip = 4f;
        /// <summary>Sleep pressure and body clock are scaled up by this to make the 0..100 score (0 = not tired at all).</summary>
        public const float SleepinessScale = 1.5f;
        /// <summary>Above this sleepiness, each hour awake risks turning grumpy (more the sleepier you are).</summary>
        public const float GrumpyFrom = 60f;
        /// <summary>Chance each hour of turning grumpy when sleepiness is maxed out.</summary>
        public const float GrumpyChancePerHour = 0.3f;
        /// <summary>While grumpy, powers are multiplied by this (damage, strumming speed, crit chance).</summary>
        public const float GrumpyPowerFactor = 0.85f;
        /// <summary>A sleep at least this long shakes off the grumpiness.</summary>
        public const int GrumpyCureSleepMinutes = 60;

        /// <summary>0..100: builds while awake, drains while asleep.</summary>
        public static float SleepPressure = 0f;
        public static bool Grumpy;
        /// <summary>Set when the busker has just turned grumpy, so the screen can say so once.</summary>
        public static bool JustGotGrumpy;

        /// <summary>The body clock's push towards (+) or away from (-) sleep at a minute of the day.</summary>
        public static float BodyClock(float minuteOfDay)
        {
            float h = minuteOfDay / 60f;
            return BodyClockSwing * UnityEngine.Mathf.Cos(2f * UnityEngine.Mathf.PI * (h - 4f) / 24f)
                 + AfternoonDip * UnityEngine.Mathf.Cos(2f * UnityEngine.Mathf.PI * (h - 14f) / 12f);
        }

        public static float SleepinessWith(float pressure, float minuteOfDay) =>
            UnityEngine.Mathf.Clamp((pressure + BodyClock(minuteOfDay)) * SleepinessScale, 0f, 100f);

        /// <summary>How sleepy the busker is right now, 0..100.</summary>
        public static float Sleepiness => SleepinessWith(SleepPressure, GameClock.MinuteOfDay);
        public static int SleepinessShown => UnityEngine.Mathf.RoundToInt(Sleepiness);
        public static bool Sleepy => Sleepiness >= GrumpyFrom;
        /// <summary>Very sleepy, everything takes more out of you: energy and food are used up this many times as fast.</summary>
        public const float SleepyDrainFactor = 1.5f;
        public static float SleepyDrain => Sleepy ? SleepyDrainFactor : 1f;

        /// <summary>Asleep for a while: pressure drains, and a long enough sleep cures grumpiness.</summary>
        public static void RecordSleep(int start, int end)
        {
            if (end <= start) return;
            SleepPressure = UnityEngine.Mathf.Max(0f, SleepPressure - PressurePerHourAsleep * (end - start) / 60f);
            if (end - start >= GrumpyCureSleepMinutes) Grumpy = false;
            ChangeHealth(HealthPerHourAsleep * (end - start) / 60f);
        }

        /// <summary>Awake as time passes: pressure builds, and each hour while very sleepy there's a chance of turning grumpy.</summary>
        public static void OnTimePassed(int from, int to, bool resting = false)
        {
            int prev = from;
            for (int hour = from / 60 + 1; hour * 60 <= to; hour++)
            {
                SleepPressure = UnityEngine.Mathf.Min(100f, SleepPressure + PressurePerHourAwake * (hour * 60 - prev) / 60f);
                prev = hour * 60;
                HappinessHour(resting);
                HealthHour(resting);
                if (Grumpy) continue;
                float over = UnityEngine.Mathf.Clamp01((SleepinessWith(SleepPressure, prev % GameClock.MinutesPerDay) - GrumpyFrom) / (100f - GrumpyFrom));
                if (over > 0f && UnityEngine.Random.value < GrumpyChancePerHour * over)
                {
                    Grumpy = true;
                    JustGotGrumpy = true;
                }
            }
            SleepPressure = UnityEngine.Mathf.Min(100f, SleepPressure + PressurePerHourAwake * (to - prev) / 60f);
        }

        public static float GrumpyFactor => Grumpy ? GrumpyPowerFactor : 1f;

        /// <summary>What the hero is playing: picked at the start, and then any instrument they own.</summary>
        public static Instrument Instrument = Instrument.Guitar;

        /// <summary>The hero always owns what they play: it goes first in their equipment if it isn't there (a new game, or a save
        /// from before instruments were items).</summary>
        public static void OwnInstrument()
        {
            string item = Music.Instruments.ItemOf(Instrument);
            if (!Owns(item)) Inventory.Insert(0, item);
        }

        public static void Reset()
        {
            PendingArticle = null;
            ReporterWonDay = -1;
            Jobs.Clear();
            ShiftWorkedDay.Clear();
            Clippings.Clear();
            FanBook.Clear();
            System.Array.Clear(FansByLevel, 0, FansByLevel.Length);
            Songs.Clear();
            ResetBand();
            Inventory.Clear();
            Spots.Clear();
            Fines.Clear();
            Cash = StartingCash;
            Location = Home;
            Energy = MaxEnergy;
            Fullness = MaxFullness;
            Permits.Clear();
            Fans = 0;
            SetsPlayed = 0;
            VenueIndex = 0;
            GameClock.Reset();
            SleepPressure = 0f; // the game starts with the hero not tired at all (sleepiness 0)
            Grumpy = JustGotGrumpy = false;
            Happiness = StartingHappiness;
            Health = MaxHealth;
            ResetInspiration();
            BuskerName = "Sam";
            BuskerGender = World.Gender.Male;
            Levels.Clear();
            PointsSpent.Clear();
            GenreXp.Clear();
            ResetHero();
            KnownGenres.Clear();
            KnownGenres.Add(Genre.Folk);
            StartingGenre = Genre.Folk;
            HasChosenStartingGenre = false;
            Instrument = Instrument.Guitar;
        }
    }
}
