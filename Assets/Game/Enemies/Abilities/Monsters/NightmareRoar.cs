using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Nightmare: Terrifying Roar. A shockwave of embers rolls out and slows the player.</summary>
    public class NightmareRoar : DragonAbility
    {
        public float radius = 10f, slowAmount = 0.55f, slowSeconds = 3.5f;

        public override IEnumerator Run()
        {
            Fire(trigger);
            yield return WaitEvent("roar");
            var pos = Fx.OnGround(transform.position);
            Fx.Spawn("RoarWave", pos + Vector3.up * 0.15f, Quaternion.identity, 3f, null, radius);
            Fx.Spawn("EmberBurst", pos + Vector3.up * 1.5f, Quaternion.identity, 4f, null, 1.4f);
            Fx.Shake(0.75f, pos);
            foreach (var v in AbilityTargets.Within(pos, radius))
                if (v.TryGetComponent<ExplorerPlayer>(out var player))
                {
                    PlayerSlow.Apply(player, slowAmount, slowSeconds);
                    KnockbackImpulse.Apply(v, pos, 1.2f, 0.25f);
                    if (damage > 0) v.TakeDamage(damage, pos);
                }
            yield return new WaitForSeconds(0.8f);
        }
    }
}
