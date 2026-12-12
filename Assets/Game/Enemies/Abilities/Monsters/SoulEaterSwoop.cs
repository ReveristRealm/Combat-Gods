using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Soul Eater: Swoop &amp; Dive. Takes off, glides across the arena dropping fireballs, then slams down.</summary>
    public class SoulEaterSwoop : DragonAbility
    {
        public float glideSpeed = 13f, overshoot = 7f, dropEvery = 0.5f, slamRadius = 3.6f;
        [Tooltip("Damage of each fireball dropped during the glide (the landing slam uses Damage).")]
        public float fireballDamage = 5f;
        public float zoneTickDamage = 2f;

        public override IEnumerator Run()
        {
            flight.BeginTakeOff(altitude);
            yield return flight.WaitAirborne(altitude);

            var dir = Flat(TargetPos - transform.position).normalized;
            var end = transform.position + dir * (Flat(TargetPos - transform.position).magnitude + overshoot);
            animator.SetBool("Glide", true);
            float nextDrop = 0.2f, clock = 0;
            yield return Glide(end, glideSpeed, (p, k) =>
            {
                clock += Time.deltaTime;
                if (clock < nextDrop) return;
                nextDrop = clock + dropEvery;
                var spot = Fx.OnGround(p + dir * 2.5f + Random.insideUnitSphere * 0.8f);
                var from = p + Vector3.up * (flight.Lift - 0.5f);
                var f = EnemyProjectile.Launch("SoulFireball", "SoulFireImpact", from, null, EnemyProjectile.Mode.Arc, 10f, fireballDamage, 0.8f, knockback * 0.6f, spot);
                f.arcHeight = 0.3f; f.impactRadius = 1.6f; f.owner = transform;
                f.onImpact = at => BurnZone.Spawn(Fx.OnGround(at), 1.8f, 3.5f, zoneTickDamage, 1.25f, "CursedFlame", new Color(0.55f, 0.25f, 1f));
            });
            animator.SetBool("Glide", false);
            Reattach();
            yield return flight.Land();

            var at = Fx.OnGround(transform.position);
            Fx.Spawn("ShockwaveViolet", at + Vector3.up * 0.1f, Quaternion.identity, 3f, null, slamRadius);
            Fx.Spawn("FieryCrater", at, Quaternion.identity, 6f, null, slamRadius * 0.7f);
            Fx.Shake(0.8f, at);
            Fx.Blast(at, slamRadius, damage, knockback + 1.5f, at, 360f, null, 0.5f);
            yield return new WaitForSeconds(0.4f);
        }
    }
}
