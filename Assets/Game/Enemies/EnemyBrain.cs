using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    public enum EnemyState { Idle, Chase, Attack, Hurt, Dead, Return }

    /// <summary>
    /// Basic melee enemy: waits at its post, SEES the player (forward cone + clear line of sight), chases on the
    /// NavMesh, attacks, reacts to hits, dies. If it loses sight of the player it goes to where it last saw them,
    /// searches briefly, then walks back to its post. A leash stops it chasing across the whole map.
    /// Tune everything per enemy type in the inspector (see Slime / Turtle prefabs).
    /// Animator parameters expected: Speed (float), Attack (trigger), Hit (trigger), Dead (bool).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent), typeof(Health))]
    public class EnemyBrain : MonoBehaviour
    {
        [Header("Vision")]
        [Tooltip("How far it can spot you while idle (must be inside the cone and in line of sight).")]
        [UnityEngine.Serialization.FormerlySerializedAs("aggroRange")] public float sightRange = 12f;
        [Tooltip("Total width of the vision cone in degrees.")]
        [Range(20, 360)] public float sightAngle = 130f;
        [Tooltip("It notices you inside this radius even from behind (as long as nothing blocks the view).")]
        public float awarenessRadius = 3f;
        [Tooltip("Once chasing, it keeps seeing you out to this distance (any direction, needs line of sight).")]
        [UnityEngine.Serialization.FormerlySerializedAs("loseRange")] public float loseSightRange = 16f;
        public float eyeHeight = 1.2f;
        [Tooltip("Seconds it keeps searching at your last known spot before giving up.")]
        public float memorySeconds = 3f;
        [Tooltip("Max distance from its post. Beyond this it gives up and walks home.")]
        public float leashDistance = 30f;
        public bool healOnReturn = true;

        [Header("Movement")]
        public float moveSpeed = 3f;
        public float turnSpeed = 10f;

        [Header("Attack")]
        public float attackRange = 1.6f;
        public float attackDamage = 8f;
        [Tooltip("Seconds from starting the attack animation until the hit lands.")]
        public float attackWindup = 0.45f;
        [Tooltip("Total seconds the enemy is locked into the attack.")]
        public float attackDuration = 0.9f;
        public float attackCooldown = 1.2f;
        [Range(10, 180)] public float attackArc = 100f;

        [Header("Heavy attack (second pattern)")]
        [Range(0, 1)] public float heavyChance = 0.3f;
        public float heavyDamageMultiplier = 1.7f;
        public float heavyWindup = 0.8f;
        public float heavyDuration = 1.5f;

        [Header("Reactions")]
        public float hurtStun = 0.4f;
        public float despawnDelay = 4f;

        [Header("References")]
        public Animator animator;

        public EnemyState State { get; private set; } = EnemyState.Idle;

        NavMeshAgent agent;
        Health health;
        Transform target;
        Health targetHealth;
        float stateTimer, cooldownTimer, lostSightTimer, retargetTimer;
        ExplorerPlayer player;
        Vector3 home, lastKnown;
        Quaternion homeRotation;
        bool damageDealt, heavy;
        float curWindup, curDuration;

        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int AttackHash = Animator.StringToHash("Attack");
        static readonly int Attack2Hash = Animator.StringToHash("Attack2");
        static readonly int HitHash = Animator.StringToHash("Hit");
        static readonly int DeadHash = Animator.StringToHash("Dead");

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            if (!animator) animator = GetComponentInChildren<Animator>();
            agent.speed = moveSpeed;
            agent.stoppingDistance = attackRange * 0.8f;
            agent.updateRotation = false;
            home = transform.position; homeRotation = transform.rotation;
        }

        void OnEnable()
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        void OnDisable()
        {
            health.Damaged -= OnDamaged;
            health.Died -= OnDied;
        }

        void Update()
        {
            if (State == EnemyState.Dead)
            {
                // Die clips loop on import; hold the final pose instead of re-dying.
                if (animator && animator.speed > 0 && !animator.IsInTransition(0))
                {
                    var info = animator.GetCurrentAnimatorStateInfo(0);
                    if (info.IsName("Die") && info.normalizedTime >= 0.97f)
                    {
                        animator.Play("Die", 0, 0.99f); // snap to the last frame, then hold it
                        animator.Update(0);
                        animator.speed = 0;
                    }
                }
                return;
            }
            cooldownTimer -= Time.deltaTime;
            FindTarget();

            switch (State)
            {
                case EnemyState.Idle: UpdateIdle(); break;
                case EnemyState.Chase: UpdateChase(); break;
                case EnemyState.Attack: UpdateAttack(); break;
                case EnemyState.Hurt: UpdateHurt(); break;
                case EnemyState.Return: UpdateReturn(); break;
            }

            if (animator) animator.SetFloat(SpeedHash, agent.velocity.magnitude, 0.1f, Time.deltaTime);
        }

        // Targets are the player and any player dummies. A dummy in view acts as a lure and wins over the
        // player (it's there for testing). Otherwise stick with the current target while fighting.
        void FindTarget()
        {
            if (!target || (targetHealth && targetHealth.IsDead)) { target = null; targetHealth = null; }
            bool engaged = State == EnemyState.Chase || State == EnemyState.Attack || State == EnemyState.Hurt;
            if (target && engaged && (IsDummy(target) || State != EnemyState.Chase)) return;
            retargetTimer -= Time.deltaTime;
            if (target && retargetTimer > 0) return;
            retargetTimer = 0.2f;

            Transform best = null; Health bestHealth = null; int bestScore = -1; float bestDistance = float.MaxValue;
            foreach (var (candidate, candidateHealth) in Candidates())
            {
                bool seen = CanSee(candidate, false);
                int score = seen ? (IsDummy(candidate) ? 2 : 1) : 0;
                float distance = FlatDistance(candidate.position);
                if (score > bestScore || (score == bestScore && distance < bestDistance))
                { best = candidate; bestHealth = candidateHealth; bestScore = score; bestDistance = distance; }
            }
            if (engaged && target && bestScore < 2) return;   // mid-chase, only a visible dummy pulls us away
            target = best; targetHealth = bestHealth;
        }

        static bool IsDummy(Transform t) => t.TryGetComponent<TrainingDummy>(out var d) && d.isPlayerDummy;

        System.Collections.Generic.IEnumerable<(Transform, Health)> Candidates()
        {
            if (!player) player = FindAnyObjectByType<ExplorerPlayer>();
            if (player)
            {
                var h = player.GetComponent<Health>();
                if (!h || !h.IsDead) yield return (player.transform, h); // don't keep fighting a dead player
            }
            foreach (var dummy in TrainingDummy.All)
                if (dummy.isPlayerDummy && !dummy.Health.IsDead) yield return (dummy.transform, dummy.Health);
        }

        float FlatDistance(Vector3 point)
        {
            var d = point - transform.position; d.y = 0; return d.magnitude;
        }

        float DistanceToTarget()
        {
            var d = target.position - transform.position; d.y = 0; return d.magnitude;
        }

        /// <summary>Vision: range, forward cone (or very close), and nothing solid in the way.</summary>
        bool CanSee(bool alreadyChasing) => target && CanSee(target, alreadyChasing);

        bool CanSee(Transform subject, bool alreadyChasing)
        {
            float dist = FlatDistance(subject.position);
            if (dist > (alreadyChasing ? loseSightRange : sightRange)) return false;

            var eye = transform.position + Vector3.up * eyeHeight;
            var aim = subject.position + Vector3.up * 1f;
            var toAim = aim - eye;

            if (!alreadyChasing && dist > awarenessRadius && !IsDummy(subject)) // dummies are noticed from any side
            {
                var flat = subject.position - transform.position; flat.y = 0;
                if (Vector3.Angle(transform.forward, flat) > sightAngle * 0.5f) return false; // outside the cone
            }
            // Line of sight: the first solid thing hit must be the target (or us).
            if (Physics.Raycast(eye, toAim.normalized, out var hit, toAim.magnitude, ~0, QueryTriggerInteraction.Ignore))
                return hit.transform.IsChildOf(subject) || hit.transform.IsChildOf(transform);
            return true;
        }

        float DistanceFromHome()
        {
            var d = transform.position - home; d.y = 0; return d.magnitude;
        }

        void UpdateIdle()
        {
            if (CanSee(false)) SpotTarget();
            else FaceDirection(homeRotation * Vector3.forward); // settle back into the post's facing
        }

        void SpotTarget()
        {
            lastKnown = target.position; lostSightTimer = 0;
            SetState(EnemyState.Chase);
        }

        void UpdateChase()
        {
            if (!target) { SetState(EnemyState.Return); return; }

            bool sees = CanSee(true);
            if (sees) { lastKnown = target.position; lostSightTimer = 0; }
            else lostSightTimer += Time.deltaTime;

            // Give up: lost the player for too long, or dragged too far from the post.
            if (lostSightTimer > memorySeconds || DistanceFromHome() > leashDistance) { SetState(EnemyState.Return); return; }

            if (sees && DistanceToTarget() <= attackRange && cooldownTimer <= 0) { SetState(EnemyState.Attack); return; }

            agent.isStopped = false;
            agent.SetDestination(sees ? target.position : lastKnown); // no sight: head to where we last saw them
            FaceDirection(agent.desiredVelocity);
        }

        void UpdateReturn()
        {
            // Only re-notice the player once we're well back inside our territory.
            if (target && DistanceFromHome() < leashDistance * 0.7f && CanSee(false)) { SpotTarget(); return; }

            agent.isStopped = false;
            agent.SetDestination(home);
            FaceDirection(agent.desiredVelocity);
            // The agent stops short of its target by its stopping distance, so judge "home" by our own distance.
            if (DistanceFromHome() <= Mathf.Max(1.5f, agent.stoppingDistance + 0.5f))
            {
                if (healOnReturn) health.Heal(health.maxHealth);
                SetState(EnemyState.Idle);
            }
        }

        void UpdateAttack()
        {
            stateTimer += Time.deltaTime;
            if (target) FaceDirection(target.position - transform.position);

            if (!damageDealt && stateTimer >= curWindup)
            {
                damageDealt = true;
                DealDamage();
            }
            if (stateTimer >= curDuration)
            {
                cooldownTimer = attackCooldown;
                SetState(EnemyState.Chase);
            }
        }

        void UpdateHurt()
        {
            stateTimer += Time.deltaTime;
            if (stateTimer >= hurtStun) SetState(EnemyState.Chase);
        }

        void DealDamage()
        {
            if (!target || !targetHealth) return;
            var toTarget = target.position - transform.position; toTarget.y = 0;
            if (toTarget.magnitude > attackRange + 0.5f) return;                 // player stepped away
            if (Vector3.Angle(transform.forward, toTarget) > attackArc * 0.5f) return; // player dodged around
            targetHealth.TakeDamage(heavy ? attackDamage * heavyDamageMultiplier : attackDamage, transform.position);
        }

        void FaceDirection(Vector3 dir)
        {
            dir.y = 0;
            if (dir.sqrMagnitude < 0.001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir),
                1 - Mathf.Exp(-turnSpeed * Time.deltaTime));
        }

        void SetState(EnemyState next)
        {
            State = next;
            stateTimer = 0;
            switch (next)
            {
                case EnemyState.Idle:
                case EnemyState.Attack:
                case EnemyState.Hurt:
                    if (agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
                    break;
                case EnemyState.Chase:
                case EnemyState.Return:
                    agent.isStopped = false;
                    break;
            }
            if (next == EnemyState.Attack)
            {
                damageDealt = false;
                heavy = heavyChance > 0 && Random.value < heavyChance;
                curWindup = heavy ? heavyWindup : attackWindup;
                curDuration = heavy ? heavyDuration : attackDuration;
                if (animator) animator.SetTrigger(heavy ? Attack2Hash : AttackHash);
            }
        }

        void OnDamaged(float amount, Vector3 from)
        {
            if (State == EnemyState.Dead || health.IsDead) return; // killing blow goes straight to OnDied
            if (animator) { animator.ResetTrigger(AttackHash); animator.ResetTrigger(Attack2Hash); animator.SetTrigger(HitHash); }
            lastKnown = from; lostSightTimer = 0;   // being hit reveals where the attacker is
            foreach (var (candidate, candidateHealth) in Candidates())   // turn on whoever hit us
                if ((candidate.position - from).sqrMagnitude < 1f) { target = candidate; targetHealth = candidateHealth; break; }
            SetState(EnemyState.Hurt);
        }

        void OnDied()
        {
            State = EnemyState.Dead;
            if (agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
            agent.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (animator)
            {
                animator.ResetTrigger(AttackHash); animator.ResetTrigger(Attack2Hash); animator.ResetTrigger(HitHash);
                animator.SetFloat(SpeedHash, 0); animator.SetBool(DeadHash, true);
            }
            Destroy(gameObject, despawnDelay);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, attackRange);
            Gizmos.color = new Color(1, 0.9f, 0.1f); // vision cone
            var p = transform.position + Vector3.up * eyeHeight;
            foreach (var side in new[] { -1f, 1f })
                Gizmos.DrawLine(p, p + Quaternion.Euler(0, side * sightAngle * 0.5f, 0) * transform.forward * sightRange);
            Gizmos.DrawWireSphere(transform.position, awarenessRadius);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(Application.isPlaying ? home : transform.position, leashDistance);
        }
    }
}
