using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Pushes a target away over a short time through its CharacterController (so walls still stop it).</summary>
    public class KnockbackImpulse : MonoBehaviour
    {
        Health victim;
        Vector3 direction;
        float distance, seconds, lift, age;

        public static void Apply(Health victim, Vector3 from, float distance, float seconds = 0.28f, float lift = 0f)
        {
            if (!victim || victim.GetComponent<PlayerStructure>()) return;
            var d = victim.transform.position - from; d.y = 0;
            if (d.sqrMagnitude < 0.01f) d = -victim.transform.forward;
            if (!victim.TryGetComponent<KnockbackImpulse>(out var k)) k = victim.gameObject.AddComponent<KnockbackImpulse>();
            k.victim = victim; k.direction = d.normalized; k.distance = distance; k.seconds = Mathf.Max(0.05f, seconds); k.lift = lift; k.age = 0;
        }

        static float Ease(float t) => 1f - (1f - t) * (1f - t);

        void Update()
        {
            if (!victim || victim.IsDead) { Destroy(this); return; }
            float before = Ease(Mathf.Clamp01(age / seconds));
            age += Time.deltaTime;
            float t = Mathf.Clamp01(age / seconds), now = Ease(t);
            var step = direction * distance * (now - before);
            step.y = lift * (Mathf.Sin(Mathf.PI * t) - Mathf.Sin(Mathf.PI * Mathf.Clamp01((age - Time.deltaTime) / seconds)));
            AbilityTargets.Shove(victim, step);
            if (t >= 1f) Destroy(this);
        }
    }
}
