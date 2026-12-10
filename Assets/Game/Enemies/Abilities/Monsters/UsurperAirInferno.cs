using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Usurper: Sweeping Inferno (air). From above it carpet-bombs a large marked circle with columns of fire.</summary>
    public class UsurperAirInferno : DragonAbility
    {
        public float zoneRadius = 6.5f, bombSeconds = 2.4f, columnRadius = 1.7f, columns = 14;
        [Range(0f, 1f)] public float unlockBelowHealth = 0.7f;

        public override bool CanStart() => health.Normalized <= unlockBelowHealth && base.CanStart();

        public override IEnumerator Run()
        {
            flight.BeginTakeOff(altitude);
            yield return flight.WaitAirborne(altitude);
            var centre = Fx.OnGround(Predict(0.5f));
            StartCoroutine(Telegraph.Circle(centre, zoneRadius, telegraphSeconds, new Color(1f, 0.3f, 0.05f)));
            Fire("AirFlame");
            for (float t = 0; t < telegraphSeconds; t += Time.deltaTime) { Face(centre, 8f); yield return null; }

            for (int i = 0; i < columns && !health.IsDead; i++)
            {
                var r = Random.insideUnitCircle * (zoneRadius - columnRadius * 0.6f);
                var spot = Fx.OnGround(centre + new Vector3(r.x, 0, r.y));
                DelayedBlast.Spawn(spot, columnRadius, 0.45f, damage, knockback * 0.6f, null, "FireColumn", new Color(1f, 0.4f, 0.05f), 0.25f, 0.3f, true, transform.position);
                yield return new WaitForSeconds(bombSeconds / columns);
            }
            yield return new WaitForSeconds(0.8f);
            yield return flight.Land();
        }
    }
}
