namespace MusicWorld.Core
{
    /// <summary>
    /// The busker's health, 0..100. Going hungry (worst of all, starving), being very sleepy and playing while worn
    /// out wear it down; sleep, rest and a hot meal build it back up, and so does an hour awake when you're fed and
    /// rested. Below 50 you're unwell (powers down a little); below 20 you're too ill to play or work.
    /// </summary>
    public static partial class Career
    {
        public const float MaxHealth = 100f;
        public const float UnwellHealth = 50f, UnwellPowerFactor = 0.9f;
        public const float TooIllHealth = 20f;
        public const float HealthPerHourAsleep = 3f, HealthPerRest = 2f, HealthPerHotMeal = 3f, WornOutSetHealth = 5f;

        public static float Health = MaxHealth;
        public static int HealthShown => UnityEngine.Mathf.RoundToInt(Health);
        public static bool Unwell => Health < UnwellHealth;
        public static bool TooIll => Health < TooIllHealth;
        public static float HealthFactor => Unwell ? UnwellPowerFactor : 1f;

        /// <summary>Health or happiness below this and the busker retires: game over.</summary>
        public const float RetireBelow = 5f;
        public static bool RetiredFromIllHealth => Health < RetireBelow;
        public static bool RetiredUnhappy => Happiness < RetireBelow;
        public static bool Retired => RetiredFromIllHealth || RetiredUnhappy;
        /// <summary>Close to retiring (under 15 on either bar): worth a warning.</summary>
        public static bool NearRetiring => !Retired && (Health < 15f || Happiness < 15f);

        public static void ChangeHealth(float delta) => Health = UnityEngine.Mathf.Clamp(Health + delta, 0f, MaxHealth);

        public const float StarvingHealthDrop = 5f, HungryHealthDrop = 2f, TiredHealthDrop = 1f, SleepyHealthDrop = 2f;

        /// <summary>How much health an hour awake costs as things are: low food (worst when starving), low energy (unless
        /// it's spent resting) and being very sleepy add up.</summary>
        public static float HealthDrop(bool resting = false) =>
            (Starving ? StarvingHealthDrop : Hungry ? HungryHealthDrop : 0f) + (LowEnergy && !resting ? TiredHealthDrop : 0f) + (Sleepy ? SleepyHealthDrop : 0f);

        /// <summary>An hour awake: anything wearing you down hurts; fed, rested and alert, you mend (+0.5).</summary>
        static void HealthHour(bool resting)
        {
            float drop = HealthDrop(resting);
            ChangeHealth(drop > 0f ? -drop : 0.5f);
        }
    }
}
