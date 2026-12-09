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
        static void Reset() { counts.Clear(); Total = 0; }
    }
}
