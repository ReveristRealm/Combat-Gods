using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Nightmare: Pounce Slam. A warning circle marks the landing spot; it leaps along an arc and lands in a fiery crater, then claws.</summary>
    public class NightmarePounce : DragonAbility
    {
        public float landingRadius = 3.4f, leapSeconds = 0.9f, leapHeight = 3.6f, clawScale = 0.7f;

        public override IEnumerator Run()
        {
            var spot = Fx.OnGround(Predict(0.5f));
            StartCoroutine(Telegraph.Circle(spot, landingRadius, telegraphSeconds, new Color(1f, 0.3f, 0.05f)));
            for (float t = 0; t < telegraphSeconds; t += Time.deltaTime) { Face(spot, 12f); yield return null; }

            Fire("Jump");
            Detach();
            var from = transform.position;
            var dir = Flat(spot - from).normalized;
            for (float t = 0; t < leapSeconds && !health.IsDead; t += Time.deltaTime)
            {
                float k = t / leapSeconds;
                var p = Vector3.Lerp(from, spot, k) + Vector3.up * leapHeight * 4f * k * (1 - k);
                transform.position = p;
                if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
                yield return null;
            }
            transform.position = spot;
            Reattach();

            Fx.Spawn("FieryCrater", spot, Quaternion.identity, 8f, null, landingRadius);
            Fx.Spawn("ShockwaveEmber", spot + Vector3.up * 0.1f, Quaternion.identity, 3f, null, landingRadius * 0.7f);
            Fx.Shake(0.9f, spot);
            Fx.Blast(spot, landingRadius, damage, knockback + 1.5f, transform.position, 360f, null, 0.6f);

            Fire("Claw");
            yield return WaitEvent("claw");
            var at = transform.position + Forward * 1.8f;
            Fx.Spawn("ClawImpact", at + Vector3.up, Quaternion.identity, 2f);
            Fx.Blast(at, 3.1f, damage * clawScale, knockback, transform.position, 110f, Forward);
            yield return new WaitForSeconds(0.55f);
        }
    }
}
