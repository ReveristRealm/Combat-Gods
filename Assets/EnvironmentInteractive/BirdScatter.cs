using UnityEngine;
using UnityEngine.Events;

namespace CombatGods
{
    /// <summary>
    /// A spot where birds rest (a roof ridge, the shrine gate, a tree). When the player runs close,
    /// swings a sword nearby, or a Breakable smashes nearby, a small flock bursts up and flies away
    /// from the player. Re-arms after a cooldown, as if the birds came back.
    ///
    /// The birds are the Meadow pack's P_VFX_Bird_01 particle system (mesh birds that flap and face
    /// their flight direction). This script only takes over its emission and direction.
    /// </summary>
    public sealed class BirdScatter : MonoBehaviour
    {
        [Tooltip("Meadow pack: Prefabs/VFX/P_VFX_Bird_01.")]
        public ParticleSystem birdPrefab;
        [Range(1, 20)] public int birdCount = 7;
        [Tooltip("How far apart the resting birds sit, around this point.")]
        public float spread = 1.5f;

        [Header("What startles them")]
        [Tooltip("Player moving faster than a walk within this distance.")]
        public float runRadius = 9f;
        [Tooltip("Player anywhere within this distance, even walking.")]
        public float walkRadius = 4f;
        [Tooltip("A sword swing or a breaking prop within this distance.")]
        public float noiseRadius = 12f;

        [Header("Flight")]
        public float flySpeed = 7f;
        public float climb = 0.6f;
        public float flightSeconds = 7f;
        [Tooltip("Seconds before the spot can scatter again.")]
        public float cooldownSeconds = 45f;

        [Header("Hook for sound (Person 4)")]
        public UnityEvent onScatter = new UnityEvent();

        ParticleSystem birds;
        ExplorerPlayer player;
        PlayerCombat combat;
        Vector3 lastPlayerPos;
        float nextLookup;
        float readyAt;

        void Awake()
        {
            if (!birdPrefab)
            {
                Debug.LogWarning("BirdScatter needs the Meadow P_VFX_Bird_01 prefab.", this);
                enabled = false;
                return;
            }
            birds = Instantiate(birdPrefab, transform);
            birds.name = "Scatter Birds";
            birds.transform.localPosition = Vector3.zero;
            birds.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = birds.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = flightSeconds;
            main.gravityModifier = 0f;
            var emission = birds.emission; emission.enabled = false;
            var shape = birds.shape; shape.enabled = false;
            // The pack's velocity curves send birds along a fixed path; we give each bird its own heading.
            var velocity = birds.velocityOverLifetime; velocity.enabled = false;
            var noise = birds.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            noise.frequency = 0.4f;
            noise.scrollSpeed = 0.3f;
        }

        void OnEnable() => Breakable.AnyBroke += OnPropBroke;
        void OnDisable() => Breakable.AnyBroke -= OnPropBroke;

        void Update()
        {
            if (!FindPlayer())
                return;

            Vector3 p = player.transform.position;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            Vector3 step = p - lastPlayerPos; step.y = 0f;
            float speed = step.magnitude / dt;
            lastPlayerPos = p;

            if (Time.time < readyAt || Time.timeScale <= 0f)
                return;

            float dist = Vector3.Distance(p, transform.position);
            bool running = speed > player.walkSpeed * 1.25f && speed < 50f; // ignore teleports
            bool swinging = combat && combat.State == "Attack";

            if (dist < walkRadius || (running && dist < runRadius) || (swinging && dist < noiseRadius))
                Scatter(p);
        }

        void OnPropBroke(Vector3 where)
        {
            if (Time.time >= readyAt && Vector3.Distance(where, transform.position) < noiseRadius)
                Scatter(where);
        }

        bool FindPlayer()
        {
            if (player)
                return true;
            if (Time.unscaledTime < nextLookup)
                return false;
            nextLookup = Time.unscaledTime + 1f;
            player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player)
                return false;
            combat = player.GetComponent<PlayerCombat>();
            lastPlayerPos = player.transform.position;
            return true;
        }

        /// <summary>Send the flock up and away from a point (usually the player).</summary>
        public void Scatter(Vector3 awayFrom)
        {
            readyAt = Time.time + cooldownSeconds;
            Vector3 away = transform.position - awayFrom; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.forward;
            away.Normalize();

            birds.Clear();
            birds.Play();
            var emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < birdCount; i++)
            {
                Vector2 offset = Random.insideUnitCircle * spread;
                emit.position = transform.position + new Vector3(offset.x, Random.Range(0f, 0.3f), offset.y);
                Vector3 heading = Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f) * away;
                emit.velocity = (heading + Vector3.up * (climb + Random.Range(0f, 0.4f))).normalized
                    * flySpeed * Random.Range(0.8f, 1.15f);
                emit.startLifetime = flightSeconds * Random.Range(0.85f, 1f);
                birds.Emit(emit, 1);
            }
            onScatter.Invoke();
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, walkRadius);
            Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.35f);
            Gizmos.DrawWireSphere(transform.position, runRadius);
        }
    }
}
