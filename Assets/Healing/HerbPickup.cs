using UnityEngine;

namespace CombatGods
{
    /// <summary>Walk into it to heal the player a little. Hides itself, then grows back after a while.</summary>
    [RequireComponent(typeof(Collider))]
    public class HerbPickup : MonoBehaviour
    {
        [SerializeField] private float healAmount = 15f;
        [SerializeField] private float regrowSeconds = 90f;
        [SerializeField] private GameObject visual;
        [SerializeField] private ParticleSystem pickupBurst;

        private float regrowAt = -1f;

        private void Reset() { GetComponent<Collider>().isTrigger = true; }

        private void Update()
        {
            if (regrowAt > 0f && Time.time >= regrowAt) { regrowAt = -1f; SetVisible(true); }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (regrowAt > 0f) return;
            var health = other.GetComponentInParent<Health>();
            if (health == null || health.IsDead || other.GetComponentInParent<ExplorerPlayer>() == null) return;
            if (health.Current >= health.maxHealth) return;
            health.Heal(healAmount);
            regrowAt = Time.time + regrowSeconds;
            SetVisible(false);
            if (pickupBurst != null) pickupBurst.Play();
        }

        private void SetVisible(bool on)
        {
            if (visual != null) visual.SetActive(on);
        }
    }
}
