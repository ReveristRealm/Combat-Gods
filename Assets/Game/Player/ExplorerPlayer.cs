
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
        public Camera viewCamera;
        public float distance = 4f, sensitivity = .12f;
        [Tooltip("Seconds to ease into and out of the attack movement speed.")]
        [Min(.01f)] public float attackMovementBlendSeconds = .12f;
        public bool Grounded { get; private set; }
        public float VerticalSpeed { get; private set; }
        CharacterController controller;
        InputAction move, look, sprint, jump, release, capture;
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
            release = new InputAction("Release cursor", InputActionType.Button, "<Keyboard>/escape");
            capture = new InputAction("Capture cursor", InputActionType.Button, "<Mouse>/leftButton");
        }

        void OnEnable() { foreach(var action in Actions()) action.Enable(); }
        void Start() { SetCursor(true); }
        InputAction[] Actions() => new[]{move, look, sprint, jump, release, capture};
        void OnDisable() { foreach(var action in Actions()) action?.Disable(); SetCursor(false); }
        void OnDestroy() { foreach(var action in Actions()) action?.Dispose(); }
        void OnApplicationFocus(bool focus) { if(!focus) SetCursor(false); }
        void SetCursor(bool locked) { Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !locked; }

        void Update()
        {
            
    if (PauseMenuManager.IsPaused)
{
    if (footstepSource != null)
        footstepSource.Stop();

    return;
}

    if (capture.WasPressedThisFrame())
        SetCursor(true);
            bool input = Cursor.lockState == CursorLockMode.Locked && Application.isFocused;
            if(input)
            {
                var delta = look.ReadValue<Vector2>() * sensitivity;
                yaw += delta.x; pitch = Mathf.Clamp(pitch - delta.y, -25, 65);
            }
            bool canMove = input && !(health && health.IsDead) && !(combat && combat.LocksMovement);
            var stick = canMove ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(),1) : Vector2.zero;
            Vector3 direction = Quaternion.Euler(0,yaw,0) * new Vector3(stick.x,0,stick.y);
            float speed = input && sprint.IsPressed() ? sprintSpeed : walkSpeed;
            // Preserve steering and ease the speed reduction instead of freezing at attack start.
            float targetMultiplier = combat && combat.enabled ? combat.MovementMultiplier : 1;
            movementMultiplier = Mathf.MoveTowards(movementMultiplier, targetMultiplier, Time.deltaTime / Mathf.Max(.01f, attackMovementBlendSeconds));
            speed *= movementMultiplier;
            Grounded = controller.isGrounded;
            if(Grounded && VerticalSpeed < 0) VerticalSpeed = -2;
            if(canMove && Grounded && jump.WasPressedThisFrame()
                && (!combat || !combat.enabled || combat.State != "Attack" || (combat.allowJumpCancel && combat.TryCancelAttack())))
            {VerticalSpeed = Mathf.Sqrt(jumpHeight * -2 * gravity); Grounded = false;}
            VerticalSpeed += gravity * Time.deltaTime;
            var flags = controller.Move((direction * speed + Vector3.up * VerticalSpeed) * Time.deltaTime);
            if((flags & CollisionFlags.Above)!=0 && VerticalSpeed>0) VerticalSpeed=0;
            Grounded = (flags & CollisionFlags.Below)!=0;
            if(direction.sqrMagnitude>.001f) visual.rotation = Quaternion.Slerp(visual.rotation,Quaternion.LookRotation(direction),1-Mathf.Exp(-14*Time.deltaTime));
            var velocity=controller.velocity;velocity.y=0;
            UpdateFootsteps(
                input && velocity.magnitude > 0.1f,
                sprint.IsPressed()
            );
            animator.SetFloat("Speed",velocity.magnitude,.1f,Time.deltaTime);
            animator.SetBool("Grounded",Grounded);
            if(transform.position.y < spawn.y-100) {controller.enabled=false;transform.position=spawn;controller.enabled=true;VerticalSpeed=0;}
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
            if(!viewCamera) return;
            Vector3 target=transform.position+Vector3.up*1.15f;
            Vector3 backward=Quaternion.Euler(pitch,yaw,0)*Vector3.back;
            float allowed=distance;
            foreach(var hit in Physics.SphereCastAll(target,.18f,backward,distance,~0,QueryTriggerInteraction.Ignore))
                if(!hit.collider.transform.IsChildOf(transform)) allowed=Mathf.Min(allowed,Mathf.Max(.2f,hit.distance-.12f));
            viewCamera.transform.position=target+backward*allowed;
            viewCamera.transform.LookAt(target);
        }
    }
}
