using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Soul Eater: Whip-Lash Punish. If the player slips behind it, a rapid 180-degree tail sweep throws them off.</summary>
    public class SoulEaterWhipLash : DragonAbility
    {
        public float sweepRadius = 5.2f, behindAngle = 105f;

        protected override void Awake() { base.Awake(); needsSight = false; }

        public override bool CanStart()
        {
            if (flight && flight.Airborne) return false;
            if (!base.CanStart()) return false;
            var to = Flat(TargetPos - transform.position);
            return to.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, to) > behindAngle;
        }

        public override IEnumerator Run()
        {
            Fire(trigger);
            yield return WaitEvent("sweep", false);
            var back = -Forward;
            Fx.Spawn("TailSlashArc", Fx.OnGround(transform.position) + Vector3.up * 0.9f, Quaternion.LookRotation(back), 2f, null, sweepRadius * 0.55f);
            Fx.Shake(0.5f, transform.position);
            Fx.Blast(transform.position, sweepRadius, damage, knockback + 1.5f, transform.position, 180f, back, 0.4f);
            yield return new WaitForSeconds(0.6f);
        }
    }
}
