using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Usurper: Sweeping Inferno (ground). A 120-degree cone of fire sweeps across the arena.</summary>
    public class UsurperGroundInferno : DragonAbility
    {
        public float length = 9.5f, arc = 120f, sweepSeconds = 2.2f, sliceWidth = 24f;
        [Tooltip("Damage per tick of the burning patches the sweep leaves.")]
        public float burnTickDamage = 2f;

        public override IEnumerator Run()
        {
            Fire("Flame");
            bool fireStarted = false;
            StartCoroutine(Telegraph.Cone(transform.position, Forward, arc, length, eventTimeout, new Color(1f, 0.38f, 0.05f), () => fireStarted));
            yield return WaitEvent("flame");
            fireStarted = true;

            var jaw = FindBone("mouth01", "jaw01", "head");
            var fx = Fx.Spawn("FlameCone", transform.position, transform.rotation, 0f);
            var burned = new HashSet<Health>();
            float baseHeading = Mathf.Atan2(Forward.x, Forward.z) * Mathf.Rad2Deg, nextMark = 0;
            for (float t = 0; t < sweepSeconds && !health.IsDead; t += Time.deltaTime)
            {
                float k = t / sweepSeconds;
                float heading = baseHeading + Mathf.Lerp(-arc * 0.5f + sliceWidth * 0.5f, arc * 0.5f - sliceWidth * 0.5f, k);
                var dir = Quaternion.Euler(0, heading, 0) * Vector3.forward;
                var mouth = (jaw ? jaw.position : transform.position + Vector3.up * 2f) + dir * 0.6f;
                if (fx) { fx.transform.position = mouth; fx.transform.rotation = Quaternion.LookRotation(dir + Vector3.down * 0.18f); }
                Fx.Shake(0.05f, transform.position);
                foreach (var v in AbilityTargets.Within(transform.position, length))
                {
                    if (burned.Contains(v)) continue;
                    var to = Flat(v.transform.position - transform.position);
                    if (Vector3.Angle(dir, to) > sliceWidth * 0.5f) continue;
                    burned.Add(v);
                    v.TakeDamage(damage, transform.position);
                    KnockbackImpulse.Apply(v, transform.position, knockback, 0.25f);
                    Fx.Hitstop(0.04f);
                }
                if (t >= nextMark)
                {
                    nextMark = t + 0.45f;
                    BurnZone.Spawn(Fx.OnGround(transform.position + dir * length * 0.7f), 1.5f, 3.5f, burnTickDamage, 1.25f, "BurningGround", new Color(1f, 0.5f, 0.1f));
                }
                yield return null;
            }
            Fx.Stop(fx, 2f);
            yield return new WaitForSeconds(0.6f);
        }

        public override void Cancel() { }
    }
}
