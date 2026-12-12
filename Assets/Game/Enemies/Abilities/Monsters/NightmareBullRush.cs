using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    // ============================================================================ Nightmare Dragon

    /// <summary>Nightmare: Bull Rush &amp; Gore. Magma ignites along the spine, it charges in a straight lane, then guts upward with its horns.</summary>
    public class NightmareBullRush : DragonAbility
    {
        public float chargeSpeed = 14f, maxDistance = 22f, laneWidth = 2.8f, contactDamageScale = 0.6f;
        public float goreRadius = 3.3f, goreScale = 1.3f;

        public override IEnumerator Run()
        {
            var spine = FindBone("spine02", "spine");
            var fissure = Fx.Spawn("MagmaFissure", transform.position, Quaternion.identity, 0f, spine ? spine : transform);
            var dir = Flat(TargetPos - transform.position).normalized;
            float dist = Mathf.Min(maxDistance, Flat(TargetPos - transform.position).magnitude + 4f);
            StartCoroutine(Telegraph.Strip(Fx.OnGround(transform.position), dir, dist, laneWidth, telegraphSeconds, new Color(1f, 0.38f, 0.05f)));
            for (float t = 0; t < telegraphSeconds; t += Time.deltaTime) { Face(transform.position + dir, 14f); yield return null; }

            animator.SetBool("Rush", true);
            var dust = Fx.Spawn("DirtTrail", transform.position, transform.rotation, 0f, transform);
            float travelled = 0; bool struck = false;
            while (travelled < dist && !struck && !health.IsDead)
            {
                var before = transform.position;
                if (agent.isOnNavMesh) agent.Move(dir * chargeSpeed * Time.deltaTime);
                float moved = Flat(transform.position - before).magnitude;
                travelled += moved;
                if (moved < chargeSpeed * Time.deltaTime * 0.3f) break;     // a wall
                if (Fx.Blast(transform.position + dir * 1.5f, 1.8f, damage * contactDamageScale, knockback, transform.position, 360f, null, 0.2f) > 0)
                    struck = true;
                yield return null;
            }
            animator.SetBool("Rush", false);
            Fx.Stop(dust, 2f);

            Fire("Horn");
            yield return WaitEvent("gore", false);
            var at = transform.position + Forward * 1.9f;
            Fx.Spawn("ClawImpact", at + Vector3.up * 1.0f, Quaternion.identity, 2f, null, 1.3f);
            Fx.Spawn("ShockwaveEmber", Fx.OnGround(at) + Vector3.up * 0.1f, Quaternion.identity, 3f, null, goreRadius * 0.45f);
            Fx.Shake(0.55f, at);
            Fx.Blast(at, goreRadius, damage * goreScale, knockback + 2.5f, transform.position, 130f, Forward, 1.0f);
            yield return new WaitForSeconds(0.9f);
            Fx.Stop(fissure, 2f);
        }
    }
}
