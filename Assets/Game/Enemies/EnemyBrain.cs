using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    public enum EnemyState { Idle, Chase, Attack, Hurt, Dead, Return, Ability }

    /// <summary>Put on an enemy to replace what its heavy attack does when the swing lands.</summary>
    public interface IHeavyHit { void HeavyHit(float damage); }

    /// <summary>
    /// Basic melee enemy: strolls around its post, SEES the player (forward cone + clear line of sight), chases on the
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

        [Header("Idle wandering")]
        [Tooltip("How far from its post it strolls while idle. 0 = stand still.")]
        public float wanderRadius = 6f;
        [Tooltip("Stroll speed as a fraction of chase speed.")]
        [Range(0.1f, 1f)] public float wanderSpeedFactor = 0.45f;
        [Tooltip("Random pause (seconds) between strolls.")]
        public Vector2 wanderPause = new Vector2(1f, 3.5f);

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
        /// <summary>True if it was fighting when it died (so anything it leaves behind keeps fighting).</summary>
        public bool WasFightingAtDeath { get; private set; }
        bool Fighting => State == EnemyState.Chase || State == EnemyState.Attack || State == EnemyState.Hurt || State == EnemyState.Ability;

        /// <summary>Set by an ability that runs its own attack cycle: the brain only closes in and aims.</summary>
        [System.NonSerialized] public bool externalAttack;
        /// <summary>Raised after a normal attack hurts something (the victim and the damage).</summary>
        public event System.Action<Health, float> DealtDamage;
        public Transform Target => target;
        public bool CanSeeTarget => target && CanSee(true);
        public float TargetDistance => target ? DistanceToTarget() : float.MaxValue;
        EnemyState stateBeforeAbility;

        /// <summary>Things enemies are allowed to hurt: the player, player dummies and player structures.</summary>
        public static bool IsOpponent(Health h) =>
            h.GetComponent<ExplorerPlayer>() || h.GetComponent<PlayerStructure>()
            || (h.TryGetComponent<TrainingDummy>(out var d) && d.isPlayerDummy);

        readonly System.Collections.Generic.Dictionary<Object, float> speedBuffs = new System.Collections.Generic.Dictionary<Object, float>();

        /// <summary>Strongest active speed buff wins; buffs don't stack.</summary>
        public float SpeedMultiplier
        {
            get { float best = 1f; foreach (var v in speedBuffs.Values) best = Mathf.Max(best, v); return best; }
        }
        public void AddSpeedBuff(Object source, float multiplier) { speedBuffs[source] = multiplier; ApplySpeed(); }
        public void RemoveSpeedBuff(Object source) { if (speedBuffs.Remove(source)) ApplySpeed(); }

        void ApplySpeed()
        {
            if (agent) agent.speed = moveSpeed * (strolling ? wanderSpeedFactor : 1f) * SpeedMultiplier;
        }

        float superArmorUntil;
        /// <summary>While true, hits still hurt but don't interrupt: no flinch, and attacks finish.</summary>
        public bool HasSuperArmor => Time.time < superArmorUntil;
        public void AddSuperArmor(float seconds) => superArmorUntil = Mathf.Max(superArmorUntil, Time.time + seconds);

        /// <summary>When the last ability finished, so special moves can leave a breather between them.</summary>
        public float LastAbilityEnd { get; private set; } = -100f;

        /// <summary>An ability takes over: the enemy stands still and doesn't flinch or attack until EndAbility.</summary>
        public void BeginAbility()
        {
            if (State == EnemyState.Dead) return;
            if (State != EnemyState.Ability) stateBeforeAbility = State;
            if (animator) { animator.ResetTrigger(AttackHash); animator.ResetTrigger(Attack2Hash); animator.ResetTrigger(HitHash); }
            SetState(EnemyState.Ability);
        }

        public void EndAbility()
        {
            if (State != EnemyState.Ability) return;
            LastAbilityEnd = Time.time;
            lostSightTimer = 0;
            if (stateBeforeAbility == EnemyState.Idle) SetState(EnemyState.Idle); // wasn't fighting, so don't start now
            else SetState(target ? EnemyState.Chase : EnemyState.Return);
        }

        /// <summary>Take over another enemy's post, target and fight (used when a slime splits).</summary>
        public void Inherit(EnemyBrain parent)
        {
            home = parent.home; lastKnown = parent.lastKnown;
            target = parent.target; targetHealth = parent.targetHealth;
            if (parent.WasFightingAtDeath) { lostSightTimer = 0; SetState(EnemyState.Chase); }
        }

        NavMeshAgent agent;
        Health health;
        Transform target;
        Health targetHealth;
        float stateTimer, cooldownTimer, lostSightTimer, retargetTimer, pauseTimer, strollTimer;
        bool strolling;
        ExplorerPlayer player;
        Vector3 home, lastKnown;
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
            home = transform.position;
            pauseTimer = Random.Range(0f, wanderPause.y);   // so a group doesn't move in step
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
            bool engaged = Fighting;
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
            foreach (var structure in PlayerStructure.All)
                if (!structure.Health.IsDead) yield return (structure.transform, structure.Health);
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
            else Wander();
        }

        /// <summary>Stroll to a random walkable spot near the post, pause, repeat.</summary>
        void Wander()
        {
            if (wanderRadius <= 0 || !agent.isOnNavMesh) return;

            if (strolling)
            {
                strollTimer += Time.deltaTime;
                FaceDirection(agent.desiredVelocity);
                bool arrived = !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f;
                if (arrived || strollTimer > 10f) // the timeout covers getting stuck
                {
                    strolling = false; ApplySpeed();
                    agent.isStopped = true; agent.ResetPath();
                    pauseTimer = Random.Range(wanderPause.x, wanderPause.y);
                }
                return;
            }

            pauseTimer -= Time.deltaTime;
            if (pauseTimer > 0) return;

            var offset = Random.insideUnitCircle * wanderRadius;
            var guess = home + new Vector3(offset.x, 0, offset.y);
            var path = new NavMeshPath();
            // Only take spots that are a real step away and fully reachable.
            if (!NavMesh.SamplePosition(guess, out var spot, 3f, agent.areaMask) || FlatDistance(spot.position) < 2f
                || !agent.CalculatePath(spot.position, path) || path.status != NavMeshPathStatus.PathComplete)
            { pauseTimer = 0.25f; return; }

            strolling = true; strollTimer = 0;
            ApplySpeed();
            agent.stoppingDistance = 0.2f;
            agent.isStopped = false;
            agent.SetPath(path);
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

            if (externalAttack)
            {
                if (sees && DistanceToTarget() <= attackRange) // close enough: hold position and aim
                {
                    agent.isStopped = true;
                    FaceDirection(target.position - transform.position);
                    return;
                }
            }
            else if (sees && DistanceToTarget() <= attackRange && cooldownTimer <= 0) { SetState(EnemyState.Attack); return; }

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
            if (heavy && TryGetComponent<IHeavyHit>(out var special))
            {
                special.HeavyHit(attackDamage * heavyDamageMultiplier);
                return;
            }
            if (!target || !targetHealth) return;
            var toTarget = target.position - transform.position; toTarget.y = 0;
            if (toTarget.magnitude > attackRange + 0.5f) return;                 // player stepped away
            if (Vector3.Angle(transform.forward, toTarget) > attackArc * 0.5f) return; // player dodged around
            var amount = heavy ? attackDamage * heavyDamageMultiplier : attackDamage;
            var victim = targetHealth;
            victim.TakeDamage(amount, transform.position);
            DealtDamage?.Invoke(victim, amount);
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
            // Leaving a stroll: back to full speed and attack-range stopping.
            strolling = false;
            ApplySpeed();
            agent.stoppingDistance = attackRange * 0.8f;
            if (next == EnemyState.Idle) pauseTimer = Random.Range(wanderPause.x, wanderPause.y);
            switch (next)
            {
                case EnemyState.Idle:
                case EnemyState.Attack:
                case EnemyState.Hurt:
                case EnemyState.Ability:
                    if (agent.isOnNavMesh) { agent.ResetPath(); agent.isStopped = true; } // ResetPath clears isStopped, so set it after
                    break;
                case EnemyState.Chase:
                case EnemyState.Return:
                    if (agent.isOnNavMesh) agent.isStopped = false; // false while being removed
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
            if (State == EnemyState.Ability) // no flinching mid-ability, but remember it was attacked
            {
                lastKnown = from;
                if (stateBeforeAbility == EnemyState.Idle) stateBeforeAbility = EnemyState.Chase;
                return;
            }
            bool armored = HasSuperArmor;
            if (animator && !armored) { animator.ResetTrigger(AttackHash); animator.ResetTrigger(Attack2Hash); animator.SetTrigger(HitHash); }
            lastKnown = from; lostSightTimer = 0;   // being hit reveals where the attacker is
            foreach (var (candidate, candidateHealth) in Candidates())   // turn on whoever hit us
                if ((candidate.position - from).sqrMagnitude < 1f) { target = candidate; targetHealth = candidateHealth; break; }
            if (!armored) SetState(EnemyState.Hurt);
            else if (State == EnemyState.Idle || State == EnemyState.Return) SetState(EnemyState.Chase);
        }

        void OnDied()
        {
            WasFightingAtDeath = Fighting;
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
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(Application.isPlaying ? home : transform.position, wanderRadius);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(Application.isPlaying ? home : transform.position, leashDistance);
        }
    }
}
