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

        /// <summary>An hour awake: starving (-4), hungry (-1) and very sleepy (-1) hurt; fed and alert, you mend (+0.5).</summary>
        static void HealthHour()
        {
            float drop = (Starving ? 4f : Hungry ? 1f : 0f) + (Sleepy ? 1f : 0f);
            ChangeHealth(drop > 0f ? -drop : 0.5f);
        }
    }
}
