using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Mini Slime.
    /// Coalesce: two left close together and unharmed for a few seconds leap into each other and become a full
    /// Slime at half health.
    /// Volatile Pop: brought to low health (even by a would-be killing blow) it stops, flashes and explodes.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class MiniSlimeAbility : MonoBehaviour
    {
        [Header("Coalesce")]
        public EnemyBrain slimePrefab;
        public float mergeDistance = 3f;
        public float mergeTime = 4f;
        [Range(0.05f, 1f)] public float mergedHealth = 0.5f;

        [Header("Volatile Pop")]
        public float popThreshold = 3f;
        public float fuse = 1.2f;
        public float popRadius = 1.8f;
        public float popDamage = 6f;
        public float puddleRadius = 1.1f;
        public float puddleTime = 3f;

        public static readonly List<MiniSlimeAbility> All = new List<MiniSlimeAbility>();
        public bool IsPopping { get; private set; }
        public bool IsMerging { get; private set; }

        EnemyBrain brain;
        Health health;
        NavMeshAgent agent;
        Collider body;
        SlimeLook look;
        float lastHurt, together;
        MiniSlimeAbility partner;
        GroundShape marker;

        void Awake()
        {
            brain = GetComponent<EnemyBrain>(); health = GetComponent<Health>();
            agent = GetComponent<NavMeshAgent>(); body = GetComponent<Collider>();
            look = SlimeLook.For(gameObject);
        }

        void OnEnable()
        {
            All.Add(this);
            health.Blocker = Block; health.Damaged += OnHurt; health.Died += Stop;
            lastHurt = Time.time;
        }

        void OnDisable()
        {
            All.Remove(this);
            if (health.Blocker == Block) health.Blocker = null;
            health.Damaged -= OnHurt; health.Died -= Stop;
            Stop();
        }

        void OnHurt(float amount, Vector3 from) { lastHurt = Time.time; together = 0; }

        bool Block(float amount, Vector3 from)
        {
            if (IsPopping || IsMerging) return true; // nothing stops it now
            float left = health.Current - amount / Mathf.Max(0.01f, health.armor);
            if (left > popThreshold) return false;
            health.SetCurrent(left);
            StartCoroutine(Pop());
            return true;
        }

        bool Free => isActiveAndEnabled && !health.IsDead && !IsPopping && !IsMerging && brain.State != EnemyState.Ability
            && agent.enabled && Time.time - lastHurt >= 0.05f;

        void Update()
        {
            if (!Free || !slimePrefab) { together = 0; return; }
            if (!partner || !partner.Free || AbilityTargets.FlatDistance(transform.position, partner.transform.position) > mergeDistance)
            {
                partner = null; together = 0;
                float best = mergeDistance;
                foreach (var other in All)
                {
                    if (other == this || !other.Free) continue;
                    float d = AbilityTargets.FlatDistance(transform.position, other.transform.position);
                    if (d <= best) { best = d; partner = other; }
                }
                look.Flash(0);
                return;
            }
            together += Time.deltaTime;
            float unharmed = Mathf.Min(together, Time.time - lastHurt);
            // Throbs faster as the merge gets closer.
            look.Flash(unharmed > 1.5f ? 0.45f * Mathf.Abs(Mathf.Sin(unharmed * unharmed * 1.6f)) : 0f);
            if (unharmed >= mergeTime && Time.time - partner.lastHurt >= mergeTime) Merge(partner);
        }

        /// <summary>Both leap to the middle and become one Slime.</summary>
        public void Merge(MiniSlimeAbility other)
        {
            if (!Free || !other || !other.Free || !slimePrefab) return;
            var middle = (transform.position + other.transform.position) * 0.5f;
            if (NavMesh.SamplePosition(middle, out var hit, 2f, NavMesh.AllAreas)) middle = hit.position;
            other.IsMerging = IsMerging = true;
            other.StartCoroutine(other.Leap(middle, null));
            StartCoroutine(Leap(middle, other));
        }

        IEnumerator Leap(Vector3 to, MiniSlimeAbility toAbsorb)
        {
            brain.BeginAbility();
            agent.enabled = false; body.enabled = false;
            look.Flash(0.5f);
            var from = transform.position;
            const float time = 0.55f;
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                float k = t / time;
                transform.position = Vector3.Lerp(from, to, k * k) + Vector3.up * 1.5f * 4f * k * (1 - k);
                yield return null;
            }
            transform.position = to;
            if (!toAbsorb) yield break; // the leader finishes the merge

            var slime = Instantiate(slimePrefab, to, transform.rotation, transform.parent);
            slime.name = slimePrefab.name;
            var slimeHealth = slime.GetComponent<Health>();
            slimeHealth.SetCurrent(slimeHealth.maxHealth * mergedHealth);
            slime.Inherit(brain);
            SpawnWobble.Begin(slime.transform, to, 0.6f, 0.5f);
            AbilityVfx.Splatter(to + Vector3.up * 0.6f);
            AbilityVfx.Sparks(to + Vector3.up * 0.7f, new Color(1f, 0.55f, 0.1f), 30);
            FloatingText.Show("Coalesced!", to + Vector3.up * 1.8f, new Color(1f, 0.6f, 0.2f));
            toAbsorb.gameObject.SetActive(false); Destroy(toAbsorb.gameObject);
            gameObject.SetActive(false); Destroy(gameObject);
        }

        IEnumerator Pop()
        {
            IsPopping = true;
            brain.BeginAbility(); // stands still
            var model = brain.animator ? brain.animator.transform : null;
            var scale = model ? model.localScale : Vector3.one;
            marker = GroundShape.Create("Pop Marker", false, new Color(1f, 0.3f, 0f, 0f),
                new Color(1f, 0.3f, 0f, 0.2f), new Color(1f, 0.75f, 0.15f, 0.9f), new Color(1f, 0.4f, 0f, 0f));
            float phase = 0;
            for (float t = 0; t < fuse; t += Time.deltaTime)
            {
                float k = t / fuse;
                phase += Time.deltaTime * Mathf.Lerp(10f, 45f, k);
                look.Flash(Mathf.Sin(phase) > 0 ? 0.9f : 0f);
                look.Core(1f + k, Mathf.Sin(phase) > 0 ? 1f : 0f);
                if (model) model.localScale = scale * (1f + 0.45f * k + 0.05f * Mathf.Sin(phase * 2f));
                marker.Set(transform.position, 0f, popRadius, 0.35f + 0.65f * k);
                yield return null;
            }
            Destroy(marker.gameObject);
            var at = transform.position;
            foreach (var victim in AbilityTargets.Within(at, popRadius))
                if (victim.transform.position.y < at.y + 1.2f) victim.TakeDamage(popDamage, at);
            AbilityVfx.Splatter(at + Vector3.up * 0.4f);
            AbilityVfx.Burst(at + Vector3.up * 0.1f, Quaternion.identity,
                AbilityVfx.Arc(0.35f, 0.75f, 360f, new Color(1f, 0.45f, 0.05f, 0.95f), false), 0.4f, 0.4f, popRadius / 0.6f);
            AbilityVfx.Sparks(at + Vector3.up * 0.5f, new Color(1f, 0.5f, 0.1f), 34);
            SlimePuddle.Spawn(at, puddleRadius, puddleTime, 0.5f);
            foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = false;
            health.Blocker = null;
            health.TakeDamage(health.maxHealth * 100f, at);
        }

        void Stop()
        {
            StopAllCoroutines();
            if (marker) Destroy(marker.gameObject);
        }
    }
}
