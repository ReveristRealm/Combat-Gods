using System.Collections;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Corrupted Knight: Vortex Cleave. While winding up it drags nearby targets in, faster than a walk, so the
    /// player has to sprint out or get behind it before the wide swing lands.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class CleaveAbility : MonoBehaviour
    {
        [Tooltip("It starts the move when its target is this close.")]
        public float triggerRange = 4.5f;
        public float cooldown = 6f;

        [Header("Vortex")]
        public float windUp = 1.3f;
        public float pullRadius = 5.5f;
        [Tooltip("Metres per second. The player walks at 2.5 and sprints at 5.")]
        public float pullSpeed = 3.6f;
        [Tooltip("It stops dragging once the target is this close.")]
        public float pullStop = 1.3f;
        [Tooltip("The last moment of the wind-up, when it stops turning to follow.")]
        public float lockTime = 0.35f;

        [Header("Swing")]
        public float swingReach = 2.7f;
        [Range(30, 360)] public float swingArc = 200f;
        public float damageMultiplier = 1.7f;
        public float recovery = 0.8f;

        public bool IsCleaving { get; private set; }
        public bool IsPulling { get; private set; }

        EnemyBrain brain;
        Health health;
        float timer;
        GroundShape ring, danger;
        ParticleSystem swirl;
        static readonly int Attack2Hash = Animator.StringToHash("Attack2");

        void Awake() { brain = GetComponent<EnemyBrain>(); health = GetComponent<Health>(); }
        void OnEnable() { health.Died += Cancel; timer = 2f; }
        void OnDisable() { health.Died -= Cancel; Cancel(); }

        void Update()
        {
            if (IsCleaving || health.IsDead) return;
            timer -= Time.deltaTime;
            if (timer <= 0 && brain.State == EnemyState.Chase && brain.CanSeeTarget && brain.TargetDistance <= triggerRange)
                StartCoroutine(VortexCleave());
        }

        IEnumerator VortexCleave()
        {
            IsCleaving = true; IsPulling = true;
            brain.BeginAbility();
            swirl = AbilityVfx.VortexSwirl(transform, pullRadius);
            ring = GroundShape.Create("Vortex Ring", true, new Color(0.5f, 0f, 1f, 0f),
                new Color(0.55f, 0.05f, 1f, 0.25f), new Color(0.9f, 0.35f, 1f, 0.75f), new Color(0.6f, 0.1f, 1f, 0f));
            danger = GroundShape.Create("Cleave Danger", false, new Color(1f, 0f, 0.35f, 0f),
                new Color(0.9f, 0f, 0.35f, 0.1f), new Color(1f, 0.1f, 0.45f, 0.65f), new Color(1f, 0.2f, 0.5f, 0f));

            bool swung = false;
            for (float t = 0; t < windUp; t += Time.deltaTime)
            {
                // Rings sweep inward to show the pull; a steady ring shows how far the blade reaches.
                float r = Mathf.Lerp(pullRadius, 1.2f, Mathf.Repeat(t * 1.8f, 1f));
                ring.Set(transform.position, Mathf.Max(0, r - 0.8f), r, 1f);
                danger.Set(transform.position, 0.4f, swingReach, Mathf.Lerp(0.25f, 1f, t / windUp), 0f, 0.09f);

                if (t < windUp - lockTime && brain.Target)
                {
                    var flat = brain.Target.position - transform.position; flat.y = 0;
                    if (flat.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 1 - Mathf.Exp(-brain.turnSpeed * Time.deltaTime));
                }
                foreach (var victim in AbilityTargets.Within(transform.position, pullRadius))
                {
                    var inward = transform.position - victim.transform.position; inward.y = 0;
                    float gap = inward.magnitude - pullStop;
                    if (gap > 0) AbilityTargets.Shove(victim, inward.normalized * Mathf.Min(gap, pullSpeed * Time.deltaTime));
                }
                if (!swung && t >= windUp - 0.4f) // start the swing so the blade connects as the wind-up ends
                {
                    swung = true;
                    if (brain.animator) brain.animator.SetTrigger(Attack2Hash);
                    if (TryGetComponent<KnightArtsAbility>(out var arts)) arts.SwingTrail(0.65f);
                }
                yield return null;
            }

            IsPulling = false;
            ClearEffects();
            Swing();
            yield return new WaitForSeconds(recovery);

            timer = cooldown;
            IsCleaving = false;
            brain.EndAbility();
        }

        void Swing()
        {
            foreach (var victim in AbilityTargets.Within(transform.position, swingReach))
            {
                var to = victim.transform.position - transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, to) > swingArc * 0.5f) continue;
                victim.TakeDamage(brain.attackDamage * damageMultiplier, transform.position);
                AbilityTargets.Shove(victim, to.normalized * 1.2f);
            }
            AbilityVfx.CleaveSlash(transform, swingReach, swingArc);
        }

        void ClearEffects()
        {
            if (ring) Destroy(ring.gameObject);
            if (danger) Destroy(danger.gameObject);
            if (swirl) swirl.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void Cancel()
        {
            StopAllCoroutines();
            IsCleaving = false; IsPulling = false;
            ClearEffects();
        }
    }
}
