using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Keeps an enemy moving between attacks: circles to the player's side, or backs off to its preferred distance,
    /// instead of standing still while its abilities cool down.
    /// </summary>
    public class EnemyReposition : EnemyAbilityBase
    {
        [Header("Movement")]
        public float duration = 1.1f;
        public float speedMultiplier = 1.35f;
        [Tooltip("How far around the player to circle, in degrees.")]
        public float circleAngle = 65f;
        [Tooltip("Distance from the player to end up at.")]
        public float keepDistance = 4f;
        [Tooltip("Back away to keepDistance instead of circling at the current distance.")]
        public bool backOff;

        bool strafeAnim;

        protected override void Awake()
        {
            base.Awake();
            needsSight = false;
            if (animator) foreach (var p in animator.parameters) if (p.name == "Strafe") strafeAnim = true;
        }

        public override bool CanStart()
        {
            if (flight && flight.Airborne) return false;
            return base.CanStart();
        }

        public override IEnumerator Run()
        {
            if (!agent.isOnNavMesh) yield break;
            var target = TargetPos;
            var offset = Flat(transform.position - target);
            if (offset.sqrMagnitude < 0.25f) offset = -Flat(transform.forward);
            float dist = backOff ? Mathf.Max(keepDistance, offset.magnitude + 2.5f) : Mathf.Clamp(offset.magnitude, keepDistance * 0.75f, keepDistance * 1.25f);
            float side = Random.value < 0.5f ? -1f : 1f;
            var dest = target + Quaternion.Euler(0, side * (backOff ? circleAngle * 0.4f : circleAngle), 0) * offset.normalized * dist;
            if (!NavMesh.SamplePosition(dest, out var hit, 3f, agent.areaMask)) yield break;

            brain.AddSpeedBuff(this, speedMultiplier);
            agent.isStopped = false;
            agent.SetDestination(hit.position);
            if (strafeAnim) animator.SetBool("Strafe", true);
            for (float t = 0; t < duration && !health.IsDead; t += Time.deltaTime)
            {
                if (strafeAnim)
                {
                    Face(TargetPos, 10f);
                    float lateral = Vector3.Dot(agent.velocity, transform.right);
                    animator.SetFloat("StrafeX", Mathf.Clamp(lateral / Mathf.Max(0.1f, brain.moveSpeed), -1f, 1f), 0.1f, Time.deltaTime);
                }
                else Face(transform.position + (agent.desiredVelocity.sqrMagnitude > 0.01f ? agent.desiredVelocity : TargetPos - transform.position), 12f);
                if (!agent.pathPending && agent.remainingDistance < 0.4f) break;
                yield return null;
            }
            Cleanup();
            // Turn back to face the player before the next move.
            for (float t = 0; t < 0.2f; t += Time.deltaTime) { Face(TargetPos, 14f); yield return null; }
        }

        void Cleanup()
        {
            brain.RemoveSpeedBuff(this);
            if (strafeAnim && animator) animator.SetBool("Strafe", false);
            if (agent.isOnNavMesh) { agent.ResetPath(); agent.isStopped = true; }
        }

        public override void Cancel()
        {
            brain.RemoveSpeedBuff(this);
            if (strafeAnim && animator) animator.SetBool("Strafe", false);
        }
    }
}
