
using UnityEngine;
using UnityEngine.InputSystem;

namespace CombatGods
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ExplorerPlayer : MonoBehaviour
    {
        public Animator animator;
        [Header("Footstep Audio")]
public AudioSource footstepSource;
public AudioClip walkClip;
public AudioClip runClip;
        public Transform visual;
        public float walkSpeed = 2.5f, sprintSpeed = 5f, jumpHeight = 1.2f, gravity = -22f;
        [Header("Dash")]
        [Min(0)] public float dashSpeed = 14f;
        [Min(.01f)] public float dashDuration = .2f;
        [Min(0)] public float dashCooldownSeconds = 5f;
        public bool IsDashing => dashTimeLeft > 0;
        public float DashCooldownRemaining => Mathf.Max(0, dashReadyAt - Time.time);
        float dashTimeLeft, dashReadyAt;
        Vector3 dashDirection;
        public Camera viewCamera;
        public float distance = 4f, sensitivity = .12f;
        [Header("Target Lock")]
        [Min(1)] public float lockOnRange = 18f;
        [Min(1)] public float lockBreakRange = 24f;
        [Min(0)] public float lockOcclusionGrace = .75f;
        [Min(1)] public float lockCameraTurnSpeed = 8f;
        public EnemyBrain LockedTarget { get; private set; }
        InputAction lockToggle, nextTarget, previousTarget;
        float occludedTime;
        [Tooltip("Seconds to ease into and out of the attack movement speed.")]
        [Min(.01f)] public float attackMovementBlendSeconds = .12f;
        public bool Grounded { get; private set; }
        public float VerticalSpeed { get; private set; }
        CharacterController controller;
        InputAction move, look, sprint, jump, release, capture, dash;
        float yaw, pitch = 18f;
        Vector3 spawn;
        PlayerCombat combat;
        Health health;
        float movementMultiplier = 1f;
        public float CurrentMovementMultiplier => movementMultiplier;
        public void ResetVerticalMotion() { VerticalSpeed = 0; movementMultiplier = 1; }

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            dashTimeLeft = dashReadyAt = 0; // Play restarts the clock, even without a scene reload.
            combat = GetComponent<PlayerCombat>();
            health = GetComponent<Health>();
            spawn = transform.position;
            yaw = transform.eulerAngles.y;
            animator.applyRootMotion = false;
            move = new InputAction("Move", InputActionType.Value);
            move.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            sprint = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            sprint.AddBinding("<Keyboard>/rightShift");
            jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            dash = new InputAction("Dash", InputActionType.Button, "<Keyboard>/f");
            release = new InputAction("Release cursor", InputActionType.Button, "<Keyboard>/escape");
            capture = new InputAction("Capture cursor", InputActionType.Button, "<Mouse>/leftButton");
            lockToggle = new InputAction("Lock target", InputActionType.Button, "<Keyboard>/tab");
            lockToggle.AddBinding("<Mouse>/middleButton");
            nextTarget = new InputAction("Next target", InputActionType.Button, "<Keyboard>/r");
            previousTarget = new InputAction("Previous target", InputActionType.Button, "<Keyboard>/z");
        }

        void OnEnable() { foreach(var action in Actions()) action.Enable(); }
        void Start() { SetCursor(true); DashCooldownHUD.Create(this); }
        InputAction[] Actions() => new[]{move, look, sprint, jump, release, capture, dash, lockToggle, nextTarget, previousTarget};
        void OnDisable() { dashTimeLeft = 0; foreach(var action in Actions()) action?.Disable(); SetCursor(false); }
        void OnDestroy() { foreach(var action in Actions()) action?.Dispose(); }
        void OnApplicationFocus(bool focus) { if(!focus) SetCursor(false); }
        void SetCursor(bool locked) { Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !locked; }

        void Update()
        {
        if (MossgateStory.OpeningActive) return;

            
    if (PauseMenuManager.IsPaused)
{
    if (footstepSource != null)
        footstepSource.Stop();

    return;
}

    if (capture.WasPressedThisFrame())
        SetCursor(true);
            bool input = Cursor.lockState == CursorLockMode.Locked && Application.isFocused;
            UpdateTargetLock(input);
            if(input)
            {
                var delta = look.ReadValue<Vector2>() * sensitivity;
                if(!LockedTarget) yaw += delta.x;
                pitch = Mathf.Clamp(pitch - delta.y, -25, 65);
            }
            if(LockedTarget)
            {
                Vector3 facing = LockedTarget.transform.position-transform.position;
                if(facing.sqrMagnitude>.01f) yaw=Mathf.LerpAngle(yaw,Mathf.Atan2(facing.x,facing.z)*Mathf.Rad2Deg,1-Mathf.Exp(-lockCameraTurnSpeed*Time.deltaTime));
            }
            bool canMove = input && !(health && health.IsDead) && !(combat && combat.LocksMovement);
            var stick = canMove ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(),1) : Vector2.zero;
            Vector3 direction = Quaternion.Euler(0,yaw,0) * new Vector3(stick.x,0,stick.y);
            bool blocking = combat && combat.enabled && combat.IsBlocking;
            float speed = input && sprint.IsPressed() && !blocking ? sprintSpeed : walkSpeed;
            // Preserve steering and ease the speed reduction instead of freezing at attack start.
            float targetMultiplier = combat && combat.enabled ? combat.MovementMultiplier : 1;
            movementMultiplier = Mathf.MoveTowards(movementMultiplier, targetMultiplier, Time.deltaTime / Mathf.Max(.01f, attackMovementBlendSeconds));
            speed *= movementMultiplier;
            Grounded = controller.isGrounded;
            if(Grounded && VerticalSpeed < 0) VerticalSpeed = -2;
            if(canMove && !blocking && Grounded && jump.WasPressedThisFrame() && !MossgateStory.ConsumedJumpThisFrame
                && (!combat || !combat.enabled || combat.State != "Attack" || (combat.allowJumpCancel && combat.TryCancelAttack())))
            {VerticalSpeed = Mathf.Sqrt(jumpHeight * -2 * gravity); Grounded = false; EndDash("Jump Start");}
            if(dash.WasPressedThisFrame()) TryDash(canMove && !blocking, direction);
            // Blocking, attacking, getting hit or being staggered cuts the dash short.
            if(IsDashing && (!canMove || blocking || Staggered || (combat && combat.enabled && combat.State != "Ready"))) EndDash("Locomotion");
            VerticalSpeed += gravity * Time.deltaTime;
            // Only the part of this frame still inside the dash counts, so a hitch can't stretch its length.
            bool charging = combat && combat.enabled && combat.IsCharging;
            Vector3 travel = IsDashing ? dashDirection * dashSpeed * Mathf.Min(1, dashTimeLeft / Mathf.Max(.0001f, Time.deltaTime)) : charging ? combat.ChargeDirection * combat.chargeRushSpeed : direction * speed;
            var flags = controller.Move((travel + Vector3.up * VerticalSpeed) * Time.deltaTime);
            if((flags & CollisionFlags.Above)!=0 && VerticalSpeed>0) VerticalSpeed=0;
            Grounded = (flags & CollisionFlags.Below)!=0;
            // Keep the shield facing the camera's heading while strafing or backing away.
            Vector3 lockDirection = LockedTarget ? Vector3.ProjectOnPlane(LockedTarget.transform.position-transform.position,Vector3.up) : Vector3.zero;
            if(IsDashing)
                visual.rotation = Quaternion.LookRotation(dashDirection);
            else if(charging)
                visual.rotation = Quaternion.LookRotation(combat.ChargeDirection);
            else if(!(health && health.IsDead) && (lockDirection.sqrMagnitude>.001f || blocking || direction.sqrMagnitude>.001f))
                visual.rotation = Quaternion.Slerp(visual.rotation,lockDirection.sqrMagnitude>.001f ? Quaternion.LookRotation(lockDirection) : blocking ? Quaternion.Euler(0,yaw,0) : Quaternion.LookRotation(direction),1-Mathf.Exp(-14*Time.deltaTime));
            var velocity=controller.velocity;velocity.y=0;
            UpdateFootsteps(
                input && velocity.magnitude > 0.1f,
                sprint.IsPressed()
            );
            animator.SetFloat("Speed",Mathf.Min(velocity.magnitude,sprintSpeed),.1f,Time.deltaTime);
            animator.SetBool("Grounded",Grounded);
            if(transform.position.y < spawn.y-100) {controller.enabled=false;transform.position=spawn;controller.enabled=true;VerticalSpeed=0;}
            if(IsDashing && (dashTimeLeft -= Time.deltaTime) <= 0) { dashTimeLeft = 0; animator.CrossFadeInFixedTime("Locomotion", .1f, 0); }
        }

        // A slow doesn't stop the dash or shorten it (dashSpeed is its own number); a stagger does.
        bool Staggered => TryGetComponent<PlayerSlow>(out var slow) && slow.IsStaggered;

        /// <summary>A short burst the way you're steering, or the way you're facing when standing still.</summary>
        void TryDash(bool allowed, Vector3 steering)
        {
            if(!allowed || !Grounded || IsDashing || Staggered || Time.time < dashReadyAt) return;
            // Same rule as jumping: a swing can only be dashed out of during its cancel window.
            if(combat && combat.enabled && combat.State == "Attack" && !combat.TryCancelAttack()) return;
            dashDirection = steering.sqrMagnitude > .001f ? steering.normalized : Vector3.ProjectOnPlane(visual.forward, Vector3.up).normalized;
            dashTimeLeft = dashDuration;
            dashReadyAt = Time.time + dashCooldownSeconds;
            animator.CrossFadeInFixedTime("Dash", .05f, 0, 0);
        }

        void EndDash(string nextState)
        {
            if(!IsDashing) return;
            dashTimeLeft = 0;
            animator.CrossFadeInFixedTime(nextState, .1f, 0);
        }
        void UpdateFootsteps(bool moving, bool running)
{
    if (footstepSource == null)
        return;

    if (!moving || !Grounded || PauseMenuManager.IsPaused)
    {
        footstepSource.Stop();
        return;
    }

    AudioClip selectedClip = running ? runClip : walkClip;

    if (selectedClip == null)
    {
        footstepSource.Stop();
        return;
    }

    if (footstepSource.clip != selectedClip)
    {
        footstepSource.Stop();
        footstepSource.clip = selectedClip;
    }

    if (!footstepSource.isPlaying)
    {
        footstepSource.Play();
    }
}

        void LateUpdate()
        {
            if(!viewCamera || PauseMenuManager.IsPaused || Time.timeScale<=0) return;
            Vector3 target=transform.position+Vector3.up*1.15f;
            Vector3 backward=Quaternion.Euler(pitch,yaw,0)*Vector3.back;
            float allowed=distance;
            foreach(var hit in Physics.SphereCastAll(target,.18f,backward,distance,~0,QueryTriggerInteraction.Ignore))
                if(!hit.collider.transform.IsChildOf(transform)) allowed=Mathf.Min(allowed,Mathf.Max(.2f,hit.distance-.12f));
            viewCamera.transform.position=target+backward*allowed;
            Vector3 aim = LockedTarget ? Vector3.Lerp(target,LockedTarget.transform.position+Vector3.up, .35f) : target;
            viewCamera.transform.LookAt(aim);
        }

        bool VisibleEnemy(EnemyBrain enemy, float maxRange)
        {
            if(!enemy || !enemy.isActiveAndEnabled) return false;
            var targetHealth=enemy.GetComponent<Health>();
            if(!targetHealth || targetHealth.IsDead || Vector3.Distance(transform.position,enemy.transform.position)>maxRange) return false;
            Vector3 origin=transform.position+Vector3.up, delta=enemy.transform.position+Vector3.up-origin;
            foreach(var hit in Physics.RaycastAll(origin,delta.normalized,delta.magnitude,~0,QueryTriggerInteraction.Ignore))
                if(!hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(enemy.transform)) return false;
            return true;
        }

        public bool SelectLockTarget(int direction = 0)
        {
            if(!viewCamera || (health && health.IsDead)) return false;
            var candidates=new System.Collections.Generic.List<EnemyBrain>();
            foreach(var enemy in FindObjectsByType<EnemyBrain>())
            {
                if(!VisibleEnemy(enemy,lockOnRange)) continue;
                var screen=viewCamera.WorldToViewportPoint(enemy.transform.position+Vector3.up);
                if(screen.z>0 && screen.x>=0 && screen.x<=1 && screen.y>=0 && screen.y<=1) candidates.Add(enemy);
            }
            if(candidates.Count==0) return false;
            if(direction==0)
                candidates.Sort((a,b)=>TargetScore(a).CompareTo(TargetScore(b)));
            else
                candidates.Sort((a,b)=>viewCamera.WorldToViewportPoint(a.transform.position).x.CompareTo(viewCamera.WorldToViewportPoint(b.transform.position).x));
            int index=direction==0 ? 0 : candidates.IndexOf(LockedTarget);
            if(direction!=0) index=index<0 ? (direction>0?0:candidates.Count-1) : (index+direction+candidates.Count)%candidates.Count;
            LockedTarget=candidates[index];occludedTime=0;return true;
        }
        float TargetScore(EnemyBrain enemy)
        {
            var p=viewCamera.WorldToViewportPoint(enemy.transform.position+Vector3.up);
            return new Vector2(p.x-.5f,p.y-.5f).sqrMagnitude+Vector3.Distance(transform.position,enemy.transform.position)*.002f;
        }
        public void ClearLockTarget() {LockedTarget=null;occludedTime=0;}
        void UpdateTargetLock(bool input)
        {
            if(health && health.IsDead) {ClearLockTarget();return;}
            if(LockedTarget)
            {
                var h=LockedTarget.GetComponent<Health>();
                if(!LockedTarget.isActiveAndEnabled || !h || h.IsDead || Vector3.Distance(transform.position,LockedTarget.transform.position)>lockBreakRange) ClearLockTarget();
                else {occludedTime=VisibleEnemy(LockedTarget,lockBreakRange)?0:occludedTime+Time.deltaTime;if(occludedTime>lockOcclusionGrace)ClearLockTarget();}
            }
            if(!input) return;
            if(lockToggle.WasPressedThisFrame()) {if(LockedTarget)ClearLockTarget();else SelectLockTarget();}
            if(LockedTarget && !FishingHUD.CapturesUse && nextTarget.WasPressedThisFrame())SelectLockTarget(1);
            if(LockedTarget && previousTarget.WasPressedThisFrame())SelectLockTarget(-1);
        }
        void OnGUI()
        {
            if(!LockedTarget || !viewCamera || PauseMenuManager.IsPaused) return;
            var p=viewCamera.WorldToScreenPoint(LockedTarget.transform.position+Vector3.up*1.7f);
            if(p.z<=0)return;
            var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,fontSize=24,fontStyle=FontStyle.Bold};
            style.normal.textColor=Color.yellow;
            GUI.Label(new Rect(p.x-20,Screen.height-p.y-20,40,40),"▼",style);
        }
    }
}
