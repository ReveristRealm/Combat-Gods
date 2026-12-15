using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// A safety net for Stillmere Lake: if the player ever ends up in deep water (fell from the
    /// dock past the rails, or slipped past a shore edge), they are put back on the nearest
    /// landing. The shallows stay free to wade in.
    /// </summary>
    public sealed class LakeRescue : MonoBehaviour
    {
        [Tooltip("Safe spots on land or deck. The nearest one is used.")]
        [SerializeField] private Transform[] landings;
        [Tooltip("How far below the water the player's feet may go before the rescue.")]
        [SerializeField] private float deepBelowWater = 1.0f;

        private ExplorerPlayer player;
        private float nextSearch;

        private void Update()
        {
            if (!player)
            {
                if (Time.unscaledTime < nextSearch)
                    return;
                nextSearch = Time.unscaledTime + 1f;
                player = FindAnyObjectByType<ExplorerPlayer>();
                if (!player)
                    return;
            }

            Vector3 offset = StillmereLakeAddOn.Offset;
            Vector3 feet = player.transform.position;
            Vector2 local = new Vector2(feet.x - offset.x, feet.z - offset.z);
            if (StillmereLayout.LakeRho(local) > 1f)
                return;

            float water = StillmereLayout.WaterLevel + offset.y;
            if (feet.y > water - deepBelowWater)
                return;

            Transform landing = Nearest(feet);
            if (!landing)
                return;

            var controller = player.GetComponent<CharacterController>();
            if (controller)
                controller.enabled = false;
            player.transform.position = landing.position;
            if (controller)
                controller.enabled = true;
        }

        private Transform Nearest(Vector3 from)
        {
            Transform best = null;
            float bestDistance = float.MaxValue;
            foreach (Transform landing in landings)
            {
                if (!landing)
                    continue;
                float d = (landing.position - from).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = landing;
                }
            }

            return best;
        }
    }
}
