using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Lich: when the player gets close it runs backwards to regain range before casting.</summary>
    public class LichKite : EnemyAbilityBase
    {
        public float runSeconds = 1.3f;
        public float runSpeedMultiplier = 1.5f;
        public float retreatDistance = 7f;

        public override IEnumerator Run()
        {
            brain.AddSpeedBuff(this, runSpeedMultiplier);
            agent.isStopped = false;
            for (float t = 0; t < runSeconds; t += Time.deltaTime)
            {
                var away = Flat(transform.position - TargetPos);
                if (away.sqrMagnitude < 0.01f) away = -transform.forward;
                var dest = transform.position + away.normalized * retreatDistance;
                if (NavMesh.SamplePosition(dest, out var hit, 3f, agent.areaMask)) agent.SetDestination(hit.position);
                Face(transform.position + agent.desiredVelocity, 12f);
                yield return null;
            }
            Cleanup();
        }

        void Cleanup()
        {
            brain.RemoveSpeedBuff(this);
            if (agent.isOnNavMesh) { agent.ResetPath(); agent.isStopped = true; }
        }

        public override void Cancel() { brain.RemoveSpeedBuff(this); }
    }
}
