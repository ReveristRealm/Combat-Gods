using UnityEngine;
using UnityEngine.Events;

namespace CombatGods
{
    /// <summary>
    /// A bush that shakes and lets go of a few leaves when the player pushes through it.
    /// The leaves come from a child particle system (Meadow FallLeaves) that only emits on a rustle.
    /// The bush needs to be non-static so it can move; the editor menu takes care of that.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RustlingBush : MonoBehaviour
    {
        [SerializeField, Min(0.2f)] private float radius = 1.3f;
        [SerializeField, Min(0f)] private float minPlayerSpeed = 0.6f;
        [SerializeField] private float shakeDegrees = 7f;
        [SerializeField, Min(0.1f)] private float shakeSeconds = 0.8f;
        [SerializeField] private float shakesPerSecond = 6f;
        [SerializeField] private ParticleSystem leaves;
        [SerializeField, Min(0)] private int leavesPerRustle = 6;
        [SerializeField, Min(0f)] private float cooldown = 1.2f;

        [Header("Hook for sound (Person 4)")]
        public UnityEvent onRustle = new UnityEvent();

        private static ExplorerPlayer player;
        private static float nextPlayerLookup;
        private static Vector3 lastPlayerPos;
        private static float playerSpeed;
        private static int speedFrame = -1;

        private Quaternion rest;
        private Vector3 shakeAxis;
        private float shakeT = 1f;
        private float readyAt;
        private bool wasInside;

        private void Awake() => rest = transform.localRotation;

        private void Update()
        {
            if (!TrackPlayer())
                return;

            Vector3 d = player.transform.position - transform.position;
            bool inside = Mathf.Abs(d.y) < 2.5f && new Vector2(d.x, d.z).sqrMagnitude < radius * radius;
            if (inside && !wasInside && playerSpeed >= minPlayerSpeed && Time.time >= readyAt)
                Rustle(d);
            // Running around inside the bush keeps it moving a little.
            else if (inside && playerSpeed >= minPlayerSpeed && shakeT >= 1f && Time.time >= readyAt)
                Rustle(d);
            wasInside = inside;

            if (shakeT < 1f)
            {
                shakeT = Mathf.Min(1f, shakeT + Time.deltaTime / shakeSeconds);
                float angle = Mathf.Sin(shakeT * shakeSeconds * shakesPerSecond * Mathf.PI * 2f) * shakeDegrees * (1f - shakeT);
                transform.localRotation = rest * Quaternion.AngleAxis(angle, shakeAxis);
            }
        }

        private void Rustle(Vector3 fromBushToPlayer)
        {
            readyAt = Time.time + cooldown;
            shakeT = 0f;
            Vector3 flat = new Vector3(fromBushToPlayer.x, 0f, fromBushToPlayer.z);
            // Lean away from the player: tilt around the axis across their path.
            shakeAxis = flat.sqrMagnitude > 0.001f
                ? transform.InverseTransformDirection(Vector3.Cross(Vector3.up, flat.normalized))
                : Vector3.right;
            if (leaves && leavesPerRustle > 0)
                leaves.Emit(leavesPerRustle);
            onRustle.Invoke();
        }

        private static bool TrackPlayer()
        {
            if (!player)
            {
                if (Time.unscaledTime < nextPlayerLookup)
                    return false;
                nextPlayerLookup = Time.unscaledTime + 1f;
                player = FindAnyObjectByType<ExplorerPlayer>();
                if (!player)
                    return false;
                lastPlayerPos = player.transform.position;
            }

            // Work out the player's ground speed once per frame for every bush.
            if (speedFrame != Time.frameCount)
            {
                speedFrame = Time.frameCount;
                Vector3 p = player.transform.position;
                Vector3 moved = p - lastPlayerPos;
                moved.y = 0f;
                playerSpeed = Time.deltaTime > 0f ? moved.magnitude / Time.deltaTime : 0f;
                lastPlayerPos = p;
            }
            return true;
        }
    }
}
