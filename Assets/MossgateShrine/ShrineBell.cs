using UnityEngine;
using UnityEngine.InputSystem;

namespace CombatGods
{
    /// <summary>
    /// A silent shrine bell: press E nearby to swing it. No sound, prompt or progression;
    /// those belong to Person 4 and can be hooked into Ring().
    /// </summary>
    public sealed class ShrineBell : MonoBehaviour
    {
        [SerializeField] private Transform swingPivot;
        [SerializeField] private float useRange = 2.2f;
        [SerializeField] private float swingAngle = 28f;
        [SerializeField] private float swingsPerSecond = 0.9f;
        [SerializeField] private float swingSeconds = 4f;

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
        }
    }
}
