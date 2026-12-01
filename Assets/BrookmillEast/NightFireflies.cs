using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Shows its child fireflies only at night and lets them drift. Reads the time from
    /// DayNightAtmosphere; if there is none in play (a scene opened on its own) they stay on.
    /// </summary>
    public sealed class NightFireflies : MonoBehaviour
    {
        [SerializeField] private Transform swarm;
        [SerializeField] private float nightFrom = 0.8f;
        [SerializeField] private float nightUntil = 0.2f;
        [SerializeField] private float drift = 0.16f;

        private DayNightAtmosphere sky;
        private Vector3[] home;
        private float nextSkySearch;
        private Renderer[] dots;
        private Light[] glows;
        private bool visible = true;

        private void Awake()
        {
            if (!swarm)
                return;

            dots = swarm.GetComponentsInChildren<Renderer>(true);
            glows = swarm.GetComponentsInChildren<Light>(true);

            home = new Vector3[swarm.childCount];
            for (int i = 0; i < home.Length; i++)
                home[i] = swarm.GetChild(i).localPosition;
        }

        private void Update()
        {
            if (home == null)
                return;

            if (!sky && Time.unscaledTime >= nextSkySearch)
            {
                nextSkySearch = Time.unscaledTime + 2f;
                sky = FindAnyObjectByType<DayNightAtmosphere>();
            }

            bool night = !sky || sky.TimeOfDay >= nightFrom || sky.TimeOfDay <= nightUntil;
            if (visible != night)
                SetVisible(night);
            if (!night)
                return;

            float time = Time.time;
            for (int i = 0; i < home.Length; i++)
            {
                Vector3 offset = new Vector3(
                    Mathf.Sin(time * 0.9f + i * 1.7f),
                    Mathf.Sin(time * 1.3f + i * 2.3f),
                    Mathf.Cos(time * 0.7f + i * 1.1f));
                swarm.GetChild(i).localPosition = home[i] + offset * drift;
            }
        }

        // The objects stay active. DayNightAtmosphere only picks up lights on active objects
        // when it rescans after a scene load, so a hidden light would stop being updated.
        private void SetVisible(bool show)
        {
            visible = show;
            foreach (Renderer dot in dots)
                dot.enabled = show;
            foreach (Light glow in glows)
                glow.enabled = show;
        }
    }
}
