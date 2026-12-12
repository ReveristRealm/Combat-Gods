using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Shared movement helpers for the dragons: gliding and leaping with the NavMesh agent switched off.</summary>
    public abstract class DragonAbility : EnemyAbilityBase
    {
        public float altitude = 4.5f;

        protected void Detach()
        {
            if (agent.enabled) { if (agent.isOnNavMesh) agent.ResetPath(); agent.enabled = false; }
        }

        protected void Reattach()
        {
            if (health.IsDead) return;
            if (NavMesh.SamplePosition(transform.position, out var hit, 10f, NavMesh.AllAreas)) transform.position = hit.position;
            agent.enabled = true;
            if (agent.isOnNavMesh) { agent.Warp(transform.position); agent.isStopped = true; }
        }

        /// <summary>Flies in a straight line over the ground at speed; each is called with the position and progress 0..1.</summary>
        protected IEnumerator Glide(Vector3 end, float speed, System.Action<Vector3, float> each = null)
        {
            Detach();
            var dir = Flat(end - transform.position).normalized;
            float total = Flat(end - transform.position).magnitude, travelled = 0;
            while (travelled < total && !health.IsDead)
            {
                float step = speed * Time.deltaTime;
                travelled += step;
                var p = transform.position + dir * step;
                p.y = Fx.GroundY(p);
                transform.position = p;
                if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 1 - Mathf.Exp(-10f * Time.deltaTime));
                each?.Invoke(p, Mathf.Clamp01(travelled / Mathf.Max(0.1f, total)));
                yield return null;
            }
        }

        protected Vector3 Forward => Flat(transform.forward).normalized;
    }
}
