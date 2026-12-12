using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    // ================================================================== Projectiles

    /// <summary>A flying attack: straight, homing or lobbed. Damages through Health on contact and spawns its impact effect.</summary>
    public class EnemyProjectile : MonoBehaviour
    {
        public enum Mode { Straight, Homing, Arc }

        public Mode mode;
        public float speed = 12f, turnRate = 100f, damage = 10f, hitRadius = 0.7f, knock = 2.5f, life = 6f;
        public float arcHeight = 3f, impactRadius = 0f;
        public string impactKey;
        public bool destroyOnImpact = true;
        public Transform owner, target;
        public System.Action<Vector3> onImpact;

        Vector3 start, end, velocity, previous;
        float age, flight;

        /// <summary>Launches an existing object (or a library prefab by key) as a projectile.</summary>
        public static EnemyProjectile Launch(GameObject visual, Vector3 from, Transform target, Mode mode, float speed,
            float damage, float hitRadius, float knock, Vector3? aimAt = null)
        {
            visual.transform.SetParent(null, true);
            visual.transform.position = from;
            var p = visual.GetComponent<EnemyProjectile>() ? visual.GetComponent<EnemyProjectile>() : visual.AddComponent<EnemyProjectile>();
            p.mode = mode; p.speed = speed; p.damage = damage; p.hitRadius = hitRadius; p.knock = knock; p.target = target;
            p.start = from; p.previous = from;
            var aim = aimAt ?? (target ? target.position : from + visual.transform.forward * 10f);
            if (mode == Mode.Arc)
            {
                p.end = aim;
                p.flight = Mathf.Clamp(Vector3.Distance(Flat(from), Flat(aim)) / Mathf.Max(1f, speed), 0.55f, 2f);
            }
            else
            {
                var dir = (aim + (target ? Vector3.up : Vector3.zero) - from).normalized;
                p.velocity = dir * speed;
                if (dir.sqrMagnitude > 0.01f) visual.transform.rotation = Quaternion.LookRotation(dir);
            }
            return p;
        }

        public static EnemyProjectile Launch(string visualKey, string impactKey, Vector3 from, Transform target, Mode mode,
            float speed, float damage, float hitRadius, float knock, Vector3? aimAt = null)
        {
            var prefab = EnemyVfxLibrary.Get(visualKey);
            var go = prefab ? Instantiate(prefab) : new GameObject("Projectile");
            var p = Launch(go, from, target, mode, speed, damage, hitRadius, knock, aimAt);
            p.impactKey = impactKey;
            return p;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

        void Update()
        {
            age += Time.deltaTime;
            if (age > life) { Impact(transform.position, false); return; }
            previous = transform.position;
            if (mode == Mode.Arc)
            {
                float t = Mathf.Clamp01(age / flight);
                var p = Vector3.Lerp(start, end, t) + Vector3.up * arcHeight * 4f * t * (1 - t);
                transform.position = p;
                var step = p - previous;
                if (step.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(step);
                if (t >= 1f) { Impact(end, true); return; }
            }
            else
            {
                if (mode == Mode.Homing && target)
                {
                    var want = (target.position + Vector3.up - transform.position).normalized;
                    velocity = Vector3.RotateTowards(velocity, want * speed, turnRate * Mathf.Deg2Rad * Time.deltaTime, 0f);
                }
                transform.position += velocity * Time.deltaTime;
                if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
            }

            var pos = transform.position;
            foreach (var v in AbilityTargets.Within(pos, hitRadius + 0.35f))
                if (Mathf.Abs(pos.y - (v.transform.position.y + 1f)) < 1.7f) { Impact(pos, true); return; }
            if (pos.y <= Fx.GroundY(pos) + 0.1f && mode != Mode.Arc) { Impact(pos, true); return; }
            if (Physics.Linecast(previous, pos, out var hit, ~0, QueryTriggerInteraction.Ignore))
            {
                var h = hit.collider.GetComponentInParent<Health>();
                bool ownBody = owner && hit.collider.transform.IsChildOf(owner);
                if (!ownBody && !(h && !EnemyBrain.IsOpponent(h)) && !hit.collider.GetComponentInParent<EnemyBrain>())
                { Impact(hit.point, true); return; }
            }
        }

        void Impact(Vector3 at, bool hurt)
        {
            if (hurt) Fx.Blast(at, Mathf.Max(impactRadius, hitRadius + 0.4f), damage, knock, at);
            if (!string.IsNullOrEmpty(impactKey)) Fx.Spawn(impactKey, at, Quaternion.identity, 5f);
            Fx.Shake(0.18f, at);
            onImpact?.Invoke(at);
            if (destroyOnImpact) Destroy(gameObject);
            else { enabled = false; }
        }
    }
}
