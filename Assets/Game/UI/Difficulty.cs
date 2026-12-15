using UnityEngine;

namespace CombatGods
{
    /// <summary>Chosen on the opening screen. It only changes how hard enemies hit the player.</summary>
    public static class Difficulty
    {
        public enum Level { Easy, Normal, Hard }

        public static Level Current { get; private set; } = Level.Normal;

        /// <summary>Multiplies the damage the player takes. Normal is the game's original balance.</summary>
        public static float DamageTaken => Current == Level.Easy ? 0.65f : Current == Level.Normal ? 1f : 1.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => Current = Level.Normal;

        public static void Choose(Level level)
        {
            Current = level;
            foreach (var combat in Object.FindObjectsByType<PlayerCombat>(FindObjectsSortMode.None))
                combat.ApplyDifficulty();
        }
    }
}
