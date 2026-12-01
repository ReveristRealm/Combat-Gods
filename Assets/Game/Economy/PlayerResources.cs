using System;
using UnityEngine;

namespace CombatGods
{
    public enum ResourceType { Wood, Stone, MonsterPart }

    /// <summary>
    /// The team's shared resource counts. A small stand-in until a real economy system exists:
    /// read with Get, change with Add / Take, and listen to Changed to update a HUD.
    /// </summary>
    public static class PlayerResources
    {
        public const int StartingWood = 20, StartingStone = 20;

        static readonly int[] amounts = new int[3];
        public static event Action Changed;

        static PlayerResources() { Reset(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() // domain reload is off in this project, so counts are reset by hand on Play
        {
            amounts[(int)ResourceType.Wood] = StartingWood;
            amounts[(int)ResourceType.Stone] = StartingStone;
            amounts[(int)ResourceType.MonsterPart] = 0;
            Changed = null;
        }

        public static int Get(ResourceType type) => amounts[(int)type];

        public static void Add(ResourceType type, int amount)
        {
            if (amount <= 0) return;
            amounts[(int)type] += amount;
            Changed?.Invoke();
        }

        /// <summary>Removes up to the amount (never below zero) and returns how much was actually taken.</summary>
        public static int Take(ResourceType type, int amount)
        {
            int taken = Mathf.Clamp(amount, 0, amounts[(int)type]);
            if (taken == 0) return 0;
            amounts[(int)type] -= taken;
            Changed?.Invoke();
            return taken;
        }
    }
}
