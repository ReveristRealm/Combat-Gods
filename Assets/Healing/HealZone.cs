using UnityEngine;

namespace CombatGods
{
    /// <summary>Standing inside this trigger heals the player over time. Uses Health.Heal only.</summary>
    [RequireComponent(typeof(Collider))]
    public class HealZone : MonoBehaviour
    {
        [SerializeField] private float healPerSecond = 8f;
        [Tooltip("Total health this zone can give before it needs to recharge. 0 = unlimited.")]
        [SerializeField] private float reservoir = 0f;
        [SerializeField] private float rechargePerSecond = 0f;
        [SerializeField] private ParticleSystem glow;

        private float stored;
        private float lastHealTime = -10f;

        /// <summary>True while the zone is actively healing the player (used by HealingAura for visuals).</summary>
        public bool IsHealing => Time.time - lastHealTime < 0.25f;
        /// <summary>True while the player stands in the zone, even at full health.</summary>
        public bool PlayerInside { get; private set; }
        private float lastInsideTime = -10f;

        private void Reset() { GetComponent<Collider>().isTrigger = true; }
        private void Awake() { stored = reservoir; }

        private void Update()
        {
            if (reservoir > 0f && rechargePerSecond > 0f) stored = Mathf.Min(reservoir, stored + rechargePerSecond * Time.deltaTime);
        }

        private void LateUpdate() { PlayerInside = Time.time - lastInsideTime < 0.25f; }

        private void OnTriggerStay(Collider other)
        {
            if (other.GetComponentInParent<ExplorerPlayer>() != null) lastInsideTime = Time.time;
            var health = other.GetComponentInParent<Health>();
            if (health == null || health.IsDead || other.GetComponentInParent<ExplorerPlayer>() == null) return;
            if (health.Current >= health.maxHealth) return;
            float amount = healPerSecond * Time.deltaTime;
            if (reservoir > 0f)
            {
                if (stored <= 0f) return;
                amount = Mathf.Min(amount, stored);
                stored -= amount;
            }
            health.Heal(amount);
            lastHealTime = Time.time;
            if (glow != null && !glow.isPlaying) glow.Play();
        }

        private void OnTriggerExit(Collider other)
        {
            if (glow != null && other.GetComponentInParent<ExplorerPlayer>() != null) glow.Stop();
        }
    }
}
