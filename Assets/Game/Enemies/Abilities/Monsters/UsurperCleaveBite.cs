using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    // ============================================================================ Usurper Dragon

    /// <summary>Usurper: Cleave &amp; Bite. A staggering claw slash followed at once by a lunging jaw snap.</summary>
    public class UsurperCleaveBite : DragonAbility
    {
        public float cleaveRadius = 4.2f, cleaveArc = 150f, biteRadius = 4f, biteArc = 80f, lunge = 2.6f, staggerSeconds = 0.5f;
        [Tooltip("Damage of the lunging bite that follows the cleave (the cleave uses Damage).")]
        public float biteDamage = 19f;

        public override IEnumerator Run()
        {
            Fire("Hand");
            yield return WaitEvent("hit1");
            var at = transform.position;
            Fx.Spawn("SlashCrimson", Fx.OnGround(at) + Vector3.up * 1.4f, Quaternion.LookRotation(Forward), 1.5f, null, cleaveRadius * 0.3f);
            Fx.Shake(0.5f, at);
            foreach (var v in AbilityTargets.Within(at, cleaveRadius))
            {
                var to = Flat(v.transform.position - at);
                if (to.sqrMagnitude > 0.01f && Vector3.Angle(Forward, to) > cleaveArc * 0.5f) continue;
                v.TakeDamage(damage, at);
                KnockbackImpulse.Apply(v, at, knockback, 0.25f);
                if (v.TryGetComponent<ExplorerPlayer>(out var p)) PlayerSlow.Stagger(p, staggerSeconds);
                Fx.Hitstop(0.05f);
            }

            yield return new WaitForSeconds(0.45f);
            Fire("Mouth");
            yield return WaitEvent("hit2");
            for (float t = 0; t < 0.18f; t += Time.deltaTime) { if (agent.isOnNavMesh) agent.Move(Forward * (lunge / 0.18f) * Time.deltaTime); yield return null; }
            var bite = transform.position + Forward * 2.2f;
            Fx.Spawn("ClawImpact", bite + Vector3.up * 1.2f, Quaternion.identity, 2f, null, 1.6f);
            Fx.Shake(0.6f, bite);
            Fx.Blast(bite, biteRadius, biteDamage, knockback + 1f, transform.position, biteArc, Forward);
            yield return new WaitForSeconds(0.7f);
        }
    }
}
