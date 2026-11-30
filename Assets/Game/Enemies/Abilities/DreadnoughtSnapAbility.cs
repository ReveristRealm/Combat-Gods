using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// TurtleShell's heavy attack, Dreadnought Snap: it draws its head back while the cracks on its neck blaze,
    /// then lunges and bites everything in a wide cone. A hit staggers. A complete miss makes the jaws snap shut
    /// on air, and the blast of wind shoves the player away (no damage).
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class DreadnoughtSnapAbility : MonoBehaviour
    {
        public float triggerRange = 3.2f;
        public float cooldown = 7f;

        [Header("Telegraph")]
        public float windUp = 1.5f;
        [Tooltip("The last moment of the wind-up, when it stops turning to follow.")]
        public float lockTime = 0.4f;
        [Tooltip("How far the head draws back into the shell (metres).")]
        public float headRetract = 0.28f;

        [Header("Bite")]
        public float reach = 3.1f;
        [Range(20, 180)] public float coneAngle = 100f;
        public float damage = 34f;
        public float staggerTime = 0.8f;
        public float headThrust = 0.55f;
        public float bodyLunge = 0.9f;

        [Header("Whiff")]
        public float windRadius = 5f;
        public float windPush = 3f;

        public bool IsSnapping { get; private set; }
        /// <summary>Did the last bite catch anything?</summary>
        public bool LastBiteHit { get; private set; }

        EnemyBrain brain;
        Health health;
        UnityEngine.AI.NavMeshAgent agent;
        SkinnedMeshRenderer skin;
        Transform head;
        Vector3 headRest;
        bool headMoved;
        float headOffset, neckHeat, ready;
        Vector4 neckSpot;
        TurtleBiteVfx effect;
        MaterialPropertyBlock block;
        static readonly int Attack2Hash = Animator.StringToHash("Attack2");
        static readonly int SpotId = Shader.PropertyToID("_Spot");
        static readonly int SpotHeatId = Shader.PropertyToID("_SpotHeat");

        void Awake()
        {
            brain = GetComponent<EnemyBrain>(); health = GetComponent<Health>();
            agent = GetComponent<UnityEngine.AI.NavMeshAgent>();
            skin = GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin) return;
            var bones = skin.bones;
            for (int i = 0; i < bones.Length; i++)
                if (bones[i].name == "Head")
                {
                    head = bones[i];
                    // Where the head sits in the mesh's rest pose, which is what the crack shader measures in.
                    var rest = skin.sharedMesh.bindposes[i].inverse.MultiplyPoint(Vector3.zero);
                    neckSpot = new Vector4(rest.x, rest.y + 0.03f, rest.z, 0.48f);
                }
        }

        void OnEnable() { health.Died += Cancel; ready = Time.time + 2f; }
        void OnDisable() { health.Died -= Cancel; Cancel(); }

        void Update()
        {
            // Undo last frame's head offset before the animator runs, so it can never build up.
            if (headMoved) { head.localPosition = headRest; headMoved = false; }
            if (IsSnapping || health.IsDead || Time.time < ready) return;
            if (brain.State == EnemyState.Chase && brain.CanSeeTarget && brain.TargetDistance <= triggerRange) Use();
        }

        // The head is moved after animation, on top of whatever pose the animator chose.
        void LateUpdate()
        {
            if (!head || Mathf.Abs(headOffset) < 0.001f) return;
            headRest = head.localPosition; headMoved = true;
            head.position += transform.forward * headOffset;
        }

        public bool Use()
        {
            if (IsSnapping || health.IsDead || !brain.Target || brain.State == EnemyState.Ability) return false;
            StartCoroutine(Snap());
            return true;
        }

        IEnumerator Snap()
        {
            IsSnapping = true;
            brain.BeginAbility();
            var direction = Flat(brain.Target.position - transform.position);
            effect = TurtleBiteVfx.Begin(transform, reach, coneAngle);

            for (float t = 0; t < windUp; t += Time.deltaTime)
            {
                float k = t / windUp;
                if (t < windUp - lockTime && brain.Target) direction = Flat(brain.Target.position - transform.position);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 1 - Mathf.Exp(-10f * Time.deltaTime));
                headOffset = -headRetract * Mathf.SmoothStep(0, 1, k * 2.2f);
                // Brightens steadily, then flickers in the last moment.
                NeckGlow(Mathf.Lerp(0.2f, 1.5f, k) + (t > windUp - lockTime ? 0.35f * Mathf.Sin(t * 45f) : 0f));
                effect.Charge(k, direction, t);
                yield return null;
            }

            transform.rotation = Quaternion.LookRotation(direction);
            if (brain.animator) brain.animator.SetTrigger(Attack2Hash);
            const float strike = 0.14f;
            for (float t = 0; t < strike; t += Time.deltaTime) // the head and body shoot forward
            {
                float step = Mathf.Min(Time.deltaTime, strike - t) / strike;
                headOffset = Mathf.Lerp(-headRetract, headThrust, t / strike);
                if (agent.isOnNavMesh && !BlockedAhead(direction)) agent.Move(direction * bodyLunge * step);
                effect.Lunge(t / strike);
                yield return null;
            }
            headOffset = headThrust;
            effect.Snap();   // the effect finishes and removes itself
            effect = null;
            Bite(direction);

            for (float t = 0; t < 0.45f; t += Time.deltaTime) // jaws stay out: the moment to punish
            {
                NeckGlow(Mathf.Lerp(1.5f, 0.5f, t / 0.45f));
                yield return null;
            }
            for (float t = 0; t < 0.5f; t += Time.deltaTime)
            {
                headOffset = Mathf.Lerp(headThrust, 0, t / 0.5f);
                NeckGlow(Mathf.Lerp(0.5f, 0f, t / 0.5f));
                yield return null;
            }
            headOffset = 0; NeckGlow(0);
            ready = Time.time + cooldown;
            IsSnapping = false;
            brain.EndAbility();
        }

        // Don't lunge on top of whoever is being bitten.
        bool BlockedAhead(Vector3 direction)
        {
            foreach (var victim in AbilityTargets.Within(transform.position + direction * 0.9f, 0.7f))
                if (victim) return true;
            return false;
        }

        void Bite(Vector3 direction)
        {
            var mouth = transform.position + direction * 1.4f + Vector3.up * 0.55f;
            LastBiteHit = false;
            // OverlapSphere covers the cone's reach; the angle test narrows it to the front.
            var done = new HashSet<Health>();
            foreach (var hit in Physics.OverlapSphere(transform.position + Vector3.up * 0.7f, reach, ~0, QueryTriggerInteraction.Ignore))
            {
                var victim = hit.GetComponentInParent<Health>();
                if (!victim || victim.IsDead || !EnemyBrain.IsOpponent(victim) || !done.Add(victim)) continue;
                var to = victim.transform.position - transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.5f && Vector3.Angle(direction, to) > coneAngle * 0.5f) continue;
                LastBiteHit = true;
                victim.TakeDamage(damage, transform.position);
                AbilityTargets.Shove(victim, to.normalized * 1.2f);
                if (victim.TryGetComponent<ExplorerPlayer>(out var player)) PlayerSlow.Stagger(player, staggerTime);
                AbilityVfx.Sparks(victim.transform.position + Vector3.up * 0.9f, new Color(1f, 0.4f, 0.05f), 30);
            }
            AbilityVfx.Sparks(mouth, new Color(1f, 0.8f, 0.35f), 24); // teeth clashing
            if (LastBiteHit) return;

            FloatingText.Show("SNAP!", mouth + Vector3.up * 1.1f, new Color(0.85f, 0.95f, 1f));
            AbilityVfx.WindBurst(transform.position + direction * 0.8f, Quaternion.LookRotation(direction), windRadius);
            foreach (var victim in AbilityTargets.Within(transform.position, windRadius))
                StartCoroutine(Blow(victim));
        }

        /// <summary>Slides someone straight away from the turtle over a short moment.</summary>
        IEnumerator Blow(Health victim)
        {
            var away = Flat(victim.transform.position - transform.position);
            const float time = 0.3f;
            float moved = 0;
            for (float t = 0; t < time && victim; t += Time.deltaTime)
            {
                float k = Mathf.Min(1f, (t + Time.deltaTime) / time);
                float wanted = windPush * (1 - (1 - k) * (1 - k)); // fast, then easing off
                AbilityTargets.Shove(victim, away * (wanted - moved));
                moved = wanted;
                yield return null;
            }
        }

        // Merged into the renderer's overrides, so the Thermal Shockwave's heat is kept.
        void NeckGlow(float heat)
        {
            neckHeat = Mathf.Max(0, heat);
            if (!skin) return;
            if (block == null) block = new MaterialPropertyBlock();
            skin.GetPropertyBlock(block);
            block.SetVector(SpotId, neckSpot);
            block.SetFloat(SpotHeatId, neckHeat);
            skin.SetPropertyBlock(block);
        }

        void Cancel()
        {
            StopAllCoroutines();
            IsSnapping = false;
            headOffset = 0;
            if (headMoved) { head.localPosition = headRest; headMoved = false; }
            NeckGlow(0);
            if (effect) Destroy(effect.gameObject);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude > 0.01f ? v.normalized : Vector3.forward; }
    }
}
