using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Usurper: Ambush Wake-Up (passive). Starts asleep. When damaged or approached it wakes with a roar whose
    /// shockwave ring makes it attack 25% faster for the rest of the fight.
    /// </summary>
    public class UsurperAmbush : MonoBehaviour, IAnimEventListener
    {
        public float wakeRadius = 9f, attackSpeedBonus = 1.25f, roarRadius = 11f, roarKnock = 4f;
        Health health; EnemyBrain brain; Animator animator; EnemyAbilityDirector director;
        bool woken, roared;

        void Awake() { health = GetComponent<Health>(); brain = GetComponent<EnemyBrain>(); director = GetComponent<EnemyAbilityDirector>(); }
        void Start() { animator = brain.animator; StartCoroutine(Sleep()); }
        void OnDisable() { if (health) health.Damaged -= Wake; }
        void Wake(float amount, Vector3 from) { woken = true; }
        public void OnAnimEvent(string key) { if (key == "roar") roared = true; }

        IEnumerator Sleep()
        {
            yield return null;
            brain.BeginAbility();
            animator.SetBool("Sleep", true);
            health.Damaged += Wake;
            var player = FindAnyObjectByType<ExplorerPlayer>();
            while (!woken && !health.IsDead)
            {
                if (!player) player = FindAnyObjectByType<ExplorerPlayer>();
                if (player)
                {
                    var d = player.transform.position - transform.position; d.y = 0;
                    if (d.magnitude < wakeRadius) woken = true;
                }
                yield return new WaitForSeconds(0.1f);
            }
            if (health.IsDead) yield break;
            health.Damaged -= Wake;

            animator.SetBool("Sleep", false);
            animator.SetTrigger("Scream");
            for (float t = 0; !roared && t < 2.5f; t += Time.deltaTime) yield return null;
            var pos = Fx.OnGround(transform.position);
            Fx.Spawn("ShockwaveGold", pos + Vector3.up * 0.15f, Quaternion.identity, 3f, null, roarRadius);
            Fx.Spawn("EmberBurst", pos + Vector3.up * 2f, Quaternion.identity, 4f, null, 1.6f);
            Fx.Shake(0.9f, pos);
            foreach (var v in AbilityTargets.Within(pos, roarRadius)) KnockbackImpulse.Apply(v, pos, roarKnock, 0.4f);

            animator.speed *= attackSpeedBonus;
            brain.attackCooldown /= attackSpeedBonus;
            if (director) director.cooldownScale /= attackSpeedBonus;
            yield return new WaitForSeconds(0.9f);
            brain.EndAbility();
        }
    }
}
