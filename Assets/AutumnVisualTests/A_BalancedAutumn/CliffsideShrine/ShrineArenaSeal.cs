using UnityEngine;

namespace CombatGods
{
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class ShrineArenaSeal : MonoBehaviour
    {
        [SerializeField] private GameObject entranceGrille;
        [SerializeField] private GameObject mountainPassGate;
        [SerializeField] private GameObject passGrille;

        private bool hasEntered;
        private bool isComplete;

        public bool IsAwaitingCompletion => hasEntered && !isComplete;

        private void OnTriggerEnter(Collider other)
        {
            if (hasEntered || !other.TryGetComponent<ExplorerPlayer>(out _))
                return;

            hasEntered = true;
            entranceGrille.SetActive(true);
        }

        public void CompleteEncounter()
        {
            if (!IsAwaitingCompletion)
                return;

            isComplete = true;
            mountainPassGate.SetActive(false);
            passGrille.SetActive(false);
        }

        public void ReopenEntrance()
        {
            if (!entranceGrille)
                return;

            entranceGrille.SetActive(false);
            hasEntered = false;
        }
    }
}
