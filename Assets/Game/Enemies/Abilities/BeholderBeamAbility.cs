using System.Collections;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Beholder: a ranged attack cycle. In range it stops, charges, fires a beam bolt, then overheats and
    /// stands dizzy for a few seconds before it can move or attack again.
    /// The bolt flies straight, so stepping aside dodges it.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class BeholderBeamAbility : MonoBehaviour
    {
        [Tooltip("Seconds from starting the attack animation until the bolt leaves the eye.")]
        public float chargeTime = 0.45f;
        [Tooltip("Total length of the attack before it overheats.")]
        public float attackTime = 0.8f;
        public float stunDuration = 3f;
        public float boltSpeed = 13f;
        public float eyeForward = 0.75f;

        public bool IsStunned { get; private set; }

        EnemyBrain brain;
        Health health;
        float cooldown;
        bool busy;
        GameObject chargeOrb;
        ParticleSystem smoke;

        static readonly int AttackHash = Animator.StringToHash("Attack");
        static readonly int DizzyHash = Animator.StringToHash("Dizzy");

        void Awake()
        {
            brain = GetComponent<EnemyBrain>(); health = GetComponent<Health>();
            brain.externalAttack = true;
        }

        void OnEnable() { health.Died += Cancel; }
        void OnDisable() { health.Died -= Cancel; Cancel(); }

        Vector3 Eye => transform.position + Vector3.up * brain.eyeHeight + transform.forward * eyeForward;

        void Update()
        {
            if (busy || health.IsDead) return;
            cooldown -= Time.deltaTime;
            if (cooldown <= 0 && brain.State == EnemyState.Chase && brain.CanSeeTarget && brain.TargetDistance <= brain.attackRange)
                StartCoroutine(AttackCycle());
        }

        IEnumerator AttackCycle()
        {
            busy = true;
            brain.BeginAbility(); // stops the NavMeshAgent
            if (brain.animator) brain.animator.SetTrigger(AttackHash);

            var target = brain.Target;
            var aim = target ? target.position + Vector3.up * 0.9f : Eye + transform.forward;
            chargeOrb = AbilityVfx.ChargeOrb(transform);
            for (float t = 0; t < chargeTime; t += Time.deltaTime)
            {
                if (target) // keeps tracking while charging; the direction locks when the bolt fires
                {
                    aim = target.position + Vector3.up * 0.9f;
                    var flat = target.position - transform.position; flat.y = 0;
                    if (flat.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 1 - Mathf.Exp(-brain.turnSpeed * Time.deltaTime));
                }
                chargeOrb.transform.position = Eye;
                chargeOrb.transform.localScale = Vector3.one * Mathf.Lerp(0.1f, 0.55f, t / chargeTime);
                yield return null;
            }
            Destroy(chargeOrb);
            BeamBolt.Fire(this, Eye, (aim - Eye).normalized, boltSpeed, brain.attackDamage);

            yield return new WaitForSeconds(Mathf.Max(0, attackTime - chargeTime));

            // Overheated.
            IsStunned = true;
            if (brain.animator) brain.animator.SetBool(DizzyHash, true);
            smoke = AbilityVfx.OverheatSmoke(transform, brain.eyeHeight + 0.55f);
            yield return new WaitForSeconds(stunDuration);

            cooldown = brain.attackCooldown;
            Cancel();
            brain.EndAbility(); // movement resumes
        }

        void Cancel()
        {
            StopAllCoroutines();
            busy = false; IsStunned = false;
            if (chargeOrb) Destroy(chargeOrb);
            if (smoke) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (brain && brain.animator) brain.animator.SetBool(DizzyHash, false);
        }
    }

    /// <summary>The Beholder's projectile: flies straight, hurts the first opponent it touches, bursts on walls.</summary>
    public class BeamBolt : MonoBehaviour
    {
        const float Radius = 0.25f, MaxLife = 2f;

        Transform owner;
        Vector3 direction;
        float speed, damage, age;
        readonly RaycastHit[] hits = new RaycastHit[16];

        public static BeamBolt Fire(BeholderBeamAbility source, Vector3 from, Vector3 direction, float speed, float damage)
        {
            var go = new GameObject("Beholder Bolt");
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(direction));
            var bolt = go.AddComponent<BeamBolt>();
            bolt.owner = source.transform; bolt.direction = direction; bolt.speed = speed; bolt.damage = damage;
            AbilityVfx.DressBolt(go.transform);
            return bolt;
        }

        void Update()
        {
            float step = speed * Time.deltaTime;
            // Ignore Raycast layer (loot) is left out of the mask.
            int count = Physics.SphereCastNonAlloc(transform.position, Radius, direction, hits, step, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue; Collider struck = null;
            for (int i = 0; i < count; i++)
            {
                var c = hits[i].collider;
                if (c.GetComponentInParent<EnemyBrain>() || (owner && c.transform.IsChildOf(owner))) continue; // flies past other enemies
                if (hits[i].distance < nearest) { nearest = hits[i].distance; struck = c; }
            }
            if (struck)
            {
                var victim = struck.GetComponentInParent<Health>();
                if (victim && EnemyBrain.IsOpponent(victim)) victim.TakeDamage(damage, owner ? owner.position : transform.position);
                Burst(transform.position + direction * nearest);
                return;
            }
            transform.position += direction * step;
            age += Time.deltaTime;
            if (age > MaxLife) Burst(transform.position);
        }

        void Burst(Vector3 at)
        {
            AbilityVfx.BoltImpact(at);
            foreach (var ps in GetComponentsInChildren<ParticleSystem>()) // let the trail fade on its own
            {
                ps.transform.SetParent(null, true);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            Destroy(gameObject);
        }
    }
}
