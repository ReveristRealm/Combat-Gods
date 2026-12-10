using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    // ================================================================== Animation events

    /// <summary>Anything that wants to hear animation events (abilities, passives).</summary>
    public interface IAnimEventListener { void OnAnimEvent(string key); }

    // ================================================================== Effects, damage, camera

    public static class Fx
    {
        /// <summary>Spawns a library prefab. life &lt;= 0 keeps it (looping effects: stop it with Stop).</summary>
        public static GameObject Spawn(string key, Vector3 position, Quaternion rotation, float life = 5f, Transform parent = null, float scale = 1f)
        {
            var prefab = EnemyVfxLibrary.Get(key);
            if (!prefab) return null;
            var go = Object.Instantiate(prefab, position, rotation, parent);
            go.transform.localScale = prefab.transform.localScale * scale;
            if (life > 0) Object.Destroy(go, life);
            return go;
        }

        /// <summary>Stops emitting and removes a looping effect once its particles have faded.</summary>
        public static void Stop(GameObject fx, float fade = 3f)
        {
            if (!fx) return;
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            foreach (var t in fx.GetComponentsInChildren<TrailRenderer>()) t.emitting = false;
            foreach (var l in fx.GetComponentsInChildren<Light>()) l.enabled = false;
            fx.transform.SetParent(null, true);
            Object.Destroy(fx, fade);
        }

        public static float GroundY(Vector3 p) => AbilityTargets.GroundHeight(p, p.y);
        public static Vector3 OnGround(Vector3 p) { p.y = GroundY(p); return p; }

        /// <summary>
        /// Hurts everything the enemy side may hurt (player, dummies, structures) inside a flat radius, optionally within an arc.
        /// Goes through Health.TakeDamage, so the player's shield block, armour and events all apply. Returns how many were hit.
        /// </summary>
        public static int Blast(Vector3 centre, float radius, float damage, float knock, Vector3 attackerPosition,
            float arc = 360f, Vector3? facing = null, float lift = 0f, float heightTolerance = 2.4f, bool feedback = true)
        {
            int hits = 0;
            foreach (var victim in AbilityTargets.Within(centre, radius))
            {
                if (Mathf.Abs(victim.transform.position.y - centre.y) > heightTolerance) continue;
                var to = victim.transform.position - centre; to.y = 0;
                if (arc < 359f && facing.HasValue && to.sqrMagnitude > 0.01f && Vector3.Angle(facing.Value, to) > arc * 0.5f) continue;
                bool wasAlive = !victim.IsDead;
                victim.TakeDamage(damage, attackerPosition);
                if (knock > 0 && wasAlive) KnockbackImpulse.Apply(victim, centre, knock, 0.28f, lift);
                hits++;
            }
            if (hits > 0 && feedback) { Shake(0.35f, centre); Hitstop(0.045f); }
            return hits;
        }

        public static void Shake(float amount, Vector3 origin, float range = 28f)
        {
            var shaker = CameraShaker.Find();
            if (!shaker) return;
            float falloff = 1f - Mathf.Clamp01(Vector3.Distance(origin, shaker.transform.position) / range);
            shaker.Add(amount * falloff);
        }

        static FxRunner runner;
        public static void Hitstop(float seconds)
        {
            if (!runner) runner = new GameObject("Fx Runner").AddComponent<FxRunner>();
            runner.StartCoroutine(runner.Stop(seconds));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { runner = null; }
    }

    // ================================================================== Telegraphs

    /// <summary>Ground warnings drawn on top of the terrain. Run them with yield return, or StartCoroutine and pass a stop test.</summary>
    public static class Telegraph
    {
        static Color Alpha(Color c, float a) { c.a = a; return c; }

        /// <summary>A ring plus a disc that fills outward over the time. stop() ends it early.</summary>
        public static IEnumerator Circle(Vector3 centre, float radius, float seconds, Color color, System.Func<bool> stop = null)
        {
            var ring = GroundShape.Create("Telegraph Ring", true, Alpha(color, 0f), Alpha(color, 0.25f), Alpha(color, 1f), Alpha(color, 0f));
            var fill = GroundShape.Create("Telegraph Fill", false, Alpha(color, 0.05f), Alpha(color, 0.22f), Alpha(color, 0.38f), Alpha(color, 0.05f));
            for (float t = 0; t < seconds && (stop == null || !stop()); t += Time.deltaTime)
            {
                float k = t / seconds;
                float pulse = 0.65f + 0.35f * Mathf.Sin(t * 14f);
                ring.Set(centre, radius * 0.86f, radius, pulse, 0f, 0.09f);
                fill.Set(centre, 0f, radius * Mathf.Max(0.08f, k), 0.5f + 0.5f * k, 0f, 0.07f);
                yield return null;
            }
            if (ring) Object.Destroy(ring.gameObject);
            if (fill) Object.Destroy(fill.gameObject);
        }

        /// <summary>A wedge of the given angle starting at the origin, filling outward.</summary>
        public static IEnumerator Cone(Vector3 origin, Vector3 forward, float arc, float length, float seconds, Color color, System.Func<bool> stop = null)
        {
            float heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            var edge = GroundShape.Create("Telegraph Cone Edge", true, Alpha(color, 0f), Alpha(color, 0.2f), Alpha(color, 1f), Alpha(color, 0f));
            var fill = GroundShape.Create("Telegraph Cone Fill", false, Alpha(color, 0.05f), Alpha(color, 0.2f), Alpha(color, 0.34f), Alpha(color, 0.05f));
            edge.arc = fill.arc = arc; edge.heading = fill.heading = heading;
            for (float t = 0; t < seconds && (stop == null || !stop()); t += Time.deltaTime)
            {
                float k = t / seconds;
                edge.Set(origin, length * 0.9f, length, 0.6f + 0.4f * Mathf.Sin(t * 14f), 0f, 0.09f);
                fill.Set(origin, 0.3f, length * Mathf.Max(0.1f, k), 0.5f + 0.5f * k, 0f, 0.07f);
                yield return null;
            }
            if (edge) Object.Destroy(edge.gameObject);
            if (fill) Object.Destroy(fill.gameObject);
        }

        /// <summary>A straight lane (charges, fire runs).</summary>
        public static IEnumerator Strip(Vector3 start, Vector3 direction, float length, float width, float seconds, Color color, System.Func<bool> stop = null)
        {
            var strip = GroundStrip.Create("Telegraph Lane", Alpha(color, 0.3f), Alpha(color, 0.95f), true);
            for (float t = 0; t < seconds && (stop == null || !stop()); t += Time.deltaTime)
            {
                strip.Set(start, direction, length, width, (0.45f + 0.55f * (t / seconds)) * (0.75f + 0.25f * Mathf.Sin(t * 16f)));
                yield return null;
            }
            if (strip) Object.Destroy(strip.gameObject);
        }
    }
}
