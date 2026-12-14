using UnityEngine;
using UnityEngine.InputSystem;

namespace CombatGods
{
    public sealed class ShrineExitLever : MonoBehaviour
    {
        [SerializeField] private ShrineArenaSeal arena;
        [SerializeField] private GameObject prompt;
        [SerializeField] private Transform handle;
        [SerializeField, Min(0f)] private float interactionRange = 3f;

        private ExplorerPlayer player;
        private InputAction openGate;

        private bool IsInReach => arena.IsAwaitingCompletion && player &&
            (player.transform.position - transform.position).sqrMagnitude <= interactionRange * interactionRange;

        private void Awake()
        {
            openGate = new InputAction("Open Gate", InputActionType.Button, "<Keyboard>/e");
        }

        private void OnEnable()
        {
            openGate.performed += OnOpenGate;
            openGate.Enable();
        }

        private void OnDisable()
        {
            openGate.performed -= OnOpenGate;
            openGate.Disable();
        }

        private void OnDestroy() => openGate?.Dispose();

        private void Update()
        {
            if (arena.IsAwaitingCompletion && !player)
                player = FindAnyObjectByType<ExplorerPlayer>();

            bool inReach = IsInReach;
            if (prompt.activeSelf != inReach)
                prompt.SetActive(inReach);
        }

        private void OnOpenGate(InputAction.CallbackContext context)
        {
            if (FishingHUD.CapturesUse) return;
            if (!IsInReach)
                return;

            arena.CompleteEncounter();
            handle.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            prompt.SetActive(false);
            enabled = false;
        }
    }
}
