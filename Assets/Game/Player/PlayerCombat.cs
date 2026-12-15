using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CombatGods
{
    [DefaultExecutionOrder(-10)]
    [RequireComponent(typeof(ExplorerPlayer), typeof(Health))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        [Serializable]
        public class Swing
        {
            public AnimationClip clip;
            public float damage = 15;
            [Range(0, 1)] public float hitStart = .25f, hitEnd = .55f;
            [Tooltip("Normalized recovery window. Cancels never open before the damage window ends.")]
            [Range(0, 1)] public float cancelStart = .65f, cancelEnd = 1f;
        }
        public const int ExperiencePerLevel = 50;
        const float HealthPerLevel = 5f;
        const float DamageBonusPerLevel = 0.04f;
        public static int SessionExperience { get; private set; }
        public static int SessionLevel => 1 + SessionExperience / ExperiencePerLevel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetExperience() => SessionExperience = 0;

        /// <summary>Set by the equipped weapon (see <see cref="WeaponStand"/>): damage and swing-speed multipliers, extra reach in metres.</summary>
        public float WeaponDamage { get; set; } = 1f;
        public float WeaponSpeed { get; set; } = 1f;
        public float WeaponReach { get; set; }
        float Reach => range + WeaponReach;

        [Header("Spin ability (Q)")]
        [Tooltip("How long the spin lasts.")] public float spinSeconds = 5f;
        [Tooltip("Damage per hit, as a multiple of the first auto attack.")] public float spinDamageScale = 1.2f;
        [Tooltip("One full turn takes this long and hits every enemy around the player once.")] public float spinRotationSeconds = .5f;
        [Tooltip("Seconds before the spin can be used again, counted from when it ends.")] public float spinCooldown = 10f;
        [Range(0, 1)] public float spinMovementMultiplier = .5f;
        public bool IsSpinning => State == "Spin";
        public float SpinCooldownRemaining => Mathf.Max(0f, spinReadyAt - Time.time);
        float spinEndsAt, spinReadyAt;

        [Header("Shield charge (E)")]
        [Tooltip("Damage, as a multiple of the first auto attack.")] public float chargeDamageScale = 4f;
        [Min(0)] public float chargeRushSpeed = 18f;
        [Min(.05f)] public float chargeRushSeconds = .5f;
        [Tooltip("Seconds before the charge can be used again.")] public float chargeCooldown = 8f;
        public bool IsCharging => State == "Charge";
        public Vector3 ChargeDirection { get; private set; }
        public float ChargeCooldownRemaining => Mathf.Max(0f, chargeReadyAt - Time.time);
        float chargeReadyAt;

        public Swing[] combo = new Swing[4];
        [SerializeField] AudioSource swordAudio;
        [SerializeField] AudioClip[] swordSwingClips;
        public AnimationClip hitReaction, defend, defendHit, death;
        public float range = 2.1f, arc = 110, blockArc = 120, bufferSeconds = .35f;
        [Range(0, 1)] public float comboLinkTime = .9f;
        [Range(0, 1)] public float attackMovementMultiplier = .5f;
        [Tooltip("Walking speed while holding the shield up. Sprint is disabled while blocking.")]
        [Range(0, 1)] public float blockMovementMultiplier = .5f;
        [Min(.01f)] public float animationBlendSeconds = .1f;
        public bool allowJumpCancel = true, allowBlockCancel = true, allowSprintCancel = true;
        [Tooltip("Hits weaker than this still hurt but don't play the movement-locking Hurt reaction (damage-over-time ticks, chip damage).")]
        [Min(0)] public float hurtStunThreshold = 10f;
        [Tooltip("Minimum seconds between two Hurt reactions, so chained hits can't stun-lock the player.")]
        [Min(0)] public float hurtStunCooldown = 1.2f;
        public string State { get; private set; } = "Ready";
        public int ComboIndex { get; private set; } = -1;
        public float Progress { get; private set; }
        public bool IsBlocking => State == "Block" || State == "BlockHit";
        public bool LocksMovement => health && (health.IsDead || (State != "Ready" && State != "Attack" && State != "Block" && State != "Spin"));
        public float MovementMultiplier => IsBlocking ? blockMovementMultiplier : State == "Attack" ? attackMovementMultiplier : State == "Spin" ? spinMovementMultiplier : 1f;
        ExplorerPlayer player;
        [Tooltip("Scales ALL damage the player takes from enemies. 1 = original, 0.75 = 25% less.")]
        [Range(0.1f, 1.5f)] public float incomingDamageScale = 0.75f;
        Health health;
        Animator animator;
        int layer;
        float bufferedUntil = -1;
        bool wasDead;
        InputAction attack, block, sprintCancel, spin, charge;
        string timeParameter;
        float layerWeight;
        Func<float, Vector3, bool> previousBlocker;
        readonly HashSet<Health> struck = new HashSet<Health>();
        float lastHurtStun = -100f;
        bool Staggered => TryGetComponent<PlayerSlow>(out var slow) && slow.IsStaggered;
        bool CanControl => player.enabled && Time.timeScale > 0 && !health.IsDead && !Staggered;
        bool HasFocus => Application.isFocused && Cursor.lockState == CursorLockMode.Locked;

        float baseArmor = 1f;
        internal void ApplyDifficulty()
        {
            if (health) health.armor = baseArmor / Mathf.Max(0.01f, incomingDamageScale * Difficulty.DamageTaken);
        }

        void Awake()
        {
            player = GetComponent<ExplorerPlayer>(); health = GetComponent<Health>(); animator = player.animator;
            // Health.Awake fills to this maximum after PlayerCombat.Awake runs.
            health.maxHealth += (SessionLevel - 1) * HealthPerLevel;
            baseArmor = health.armor;
            ApplyDifficulty();
            layer = animator.GetLayerIndex("Player Combat");
            attack = new InputAction("Sword attack", InputActionType.Button, "<Mouse>/leftButton");
            block = new InputAction("Shield block", InputActionType.Button, "<Mouse>/rightButton");
            sprintCancel = new InputAction("Sprint cancel", InputActionType.Button, "<Keyboard>/leftShift");
            sprintCancel.AddBinding("<Keyboard>/rightShift");
            spin = new InputAction("Spin attack", InputActionType.Button, "<Keyboard>/q");
            charge = new InputAction("Shield charge", InputActionType.Button, "<Keyboard>/e");
            if(layer < 0) { Debug.LogError("Player Combat Animator layer is missing.", this); enabled = false; }
        }
        void Start() => PlayerWeapons.ApplyEquipped(player);

        void OnEnable()
        {
            if(layer < 0) return;
            attack.Enable(); block.Enable(); sprintCancel.Enable(); spin.Enable(); charge.Enable();
            health.Damaged += OnDamaged; health.Died += OnDied;
            previousBlocker = health.Blocker; health.Blocker = TryBlock;
        }
        void OnDisable()
        {
            attack?.Disable(); block?.Disable(); sprintCancel?.Disable(); spin?.Disable(); charge?.Disable();
            if(health) { health.Damaged -= OnDamaged; health.Died -= OnDied; if(health.Blocker == TryBlock) health.Blocker = previousBlocker; }
            if(animator && layer >= 0) animator.SetLayerWeight(layer, 0);
            State = "Ready"; bufferedUntil = -1;
            layerWeight = 0;
        }
        void OnDestroy() { attack?.Dispose(); block?.Dispose(); sprintCancel?.Dispose(); spin?.Dispose(); charge?.Dispose(); }

        public bool TryCancelAttack()
        {
            if(State != "Attack" || !CanControl) return false;
            var swing = combo[ComboIndex];
            if(Progress < Mathf.Max(swing.cancelStart, swing.hitEnd) || Progress > swing.cancelEnd) return false;
            Ready(); return true;
        }

        public bool TryAttack()
        {
            if(!CanControl || !player.Grounded || State == "Hurt" || State == "BlockHit") return false;
            if(State == "Attack")
            {
                if(ComboIndex >= combo.Length-1) return false;
                bufferedUntil = Time.time + bufferSeconds;
                return true;
            }
            if(State != "Ready") return false;
            BeginSwing(0); return true;
        }
        public bool TrySpin()
        {
            if(!CanControl || !player.Grounded || State != "Ready" || Time.time < spinReadyAt || MiniGameZone.Active != null) return false;
            struck.Clear(); bufferedUntil = -1;
            spinEndsAt = Time.time + spinSeconds;
            nextSpinHit = 0f;
            Begin("Spin", "Spin");
            return true;
        }
        float nextSpinHit;

        public bool TryCharge()
        {
            if(!CanControl || !player.Grounded || State != "Ready" || Time.time < chargeReadyAt || MiniGameZone.Active != null) return false;
            Vector3 aim = player.LockedTarget ? player.LockedTarget.transform.position - transform.position : player.visual.forward;
            aim.y = 0;
            ChargeDirection = aim.sqrMagnitude > .001f ? aim.normalized : transform.forward;
            struck.Clear(); bufferedUntil = -1;
            Begin("Charge", "Charge");
            return true;
        }
        static bool EIsBusy()
        {
            if(FishingHUD.CapturesUse || InteractPrompt.Current != null || InteractPrompt.MessageOpen) return true;
            foreach(var bell in FindObjectsByType<ShrineBell>(FindObjectsSortMode.None))
                if(bell.isActiveAndEnabled && bell.PlayerInRange()) return true;
            return false;
        }
        void EndCharge()
        {
            chargeReadyAt = Time.time + chargeCooldown;
            Ready();
        }
        void EndSpin()
        {
            spinReadyAt = Time.time + spinCooldown;
            Ready();
        }

        void BeginSwing(int index)
        {
            ComboIndex = index; struck.Clear(); bufferedUntil = -1;
            Begin("Attack", "Sword " + (index + 1));
            if (combo[index].clip && swordAudio && swordSwingClips != null && swordSwingClips.Length > 0)
            {
                var sound = swordSwingClips[index % swordSwingClips.Length];
                if (sound) swordAudio.PlayOneShot(sound);
            }
        }
        void Begin(string state, string animatorState)
        {
            State = state; Progress = 0;
            // Separate clocks preserve the outgoing pose while crossfading to a new swing.
            timeParameter = animatorState + " Time";
            animator.SetFloat(timeParameter, 0);
            if(layerWeight <= .001f) animator.Play(animatorState, layer, 0);
            else animator.CrossFadeInFixedTime(animatorState, animationBlendSeconds, layer, 0);
        }
        void Ready()
        {
            State = "Ready"; ComboIndex = -1; Progress = 0; bufferedUntil = -1;
            // Leave the outgoing clock at its last pose while the overlay fades to locomotion.
        }

        void Update()
        {
            if(wasDead && !health.IsDead) { wasDead = false; Ready(); player.ResetVerticalMotion(); }
            if(!player.enabled || Time.timeScale <= 0) { bufferedUntil = -1; return; }
            layerWeight = Mathf.MoveTowards(layerWeight, State == "Ready" ? 0 : 1, Time.deltaTime / Mathf.Max(.01f, animationBlendSeconds));
            animator.SetLayerWeight(layer, layerWeight);
            if(Staggered && (State == "Attack" || State == "Block" || State == "BlockHit")) Ready();
            if(Staggered && State == "Spin") EndSpin();
            if(Staggered && State == "Charge") EndCharge();
            if(!HasFocus) bufferedUntil = -1;
            if(CanControl && HasFocus)
            {
                if(attack.WasPressedThisFrame()) TryAttack();
                if(spin.WasPressedThisFrame()) TrySpin();
                // E also uses things, reads messages and rings bells: the charge only fires when it has nothing else to do.
                if(charge.WasPressedThisFrame() && !EIsBusy()) TryCharge();
                if(State == "Attack" && ((allowBlockCancel && block.IsPressed()) || (allowSprintCancel && sprintCancel.WasPressedThisFrame()))) TryCancelAttack();
                if(State == "Ready" && player.Grounded && block.IsPressed()) Begin("Block", "Defend");
            }
            if(State == "Spin" && (!player.Grounded || Time.time >= spinEndsAt)) { EndSpin(); return; }
            if(State == "Block" && (!HasFocus || !block.IsPressed() || !player.Grounded)) Ready();
            if(State == "Ready") return;
            if(State == "Charge")
            {
                Progress += Time.deltaTime / chargeRushSeconds;
                animator.SetFloat(timeParameter, Mathf.Min(Progress, .9999f));
                HitTargets(combo[0].damage * chargeDamageScale);
                // Bumping something stops the charge on the spot.
                if(State == "Charge" && (struck.Count > 0 || Progress >= 1 || !player.Grounded)) EndCharge();
                return;
            }
            AnimationClip clip = State == "Spin" ? null : State == "Attack" ? combo[ComboIndex].clip : State == "Hurt" ? hitReaction : State == "BlockHit" ? defendHit : State == "Dead" ? death : defend;
            if(!clip && State != "Spin") { Ready(); return; }
            float old = Progress;
            float rate = State == "Attack" ? Mathf.Clamp(PlayerSlow.AttackSpeed(player), .05f, 2f) * WeaponSpeed : 1;
            bool spinning = State == "Spin";
            Progress += Time.deltaTime * rate / Mathf.Max(.01f, spinning ? spinRotationSeconds : clip.length);
            animator.SetFloat(timeParameter, State == "Block" || spinning ? Progress % 1 : Mathf.Min(Progress,.9999f));
            if(spinning)
            {
                // One hit on every enemy per full turn; each turn may hit them again.
                if(Time.time >= nextSpinHit)
                {
                    nextSpinHit = Time.time + spinRotationSeconds;
                    struck.Clear();
                    HitTargets(combo[0].damage * spinDamageScale, true);
                }
                return;
            }
            if(State == "Attack")
            {
                var swing = combo[ComboIndex];
                // Intersect the elapsed interval so low frame rates cannot skip a damage window.
                if(old <= swing.hitEnd && Progress >= swing.hitStart) HitTargets(swing.damage);
                if(State != "Attack") return; // A Knight counter can interrupt or kill during TakeDamage.
                if(Progress >= comboLinkTime && Time.time <= bufferedUntil && ComboIndex < combo.Length-1)
                { BeginSwing(ComboIndex+1); return; }
            }
            if(Progress >= 1 && State != "Dead" && State != "Block") Ready();
        }

        void HitTargets(float damage, bool allAround = false)
        {
            Vector3 origin = transform.position + Vector3.up * .8f;
            foreach(var col in Physics.OverlapSphere(origin, Reach, ~0, QueryTriggerInteraction.Ignore))
            {
                var target = col.GetComponentInParent<Health>();
                if(!target || target == health || target.IsDead || struck.Contains(target)) continue;
                bool enemy = target.GetComponent<EnemyBrain>() || (target.TryGetComponent<TrainingDummy>(out var dummy) && !dummy.isPlayerDummy);
                if(!enemy) continue;
                Vector3 aim = col.ClosestPoint(origin), flat = aim - origin; flat.y = 0;
                if(flat.magnitude > Reach || (!allAround && Vector3.Angle(player.visual.forward,flat) > arc*.5f)) continue;
                Vector3 delta = aim-origin;
                bool obstructed = false;
                foreach(var hit in Physics.RaycastAll(origin,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))
                    if(!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(target.transform)) {obstructed=true;break;}
                if(obstructed) continue;
                struck.Add(target);
                ApplyPlayerDamage(target, damage);
                if((State != "Attack" && State != "Spin" && State != "Charge") || health.IsDead) break;
            }
        }
        void ApplyPlayerDamage(Health target, float damage)
        {
            if (!target || target.IsDead) return;
            bool eligible = target.GetComponent<EnemyBrain>() && !target.GetComponent<TrainingDummy>();
            Vector3 origin = transform.position;
            target.TakeDamage(damage * WeaponDamage * Difficulty.DamageDealt * (1f + (SessionLevel - 1) * DamageBonusPerLevel), origin);
            if (!target || !eligible || !target.IsDead) return;

            AwardExperience(10);
            EnemyHealingOrb.DropOnce(target, origin);
            RewardRoamingDragon(target);
        }

        // The guardians of the side loops (dragons, and the golem at the east tip) are optional, so beating one pays well.
        const int RoamingDragonBonus = 100;
        void RewardRoamingDragon(Health target)
        {
            string area = target.gameObject.scene.name;
            if ((area != "BrookmillWest" && area != "BrookmillEast") || !(target.name.Contains("Dragon") || target.name.Contains("Golem"))) return;
            AwardExperience(RoamingDragonBonus);
            InteractPrompt.ShowMessage($"Guardian slain!  +{RoamingDragonBonus} XP", 5f);
        }

        void AwardExperience(int amount)
        {
            int previousLevel = SessionLevel;
            SessionExperience += amount;
            int levelsGained = SessionLevel - previousLevel;
            if (levelsGained == 0) return;

            float healthGained = levelsGained * HealthPerLevel;
            health.maxHealth += healthGained;
            health.Heal(healthGained);
        }

        bool TryBlock(float amount, Vector3 from)
        {
            if(previousBlocker != null && previousBlocker(amount,from)) return true;
            if(!CanControl || !HasFocus || !block.IsPressed() || (State != "Block" && State != "BlockHit")) return false;
            Vector3 direction=from-transform.position;direction.y=0;
            if(direction.sqrMagnitude < .001f || Vector3.Angle(player.visual.forward,direction)>blockArc*.5f) return false;
            bufferedUntil=-1; Begin("BlockHit","Defend Hit");return true;
        }
        void OnDamaged(float amount, Vector3 from)
        {
            if(health.IsDead) return;
            // Small hits and hits right after another stun don't lock movement.
            if(amount < hurtStunThreshold || Time.time < lastHurtStun + hurtStunCooldown) return;
            lastHurtStun = Time.time;
            bufferedUntil=-1; Begin("Hurt","Player Hit");
        }
        void OnDied() {wasDead=true;bufferedUntil=-1;Begin("Dead","Player Death");player.ResetVerticalMotion();}
    }
}
