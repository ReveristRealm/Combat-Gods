using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Lich: Necrotic Bolt. A homing dark-magic orb leaves the staff tip on the launch frame.</summary>
    public class LichNecroticBolt : EnemyAbilityBase
    {
        public float boltSpeed = 9f;
        public float turnRate = 105f;
        public float boltLife = 6f;
        public float boltRadius = 0.6f;
        Transform staff;

        protected override void Awake() { base.Awake(); staff = FindBone("staff"); }

        public override IEnumerator Run()
        {
            Fire(trigger);
            // A faint glow gathers at the staff while it winds up.
            var charge = Fx.Spawn("NecroticCharge", TopOf(staff), Quaternion.identity, 0f, staff);
            yield return WaitEvent("launch");
            Fx.Stop(charge, 0.8f);

            var from = TopOf(staff, 0.05f);
            var p = EnemyProjectile.Launch("NecroticBolt", "NecroticImpact", from, brain.Target, EnemyProjectile.Mode.Homing,
                boltSpeed, damage, boltRadius, knockback);
            p.turnRate = turnRate; p.life = boltLife; p.owner = transform;
            Fx.Shake(0.12f, from);
            yield return new WaitForSeconds(0.7f);
        }
    }
}
