using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Terror Bringer: Gale Gust. Takes off with a wind blast that shoves the player back to reset the spacing.</summary>
    public class TerrorGaleGust : DragonAbility
    {
        public float range = 10f, coneArc = 100f, slowAmount = 0.7f, slowSeconds = 1.5f;

        public override IEnumerator Run()
        {
            flight.BeginTakeOff(altitude);
            yield return WaitEvent("gust", true, 2f);

            var dir = Forward;
            var origin = transform.position + Vector3.up * 1.2f;
            Fx.Spawn("GaleCone", origin, Quaternion.LookRotation(dir), 2.5f, null, range / 8f);
            Fx.Shake(0.5f, origin);
            foreach (var v in AbilityTargets.Within(transform.position, range))
            {
                var to = Flat(v.transform.position - transform.position);
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(dir, to) > coneArc * 0.5f) continue;
                if (damage > 0) v.TakeDamage(damage, transform.position);
                KnockbackImpulse.Apply(v, transform.position, knockback, 0.45f);
                if (v.TryGetComponent<ExplorerPlayer>(out var player)) PlayerSlow.Apply(player, slowAmount, slowSeconds);
            }
            yield return flight.WaitAirborne(altitude);
            yield return new WaitForSeconds(1.0f);
            yield return flight.Land();
        }
    }
}
