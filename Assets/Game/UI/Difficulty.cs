using UnityEngine;

namespace CombatGods
{
    /// <summary>Chosen on the opening screen. It changes how hard enemies hit the player, and how hard the player hits back.</summary>
    public static class Difficulty
    {
        public enum Level { Easy, Normal, Hard }

        public static Level Current { get; private set; } = Level.Normal;

        /// <summary>Multiplies the damage the player takes. Normal is the game's original balance.</summary>
        public static float DamageTaken => Current == Level.Easy ? 0.5f : Current == Level.Normal ? 1f : 1.2f;

        /// <summary>Multiplies the damage the player deals. Easy 2x, Normal 1.3x, Hard 1x.</summary>
        public static float DamageDealt => Current == Level.Easy ? 2f : Current == Level.Normal ? 1.3f : 1f;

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
