using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Nightmare: Iron Scales. Circles the player sideways with its scales up. Hits from the front are deflected in a
    /// shower of metallic sparks.
    /// </summary>
    public class NightmareIronScales : DragonAbility
    {
        public float duration = 5f, circleRadius = 6f, circleSpeed = 38f, blockArc = 150f;
        System.Func<float, Vector3, bool> previous;
        bool blocking;
        GameObject sheen;

        public override IEnumerator Run()
        {
            animator.SetBool("Guard", true);
            sheen = Fx.Spawn("IronSheen", transform.position + Vector3.up * 1.2f, Quaternion.identity, 0f, transform);
            blocking = true; previous = health.Blocker; health.Blocker = Block;
            yield return new WaitForSeconds(0.55f);
            animator.SetBool("Guard", false);

            animator.SetBool("Strafe", true);
            float side = Random.value < 0.5f ? -1f : 1f, angle = 0;
            var offset = Flat(transform.position - TargetPos);
            if (offset.sqrMagnitude < 1f) offset = -transform.forward;
            offset = offset.normalized;
            agent.isStopped = false;
            for (float t = 0; t < duration && !health.IsDead; t += Time.deltaTime)
            {
                angle += side * circleSpeed * Time.deltaTime;
                var spot = TargetPos + Quaternion.Euler(0, angle, 0) * offset * circleRadius;
                if (NavMesh.SamplePosition(spot, out var hit, 3f, agent.areaMask)) agent.SetDestination(hit.position);
                Face(TargetPos, 10f);
                float lateral = Vector3.Dot(agent.velocity, transform.right);
                animator.SetFloat("StrafeX", Mathf.Clamp(lateral / Mathf.Max(0.1f, brain.moveSpeed), -1f, 1f), 0.1f, Time.deltaTime);
                yield return null;
            }
            Cleanup();
        }

        bool Block(float amount, Vector3 from)
        {
            if (previous != null && previous(amount, from)) return true;
            var d = Flat(from - transform.position);
            if (d.sqrMagnitude < 0.01f || Vector3.Angle(transform.forward, d) > blockArc * 0.5f) return false;
            var at = transform.position + d.normalized * 1.8f + Vector3.up * 1.3f;
            Fx.Spawn("ShieldSpark", at, Quaternion.LookRotation(d), 1.5f);
            Fx.Shake(0.15f, at);
            return true;
        }

        void Cleanup()
        {
            if (blocking && health.Blocker == Block) health.Blocker = previous;
            blocking = false;
            animator.SetBool("Guard", false); animator.SetBool("Strafe", false);
            Fx.Stop(sheen, 1.5f);
            if (agent.isOnNavMesh) { agent.ResetPath(); agent.isStopped = true; }
        }

        public override void Cancel() { if (blocking && health.Blocker == Block) health.Blocker = previous; Fx.Stop(sheen, 1f); }
    }
}
