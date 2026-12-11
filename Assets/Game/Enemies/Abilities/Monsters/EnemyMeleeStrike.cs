using System.Collections;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// A quick close-range attack (claw, bite, staff jab, backhand) the director falls back on when the player is in
    /// reach and the big abilities are cooling down. Can chain into a second hit.
    /// </summary>
    public class EnemyMeleeStrike : EnemyAbilityBase
    {
        [Header("Strike")]
        [Tooltip("Animation event key that marks the hit frame on the trigger's clip.")]
        public string hitKey = "hit";
        public float reach = 3.5f;
        [Range(30f, 360f)] public float arc = 130f;
        public string impactVfx = "ClawImpact";
        public float vfxScale = 1f;

        [Header("Follow-up")]
        [Range(0f, 1f)] public float comboChance = 0.35f;
        public string comboTrigger = "Attack2";
        public string comboKey = "hit";
        public float comboDamageScale = 1.2f;
        public float recovery = 0.35f;

        public override bool CanStart()
        {
            if (flight && flight.Airborne) return false;
            return base.CanStart();
        }

        public override IEnumerator Run()
        {
            Fire(trigger);
            yield return WaitEvent(hitKey);
            Strike(damage);

            if (comboChance > 0f && Random.value < comboChance && !health.IsDead && brain.Target && brain.TargetDistance <= reach + 1f)
            {
                yield return new WaitForSeconds(0.15f);
                Fire(comboTrigger);
                yield return WaitEvent(comboKey);
                Strike(damage * comboDamageScale);
            }
            yield return new WaitForSeconds(recovery);
        }

        void Strike(float amount)
        {
            var fwd = Flat(transform.forward).normalized;
            var at = transform.position + fwd * reach * 0.55f + Vector3.up * 1.1f;
            if (!string.IsNullOrEmpty(impactVfx)) Fx.Spawn(impactVfx, at, Quaternion.LookRotation(fwd), 1.5f, null, vfxScale);
            Fx.Blast(transform.position, reach, amount, knockback, transform.position, arc, fwd, 0f, 2.4f);
        }
    }
}
