using UnityEngine;
using UnityEngine.InputSystem;

namespace CombatGods
{
    public sealed class ShrineEntranceReturnButton : MonoBehaviour
    {
        [SerializeField] private ShrineArenaSeal arena;
        [SerializeField] private GameObject entranceGrille;
        [SerializeField] private GameObject prompt;
        [SerializeField] private Transform handle;
        [SerializeField, Min(0f)] private float interactionRange = 3.2f;

        private ExplorerPlayer player;
        private InputAction goBack;

        private bool CanUse => arena && entranceGrille && entranceGrille.activeSelf && player &&
            (player.transform.position - transform.position).sqrMagnitude <= interactionRange * interactionRange;

        private void Awake()
        {
            goBack = new InputAction("Go Back", InputActionType.Button, "<Keyboard>/e");
        }

        private void OnEnable()
        {
            goBack.performed += OnGoBack;
            goBack.Enable();
        }

        private void OnDisable()
        {
            goBack.performed -= OnGoBack;
            goBack.Disable();
        }

        private void OnDestroy() => goBack?.Dispose();

        private void Update()
        {
            if (!player)
                player = FindAnyObjectByType<ExplorerPlayer>();

            bool inReach = CanUse;
            if (prompt && prompt.activeSelf != inReach)
                prompt.SetActive(inReach);
        }

        private void OnGoBack(InputAction.CallbackContext context)
        {
            if (FishingHUD.CapturesUse) return;
            if (!CanUse)
                return;

            arena.ReopenEntrance();
            if (handle)
                handle.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            if (prompt)
                prompt.SetActive(false);
        }
    }
}
