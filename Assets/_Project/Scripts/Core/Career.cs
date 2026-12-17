using System.Collections.Generic;
using MusicWorld.Music;

namespace MusicWorld.Core
{
    /// <summary>
    /// Everything that carries over between sets: cash, fans and upgrades.
    /// Lives in memory only for the prototype (resets when Play mode stops).
    /// </summary>
    public static class Career
    {
        public static int Cash;
        public static int Fans;
        public static int SetsPlayed;

        static readonly Dictionary<UpgradeId, int> Levels = new Dictionary<UpgradeId, int>();

        public static readonly (string name, int fansNeeded)[] Venues =
        {
            ("Market Square", 0),
            ("Station Underpass", 10),
            ("Park Bandstand", 25),
            ("Riverside Pub", 50),
        };

        public static int Level(UpgradeId id)
        {
            return Levels.TryGetValue(id, out var level) ? level : 0;
        }

        public static bool TryBuy(UpgradeDef def)
        {
            int level = Level(def.Id);
            if (level >= def.MaxLevel) return false;
            int cost = def.CostForLevel(level);
            if (Cash < cost) return false;
            Cash -= cost;
            Levels[def.Id] = level + 1;
            return true;
        }

        public static void Reset()
        {
            Cash = 0;
            Fans = 0;
            SetsPlayed = 0;
            Levels.Clear();
        }
    }
}
