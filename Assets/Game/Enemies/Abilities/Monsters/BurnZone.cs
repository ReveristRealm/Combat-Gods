using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>A lingering patch of fire or curse: glowing ground, effect prefab, and a slow damage tick.</summary>
    public class BurnZone : MonoBehaviour
    {
        float radius, duration, damage, tick, age, nextTick;
        GroundShape glow;
        GameObject fx;
        Color color;

        public static BurnZone Spawn(Vector3 position, float radius, float duration, float damagePerTick, float tick, string fxKey, Color color)
        {
            var go = new GameObject("Burn Zone");
            go.transform.position = position;
            var z = go.AddComponent<BurnZone>();
            z.radius = radius; z.duration = duration; z.damage = damagePerTick; z.tick = tick; z.color = color;
            z.nextTick = tick * 0.6f;
            z.glow = GroundShape.Create("Burn Glow", true, new Color(color.r, color.g, color.b, 0.5f), new Color(color.r, color.g, color.b, 0.35f),
                new Color(color.r, color.g, color.b, 0.28f), new Color(color.r, color.g, color.b, 0f));
            if (!string.IsNullOrEmpty(fxKey)) z.fx = Fx.Spawn(fxKey, position, Quaternion.identity, 0f, go.transform, radius);
            return z;
        }

        void Update()
        {
            age += Time.deltaTime;
            if (age >= duration) { Fx.Stop(fx, 2f); if (glow) Destroy(glow.gameObject); Destroy(gameObject); return; }
            float fade = Mathf.Clamp01((duration - age) / 1.2f);
            glow.Set(transform.position, 0f, radius, fade * (0.8f + 0.2f * Mathf.Sin(age * 6f)), 0.1f, 0.06f);
            nextTick -= Time.deltaTime;
            if (nextTick <= 0)
            {
                nextTick = tick;
                Fx.Blast(transform.position, radius, damage, 0f, transform.position, 360f, null, 0f, 1.2f, false);
            }
        }

        void OnDestroy() { if (glow) Destroy(glow.gameObject); }
    }
}
