using UnityEngine;
using UnityEngine.InputSystem;

namespace CombatGods
{
    /// <summary>
    /// TEMPORARY test helper until the real player attack exists. Put it on any scene object:
    /// press F to hit any enemy in front of the player. Remove once combat is implemented.
    /// </summary>
    public class DebugPlayerAttack : MonoBehaviour
    {
        public float range = 2.5f, damage = 15f;

        void Update()
        {
            if (Keyboard.current == null || !Keyboard.current.fKey.wasPressedThisFrame) return;
            var player = FindAnyObjectByType<ExplorerPlayer>();
            if (!player) return;
            var forward = player.visual.forward;
            foreach (var h in FindObjectsByType<Health>())
            {
                if (h.gameObject == player.gameObject || h.IsDead) continue;
                var to = h.transform.position - player.transform.position; to.y = 0;
                if (to.magnitude <= range && Vector3.Angle(forward, to) < 70f)
                    h.TakeDamage(damage, player.transform.position);
            }
        }
    }
}
