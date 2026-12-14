using UnityEngine;
using UnityEngine.InputSystem;

namespace CombatGods.LocalPlaytest
{
    public sealed class SecretCommaAttack : MonoBehaviour
    {
        private const float AttackRange = 5.5f;

        private InputAction commaAttack;
        private ExplorerPlayer player;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Spawn()
        {
            if (FindAnyObjectByType<SecretCommaAttack>())
                return;

            var go = new GameObject("LocalSecretCommaAttack");
            DontDestroyOnLoad(go);
            go.AddComponent<SecretCommaAttack>();
        }

        private void Awake()
        {
            commaAttack = new InputAction("SecretCommaAttack", InputActionType.Button, "<Keyboard>/comma");
        }

        private void OnEnable()
        {
            commaAttack.performed += OnCommaPressed;
            commaAttack.Enable();
        }

        private void OnDisable()
        {
            commaAttack.performed -= OnCommaPressed;
            commaAttack.Disable();
        }

        private void OnDestroy() => commaAttack?.Dispose();

        private void OnCommaPressed(InputAction.CallbackContext context)
        {
            if (MossgateStory.OpeningActive) return;
            if (!player)
                player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player)
                return;

            Vector3 origin = player.transform.position;
            EnemyBrain nearest = null;
            float bestSqr = AttackRange * AttackRange;

            foreach (var enemy in FindObjectsByType<EnemyBrain>(FindObjectsSortMode.None))
            {
                if (!enemy || !enemy.isActiveAndEnabled)
                    continue;
                var h = enemy.GetComponent<Health>();
                if (!h || h.IsDead)
                    continue;

                float sqr = (enemy.transform.position - origin).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    nearest = enemy;
                }
            }

            if (!nearest)
                return;

            var targetHealth = nearest.GetComponent<Health>();
            if (!targetHealth)
                return;

            float damage = Mathf.Max(1f, Mathf.Ceil(targetHealth.maxHealth / 3f));
            PlayerCombat.ApplyPlayerDamage(targetHealth, damage, origin, awardExperience: false);
        }
    }
}
