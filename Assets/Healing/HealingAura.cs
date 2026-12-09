using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Makes a HealZone look like a healing place: the light pulses slowly, the sparkles and
    /// ground ring brighten while the player stands in it. Visual only.
    /// </summary>
    public class HealingAura : MonoBehaviour
    {
        [SerializeField] private HealZone zone;
        [SerializeField] private Light glowLight;
        [SerializeField] private ParticleSystem sparkles;
        [SerializeField] private Renderer ring;
        [SerializeField] private float idleIntensity = 1.2f;
        [SerializeField] private float activeIntensity = 3.2f;
        [SerializeField] private float idleRate = 8f;
        [SerializeField] private float activeRate = 40f;
        [SerializeField] private float pulseSpeed = 1.4f;
        [SerializeField] private Color idleRing = new Color(0.35f, 1f, 0.55f, 0.6f);
        [SerializeField] private Color activeRing = new Color(0.6f, 1f, 0.75f, 1f);

        private float blend;
        private Material ringMat;

        private void Awake() { if (ring != null) ringMat = ring.material; }

        private void Update()
        {
            float target = zone != null && zone.PlayerInside ? 1f : 0f;
            blend = Mathf.MoveTowards(blend, target, Time.deltaTime * 2f);
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * pulseSpeed * Mathf.PI);
            if (glowLight != null) glowLight.intensity = Mathf.Lerp(idleIntensity, activeIntensity, blend) * pulse;
            if (sparkles != null)
            {
                var em = sparkles.emission;
                em.rateOverTime = Mathf.Lerp(idleRate, activeRate, blend);
            }
            if (ringMat != null)
            {
                var c = Color.Lerp(idleRing, activeRing, blend);
                c.a *= pulse;
                ringMat.SetColor("_BaseColor", c);
            }
        }
    }
}
