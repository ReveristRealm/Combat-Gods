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
        [Tooltip("Incoming damage is divided by this. 1 = normal, 5 = takes a fifth.")]
        public float armor = 1f;

        public float Current => current;
        public float Normalized => maxHealth <= 0 ? 0 : current / maxHealth;
        public bool IsDead { get; private set; }

        /// <summary>amount, world position the hit came from.</summary>
        public event Action<float, Vector3> Damaged;
        public event Action Died;
        /// <summary>Optional guard: gets each hit first (amount, where from). Return true to block it completely.</summary>
        public Func<float, Vector3, bool> Blocker;

        void Awake() { current = maxHealth; }

        public void TakeDamage(float amount, Vector3 hitFrom)
        {
            if (IsDead || amount <= 0) return;
            if (Blocker != null && Blocker(amount, hitFrom)) return;
            amount /= Mathf.Max(0.01f, armor);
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

        /// <summary>Sets health directly (a merged slime starting hurt). Never kills or revives.</summary>
        public void SetCurrent(float value) { if (!IsDead) current = Mathf.Clamp(value, 1f, maxHealth); }

        public void ResetHealth() { IsDead = false; current = maxHealth; }
    }
}
