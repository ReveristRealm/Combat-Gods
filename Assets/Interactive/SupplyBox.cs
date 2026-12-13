using UnityEngine;
using UnityEngine.Events;

namespace CombatGods
{
    /// <summary>
    /// A supply box hidden in a quiet corner of the map, as a reward for exploring. E opens it once:
    /// the closed crate swaps for an open one, the player heals, and an optional drop (a healing
    /// herb) pops out. Fireflies over it mark it until it is opened.
    /// Not named "Crate" on purpose, so the breakables menu leaves it alone.
    /// </summary>
    public sealed class SupplyBox : Interactable
    {
        [Header("Look")]
        [SerializeField] private GameObject closedVisual;
        [SerializeField] private GameObject openVisual;
        [Tooltip("Switched off once opened, e.g. Meadow fireflies.")]
        [SerializeField] private GameObject unopenedGlow;

        [Header("Reward")]
        [SerializeField, Min(0f)] private float healAmount = 25f;
        [Tooltip("Optional: dropped beside the box, e.g. the HealingHerb prefab.")]
        [SerializeField] private GameObject dropPrefab;

        [Header("Hook for sound (Person 4)")]
        public UnityEvent onOpened = new UnityEvent();

        private bool opened;
        private float pop = 1f;
        private Vector3 restScale;

        public bool IsOpened => opened;

        public override string Prompt => "open the supply box";

        public override bool CanInteract => !opened && base.CanInteract;

        private void Awake()
        {
            restScale = transform.localScale;
            if (openVisual)
                openVisual.SetActive(false);
        }

        public override void Interact(ExplorerPlayer player)
        {
            if (opened)
                return;
            opened = true;
            pop = 0f;

            if (closedVisual)
                closedVisual.SetActive(false);
            if (openVisual)
                openVisual.SetActive(true);
            if (unopenedGlow)
                unopenedGlow.SetActive(false);

            string message = "Supply box";
            Health health = player ? player.GetComponent<Health>() : null;
            if (health && healAmount > 0f && !health.IsDead)
            {
                health.Heal(healAmount);
                message += $": +{healAmount:0} health";
            }

            if (dropPrefab)
            {
                Vector3 toPlayer = player ? player.transform.position - transform.position : transform.forward;
                toPlayer.y = 0f;
                Vector3 spot = transform.position + (toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : transform.forward) * 1.2f;
                Instantiate(dropPrefab, spot + Vector3.up * 0.3f, Quaternion.identity, transform.parent);
                message += "\nSomething fell out.";
            }

            InteractPrompt.ShowMessage(message, 3f, FocusPoint);
            onOpened.Invoke();
        }

        private void Update()
        {
            if (pop >= 1f)
                return;
            // A quick squash and bounce as the lid gives.
            pop = Mathf.Min(1f, pop + Time.deltaTime / 0.35f);
            float bounce = Mathf.Sin(pop * Mathf.PI) * (1f - pop);
            transform.localScale = new Vector3(
                restScale.x * (1f + 0.15f * bounce),
                restScale.y * (1f - 0.2f * bounce),
                restScale.z * (1f + 0.15f * bounce));
        }
    }
}
