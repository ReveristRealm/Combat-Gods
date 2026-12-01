using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// TurtleShell: once, below half health, it pulls into its shell and attacks.
    /// Kinetic Rebound: it spins and ricochets at its target, knocking back whatever it hits.
    /// Parry: hit it just as it closes in and it flips over, helpless and taking extra damage.
    /// (Strikes against the shell are counted by ThermalShockwaveAbility.)
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class FortifyAbility : MonoBehaviour
    {
        public enum Phase { Ready, WindUp, Rebound, Flipped, Done }

        [Header("Shell")]
        [Range(0.05f, 0.95f)] public float healthThreshold = 0.5f;
        [Tooltip("Incoming damage is divided by this much more while spinning.")]
        public float armorMultiplier = 5f;
        public float windUp = 0.8f;

        [Header("Rebound spin")]
        public float duration = 4f;
        public float spinSpeed = 7.5f;
        public float turnRate = 110f;
        public float spinDamage = 14f;
        public float hitRadius = 1.25f;
        public float knockback = 2.2f;

        [Header("Parry")]
        [Tooltip("A hit lands as a parry when the attacker is this close and the shell is heading at them.")]
        public float parryDistance = 2.8f;
        public float flippedTime = 3.5f;
        [Tooltip("Damage multiplier while upside down.")]
        public float weakPointMultiplier = 2.5f;

        public Phase Current { get; private set; } = Phase.Ready;
        public bool HasFortified => Current != Phase.Ready;
        public bool IsFortified => Current != Phase.Ready && Current != Phase.Done;

        Health health;
        EnemyBrain brain;
        float armorBefore;
        Vector3 heading, modelPosition;
        Quaternion modelRotation;
        Transform model;
        ParticleSystem dust;
        GameObject weakPoint;
        readonly Dictionary<Health, float> nextHit = new Dictionary<Health, float>();

        static readonly int FortifiedHash = Animator.StringToHash("Fortified");
        static readonly int FlippedHash = Animator.StringToHash("Flipped");

        void Awake() { health = GetComponent<Health>(); brain = GetComponent<EnemyBrain>(); }
        void OnEnable() { health.Damaged += OnDamaged; health.Died += End; }
        void OnDisable() { health.Damaged -= OnDamaged; health.Died -= End; End(); }

        void OnDamaged(float amount, Vector3 from)
        {
            if (Current == Phase.Ready)
            {
                if (!health.IsDead && health.Normalized < healthThreshold) StartCoroutine(Fortify());
                return;
            }
            if (Current != Phase.WindUp && Current != Phase.Rebound) return;
            if (!health.IsDead) TryParry(from);
        }

        /// <summary>
        /// A heavy attack that connects with the spinning shell flips it from any angle or distance it can reach.
        /// The player has no heavy attack yet; call this from it when it exists.
        /// </summary>
        public bool HeavyStrike()
        {
            if (Current != Phase.Rebound || health.IsDead) return false;
            StopAllCoroutines();
            StartCoroutine(Flip());
            return true;
        }

        /// <summary>Flips the shell if it is rushing an attacker who is close enough. A parry system can call this too.</summary>
        public bool TryParry(Vector3 attacker)
        {
            if (Current != Phase.Rebound) return false;
            var toAttacker = attacker - transform.position; toAttacker.y = 0;
            if (toAttacker.magnitude > parryDistance || Vector3.Dot(heading, toAttacker.normalized) < 0.35f) return false;
            StopAllCoroutines();
            StartCoroutine(Flip());
            return true;
        }

        IEnumerator Fortify()
        {
            Current = Phase.WindUp;
            nextHit.Clear();
            brain.BeginAbility();                     // we steer it ourselves from here
            if (brain.animator)
            {
                brain.animator.SetBool(FortifiedHash, true);
                model = brain.animator.transform;
                modelPosition = model.localPosition; modelRotation = model.localRotation;
            }
            armorBefore = health.armor;
            health.armor = armorBefore * armorMultiplier;
            dust = AbilityVfx.FortifyDust(transform.position);

            float spin = 0;
            for (float t = 0; t < windUp; t += Time.deltaTime) // revs up on the spot
            {
                spin += Mathf.Lerp(90f, 1400f, t / windUp) * Time.deltaTime;
                Spin(spin);
                yield return null;
            }

            Current = Phase.Rebound;
            heading = TowardTarget(transform.forward);
            var agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            float bounceLock = 0;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                spin += 1400f * Time.deltaTime;
                Spin(spin);
                bounceLock -= Time.deltaTime;

                var wanted = TowardTarget(heading);
                var target = brain.Target;
                float distance = target ? AbilityTargets.FlatDistance(transform.position, target.position) : 0;
                // Curves toward the target; once it has overshot, it rebounds straight back.
                if (target && distance > 4f && Vector3.Dot(heading, wanted) < 0 && bounceLock <= 0) Bounce(wanted, ref bounceLock);
                else heading = Vector3.RotateTowards(heading, wanted, turnRate * Mathf.Deg2Rad * Time.deltaTime, 0);

                var step = heading * spinSpeed * Time.deltaTime;
                var before = transform.position;
                if (agent.isOnNavMesh) agent.Move(step); // stays on walkable ground
                var moved = transform.position - before; moved.y = 0;
                if (Time.deltaTime > 0 && moved.magnitude < step.magnitude * 0.5f && bounceLock <= 0) // hit a wall or edge
                    Bounce(Quaternion.Euler(0, Random.Range(-35f, 35f), 0) * -heading, ref bounceLock);

                foreach (var victim in AbilityTargets.Within(transform.position, hitRadius))
                {
                    if (victim.transform.position.y > transform.position.y + 0.9f) continue; // jumped over
                    if (nextHit.TryGetValue(victim, out var time) && Time.time < time) continue;
                    nextHit[victim] = Time.time + 1f;
                    victim.TakeDamage(spinDamage, transform.position);
                    AbilityTargets.Shove(victim, heading * knockback);
                    AbilityVfx.Sparks(victim.transform.position + Vector3.up * 0.7f, new Color(1f, 0.7f, 0.2f), 22);
                    Bounce(Quaternion.Euler(0, Random.Range(-60f, 60f), 0) * -heading, ref bounceLock);
                }
                if (dust) dust.transform.position = transform.position + Vector3.up * 0.15f;
                yield return null;
            }

            RestoreModel();
            End();
        }

        Vector3 TowardTarget(Vector3 fallback)
        {
            if (!brain.Target) return fallback;
            var d = brain.Target.position - transform.position; d.y = 0;
            return d.sqrMagnitude > 0.04f ? d.normalized : fallback;
        }

        void Bounce(Vector3 direction, ref float bounceLock)
        {
            direction.y = 0;
            heading = direction.normalized;
            bounceLock = 0.35f;
            AbilityVfx.Sparks(transform.position + Vector3.up * 0.4f, new Color(1f, 0.85f, 0.4f), 12);
        }

        void Spin(float angle)
        {
            if (model) model.localRotation = Quaternion.Euler(0, angle, 0) * modelRotation;
        }

        IEnumerator Flip()
        {
            Current = Phase.Flipped;
            StopDust();
            health.armor = armorBefore / weakPointMultiplier;
            if (brain.animator) { brain.animator.SetBool(FortifiedHash, false); brain.animator.SetBool(FlippedHash, true); }
            FloatingText.Show("PARRY!", transform.position + Vector3.up * 2.4f, new Color(1f, 0.9f, 0.3f));
            AbilityVfx.Sparks(transform.position + Vector3.up * 0.8f, new Color(1f, 0.95f, 0.5f), 40);
            weakPoint = AbilityVfx.WeakPoint(transform, 1.35f);

            const float tumble = 0.35f, height = 1.1f;
            for (float t = 0; t < flippedTime; t += Time.deltaTime)
            {
                // Tumble onto its back, lie there, then roll upright at the end.
                float k = Mathf.Clamp01(Mathf.Min(t / tumble, (flippedTime - t) / tumble));
                if (model)
                {
                    model.localRotation = Quaternion.Euler(0, 0, 180f * k) * modelRotation;
                    model.localPosition = modelPosition + Vector3.up * (height * k + Mathf.Sin(k * Mathf.PI) * 0.7f);
                }
                if (weakPoint) weakPoint.transform.localScale = Vector3.one * (0.85f + Mathf.PingPong(Time.time * 1.6f, 0.3f));
                yield return null;
            }
            End();
        }

        void StopDust()
        {
            if (dust) dust.Stop(true, ParticleSystemStopBehavior.StopEmitting); // let the last puffs fade
        }

        void RestoreModel()
        {
            if (model) { model.localRotation = modelRotation; model.localPosition = modelPosition; }
        }

        void End()
        {
            if (!IsFortified) return;
            Current = Phase.Done;
            StopAllCoroutines();
            StopDust();
            RestoreModel();
            if (weakPoint) Destroy(weakPoint);
            health.armor = armorBefore;
            if (brain.animator) { brain.animator.SetBool(FortifiedHash, false); brain.animator.SetBool(FlippedHash, false); }
            brain.EndAbility();                       // movement and attacks resume
        }
    }
}
