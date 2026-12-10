using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Terror Bringer: Aerial Talon Dive. Dives diagonally with wind-shear trails, slashes on landing, and carries straight on into melee.</summary>
    public class TerrorTalonDive : DragonAbility
    {
        public float diveSeconds = 0.75f, impactRadius = 3.0f, clawScale = 0.8f;

        public override IEnumerator Run()
        {
            flight.BeginTakeOff(altitude);
            yield return flight.WaitAirborne(altitude);

            var spot = Fx.OnGround(Predict(0.45f));
            StartCoroutine(Telegraph.Circle(spot, impactRadius, telegraphSeconds, new Color(1f, 0.35f, 0.1f)));
            for (float t = 0; t < telegraphSeconds; t += Time.deltaTime) { Face(spot, 10f); yield return null; }

            Fire("AirAttack");
            yield return WaitEvent("strike", false, 1.2f);

            var trails = new List<GameObject>();
            foreach (var wing in new[] { "wingclaw4_l", "wingclaw3_l" })
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (t.name.ToLowerInvariant().StartsWith(wing)) trails.Add(Fx.Spawn("WingTrail", t.position, Quaternion.identity, 0f, t));

            Detach();
            var from = transform.position; float startLift = flight.Lift;
            var dir = Flat(spot - from).normalized;
            for (float t = 0; t < diveSeconds && !health.IsDead; t += Time.deltaTime)
            {
                float k = t / diveSeconds;
                var p = Vector3.Lerp(from, spot, k * k * (3 - 2 * k));
                p.y = Fx.GroundY(p);
                transform.position = p;
                flight.SetLift(Mathf.Lerp(startLift, 0, k * k));
                if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
                yield return null;
            }
            transform.position = spot;
            flight.Grounded();
            Reattach();
            foreach (var g in trails) Fx.Stop(g, 1.2f);

            Fx.Spawn("ShockwaveDust", spot + Vector3.up * 0.1f, Quaternion.identity, 3f, null, impactRadius);
            Fx.Spawn("ClawImpact", spot + Vector3.up, Quaternion.identity, 2f, null, 1.4f);
            Fx.Shake(0.8f, spot);
            Fx.Blast(spot, impactRadius, damage, knockback + 1f, transform.position, 360f, null, 0.5f);

            Fire("Claw");
            yield return WaitEvent("claw");
            var at = transform.position + Forward * 1.9f;
            Fx.Spawn("SlashGold", at + Vector3.up * 1.1f, Quaternion.LookRotation(Forward), 1.5f, null, 1.3f);
            Fx.Blast(at, 3.4f, damage * clawScale, knockback, transform.position, 130f, Forward);
            yield return new WaitForSeconds(0.6f);
        }
    }
}
