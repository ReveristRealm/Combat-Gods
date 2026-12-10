using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>
    /// Rock Golem: Crumbling Armor (passive). Every 25% of health lost, stone chunks break off and fall, and the
    /// golem walks 15% faster, both its legs and its walk animation.
    /// </summary>
    public class GolemCrumblingArmor : MonoBehaviour
    {
        [Range(0.05f, 0.5f)] public float step = 0.25f;
        [Range(1f, 1.5f)] public float speedBonus = 1.15f;
        int stagesDone;
        Health health;
        EnemyBrain brain;
        Animator animator;
        float baseAnimSpeed = 1f;

        void Awake() { health = GetComponent<Health>(); brain = GetComponent<EnemyBrain>(); animator = brain.animator; }
        void OnEnable() { health.Damaged += OnHurt; }
        void OnDisable() { health.Damaged -= OnHurt; }

        void OnHurt(float amount, Vector3 from)
        {
            if (health.IsDead) return;
            int stages = Mathf.FloorToInt((1f - health.Normalized) / step + 0.001f);
            while (stagesDone < stages)
            {
                stagesDone++;
                Crumble();
            }
        }

        void Crumble()
        {
            Fx.Spawn("CrumbleDebris", transform.position + Vector3.up * 2f, Quaternion.identity, 4f, null, 1f);
            Fx.Spawn("BoulderDust", transform.position + Vector3.up * 1.2f, Quaternion.identity, 3f, null, 0.8f);
            Fx.Shake(0.25f, transform.position);
            brain.AddSpeedBuff(this, Mathf.Pow(speedBonus, stagesDone));
            if (animator) animator.SetFloat("WalkSpeed", Mathf.Pow(speedBonus, stagesDone));
        }
    }
}
