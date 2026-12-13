using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace CombatGods
{
    /// <summary>
    /// A village prop (crate, barrel, sack) that wobbles when the player's sword hits it and breaks
    /// after enough hits, throwing out debris pieces and maybe a drop.
    ///
    /// It reads PlayerCombat's public swing state (State, ComboIndex, Progress, range, arc) and checks the
    /// same hit window, reach and arc itself, so PlayerCombat (Person 1) needs no changes. PlayerCombat
    /// only damages EnemyBrain or TrainingDummy targets, which is why a Health component would not work here.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Breakable : MonoBehaviour
    {
        public static readonly List<Breakable> All = new List<Breakable>();
        /// <summary>Raised when any prop breaks, with its position. BirdScatter listens to this.</summary>
        public static event Action<Vector3> AnyBroke;

        [Min(1)] public int hitsToBreak = 1;

        [Header("Debris (from the asset packs)")]
        [Tooltip("Pieces thrown out when it breaks, e.g. Meadow pack P_Plank_01..04.")]
        public GameObject[] debrisPrefabs = new GameObject[0];
        [Min(0)] public int debrisCount = 5;
        public float debrisScale = 0.35f;
        public float debrisSpeed = 3.5f;
        public float debrisLifetime = 4f;

        [Header("Drop")]
        [Tooltip("Optional thing to leave behind, e.g. a healing herb pickup.")]
        public GameObject dropPrefab;
        [Range(0, 1)] public float dropChance = 0.35f;

        [Header("Coming back")]
        [Tooltip("Seconds until the prop reappears. 0 = stays broken.")]
        public float respawnSeconds = 90f;
        [Tooltip("It only reappears when the player is at least this far away, so it never pops in on screen.")]
        public float respawnMinPlayerDistance = 18f;

        [Header("Hooks for sound (Person 4)")]
        public UnityEvent onHit = new UnityEvent();
        public UnityEvent onBreak = new UnityEvent();

        static PlayerCombat combat;
        static ExplorerPlayer player;
        static float nextPlayerLookup;

        Collider[] colliders;
        Renderer[] renderers;
        Vector3 restScale;
        Quaternion restRotation;
        int hitsTaken;
        bool broken;
        float brokenAt;
        int lastSwingKey = -1;
        float wobble;

        public bool IsBroken => broken;

        void Awake()
        {
            colliders = GetComponentsInChildren<Collider>(true);
            renderers = GetComponentsInChildren<Renderer>(true);
            restScale = transform.localScale;
            restRotation = transform.localRotation;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        void Update()
        {
            if (broken)
            {
                TryRespawn();
                return;
            }

            if (wobble > 0f)
            {
                wobble = Mathf.Max(0f, wobble - Time.deltaTime * 3f);
                float s = Mathf.Sin(wobble * 40f) * wobble;
                transform.localRotation = restRotation * Quaternion.Euler(s * 8f, 0f, s * 6f);
                transform.localScale = restScale * (1f + s * 0.06f);
            }

            if (!FindPlayer() || combat.State != "Attack" || combat.ComboIndex < 0)
                return;
            var swing = combat.combo[combat.ComboIndex];
            if (combat.Progress < swing.hitStart || combat.Progress > swing.hitEnd + 0.05f)
                return;

            // One hit per swing. Each swing in a combo has its own index, and LateUpdate clears the key
            // whenever the player leaves the Attack state.
            int swingKey = combat.ComboIndex;
            if (swingKey == lastSwingKey)
                return;
            if (!InReach())
                return;

            lastSwingKey = swingKey;
            TakeHit();
        }

        void LateUpdate()
        {
            // Re-arm once the player leaves the attack state, so the next combo starts fresh.
            if (combat && combat.State != "Attack")
                lastSwingKey = -1;
        }

        static bool FindPlayer()
        {
            if (combat)
                return true;
            if (Time.unscaledTime < nextPlayerLookup)
                return false;
            nextPlayerLookup = Time.unscaledTime + 1f;
            player = FindAnyObjectByType<ExplorerPlayer>();
            combat = player ? player.GetComponent<PlayerCombat>() : null;
            return combat;
        }

        bool InReach()
        {
            Vector3 origin = player.transform.position + Vector3.up * 0.8f;
            if ((transform.position - origin).sqrMagnitude > (combat.range + 3f) * (combat.range + 3f))
                return false;

            Transform facing = player.visual ? player.visual : player.transform;
            foreach (var col in colliders)
            {
                if (!col || !col.enabled || col.isTrigger)
                    continue;
                Vector3 flat = col.ClosestPoint(origin) - origin;
                flat.y = 0f;
                if (flat.magnitude > combat.range)
                    continue;
                if (flat.sqrMagnitude > 0.0001f && Vector3.Angle(facing.forward, flat) > combat.arc * 0.5f)
                    continue;
                return true;
            }
            return false;
        }

        public void TakeHit()
        {
            if (broken)
                return;
            hitsTaken++;
            onHit.Invoke();
            if (hitsTaken >= hitsToBreak)
                Break();
            else
                wobble = 1f;
        }

        public void Break()
        {
            if (broken)
                return;
            broken = true;
            brokenAt = Time.time;
            transform.localRotation = restRotation;
            transform.localScale = restScale;

            Bounds bounds = WorldBounds();
            SpawnDebris(bounds);
            if (dropPrefab && UnityEngine.Random.value <= dropChance)
                Instantiate(dropPrefab, new Vector3(bounds.center.x, bounds.min.y + 0.1f, bounds.center.z), Quaternion.identity);

            SetVisible(false);
            onBreak.Invoke();
            AnyBroke?.Invoke(bounds.center);
        }

        void TryRespawn()
        {
            if (respawnSeconds <= 0f || Time.time - brokenAt < respawnSeconds)
                return;
            if (player && (player.transform.position - transform.position).sqrMagnitude
                < respawnMinPlayerDistance * respawnMinPlayerDistance)
                return;
            broken = false;
            hitsTaken = 0;
            wobble = 0f;
            SetVisible(true);
        }

        void SetVisible(bool visible)
        {
            foreach (var c in colliders) if (c) c.enabled = visible;
            foreach (var r in renderers) if (r) r.enabled = visible;
        }

        Bounds WorldBounds()
        {
            Bounds b = new Bounds(transform.position, Vector3.one * 0.5f);
            bool first = true;
            foreach (var r in renderers)
            {
                if (!r || !r.enabled) continue;
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        void SpawnDebris(Bounds bounds)
        {
            if (debrisPrefabs == null || debrisPrefabs.Length == 0)
                return;
            for (int i = 0; i < debrisCount; i++)
            {
                var prefab = debrisPrefabs[UnityEngine.Random.Range(0, debrisPrefabs.Length)];
                if (!prefab) continue;
                Vector3 pos = bounds.center + Vector3.Scale(UnityEngine.Random.insideUnitSphere, bounds.extents * 0.6f);
                var piece = Instantiate(prefab, pos, UnityEngine.Random.rotation);
                piece.name = prefab.name + " (debris)";
                piece.transform.localScale = prefab.transform.localScale * debrisScale;
                foreach (var c in piece.GetComponentsInChildren<Collider>()) c.isTrigger = false;
                var body = piece.GetComponent<Rigidbody>();
                if (!body) body = piece.AddComponent<Rigidbody>();
                if (!piece.GetComponentInChildren<Collider>())
                    piece.AddComponent<BoxCollider>();
                body.mass = 0.3f;
                Vector3 outward = pos - bounds.center; outward.y = 0f;
                if (outward.sqrMagnitude < 0.001f) outward = UnityEngine.Random.insideUnitSphere;
                outward.y = 0f;
                body.linearVelocity = outward.normalized * debrisSpeed * UnityEngine.Random.Range(0.6f, 1.1f)
                    + Vector3.up * debrisSpeed * UnityEngine.Random.Range(0.6f, 1.2f);
                body.angularVelocity = UnityEngine.Random.insideUnitSphere * 10f;
                piece.AddComponent<DebrisFade>().lifetime = debrisLifetime;
            }
        }
    }

    /// <summary>Shrinks a debris piece away at the end of its life, then removes it.</summary>
    public sealed class DebrisFade : MonoBehaviour
    {
        public float lifetime = 4f;
        float age;
        Vector3 startScale;

        void Start() => startScale = transform.localScale;

        void Update()
        {
            age += Time.deltaTime;
            float shrinkFrom = lifetime * 0.75f;
            if (age > shrinkFrom)
                transform.localScale = startScale * Mathf.Clamp01(1f - (age - shrinkFrom) / (lifetime - shrinkFrom));
            if (age >= lifetime)
                Destroy(gameObject);
        }
    }
}
