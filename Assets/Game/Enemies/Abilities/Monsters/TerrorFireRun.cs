using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    // ============================================================================ Terror Bringer Dragon

    /// <summary>Terror Bringer: Strafing Fire Run. A low, fast pass breathing a stream of fire that leaves the ground burning behind it.</summary>
    public class TerrorFireRun : DragonAbility
    {
        public float runSpeed = 17f, overshoot = 9f, trailSpacing = 2.4f, zoneSeconds = 4f;
        [Tooltip("Damage per tick of the burning trail.")]
        public float burnTickDamage = 2f;
        Transform jaw;

        protected override void Awake() { base.Awake(); jaw = FindBone("jaw2", "jaw1", "head"); }

        public override IEnumerator Run()
        {
            flight.BeginTakeOff(altitude);
            yield return flight.WaitAirborne(altitude);

            var dir = Flat(Predict(0.4f) - transform.position).normalized;
            float to = Flat(TargetPos - transform.position).magnitude;
            var end = transform.position + dir * (to + overshoot);
            animator.SetBool("Glide", true);
            var stream = Fx.Spawn("FlameStream", transform.position, transform.rotation, 0f);
            var burned = new HashSet<Health>();
            var last = transform.position;
            yield return Glide(end, runSpeed, (p, k) =>
            {
                if (stream)
                {
                    stream.transform.position = p + Vector3.up * (flight.Lift + 1.1f) + transform.forward * 2.2f;
                    stream.transform.rotation = Quaternion.LookRotation(transform.forward + Vector3.down * 0.45f);
                }
                if (Flat(p - last).magnitude >= trailSpacing)
                {
                    last = p;
                    BurnZone.Spawn(Fx.OnGround(p + transform.forward * 3f), 1.5f, zoneSeconds, burnTickDamage, 1.25f, "BurningGround", new Color(1f, 0.55f, 0.1f));
                }
                foreach (var v in AbilityTargets.Within(p + transform.forward * 3.5f, 2.3f))
                    if (burned.Add(v))
                    {
                        v.TakeDamage(damage, p);
                        KnockbackImpulse.Apply(v, p, 1.5f, 0.25f);
                        Fx.Shake(0.4f, p); Fx.Hitstop(0.04f);
                    }
            });
            Fx.Stop(stream, 2f);
            animator.SetBool("Glide", false);
            Reattach();
            yield return flight.Land();
        }
    }
}
