using System.Collections;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Chest Monster: every few seconds it stops and pretends to be a closed chest. While disguised it moves
    /// from the "Enemy" layer to "Default", so anything that targets by layer ignores it.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class ChestAmbushAbility : MonoBehaviour
    {
        [Tooltip("Seconds between disguises, counted from when it last got up.")]
        public float interval = 6f;
        public float disguiseDuration = 4f;
        public string enemyLayer = "Enemy";
        public string disguisedLayer = "Default";

        public bool IsDisguised { get; private set; }

        EnemyBrain brain;
        Health health;
        static readonly int HidingHash = Animator.StringToHash("Hiding");

        void Awake() { brain = GetComponent<EnemyBrain>(); health = GetComponent<Health>(); }
        void OnEnable() { health.Died += OnDied; SetLayer(enemyLayer); StartCoroutine(Cycle()); }
        void OnDisable() { health.Died -= OnDied; StopAllCoroutines(); }

        IEnumerator Cycle()
        {
            while (!health.IsDead)
            {
                yield return new WaitForSeconds(interval);
                // Wait out an attack or a flinch so the disguise never cuts one in half.
                yield return new WaitUntil(() => brain.State == EnemyState.Idle || brain.State == EnemyState.Chase || brain.State == EnemyState.Return);

                IsDisguised = true;
                brain.BeginAbility(); // stops the NavMeshAgent
                if (brain.animator) brain.animator.SetBool(HidingHash, true);
                SetLayer(disguisedLayer);

                yield return new WaitForSeconds(disguiseDuration);

                Reveal();
                yield return new WaitForSeconds(0.35f); // finish getting up, so a bite doesn't land mid-pose
                brain.EndAbility(); // movement resumes
            }
        }

        void Reveal()
        {
            IsDisguised = false;
            if (brain.animator) brain.animator.SetBool(HidingHash, false);
            SetLayer(enemyLayer);
        }

        void OnDied()
        {
            StopAllCoroutines();
            if (IsDisguised) Reveal();
        }

        void SetLayer(string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer < 0) return;
            foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
