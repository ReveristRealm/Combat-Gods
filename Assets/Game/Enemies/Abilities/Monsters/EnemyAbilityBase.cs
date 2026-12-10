using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    // ================================================================== VFX library

    // ================================================================== Ability base + director

    /// <summary>
    /// Base for the new monsters' abilities. Add as many as you like to an enemy next to an EnemyAbilityDirector; the
    /// director picks one that is off cooldown and in range. Everything tunable is a public field.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public abstract class EnemyAbilityBase : MonoBehaviour, IAnimEventListener
    {
        [Header("Selection")]
        public string abilityName;
        public float cooldown = 8f;
        public float minRange = 0f, maxRange = 12f;
        [Range(0.05f, 10f)] public float weight = 1f;
        public bool needsSight = true;

        [Header("Animation")]
        [Tooltip("Animator trigger this ability fires (the ability may fire others itself).")]
        public string trigger;
        [Tooltip("If an animation event never arrives, carry on after this many seconds.")]
        public float eventTimeout = 2.5f;

        [Header("Tuning")]
        public float telegraphSeconds = 1f;
        public float damage = 15f;
        public float knockback = 3f;

        public float NextReady { get; set; }
        public bool Running { get; set; }

        protected EnemyBrain brain;
        protected Health health;
        protected Animator animator;
        protected NavMeshAgent agent;
        protected FlightController flight;
        readonly HashSet<string> fired = new HashSet<string>();

        protected virtual void Awake()
        {
            brain = GetComponent<EnemyBrain>(); health = GetComponent<Health>(); agent = GetComponent<NavMeshAgent>();
            animator = brain.animator ? brain.animator : GetComponentInChildren<Animator>();
            flight = GetComponent<FlightController>();
            if (string.IsNullOrEmpty(abilityName)) abilityName = GetType().Name;
        }

        /// <summary>Can this be chosen right now? Override for special conditions.</summary>
        public virtual bool CanStart()
        {
            if (Time.time < NextReady || !brain.Target) return false;
            float d = brain.TargetDistance;
            if (d < minRange || d > maxRange) return false;
            return !needsSight || brain.CanSeeTarget;
        }

        public abstract IEnumerator Run();
        /// <summary>Remove anything left over (the enemy died or was interrupted).</summary>
        public virtual void Cancel() { }

        public void ResetEvents() => fired.Clear();
        public void OnAnimEvent(string key) { if (Running) fired.Add(key); }
        protected bool HasFired(string key) => fired.Contains(key);

        /// <summary>Waits for an animation event (turning to face the target); gives up after the timeout.</summary>
        protected IEnumerator WaitEvent(string key, bool face = true, float timeout = -1f)
        {
            if (timeout < 0) timeout = eventTimeout;
            for (float t = 0; !fired.Contains(key) && t < timeout; t += Time.deltaTime)
            {
                if (face) Face(TargetPos, 8f);
                yield return null;
            }
            fired.Remove(key);
        }

        protected void Fire(string triggerName)
        {
            if (animator && !string.IsNullOrEmpty(triggerName)) animator.SetTrigger(triggerName);
        }

        protected Vector3 TargetPos => brain.Target ? brain.Target.position : transform.position + transform.forward * 5f;
        protected Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        protected void Face(Vector3 worldPoint, float speed = 10f)
        {
            var d = Flat(worldPoint - transform.position);
            if (d.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1 - Mathf.Exp(-speed * Time.deltaTime));
        }

        /// <summary>Where the player will roughly be after the given time, from their recent movement.</summary>
        protected Vector3 Predict(float seconds)
        {
            var t = brain.Target; if (!t) return TargetPos;
            var cc = t.GetComponent<CharacterController>();
            var v = cc ? cc.velocity : Vector3.zero; v.y = 0;
            return t.position + v * seconds;
        }

        protected Transform FindBone(params string[] parts)
        {
            foreach (var part in parts)
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name.ToLowerInvariant().Contains(part.ToLowerInvariant())) return t;
            return null;
        }

        /// <summary>A point above a bone at the top of the model (a staff tip), or the bone itself.</summary>
        protected Vector3 TopOf(Transform bone, float inset = 0.1f)
        {
            var r = GetComponentInChildren<SkinnedMeshRenderer>();
            if (!bone) return transform.position + Vector3.up * 2f;
            if (!r) return bone.position;
            return new Vector3(bone.position.x, r.bounds.max.y - inset, bone.position.z);
        }

        protected float ClipRemainder(float seconds) => Mathf.Max(0.1f, seconds);
    }
}
