using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// A place where an arena wave brings an enemy in. The marker (rune ring, glow, light) stays dim
    /// until a wave picks this point, lights up for a moment so the player can see where the enemy will
    /// appear, then fades back once the enemy is out.
    /// </summary>
    public sealed class ArenaSpawnPoint : MonoBehaviour
    {
        [Tooltip("Shown while an enemy is about to appear here, e.g. a glow VFX and a point light.")]
        [SerializeField] private GameObject telegraph;
        [Tooltip("Shown for as long as the arena fight is on (a faint ring). Optional.")]
        [SerializeField] private GameObject idleMarker;

        public Vector3 Position => transform.position;

        private void Awake()
        {
            SetTelegraph(false);
            SetIdle(false);
        }

        public void SetTelegraph(bool on)
        {
            if (telegraph)
                telegraph.SetActive(on);
        }

        public void SetIdle(bool on)
        {
            if (idleMarker)
                idleMarker.SetActive(on);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.8f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.1f, 0.6f);
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * 1.2f);
        }
    }
}
