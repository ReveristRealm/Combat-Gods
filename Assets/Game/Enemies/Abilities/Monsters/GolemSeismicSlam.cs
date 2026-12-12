using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Rock Golem: Seismic Slam. A warning circle fills while the fists rise; on the slam a ring of rock spikes races
    /// outward and a shockwave throws back anything it passes through.
    /// </summary>
    public class GolemSeismicSlam : EnemyAbilityBase
    {
        public float radius = 7f;
        public float ringSeconds = 0.7f;
        public float innerShock = 2.8f;
        public float ringWidth = 1.3f;
        [Tooltip("Damage of the spike ring racing outward (the slam centre uses Damage).")]
        public float ringDamage = 11f;

        public override IEnumerator Run()
        {
            Fire(trigger);
            bool landed = false;
            var warn = StartCoroutine(Telegraph.Circle(transform.position, radius, eventTimeout, new Color(1f, 0.45f, 0.1f), () => landed));
            yield return WaitEvent("impact");
            landed = true;

            var centre = transform.position + transform.forward * 1.2f;
            Fx.Spawn("ShockwaveDust", Fx.OnGround(centre) + Vector3.up * 0.1f, Quaternion.identity, 3f, null, radius * 0.5f);
            Fx.Spawn("BoulderImpact", centre, Quaternion.identity, 5f, null, 1.2f);
            Fx.Shake(0.85f, centre);
            Fx.Hitstop(0.06f);
            Fx.Blast(centre, innerShock, damage, knockback + 1f, transform.position, 360f, null, 0.4f);

            var hit = new System.Collections.Generic.HashSet<Health>();
            float last = 0;
            for (float t = 0; t < ringSeconds; t += Time.deltaTime)
            {
                float r = Mathf.Lerp(innerShock, radius, t / ringSeconds);
                if (r - last > 0.7f)
                {
                    last = r;
                    int n = Mathf.Max(6, Mathf.RoundToInt(r * 2.2f));
                    for (int i = 0; i < n; i++)
                    {
                        float a = (i + Random.value * 0.4f) / n * Mathf.PI * 2f;
                        var pos = Fx.OnGround(centre + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * r);
                        var rot = Quaternion.Euler(Random.Range(-8f, 8f), Random.value * 360f, Random.Range(-8f, 8f));
                        var spike = Fx.Spawn("RockSpike", pos, rot, 4f, null, Random.Range(0.7f, 1.2f));
                        if (spike && !spike.GetComponent<RiseAndSink>()) spike.AddComponent<RiseAndSink>();
                    }
                }
                foreach (var v in AbilityTargets.Within(centre, r + ringWidth * 0.5f))
                {
                    if (hit.Contains(v) || Mathf.Abs(v.transform.position.y - centre.y) > 2.2f) continue;
                    var d = Flat(v.transform.position - centre).magnitude;
                    if (d < r - ringWidth) continue;
                    hit.Add(v);
                    v.TakeDamage(ringDamage, transform.position);
                    KnockbackImpulse.Apply(v, centre, knockback + 1.5f, 0.3f, 0.5f);
                    Fx.Shake(0.4f, centre);
                }
                yield return null;
            }
            yield return new WaitForSeconds(0.7f);
        }
    }
}
