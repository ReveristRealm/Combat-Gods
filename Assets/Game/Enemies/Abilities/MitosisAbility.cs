using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Slime: Volatile Mitosis. On death it bursts, hurls smaller slimes in arcs (one at its target) that hurt
    /// where they land, and leaves a sticky puddle behind. The mini slime has no Mitosis, so it can't split forever.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class MitosisAbility : MonoBehaviour
    {
        [Header("Launched minis")]
        public EnemyBrain miniPrefab;
        public int count = 2;
        [Tooltip("Sideways distance between landing spots.")]
        public float spread = 2.2f;
        public float maxThrow = 8f;
        public float flightTime = 0.9f;
        public float arcHeight = 2.6f;
        public float impactDamage = 10f;
        public float impactRadius = 1.2f;

        [Header("Viscous puddle (0 seconds = none)")]
        public float puddleRadius = 2.4f;
        public float puddleDuration = 6f;
        [Range(0.1f, 1f)] public float puddleSlow = 0.5f;

        Health health;

        void Awake() { health = GetComponent<Health>(); }
        void OnEnable() { health.Died += Burst; }
        void OnDisable() { health.Died -= Burst; }

        void Burst()
        {
            var brain = GetComponent<EnemyBrain>(); // already handled the death, so its fight state is recorded
            var from = transform.position;
            from.y = AbilityTargets.GroundHeight(from, from.y); // it may have been killed mid-leap

            AbilityVfx.Splatter(from + Vector3.up * 0.4f);
            AbilityVfx.Splatter(from + Vector3.up * 0.8f);
            var splash = new Color(0.8f, 0.05f, 0.05f, 0.85f);
            AbilityVfx.Burst(from + Vector3.up * 0.1f, Quaternion.identity,
                AbilityVfx.Arc(0.35f, 0.8f, 360f, splash, false), 0.5f, 0.4f, 3f);
            if (puddleDuration > 0) SlimePuddle.Spawn(from, puddleRadius, puddleDuration, puddleSlow);

            if (!miniPrefab) return;   // no minis assigned: just burst

            // Aim at whoever it was fighting; otherwise scatter forward.
            var target = brain.WasFightingAtDeath ? brain.Target : null;
            var aim = target ? target.position : from + transform.forward * 3f;
            var toAim = aim - from; toAim.y = 0;
            if (toAim.magnitude > maxThrow) aim = from + toAim.normalized * maxThrow;
            var side = toAim.sqrMagnitude > 0.01f ? Vector3.Cross(Vector3.up, toAim.normalized) : transform.right;

            for (int i = 0; i < count; i++)
            {
                // The first goes straight for the target, the rest land to alternating sides.
                float offset = i == 0 ? 0f : spread * ((i + 1) / 2) * (i % 2 == 1 ? 1f : -1f);
                var landing = aim + side * offset;
                if (NavMesh.SamplePosition(landing, out var hit, 3f, NavMesh.AllAreas)) landing = hit.position;
                else landing = from;
                var mini = Instantiate(miniPrefab, from, transform.rotation, transform.parent);
                mini.gameObject.AddComponent<SlimeLaunch>().Begin(mini, brain, from + Vector3.up * 0.4f, landing,
                    flightTime + i * 0.15f, arcHeight, impactDamage, impactRadius);
            }

            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false; // it burst apart
        }
    }

    /// <summary>Flies a newly split slime to its landing spot, hurts what it lands on, then hands it back to its brain.</summary>
    public class SlimeLaunch : MonoBehaviour
    {
        EnemyBrain brain, parent;
        NavMeshAgent agent;
        Collider body;
        Health health;
        Transform model;
        Quaternion modelRotation;
        GroundShape marker;
        Vector3 from, to;
        float duration, height, damage, radius, age;

        public void Begin(EnemyBrain mini, EnemyBrain parentBrain, Vector3 start, Vector3 landing,
            float flight, float arc, float impact, float impactRadius)
        {
            brain = mini; parent = parentBrain; from = start; to = landing;
            duration = flight; height = arc; damage = impact; radius = impactRadius;
            agent = GetComponent<NavMeshAgent>(); body = GetComponent<Collider>(); health = GetComponent<Health>();
            brain.BeginAbility();                 // no walking or attacking in mid-air
            agent.enabled = false; body.enabled = false;
            transform.position = start;
            model = brain.animator ? brain.animator.transform : null;
            if (model) modelRotation = model.localRotation;
            marker = GroundShape.Create("Slime Landing Marker", false, new Color(0.9f, 0.05f, 0f, 0f),
                new Color(0.9f, 0.05f, 0f, 0.15f), new Color(1f, 0.12f, 0.05f, 0.85f), new Color(1f, 0.3f, 0.1f, 0f));
            marker.Set(to, 0f, radius);
        }

        void Update()
        {
            if (health.IsDead) { Destroy(this); return; }
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / duration);
            transform.position = Vector3.Lerp(from, to, t) + Vector3.up * height * 4f * t * (1 - t);
            var flat = to - from; flat.y = 0;
            if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);
            if (model) model.localRotation = modelRotation * Quaternion.Euler(t * 360f, 0, 0); // tumble
            marker.Set(to, 0f, radius, 0.55f + 0.45f * Mathf.PingPong(age * 5f, 1f));
            if (t >= 1f) Land();
        }

        void Land()
        {
            if (model) model.localRotation = modelRotation;
            foreach (var victim in AbilityTargets.Within(to, radius))
                if (Mathf.Abs(victim.transform.position.y - to.y) < 1.5f) victim.TakeDamage(damage, to);
            AbilityVfx.Splatter(to + Vector3.up * 0.2f);
            AbilityVfx.Burst(to + Vector3.up * 0.1f, Quaternion.identity,
                AbilityVfx.Arc(0.3f, 0.7f, 360f, new Color(0.9f, 0.1f, 0.05f, 0.9f), false), 0.4f, 0.4f, radius / 0.7f);

            transform.position = to;
            agent.enabled = true; agent.Warp(to);
            body.enabled = true;
            brain.EndAbility();
            if (parent) brain.Inherit(parent);    // keep the parent's post, target and fight
            SpawnWobble.Begin(transform, to, 0.45f, 0.15f);
            Destroy(this);
        }

        void OnDestroy() { if (marker) Destroy(marker.gameObject); }
    }
}
