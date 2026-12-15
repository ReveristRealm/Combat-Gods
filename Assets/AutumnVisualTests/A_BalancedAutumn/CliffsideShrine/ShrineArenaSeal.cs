using System;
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

        /// <summary>The grille that shuts behind the player.</summary>
        public GameObject EntranceGrille => entranceGrille;

        /// <summary>The gates that stay shut until the boss falls.</summary>
        public GameObject[] ExitGates => new[] { mountainPassGate, passGrille };

        /// <summary>The player stepped in and the entrance grille closed.</summary>
        public event Action Entered;

        /// <summary>The entrance reopened before the fight was won (the player died).</summary>
        public event Action Reopened;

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
            Entered?.Invoke();
        }

        public void CompleteEncounter()
        {
            if (isComplete)
                return;

            isComplete = true;
            Checkpoint.SetAtPlayer();
            if (entranceGrille)
                entranceGrille.SetActive(false);
            mountainPassGate.SetActive(false);
            passGrille.SetActive(false);
        }

        public void ReopenEntrance()
        {
            if (!entranceGrille)
                return;

            bool wasFighting = hasEntered && !isComplete;
            entranceGrille.SetActive(false);
            hasEntered = false;
            if (wasFighting)
                Reopened?.Invoke();
        }
    }
}
