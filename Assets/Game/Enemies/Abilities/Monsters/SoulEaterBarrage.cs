using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    // ============================================================================ Soul Eater Dragon

    /// <summary>Soul Eater: Soul Barrage. Hovers and spits three spectral fireballs; each leaves a patch of cursed fire.</summary>
    public class SoulEaterBarrage : DragonAbility
    {
        public int shots = 3;
        public float shotGap = 0.24f, fireballSpeed = 16f, zoneRadius = 2.1f, zoneSeconds = 5f, spread = 1.8f;
        [Tooltip("Damage per tick of the cursed-fire patch each fireball leaves.")]
        public float zoneTickDamage = 2f;

        public override IEnumerator Run()
        {
            flight.BeginTakeOff(altitude);
            yield return flight.WaitAirborne(altitude);
            Fire("AirFire");
            yield return WaitEvent("fire");

            var mouth = FindBone("jawtip", "jaw", "head");
            for (int i = 0; i < shots && !health.IsDead; i++)
            {
                var from = mouth ? mouth.position : transform.position + Vector3.up * flight.Lift;
                var aim = Fx.OnGround(Predict(0.3f + 0.25f * i) + Random.insideUnitSphere * spread * (i == 0 ? 0f : 1f));
                var p = EnemyProjectile.Launch("SoulFireball", "SoulFireImpact", from, brain.Target, EnemyProjectile.Mode.Arc,
                    fireballSpeed, damage, 0.8f, knockback, aim);
                p.arcHeight = 0.8f; p.impactRadius = 1.7f; p.owner = transform;
                p.onImpact = at => BurnZone.Spawn(Fx.OnGround(at), zoneRadius, zoneSeconds, zoneTickDamage, 1.25f, "CursedFlame", new Color(0.55f, 0.25f, 1f));
                Fx.Spawn("SoulFireImpact", from, Quaternion.identity, 2f, null, 0.5f);
                Fx.Shake(0.15f, from);
                yield return new WaitForSeconds(shotGap);
            }
            yield return new WaitForSeconds(1.0f);
            yield return flight.Land();
        }
    }
}
