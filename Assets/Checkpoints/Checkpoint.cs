using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// A route checkpoint: walk through its trigger and it becomes the place you come back to after dying.
    /// The last checkpoint touched wins. The respawn pose is read from the live transform when it is
    /// needed, so checkpoints in scenes that ShrinePassage / the loop add-ons shift into place still
    /// return the right world position.
    /// Respawn code asks <see cref="TryGetRespawn"/> and falls back to its own start pose when it returns false.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class Checkpoint : MonoBehaviour
    {
        [Tooltip("Where the player reappears, facing its forward. Empty = this object.")]
        [SerializeField] private Transform respawnPoint;
        [Tooltip("Shown only while this is the active checkpoint (flame, sparkles).")]
        [SerializeField] private GameObject litVisual;
        [Tooltip("Optional lantern light: dim when inactive, steady when active, with a short flash on activation.")]
        [SerializeField] private Light glowLight;
        [SerializeField] private float idleIntensity = 0f;
        [SerializeField] private float activeIntensity = 2.5f;
        [SerializeField] private float flashIntensity = 8f;
        [SerializeField] private float flashSeconds = 0.8f;

        public static Checkpoint Current { get; private set; }
        public bool IsActive => Current == this;

        private float flashUntil = -1f;

        // A checkpoint made while playing (winning an arena), not tied to an object in a scene.
        private static bool hasRuntime;
        private static Vector3 runtimePosition;
        private static Quaternion runtimeRotation;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Current = null;
            hasRuntime = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // Play Again reloads the first scene on its own: start the new run without the old checkpoint.
        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) hasRuntime = false;
        }

        /// <summary>
        /// Makes the player's spot the new checkpoint, e.g. after an arena is won. Replaces the active
        /// checkpoint until the player touches another one.
        /// </summary>
        public static void SetAtPlayer()
        {
            var player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player || (player.TryGetComponent<Health>(out var health) && health.IsDead)) return;

            var previous = Current;
            Current = null;
            if (previous) previous.ShowState();
            hasRuntime = true;
            runtimePosition = player.transform.position;
            runtimeRotation = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
            InteractPrompt.ShowMessage("<b>Checkpoint</b>\nYou will return here if you fall.", 3f);
        }

        /// <summary>The active checkpoint's respawn pose, snapped to the ground below it. False if none is active.</summary>
        public static bool TryGetRespawn(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (hasRuntime)
            {
                position = runtimePosition;
                rotation = runtimeRotation;
            }
            else
            {
                if (!Current) return false; // none touched yet, or its scene was unloaded
                var point = Current.respawnPoint ? Current.respawnPoint : Current.transform;
                position = point.position;
                rotation = Quaternion.Euler(0f, point.eulerAngles.y, 0f);
            }
            // Same snap as PlayerSpawnPoint: only to a surface just below the marker.
            if (Physics.Raycast(position + Vector3.up * 0.1f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore))
                position = hit.point + Vector3.up * 0.08f;
            return true;
        }

        private void Reset()
        {
            var col = GetComponent<Collider>();
            col.isTrigger = true;
        }

        private void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            // A kinematic body makes the trigger fire reliably against the CharacterController.
            if (!TryGetComponent<Rigidbody>(out var body)) body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            ShowState();
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (IsActive || !other.TryGetComponent<ExplorerPlayer>(out _)) return;
            hasRuntime = false; // a checkpoint touched later replaces the arena one
            var previous = Current;
            Current = this;
            if (previous) previous.ShowState();
            flashUntil = Time.time + flashSeconds;
            ShowState();
        }

        private void Update()
        {
            if (!glowLight || flashUntil < 0f) return;
            float t = 1f - Mathf.Clamp01((flashUntil - Time.time) / Mathf.Max(0.01f, flashSeconds));
            glowLight.intensity = Mathf.Lerp(flashIntensity, activeIntensity, t);
            if (t >= 1f) flashUntil = -1f;
        }

        private void ShowState()
        {
            if (litVisual) litVisual.SetActive(IsActive);
            if (glowLight)
            {
                glowLight.enabled = IsActive || idleIntensity > 0f;
                glowLight.intensity = IsActive ? activeIntensity : idleIntensity;
            }
        }

        private void OnDrawGizmos()
        {
            var point = respawnPoint ? respawnPoint : transform;
            Gizmos.color = new Color(1f, 0.75f, 0.2f);
            Gizmos.DrawWireSphere(point.position, 0.35f);
            Gizmos.DrawLine(point.position, point.position + point.forward);
        }
    }
}
