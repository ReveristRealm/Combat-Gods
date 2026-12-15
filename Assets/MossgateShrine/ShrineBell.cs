using UnityEngine;
using UnityEngine.InputSystem;

namespace CombatGods
{
    /// <summary>
    /// A silent shrine bell: press E nearby to swing it. Ringing plays a bell tone made in code;
    /// there is no prompt or progression here.
    /// </summary>
    public sealed class ShrineBell : MonoBehaviour
    {
        [SerializeField] private Transform swingPivot;
        [SerializeField] private float useRange = 2.2f;
        [SerializeField] private float swingAngle = 28f;
        [SerializeField] private float swingsPerSecond = 0.9f;
        [SerializeField] private float swingSeconds = 4f;

        private static AudioClip ringClip;
        private AudioSource ringSource;
        private InputAction use;
        private ExplorerPlayer player;
        private Quaternion restRotation;
        private float elapsed;
        private bool swinging;

        public bool IsSwinging => swinging;

        private void Awake()
        {
            if (swingPivot)
                restRotation = swingPivot.localRotation;
            use = new InputAction("RingShrineBell", InputActionType.Button, "<Keyboard>/e");
            MiniMapMarker.Ensure(gameObject, MiniMapMarker.Kind.Bell, pinToEdge: true);
        }

        private void OnEnable() => use.Enable();
        private void OnDisable() => use.Disable();
        private void OnDestroy() => use?.Dispose();

        private void Update()
        {
            // timeScale is 0 while the pause menu is open.
            if (!FishingHUD.CapturesUse && use.WasPressedThisFrame() && Time.timeScale > 0f && PlayerInRange())
                Ring();

            if (!swinging)
                return;

            elapsed += Time.deltaTime;
            if (elapsed >= swingSeconds)
            {
                swinging = false;
                swingPivot.localRotation = restRotation;
                return;
            }

            float fade = 1f - elapsed / swingSeconds;
            float angle = swingAngle * fade * Mathf.Sin(elapsed * swingsPerSecond * 2f * Mathf.PI);
            swingPivot.localRotation = restRotation * Quaternion.Euler(angle, 0f, 0f);
        }

        public bool PlayerInRange()
        {
            if (!player)
                player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player)
                return false;

            Vector3 offset = player.transform.position - transform.position;
            offset.y = 0f;
            return offset.sqrMagnitude <= useRange * useRange;
        }

        public void Ring()
        {
            if (!swingPivot || swinging)
                return;

            swinging = true;
            elapsed = 0f;
            PlayRing();
        }

        private void PlayRing()
        {
            if (!ringSource)
            {
                ringSource = gameObject.AddComponent<AudioSource>();
                ringSource.playOnAwake = false;
                ringSource.spatialBlend = 0.6f;
                ringSource.minDistance = 6f;
                ringSource.maxDistance = 60f;
                ringSource.rolloffMode = AudioRolloffMode.Linear;
                // Follow the Sound effects slider in the pause menu.
                var settings = FindAnyObjectByType<AudioSettingsManager>();
                var groups = settings && settings.audioMixer ? settings.audioMixer.FindMatchingGroups("SFX") : null;
                if (groups != null && groups.Length > 0)
                    ringSource.outputAudioMixerGroup = groups[0];
            }
            if (!ringClip)
                ringClip = MakeRingClip();
            ringSource.PlayOneShot(ringClip);
        }

        // A struck bell is a few tones that are not exact multiples, the higher ones fading first.
        private static AudioClip MakeRingClip()
        {
            const int rate = 44100;
            const float seconds = 3.5f, pitch = 330f;
            float[] ratios = { 0.5f, 1f, 1.19f, 2f, 2.74f, 4.07f };
            float[] volumes = { 0.25f, 0.4f, 0.18f, 0.2f, 0.12f, 0.08f };
            float[] fades = { 0.8f, 1.3f, 1.8f, 2.4f, 3.5f, 6f };

            var samples = new float[(int)(rate * seconds)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float value = 0f;
                for (int n = 0; n < ratios.Length; n++)
                    value += volumes[n] * Mathf.Exp(-fades[n] * t) * Mathf.Sin(2f * Mathf.PI * pitch * ratios[n] * t);
                // Short fades at both ends so it does not click.
                float edge = Mathf.Clamp01(t / 0.004f) * Mathf.Clamp01((seconds - t) / 0.2f);
                samples[i] = value * edge * 0.75f;
            }

            var clip = AudioClip.Create("Shrine Bell", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
