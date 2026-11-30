using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// The full-size Slime's active moves.
    /// Gelatinous Lunge: squashes flat, then leaps at its target. If it misses, the crash leaves a puddle.
    /// Acidic Siphon: its core flares, then a tendril lashes out; a hit heals the Slime and slows attacks.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class SlimeArtsAbility : MonoBehaviour
    {
        public float breather = 1.2f;

        [Header("Gelatinous Lunge")]
        public float lungeMinRange = 3.2f;
        public float lungeMaxRange = 8f;
        public float squashTime = 0.65f;
        public float leapTime = 0.55f;
        public float leapHeight = 1.7f;
        public float lungeDamage = 10f;
        public float lungeRadius = 1.3f;
        public float missPuddleRadius = 1.8f;
        public float missPuddleTime = 4f;
        public float lungeCooldown = 7f;

        [Header("Acidic Siphon")]
        public float siphonRange = 3.2f;
        public float siphonCharge = 0.9f;
        public float siphonDamage = 14f;
        [Range(0, 1)] public float healShare = 0.5f;
        [Range(0.1f, 1f)] public float attackSlow = 0.5f;
        public float attackSlowTime = 3f;
        public float siphonCooldown = 6f;

        public bool IsBusy { get; private set; }

        EnemyBrain brain;
        Health health;
        NavMeshAgent agent;
        Collider body;
        SlimeLook look;
        float lungeReady, siphonReady;
        GroundShape marker;
        Transform model;
        Vector3 modelScale;
        static readonly int AttackHash = Animator.StringToHash("Attack");

        void Awake()
        {
            brain = GetComponent<EnemyBrain>(); health = GetComponent<Health>();
            agent = GetComponent<NavMeshAgent>(); body = GetComponent<Collider>();
            look = SlimeLook.For(gameObject);
        }

        void OnEnable() { health.Died += Cancel; lungeReady = Time.time + 1.5f; siphonReady = Time.time + 2.5f; }
        void OnDisable() { health.Died -= Cancel; Cancel(); }

        void Update()
        {
            if (IsBusy || health.IsDead || brain.State != EnemyState.Chase || !brain.CanSeeTarget) return;
            if (Time.time - brain.LastAbilityEnd < breather) return;
            float d = brain.TargetDistance;
            if (Time.time >= siphonReady && d <= siphonRange) UseSiphon();
            else if (Time.time >= lungeReady && d >= lungeMinRange && d <= lungeMaxRange) UseLunge();
        }

        public bool UseLunge() => Begin(Lunge());
        public bool UseSiphon() => Begin(Siphon());

        bool Begin(IEnumerator move)
        {
            if (IsBusy || health.IsDead || !brain.Target || brain.State == EnemyState.Ability) return false;
            IsBusy = true;
            brain.BeginAbility();
            model = brain.animator ? brain.animator.transform : null;
            if (model) modelScale = model.localScale;
            StartCoroutine(move);
            return true;
        }

        void Finish()
        {
            IsBusy = false;
            brain.EndAbility();
        }

        void Face(Vector3 point)
        {
            var d = point - transform.position; d.y = 0;
            if (d.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1 - Mathf.Exp(-14f * Time.deltaTime));
        }

        void Squash(float height)
        {
            if (!model) return;
            float width = 1f / Mathf.Sqrt(Mathf.Max(0.2f, height));
            model.localScale = Vector3.Scale(modelScale, new Vector3(width, height, width));
        }

        IEnumerator Lunge()
        {
            var landing = brain.Target.position;
            marker = GroundShape.Create("Lunge Marker", false, new Color(1f, 0.35f, 0f, 0f),
                new Color(1f, 0.35f, 0f, 0.2f), new Color(1f, 0.6f, 0.1f, 0.9f), new Color(1f, 0.4f, 0f, 0f));
            for (float t = 0; t < squashTime; t += Time.deltaTime) // winds up like a spring
            {
                if (t < squashTime - 0.25f && brain.Target) landing = brain.Target.position; // then commits
                Face(landing);
                Squash(Mathf.Lerp(1f, 0.45f, t / squashTime));
                look.Flash(0.35f * t / squashTime);
                marker.Set(landing, 0f, lungeRadius, 0.4f + 0.6f * t / squashTime);
                yield return null;
            }
            look.Flash(0);
            if (NavMesh.SamplePosition(landing, out var hit, 2f, NavMesh.AllAreas)) landing = hit.position;
            else landing = transform.position;

            var from = transform.position;
            agent.enabled = false; body.enabled = false;
            for (float t = 0; t < leapTime; t += Time.deltaTime)
            {
                float k = t / leapTime;
                transform.position = Vector3.Lerp(from, landing, k) + Vector3.up * leapHeight * 4f * k * (1 - k);
                Squash(1f + 0.45f * Mathf.Sin(k * Mathf.PI));
                marker.Set(landing, 0f, lungeRadius, 0.55f + 0.45f * Mathf.PingPong(t * 8f, 1f));
                yield return null;
            }
            transform.position = landing;
            Ground();
            Destroy(marker.gameObject);

            bool struck = false;
            foreach (var victim in AbilityTargets.Within(landing, lungeRadius))
            {
                if (victim.transform.position.y > landing.y + 0.9f) continue; // jumped over it
                struck = true;
                victim.TakeDamage(lungeDamage, landing);
                AbilityTargets.Shove(victim, (victim.transform.position - from).normalized * 0.7f);
            }
            AbilityVfx.Splatter(landing + Vector3.up * 0.15f);
            AbilityVfx.Burst(landing + Vector3.up * 0.1f, Quaternion.identity,
                AbilityVfx.Arc(0.3f, 0.7f, 360f, new Color(1f, 0.25f, 0.05f, 0.9f), false), 0.45f, 0.5f, lungeRadius / 0.55f);
            if (!struck) SlimePuddle.Spawn(landing, missPuddleRadius, missPuddleTime, 0.5f);

            for (float t = 0; t < 0.6f; t += Time.deltaTime) // splats, jiggles and recovers
            {
                Squash(1f - 0.55f * Mathf.Cos(t * 16f) * (1f - t / 0.6f));
                yield return null;
            }
            Squash(1f);
            lungeReady = Time.time + lungeCooldown;
            Finish();
        }

        void Ground()
        {
            if (!agent.enabled) { agent.enabled = true; agent.Warp(transform.position); }
            body.enabled = true;
        }

        IEnumerator Siphon()
        {
            var aim = brain.Target.position;
            look.Charging = true;
            var charge = AbilityVfx.SiphonCharge(transform);
            for (float t = 0; t < siphonCharge; t += Time.deltaTime) // the tell: the core blazes and swells
            {
                if (t < siphonCharge - 0.3f && brain.Target) aim = brain.Target.position;
                Face(aim);
                float k = t / siphonCharge;
                look.Core(1f + 1.1f * k + 0.25f * Mathf.Sin(t * 40f) * k, k);
                look.Flash(0.5f * k * Mathf.PingPong(t * 7f, 1f));
                Squash(1f + 0.12f * Mathf.Sin(t * 30f) * k);
                yield return null;
            }
            Destroy(charge);
            Squash(1f);
            if (brain.animator) brain.animator.SetTrigger(AttackHash);

            var toAim = aim - transform.position; toAim.y = 0;
            var direction = toAim.sqrMagnitude > 0.01f ? toAim.normalized : transform.forward;
            transform.rotation = Quaternion.LookRotation(direction);
            var tendril = SlimeTendril.Spawn(transform, look.ShellMaterial);
            float reach = Mathf.Min(siphonRange, toAim.magnitude + 0.5f);
            for (float t = 0; t < 0.16f; t += Time.deltaTime)
            {
                tendril.Stretch(direction, reach * t / 0.16f);
                yield return null;
            }
            tendril.Stretch(direction, reach);

            Health caught = null;
            foreach (var victim in AbilityTargets.Within(transform.position, siphonRange + 0.3f))
            {
                var to = victim.transform.position - transform.position; to.y = 0;
                if (to.sqrMagnitude > 0.5f && Vector3.Angle(direction, to) > 28f) continue; // dodged sideways
                caught = victim;
                float before = victim.Current;
                victim.TakeDamage(siphonDamage, transform.position);
                float dealt = before - victim.Current;
                health.Heal(dealt * healShare);
                if (dealt > 0)
                {
                    AbilityVfx.Siphon(victim.transform.position + Vector3.up * 0.9f, transform.position + Vector3.up * 0.5f);
                    FloatingText.Show($"+{dealt * healShare:0}", transform.position + Vector3.up * 1.5f, new Color(0.5f, 1f, 0.35f));
                }
                if (victim.TryGetComponent<ExplorerPlayer>(out var player)) PlayerSlow.SlowAttacks(player, attackSlow, attackSlowTime);
                break;
            }
            yield return new WaitForSeconds(caught ? 0.3f : 0.12f);
            for (float t = 0; t < 0.18f; t += Time.deltaTime)
            {
                tendril.Stretch(direction, reach * (1f - t / 0.18f));
                look.Core(Mathf.Lerp(2f, 1f, t / 0.18f), 1f - t / 0.18f);
                yield return null;
            }
            Destroy(tendril.gameObject);
            look.Reset();
            yield return new WaitForSeconds(0.35f);
            siphonReady = Time.time + siphonCooldown;
            Finish();
        }

        void Cancel()
        {
            StopAllCoroutines();
            if (marker) Destroy(marker.gameObject);
            foreach (var t in GetComponentsInChildren<SlimeTendril>()) Destroy(t.gameObject);
            var charge = transform.Find("Siphon Charge"); if (charge) Destroy(charge.gameObject);
            if (look) look.Reset();
            if (IsBusy && model) model.localScale = modelScale;
            IsBusy = false;
        }
    }

    /// <summary>A tapering string of gooey blobs that reaches out from the Slime.</summary>
    public class SlimeTendril : MonoBehaviour
    {
        const int Count = 14;
        readonly Transform[] blobs = new Transform[Count];
        Mesh mesh;

        public static SlimeTendril Spawn(Transform owner, Material material)
        {
            var go = new GameObject("Slime Tendril");
            go.transform.SetParent(owner, false);
            var tendril = go.AddComponent<SlimeTendril>();
            tendril.mesh = LowPoly.Sphere(0, 0.5f);
            for (int i = 0; i < Count; i++)
            {
                var blob = new GameObject("Blob");
                blob.transform.SetParent(go.transform, true);
                blob.AddComponent<MeshFilter>().sharedMesh = tendril.mesh;
                var r = blob.AddComponent<MeshRenderer>();
                r.sharedMaterial = material ? material : AbilityVfx.Material;
                tendril.blobs[i] = blob.transform;
                blob.transform.localScale = Vector3.zero;
            }
            return tendril;
        }

        public void Stretch(Vector3 direction, float length)
        {
            var start = transform.parent.position + Vector3.up * 0.45f;
            var side = Vector3.Cross(Vector3.up, direction);
            for (int i = 0; i < Count; i++)
            {
                float t = (i + 1f) / Count;
                var wave = side * Mathf.Sin(t * 9f - Time.time * 30f) * 0.12f * Mathf.Sin(t * Mathf.PI);
                blobs[i].position = start + direction * length * t + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.35f + 0.3f * t) + wave;
                float size = Mathf.Lerp(0.38f, 0.17f, t) + (i == Count - 1 ? 0.22f : 0f); // a fat tip
                blobs[i].localScale = Vector3.one * size * Mathf.Clamp01(length * 2f);
                blobs[i].rotation = Quaternion.Euler(i * 37f, Time.time * 200f + i * 51f, 0);
            }
        }

        void OnDestroy() { if (mesh) Destroy(mesh); }
    }

    /// <summary>Flashing and core swelling for the jelly look. Works (does nothing visible) without it.</summary>
    public class SlimeLook : MonoBehaviour
    {
        static readonly int FlashId = Shader.PropertyToID("_Flash");
        static readonly int ColorId = Shader.PropertyToID("_BaseColor");

        public bool Charging { get; set; }
        public Material ShellMaterial => shell ? shell.sharedMaterial : null;

        Renderer shell, core;
        Vector3 coreScale;
        Color coreColor;
        MaterialPropertyBlock block;

        public static SlimeLook For(GameObject slime)
        {
            if (slime.TryGetComponent<SlimeLook>(out var look)) return look;
            look = slime.AddComponent<SlimeLook>();
            look.shell = slime.GetComponentInChildren<SkinnedMeshRenderer>();
            foreach (var r in slime.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name == "Slime Core") look.core = r;
            if (look.core)
            {
                look.coreScale = look.core.transform.localScale;
                look.coreColor = look.core.sharedMaterial.GetColor(ColorId);
            }
            return look;
        }

        MaterialPropertyBlock Block => block ?? (block = new MaterialPropertyBlock());

        /// <summary>0 = normal, 1 = white hot.</summary>
        public void Flash(float amount)
        {
            if (!shell) return;
            shell.GetPropertyBlock(Block, 0);
            Block.SetFloat(FlashId, amount);
            shell.SetPropertyBlock(Block, 0);
        }

        public void Core(float size, float blaze)
        {
            if (!core) return;
            core.transform.localScale = coreScale * size;
            core.GetPropertyBlock(Block);
            Block.SetColor(ColorId, Color.Lerp(coreColor, new Color(5f, 9f, 1.2f), blaze)); // turns acid yellow-green
            core.SetPropertyBlock(Block);
        }

        public void Reset() { Charging = false; Flash(0); Core(1f, 0f); }
    }
}
