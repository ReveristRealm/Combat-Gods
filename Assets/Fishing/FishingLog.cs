using System.Collections.Generic;

namespace CombatGods
{
    /// <summary>
    /// Session fishing records and the shared inventory of edible items. The Moonfin check is how the
    /// Stillmere night bell (the Fox's blessing) can ask whether the rite is done.
    /// </summary>
    public static class FishingLog
    {
        static readonly Dictionary<string, int> counts = new Dictionary<string, int>();

        static readonly List<(string Name, float Heal, bool IsFish)> bag = new List<(string, float, bool)>();

        public static int StoredFood => bag.Count;
        public static int StoredFish { get; private set; }
        public static string NextFishName => bag.Find(item => item.IsFish).Name ?? "";
        public static float NextFishHeal => bag.Find(item => item.IsFish).Heal;

        public static int InventoryVersion { get; private set; }

        public static void GetInventory(Dictionary<(string Name, float Heal), int> stacks)
        {
            stacks.Clear();
            foreach (var item in bag)
            {
                var key = (item.Name, item.Heal);
                stacks.TryGetValue(key, out int count);
                stacks[key] = count + 1;
            }
        }

        public static void Store(string name, float heal) => StoreItem(name, heal, true);
        public static void StoreFood(string name, float heal) => StoreItem(name, heal, false);

        static void StoreItem(string name, float heal, bool isFish)
        {
            if (heal <= 0f || float.IsNaN(heal) || float.IsInfinity(heal)) return;
            bag.Add((name, heal, isFish));
            if (isFish) StoredFish++;
            InventoryVersion++;
        }

        public static bool TryEat(Health health, bool latest = false)
            => TryEatAt(health, latest ? bag.FindLastIndex(item => item.IsFish) : bag.FindIndex(item => item.IsFish));

        public static bool TryEatStack(Health health, (string Name, float Heal) food)
            => TryEatAt(health, bag.FindIndex(item => item.Name == food.Name && item.Heal == food.Heal));

        static bool TryEatAt(Health health, int index)
        {
            if (!health || health.IsDead || index < 0 || index >= bag.Count ||
                UnityEngine.Time.timeScale <= 0f || PauseMenuManager.IsPaused)
                return false;

            float before = health.Current;
            if (before >= health.maxHealth) return false;
            health.Heal(bag[index].Heal);
            if (health.Current <= before) return false;
            if (bag[index].IsFish) StoredFish--;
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
        static void Reset() { counts.Clear(); bag.Clear(); StoredFish = 0; Total = 0; InventoryVersion = 0; }
    }
}
