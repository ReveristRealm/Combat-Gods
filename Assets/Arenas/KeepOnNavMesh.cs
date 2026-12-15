using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// The dragons' glides and charges move them with walking switched off and can carry them past a
    /// wall or off the walkable ground, where they could no longer move. This brings such an enemy
    /// back to where it was placed once the move is over. It does not change how enemies fight.
    /// </summary>
    public sealed class KeepOnNavMesh : MonoBehaviour
    {
        private NavMeshAgent agent;
        private Health health;
        private Vector3 post;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<Health>();
            post = transform.position;
        }

        // LateUpdate runs after the ability's coroutine has switched walking back on and before
        // the enemy next tries to walk.
        private void LateUpdate()
        {
            if (!agent || !agent.enabled || agent.isOnNavMesh || (health && health.IsDead))
                return;

            agent.enabled = false;
            transform.position = post;
            agent.enabled = true;
        }
    }
}
