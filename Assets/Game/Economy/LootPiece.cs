using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// A dropped resource lying on the ground. Collecting it isn't built yet: a pickup system can read
    /// type and amount, then call PlayerResources.Add. Removed after a while so loot doesn't pile up.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class LootPiece : MonoBehaviour
    {
        public ResourceType type;
        public int amount = 1;
        public float lifetime = 30f;

        void Start() { Destroy(gameObject, lifetime); }
    }
}
