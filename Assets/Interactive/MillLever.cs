using UnityEngine;
using UnityEngine.Events;

namespace CombatGods
{
    /// <summary>
    /// A lever by the Brookmill watermill. E stops the waterwheel and stills the mill race, and E
    /// again starts them. Both ease in and out instead of snapping. If no wheel or race is set,
    /// it uses every one in its own scene.
    /// </summary>
    public sealed class MillLever : Interactable
    {
        [SerializeField] private WaterwheelSpin[] wheels = new WaterwheelSpin[0];
        [SerializeField] private MillRaceFlow[] races = new MillRaceFlow[0];

        [Header("Handle")]
        [Tooltip("Turns around its local X when the lever is pulled.")]
        [SerializeField] private Transform handle;
        [SerializeField] private float runningAngle = -35f;
        [SerializeField] private float stoppedAngle = 35f;
        [SerializeField, Min(0.05f)] private float handleSeconds = 0.35f;

        [Header("Wheel")]
        [SerializeField, Min(0.1f)] private float easeSeconds = 2.5f;

        [Header("Hooks for sound (Person 4)")]
        public UnityEvent onStopped = new UnityEvent();
        public UnityEvent onStarted = new UnityEvent();

        private bool running = true;
        private float speed = 1f;
        private float handleT = 1f;
        private Quaternion handleRest;

        public bool IsRunning => running;

        public override string Prompt => running ? "stop the mill wheel" : "start the mill wheel";

        private void Awake()
        {
            if (handle)
            {
                handleRest = handle.localRotation;
                handle.localRotation = handleRest * Quaternion.Euler(runningAngle, 0f, 0f);
            }

            if (wheels.Length == 0)
                wheels = FindInMyScene<WaterwheelSpin>();
            if (races.Length == 0)
                races = FindInMyScene<MillRaceFlow>();
        }

        public override void Interact(ExplorerPlayer player)
        {
            running = !running;
            handleT = 0f;
            (running ? onStarted : onStopped).Invoke();
        }

        private void Update()
        {
            float target = running ? 1f : 0f;
            speed = Mathf.MoveTowards(speed, target, Time.deltaTime / easeSeconds);
            // Smoothstep so the wheel creaks to a stop rather than braking hard.
            float eased = speed * speed * (3f - 2f * speed);
            foreach (WaterwheelSpin wheel in wheels)
                if (wheel)
                    wheel.SpeedScale = eased;
            foreach (MillRaceFlow race in races)
                if (race)
                    race.SpeedScale = eased;

            if (handle && handleT < 1f)
            {
                handleT = Mathf.Min(1f, handleT + Time.deltaTime / handleSeconds);
                float from = running ? stoppedAngle : runningAngle;
                float to = running ? runningAngle : stoppedAngle;
                float angle = Mathf.LerpAngle(from, to, Mathf.SmoothStep(0f, 1f, handleT));
                handle.localRotation = handleRest * Quaternion.Euler(angle, 0f, 0f);
            }
        }

        private T[] FindInMyScene<T>() where T : Component
        {
            var mine = new System.Collections.Generic.List<T>();
            foreach (T found in FindObjectsByType<T>(FindObjectsSortMode.None))
                if (found.gameObject.scene == gameObject.scene)
                    mine.Add(found);
            return mine.ToArray();
        }
    }
}
