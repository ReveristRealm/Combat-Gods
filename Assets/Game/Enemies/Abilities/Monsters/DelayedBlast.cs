using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// A marked spot that erupts after a delay: ground circle fills, rune effect plays, then it blasts and spawns the
    /// eruption effect. Used by the Graveyard Zone, fire columns and anything similar.
    /// </summary>
    public class DelayedBlast : MonoBehaviour
    {
        public static DelayedBlast Spawn(Vector3 position, float radius, float delay, float damage, float knock, string runesKey,
            string eruptionKey, Color warning, float shake = 0.6f, float lift = 0f, bool telegraph = true, Vector3? attacker = null)
        {
            var go = new GameObject("Delayed Blast");
            go.transform.position = position;
            var b = go.AddComponent<DelayedBlast>();
            b.StartCoroutine(b.Go(position, radius, delay, damage, knock, runesKey, eruptionKey, warning, shake, lift, telegraph, attacker ?? position));
            return b;
        }

        IEnumerator Go(Vector3 pos, float radius, float delay, float damage, float knock, string runes, string eruption,
            Color warning, float shake, float lift, bool telegraph, Vector3 attacker)
        {
            var runeFx = string.IsNullOrEmpty(runes) ? null : Fx.Spawn(runes, pos, Quaternion.identity, 0f, null, radius);
            if (telegraph) yield return Telegraph.Circle(pos, radius, delay, warning);
            else yield return new WaitForSeconds(delay);
            Fx.Stop(runeFx, 1.5f);
            if (!string.IsNullOrEmpty(eruption)) Fx.Spawn(eruption, pos, Quaternion.identity, 5f, null, radius);
            Fx.Shake(shake, pos);
            Fx.Blast(pos, radius, damage, knock, attacker, 360f, null, lift);
            Destroy(gameObject, 0.1f);
        }
    }
}
