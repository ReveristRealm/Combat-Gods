using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Chooses and runs one ability at a time, and leaves a breather between them.</summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class EnemyAbilityDirector : MonoBehaviour
    {
        public float gapBetweenAbilities = 1.1f;
        public float firstDelay = 1.5f;
        [Tooltip("Multiplies every cooldown (an enraged boss shrinks this).")]
        [Range(0.3f, 2f)] public float cooldownScale = 1f;
        [Tooltip("The brain stops at its attack range and leaves the fighting to abilities.")]
        public bool abilitiesReplaceBasicAttack;

        [Header("Poise")]
        [Tooltip("After flinching, ignore further flinches for this long, so a sword combo can't keep the enemy frozen. 0 = flinch on every hit.")]
        public float flinchEvery = 2.5f;
        [Tooltip("When hit while between moves, act again this soon instead of waiting out the full gap.")]
        public float counterDelay = 0.35f;

        public EnemyAbilityBase Current { get; private set; }
        public event System.Action<EnemyAbilityBase> AbilityStarted;

        EnemyBrain brain;
        Health health;
        EnemyAbilityBase[] abilities;
        float nextAllowed;
        bool flinchHandled;
        readonly List<EnemyAbilityBase> pool = new List<EnemyAbilityBase>();

        void Awake()
        {
            brain = GetComponent<EnemyBrain>(); health = GetComponent<Health>();
            abilities = GetComponents<EnemyAbilityBase>();
        }

        void OnEnable()
        {
            health.Died += Stop;
            health.Damaged += OnHurt;
            nextAllowed = Time.time + firstDelay;
            if (abilitiesReplaceBasicAttack) brain.externalAttack = true;
        }

        void OnDisable() { health.Died -= Stop; health.Damaged -= OnHurt; Stop(); }

        void OnHurt(float amount, Vector3 from)
        {
            // Being hit between moves makes the enemy answer quickly rather than stand there and take it.
            if (Current == null && !health.IsDead) nextAllowed = Mathf.Min(nextAllowed, Time.time + counterDelay);
        }

        void Update()
        {
            // Poise: one flinch, then super armour for a while.
            if (brain.State == EnemyState.Hurt)
            {
                if (!flinchHandled && flinchEvery > 0f) brain.AddSuperArmor(flinchEvery);
                flinchHandled = true;
            }
            else flinchHandled = false;

            if (Current != null || health.IsDead || Time.time < nextAllowed) return;
            if (brain.State != EnemyState.Chase || !brain.Target) return;

            pool.Clear(); float total = 0;
            foreach (var a in abilities) if (a && a.enabled && a.CanStart()) { pool.Add(a); total += a.weight; }
            if (pool.Count == 0) return;

            float roll = Random.value * total;
            EnemyAbilityBase chosen = pool[pool.Count - 1];
            foreach (var a in pool) { roll -= a.weight; if (roll <= 0) { chosen = a; break; } }
            StartCoroutine(Execute(chosen));
        }

        IEnumerator Execute(EnemyAbilityBase a)
        {
            Current = a; a.Running = true; a.ResetEvents();
            brain.BeginAbility();
            AbilityStarted?.Invoke(a);
            yield return StartCoroutine(a.Run());
            Finish(a);
        }

        void Finish(EnemyAbilityBase a)
        {
            a.Running = false;
            a.NextReady = Time.time + a.cooldown * cooldownScale;
            Current = null;
            nextAllowed = Time.time + gapBetweenAbilities;
            if (!health.IsDead) brain.EndAbility();
        }

        void Stop()
        {
            StopAllCoroutines();
            if (Current != null) { Current.Cancel(); Current.Running = false; Current = null; }
        }
    }
}
