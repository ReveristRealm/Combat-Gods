using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    public sealed class EnemyHealingOrb : MonoBehaviour
    {
        const float HealAmount = 5f;
        const float Lifetime = 25f;
        static readonly HashSet<Health> Dropped = new HashSet<Health>();

        Transform visual;
        Material glow;
        bool collected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDrops() => Dropped.Clear();

        public static void DropOnce(Health enemy, Vector3 attackerPosition)
        {
            if (!enemy || !enemy.IsDead || !enemy.GetComponent<EnemyBrain>() || enemy.GetComponent<TrainingDummy>())
                return;

            Dropped.RemoveWhere(defeated => !defeated);
            if (!Dropped.Add(enemy))
                return;

            var origin = enemy.transform.position;
            attackerPosition.y = origin.y;
            // Keep the glow in front of the corpse rather than hidden inside its death pose.
            origin = Vector3.MoveTowards(origin, attackerPosition, 0.65f);
            var position = origin + Vector3.up * 0.8f;
            float nearest = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(origin + Vector3.up * 1.5f, Vector3.down, 85f,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= nearest || hit.normal.y < 0.35f || hit.rigidbody || hit.collider.GetComponentInParent<Health>())
                    continue;

                nearest = hit.distance;
                position = hit.point + Vector3.up * 0.8f;
            }

            var pickup = new GameObject("Golden Healing Orb");
            pickup.transform.position = position;

            var sensor = pickup.AddComponent<SphereCollider>();
            sensor.radius = 0.85f;
            sensor.isTrigger = true;

            // Ensure trigger events even when the player uses a CharacterController.
            var body = pickup.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;

            var orb = pickup.AddComponent<EnemyHealingOrb>();
            orb.BuildVisual();
            Destroy(pickup, Lifetime);
        }

        void BuildVisual()
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Gold Glow";
            visual = sphere.transform;
            visual.SetParent(transform, false);
            visual.localScale = Vector3.one * 0.55f;
            var collider = sphere.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);

            var renderer = sphere.GetComponent<Renderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            glow = unlit ? new Material(unlit) : renderer.material;
            renderer.sharedMaterial = glow;
            var gold = new Color(1f, 0.82f, 0.14f, 1f);
            if (glow.HasProperty("_BaseColor")) glow.SetColor("_BaseColor", gold);
            else if (glow.HasProperty("_Color")) glow.SetColor("_Color", gold);
            if (glow.HasProperty("_EmissionColor"))
            {
                glow.EnableKeyword("_EMISSION");
                glow.SetColor("_EmissionColor", gold * 1.6f);
            }
        }

        void Update()
        {
            if (visual)
                visual.localPosition = Vector3.up * (Mathf.Sin(Time.time * 3.6f) * 0.12f);
        }

        void OnTriggerEnter(Collider other) => TryCollect(other);
        void OnTriggerStay(Collider other) => TryCollect(other);

        void TryCollect(Collider other)
        {
            if (collected || !other) return;
            var player = other.GetComponentInParent<ExplorerPlayer>();
            if (!player || !player.TryGetComponent<Health>(out var health) || health.IsDead || health.Current >= health.maxHealth)
                return;

            collected = true;
            health.Heal(HealAmount);
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (glow) Destroy(glow);
        }
    }
}
