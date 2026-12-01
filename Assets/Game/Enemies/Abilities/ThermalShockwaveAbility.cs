using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// TurtleShell: every strike against the shell makes its cracks glow hotter. The third one makes it erupt
    /// in a wide ring that has to be jumped. Strikes while it is flipped over (hitting the belly) don't count.
    /// </summary>
    [RequireComponent(typeof(EnemyBrain), typeof(Health))]
    public class ThermalShockwaveAbility : MonoBehaviour
    {
        public int strikesToErupt = 3;
        [Tooltip("Hits closer together than this count as one.")]
        public float strikeGap = 0.15f;
        public float chargeTime = 0.7f;
        public float radius = 6.5f;
        public float expandTime = 0.75f;
        public float damage = 24f;
        public float knockback = 2.2f;
        [Tooltip("Feet this far above the ground clear the wave.")]
        public float jumpClearance = 0.55f;

        public int Strikes { get; private set; }
        public bool IsErupting { get; private set; }
        public float Heat { get; private set; }

        Health health;
        FortifyAbility fortify;
        float lastStrike, flare;
        GroundShape wave;
        Renderer[] renderers;
        MaterialPropertyBlock block;
        static readonly int HeatId = Shader.PropertyToID("_Heat");

        void Awake()
        {
            health = GetComponent<Health>(); fortify = GetComponent<FortifyAbility>();
            renderers = GetComponentsInChildren<SkinnedMeshRenderer>();
        }

        void OnEnable() { health.Damaged += OnStruck; health.Died += Cancel; }
        void OnDisable() { health.Damaged -= OnStruck; health.Died -= Cancel; Cancel(); }

        void OnStruck(float amount, Vector3 from)
        {
            if (IsErupting || health.IsDead || Time.time - lastStrike < strikeGap) return;
            if (fortify && fortify.Current == FortifyAbility.Phase.Flipped) return;
            lastStrike = Time.time;
            Strikes++;
            flare = 0.6f;
            AbilityVfx.Sparks(transform.position + Vector3.up * 1f, new Color(1f, 0.45f, 0.05f), 10 + Strikes * 8);
            FloatingText.Show($"{Strikes} / {strikesToErupt}", transform.position + Vector3.up * 2.1f,
                Color.Lerp(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.25f, 0.1f), (Strikes - 1f) / (strikesToErupt - 1f)));
            if (Strikes >= strikesToErupt) StartCoroutine(Erupt());
        }

        void Update()
        {
            flare = Mathf.Max(0, flare - Time.deltaTime * 2f);
            float stored = IsErupting ? 1.2f : health.IsDead ? 0f : Strikes / (float)strikesToErupt;
            Heat = stored + flare;
            Glow(Heat);
        }

        // Per-renderer override, so other turtles and the shared material are unaffected.
        void Glow(float heat)
        {
            if (block == null) block = new MaterialPropertyBlock();
            foreach (var r in renderers)
            {
                if (!r) continue;
                r.GetPropertyBlock(block);
                block.SetFloat(HeatId, heat);
                r.SetPropertyBlock(block);
            }
        }

        IEnumerator Erupt()
        {
            IsErupting = true;
            wave = GroundShape.Create("Thermal Shockwave", true, new Color(1f, 0.2f, 0f, 0f),
                new Color(1f, 0.35f, 0f, 0.4f), new Color(1f, 0.75f, 0.2f, 1f), new Color(1f, 0.35f, 0f, 0f));
            // Warning: a ring closes in on the shell before it lets go.
            for (float t = 0; t < chargeTime; t += Time.deltaTime)
            {
                float r = Mathf.Lerp(3.2f, 1f, t / chargeTime);
                wave.Set(transform.position, r - 0.6f, r, 0.4f + t / chargeTime, 0f, 0.1f);
                yield return null;
            }

            var centre = transform.position;
            AbilityVfx.ShockBurst(centre);
            AbilityVfx.Magma(centre + Vector3.up * 0.7f, 70);
            Strikes = 0; flare = 1f;
            var struck = new HashSet<Health>();
            const float band = 1.4f;
            for (float t = 0; t < expandTime; t += Time.deltaTime)
            {
                float r = Mathf.Lerp(0.8f, radius, t / expandTime);
                wave.Set(centre, Mathf.Max(0, r - band), r, 1f - Mathf.Pow(t / expandTime, 3f), 0f, 0.14f);
                foreach (var victim in AbilityTargets.Within(centre, r))
                {
                    // Only the moving edge hurts, and only if its feet are near the ground.
                    if (AbilityTargets.FlatDistance(centre, victim.transform.position) < r - band || !struck.Add(victim)) continue;
                    var feet = victim.transform.position;
                    if (feet.y > AbilityTargets.GroundHeight(feet, centre.y) + jumpClearance) continue;
                    victim.TakeDamage(damage, centre);
                    AbilityTargets.Shove(victim, (feet - centre).normalized * knockback);
                }
                yield return null;
            }
            Destroy(wave.gameObject);
            IsErupting = false;
        }

        void Cancel()
        {
            StopAllCoroutines();
            IsErupting = false; Strikes = 0; flare = 0;
            if (wave) Destroy(wave.gameObject);
            if (renderers != null) Glow(0);
        }
    }
}
