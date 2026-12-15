using System;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// The Fox's blessing at Stillmere Lake. Ring the island bell at night and the Fox answers:
    /// its statue lights up and fireflies gather. Rung by day, the bell only swings. The
    /// blessing is remembered for the rest of the run.
    ///
    /// No sound, caption or objective is added here; those belong to Person 4. Hook them to
    /// <see cref="Granted"/> (and <see cref="RungByDay"/> for a "come back at night" hint).
    /// </summary>
    public sealed class FoxBlessing : MonoBehaviour
    {
        [SerializeField] private ShrineBell bell;
        [Tooltip("Switched on when the blessing is given: glow light, fireflies and so on.")]
        [SerializeField] private GameObject blessingEffects;
        [SerializeField] private Light blessingLight;
        [SerializeField] private float lightIntensity = 3.2f;
        [SerializeField] private float fadeInSeconds = 2.5f;

        [Header("Night, as DayNightAtmosphere's time of day (0 = midnight)")]
        [SerializeField] private float nightFrom = 0.8f;
        [SerializeField] private float nightUntil = 0.2f;

        /// <summary>True once the Fox's blessing has been given in this run.</summary>
        public static bool IsGranted { get; private set; }

        /// <summary>Raised once, when the island bell is rung at night.</summary>
        public static event Action Granted;

        /// <summary>Raised when the island bell is rung by day, before the blessing is given.</summary>
        public static event Action RungByDay;

        /// <summary>Forgets the blessing for a new run (Play Again). Leaves listeners subscribed.</summary>
        internal static void ResetRun() => IsGranted = false;

        private DayNightAtmosphere sky;
        private float nextSkySearch;
        private bool wasSwinging;
        private float glowTime = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsGranted = false;
            Granted = null;
            RungByDay = null;
        }

        private void Start()
        {
            ShowBlessing(IsGranted, instant: true);
        }

        private void Update()
        {
            if (bell)
            {
                bool swinging = bell.IsSwinging;
                if (swinging && !wasSwinging)
                    OnBellRung();
                wasSwinging = swinging;
            }

            if (glowTime >= 0f && blessingLight)
            {
                glowTime += Time.deltaTime;
                float fade = Mathf.Clamp01(glowTime / Mathf.Max(0.01f, fadeInSeconds));
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 1.7f);
                blessingLight.intensity = lightIntensity * fade * pulse;
            }
        }

        public bool IsNight()
        {
            if (!sky && Time.unscaledTime >= nextSkySearch)
            {
                nextSkySearch = Time.unscaledTime + 2f;
                sky = FindAnyObjectByType<DayNightAtmosphere>();
            }

            // With no day and night in play (a scene opened on its own), treat it as night.
            return !sky || sky.TimeOfDay >= nightFrom || sky.TimeOfDay <= nightUntil;
        }

        /// <summary>
        /// Gives the blessing from somewhere other than the bell (for example a catch at night).
        /// Does nothing if it was already given.
        /// </summary>
        public static void Grant()
        {
            if (IsGranted)
                return;

            FoxBlessing shrine = FindAnyObjectByType<FoxBlessing>();
            if (shrine)
            {
                shrine.GrantHere();
                return;
            }

            IsGranted = true;
            Granted?.Invoke();
        }

        private void OnBellRung()
        {
            if (IsGranted)
                return;

            if (!IsNight())
            {
                RungByDay?.Invoke();
                return;
            }

            GrantHere();
        }

        private void GrantHere()
        {
            if (IsGranted)
                return;

            IsGranted = true;
            ShowBlessing(true, instant: false);
            Debug.Log("Stillmere Lake: the Fox's blessing was given.", this);
            Granted?.Invoke();
        }

        private void ShowBlessing(bool show, bool instant)
        {
            if (blessingEffects)
                blessingEffects.SetActive(show);

            if (!blessingLight)
                return;

            blessingLight.enabled = show;
            glowTime = show ? (instant ? fadeInSeconds : 0f) : -1f;
            blessingLight.intensity = show && instant ? lightIntensity : 0f;
        }
    }
}
