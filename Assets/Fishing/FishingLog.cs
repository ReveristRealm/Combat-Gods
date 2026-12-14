using System.Collections.Generic;

namespace CombatGods
{
    /// <summary>
    /// What the player has caught this play session. The Moonfin check is how the
    /// Stillmere night bell (the Fox's blessing) can ask whether the rite is done.
    /// </summary>
    public static class FishingLog
    {
        static readonly Dictionary<string, int> counts = new Dictionary<string, int>();

        static readonly List<(string Name, float Heal)> bag = new List<(string, float)>();

        public static int StoredFish => bag.Count;
        public static string NextFishName => bag.Count == 0 ? "" : bag[0].Name;
        public static float NextFishHeal => bag.Count == 0 ? 0f : bag[0].Heal;

        public static int InventoryVersion { get; private set; }

        public static void GetInventory(Dictionary<(string Name, float Heal), int> stacks)
        {
            stacks.Clear();
            foreach (var fish in bag)
            {
                stacks.TryGetValue(fish, out int count);
                stacks[fish] = count + 1;
            }
        }

        public static void Store(string name, float heal)
        {
            if (heal <= 0f || float.IsNaN(heal) || float.IsInfinity(heal)) return;
            bag.Add((name, heal));
            InventoryVersion++;
        }

        public static bool TryEat(Health health, bool latest = false)
            => TryEatAt(health, latest ? bag.Count - 1 : 0);

        public static bool TryEatStack(Health health, (string Name, float Heal) fish)
            => TryEatAt(health, bag.IndexOf(fish));

        static bool TryEatAt(Health health, int index)
        {
            if (!health || health.IsDead || index < 0 || index >= bag.Count ||
                UnityEngine.Time.timeScale <= 0f || PauseMenuManager.IsPaused)
                return false;

            float before = health.Current;
            if (before >= health.maxHealth) return false;
            health.Heal(bag[index].Heal);
            if (health.Current <= before) return false;
            bag.RemoveAt(index);
            InventoryVersion++;
            return true;
        }

        public static int Total { get; private set; }

        public static void Record(string fishName)
        {
            counts.TryGetValue(fishName, out int n);
            counts[fishName] = n + 1;
            Total++;
        }

        public static int Count(string fishName) => counts.TryGetValue(fishName, out int n) ? n : 0;
        public static bool HasCaught(string fishName) => Count(fishName) > 0;

        // Clear between Play sessions when domain reload is off.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { counts.Clear(); bag.Clear(); Total = 0; InventoryVersion = 0; }
    }
}
