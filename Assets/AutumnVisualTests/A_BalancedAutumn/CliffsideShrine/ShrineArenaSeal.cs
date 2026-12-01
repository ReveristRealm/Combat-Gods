using UnityEngine;

namespace CombatGods
{
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class ShrineArenaSeal : MonoBehaviour
    {
        [SerializeField] private GameObject entranceGrille;
        [SerializeField] private GameObject mountainPassGate;
        [SerializeField] private GameObject passGrille;
        [SerializeField] private Health bossHealth;

        private bool hasEntered;
        private bool isComplete;

        public bool IsAwaitingCompletion => hasEntered && !isComplete;

        private void OnEnable()
        {
            if (bossHealth)
                bossHealth.Died += CompleteEncounter;
        }

        private void OnDisable()
        {
            if (bossHealth)
                bossHealth.Died -= CompleteEncounter;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (isComplete || hasEntered || !other.TryGetComponent<ExplorerPlayer>(out _))
                return;

            hasEntered = true;
            entranceGrille.SetActive(true);
        }

        public void CompleteEncounter()
        {
            if (isComplete)
                return;

            isComplete = true;
            if (entranceGrille)
                entranceGrille.SetActive(false);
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
