using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace CombatGods
{
    /// <summary>
    /// Base for environment mini games: press E in range to start, the player is held still
    /// while it runs, and Started / Succeeded / Failed / Ended fire for other systems.
    /// Sounds, objectives and final UI belong to Person 4 and hook onto these events.
    /// </summary>
    public abstract class MiniGameZone : MonoBehaviour
    {
        [Header("Zone")]
        [SerializeField] protected float useRange = 2.5f;
        [Tooltip("Optional point the player must stand near. Defaults to this object.")]
        [SerializeField] protected Transform standPoint;

        [Header("Events (hook sound, UI and objectives here)")]
        public UnityEvent Started = new UnityEvent();
        public UnityEvent Succeeded = new UnityEvent();
        public UnityEvent Failed = new UnityEvent();
        public UnityEvent Ended = new UnityEvent();

        /// <summary>The zone that is running right now, if any.</summary>
        public static MiniGameZone Active { get; private set; }

        protected InputAction Use { get; private set; }
        protected InputAction Cancel { get; private set; }
        protected ExplorerPlayer Player { get; private set; }
        public bool Running { get; private set; }

        /// <summary>Shown while the player is in range and the game is idle.</summary>
        public abstract string IdlePrompt { get; }

        /// <summary>One short line under the start prompt: what the game is and how to win.</summary>
        public virtual string Description => "";

        /// <summary>Shown while the game runs (timer, score, what to do next).</summary>
        public virtual string StatusText => "";

        /// <summary>Last result line, kept on screen for a moment after the run ends.</summary>
        public string ResultText { get; protected set; } = "";

        /// <summary>Fishing holds the player still; games you walk around in return false.</summary>
        protected virtual bool LocksPlayer => true;

        PlayerCombat lockedCombat;
        bool explorerWasEnabled, combatWasEnabled;

        protected virtual void Awake()
        {
            Use = new InputAction(GetType().Name + " Use", InputActionType.Button, "<Keyboard>/e");
            Cancel = new InputAction(GetType().Name + " Cancel", InputActionType.Button, "<Keyboard>/q");
        }

        protected virtual void OnEnable() { Use.Enable(); Cancel.Enable(); }

        protected virtual void OnDisable()
        {
            Use.Disable(); Cancel.Disable();
            if (Running) Finish(false, false);
        }

        protected virtual void OnDestroy() { Use?.Dispose(); Cancel?.Dispose(); }

        protected virtual void Update()
        {
            // timeScale is 0 while the pause menu is open.
            if (Time.timeScale <= 0f || PauseMenuManager.IsPaused)
                return;

            if (!Running)
            {
                if (!FishingHUD.CapturesUse && Use.WasPressedThisFrame() && Active == null && PlayerInRange())
                    Begin();
                return;
            }

            if (Cancel.WasPressedThisFrame())
            {
                Finish(false, true);
                return;
            }

            Tick();
        }

        public bool PlayerInRange()
        {
            if (!Player)
                Player = FindAnyObjectByType<ExplorerPlayer>();
            if (!Player || !Player.isActiveAndEnabled)
                return false;

            Health health = Player.GetComponent<Health>();
            if (health && health.IsDead)
                return false;

            Vector3 offset = Player.transform.position - (standPoint ? standPoint.position : transform.position);
            offset.y = 0f;
            return offset.sqrMagnitude <= useRange * useRange;
        }

        void Begin()
        {
            Running = true;
            Active = this;
            ResultText = "";
            if (LocksPlayer) LockPlayer(true);
            OnBegin();
            Started.Invoke();
        }

        /// <summary>Ends the run. success decides Succeeded or Failed; notify false skips both.</summary>
        protected void Finish(bool success, bool notify = true)
        {
            if (!Running)
                return;

            Running = false;
            if (Active == this)
                Active = null;
            OnFinish(success);
            if (LocksPlayer) LockPlayer(false);
            if (notify)
                (success ? Succeeded : Failed).Invoke();
            Ended.Invoke();
        }

        protected abstract void OnBegin();
        protected abstract void Tick();
        protected abstract void OnFinish(bool success);

        // ExplorerPlayer has no input lock of its own yet (Person 1's code), so the movement
        // and combat components are switched off for the run and back on afterwards.
        void LockPlayer(bool locked)
        {
            if (!Player)
                return;

            if (locked)
            {
                lockedCombat = Player.GetComponent<PlayerCombat>();
                explorerWasEnabled = Player.enabled;
                combatWasEnabled = lockedCombat && lockedCombat.enabled;
                if (Player.footstepSource) Player.footstepSource.Stop();
                if (Player.animator) Player.animator.SetFloat("Speed", 0f);
                Player.enabled = false;
                if (lockedCombat) lockedCombat.enabled = false;
                // ExplorerPlayer frees the cursor when disabled; keep it captured.
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                if (lockedCombat) lockedCombat.enabled = combatWasEnabled;
                Player.enabled = explorerWasEnabled;
                Player.ResetVerticalMotion();
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}
