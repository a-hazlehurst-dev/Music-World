namespace MusicWorld.Core
{
    /// <summary>
    /// The busker's happiness, 0..100. Good sets (listeners, fans, tips) and a hot meal lift it; hunger, grumpiness,
    /// very sleepy hours, fines and the police bring it down; otherwise it slowly settles back towards 60.
    /// Feeling low weakens the powers a little; feeling great gives them a small boost.
    /// </summary>
    public static partial class Career
    {
        public const float MaxHappiness = 100f, StartingHappiness = 70f, SettledHappiness = 60f;
        /// <summary>Below this the busker is feeling low: powers x LowPowerFactor.</summary>
        public const float LowHappiness = 30f, LowPowerFactor = 0.9f;
        /// <summary>At or above this the busker is in great spirits: powers x HappyPowerFactor.</summary>
        public const float HighHappiness = 75f, HappyPowerFactor = 1.05f;

        public static float Happiness = StartingHappiness;
        public static int HappinessShown => UnityEngine.Mathf.RoundToInt(Happiness);
        public static bool FeelingLow => Happiness < LowHappiness;
        public static bool InGreatSpirits => Happiness >= HighHappiness;
        public static float HappinessFactor => FeelingLow ? LowPowerFactor : InGreatSpirits ? HappyPowerFactor : 1f;
        public static string MoodText => FeelingLow ? "feeling low" : InGreatSpirits ? "in great spirits" : Happiness >= 50f ? "content" : "a bit flat";

        public static void ChangeHappiness(float delta) => Happiness = UnityEngine.Mathf.Clamp(Happiness + delta, 0f, MaxHappiness);

        /// <summary>An hour awake: hunger, grumpiness and being very sleepy wear you down; otherwise you settle back towards 60.</summary>
        static void HappinessHour()
        {
            float drop = (Hungry ? 2f : 0f) + (Grumpy ? 3f : 0f) + (Sleepy ? 1f : 0f);
            if (drop > 0f) ChangeHappiness(-drop);
            else Happiness = UnityEngine.Mathf.MoveTowards(Happiness, SettledHappiness, 1f);
        }

        /// <summary>How a set left you feeling: listeners, new fans and tips lift you, people walking off don't
        /// (between -15 and +20), and a fine or the police stopping you hurt on top.</summary>
        public static float SetHappiness(int listeners, int newFans, decimal tips, int walkedAway, bool fined, bool stoppedByPolice)
        {
            float d = UnityEngine.Mathf.Clamp(listeners * 0.5f + newFans * 3f + (float)tips * 0.25f - walkedAway * 0.5f, -15f, 20f);
            if (fined) d -= 8f;
            if (stoppedByPolice) d -= 10f;
            return d;
        }
    }
}
