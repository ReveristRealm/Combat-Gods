using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Lich: Graveyard Zone. Marks the player's position with a ground circle whose runes fill over 1.5 seconds,
    /// then spectral spikes erupt and hurt anything inside.
    /// </summary>
    public class LichGraveyardZone : EnemyAbilityBase
    {
        public float radius = 3.4f;
        Transform staff;
        protected override void Awake() { base.Awake(); staff = FindBone("staff"); }

        public override IEnumerator Run()
        {
            Fire(trigger);
            yield return WaitEvent("begin");
            var spot = Fx.OnGround(Predict(0.35f));
            Fx.Spawn("NecroticImpact", TopOf(staff, 0.05f), Quaternion.identity, 3f, null, 0.6f);
            DelayedBlast.Spawn(spot, radius, telegraphSeconds, damage, knockback, "GraveyardRunes", "GraveyardEruption",
                new Color(0.2f, 1f, 0.55f), 0.7f, 0.6f, true, transform.position);
            yield return new WaitForSeconds(1.0f);
        }
    }
}
