using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Shows its targets only at night (fireflies, a lit window). Reads the time from
    /// DayNightAtmosphere; with none in play the targets stay on.
    /// </summary>
    public sealed class NightOnly : MonoBehaviour
    {
        [SerializeField] private GameObject[] targets;
        [SerializeField] private float nightFrom = 0.78f;
        [SerializeField] private float nightUntil = 0.22f;

        private DayNightAtmosphere sky;
        private float nextCheck;
        private int shown = -1;

        private void Update()
        {
            if (Time.unscaledTime < nextCheck)
                return;
            nextCheck = Time.unscaledTime + 0.5f;

            if (!sky)
                sky = FindAnyObjectByType<DayNightAtmosphere>();

            bool night = !sky || sky.TimeOfDay >= nightFrom || sky.TimeOfDay <= nightUntil;
            int state = night ? 1 : 0;
            if (state == shown)
                return;

            shown = state;
            foreach (GameObject target in targets)
            {
                if (target)
                    target.SetActive(night);
            }
        }
    }
}
