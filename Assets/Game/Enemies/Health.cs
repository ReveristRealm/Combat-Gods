using System;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Shared health for anything that can be hurt (enemies, player, bosses).
    /// Call TakeDamage from any attack. Other systems (UI, animation) subscribe to the events.
    /// </summary>
    public class Health : MonoBehaviour
    {
        public float maxHealth = 50f;
        [SerializeField] float current;

        public float Current => current;
        public float Normalized => maxHealth <= 0 ? 0 : current / maxHealth;
        public bool IsDead { get; private set; }

        /// <summary>amount, world position the hit came from.</summary>
        public event Action<float, Vector3> Damaged;
        public event Action Died;

        void Awake() { current = maxHealth; }

        public void TakeDamage(float amount, Vector3 hitFrom)
        {
            if (IsDead || amount <= 0) return;
            current = Mathf.Max(0, current - amount);
            if (current <= 0) IsDead = true;      // set first so listeners can tell a killing blow
            Damaged?.Invoke(amount, hitFrom);
            if (IsDead) Died?.Invoke();
        }

        public void Heal(float amount)
        {
            if (IsDead) return;
            current = Mathf.Min(maxHealth, current + amount);
        }

        public void ResetHealth() { IsDead = false; current = maxHealth; }
    }
}
