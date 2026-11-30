using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// The Corrupted Knight's aura look: rising low-poly energy shards, a glowing ground ring that follows
    /// the terrain, and a pulsing purple point light.
    /// </summary>
    public class AuraVisual : MonoBehaviour
    {
        const int Segments = 56;
        // Distances from the centre as a fraction of the radius; denser where the border is drawn.
        static readonly float[] Rings = { 0.15f, 0.4f, 0.62f, 0.76f, 0.86f, 0.93f, 1f, 1.07f };

        float radius;
        Light glow;
        Mesh ringMesh, shardMesh;
        Material ringMaterial, shardMaterial;
        readonly Vector3[] vertices = new Vector3[(Segments + 1) * 8];
        readonly RaycastHit[] hits = new RaycastHit[12];
        Vector3 builtAt = Vector3.positiveInfinity;
        Transform ring;

        public static AuraVisual Create(Transform owner, float radius, float bodyRadius)
        {
            var go = new GameObject("Aura");
            go.transform.SetParent(owner, false);
            var visual = go.AddComponent<AuraVisual>();
            visual.radius = radius;
            visual.BuildRing();
            visual.shardMesh = AbilityVfx.Pyramid();
            visual.shardMaterial = AbilityVfx.NewGlow(true, 1.4f);
            visual.Shards("Energy Shards", bodyRadius, 38f, new Vector2(0.17f, 0.33f), new Vector2(0.7f, 1.7f), new Vector2(0.6f, 1.15f));
            visual.Shards("Sparks", bodyRadius * 1.35f, 18f, new Vector2(0.04f, 0.08f), new Vector2(1.2f, 2.4f), new Vector2(0.5f, 1.1f));
            visual.BuildLight();
            return visual;
        }

        void Shards(string name, float circle, float rate, Vector2 size, Vector2 rise, Vector2 life)
        {
            var ps = AbilityVfx.NewParticles(name, transform, new Vector3(0, 0.08f, 0), shardMesh, shardMaterial);

            var main = ps.main;
            main.loop = true; main.prewarm = true; main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            main.maxParticles = 120;

            var emission = ps.emission; emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = circle; shape.radiusThickness = 0.35f;
            shape.rotation = new Vector3(90f, 0f, 0f); // lay the circle flat on the ground

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(rise.x, rise.y);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.05f));

            // Dark purple at birth to glowing magenta, then fading away.
            var colour = ps.colorOverLifetime;
            colour.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.36f, 0f, 0.68f), 0f), new GradientColorKey(new Color(0.66f, 0.01f, 0.95f), 0.45f),
                        new GradientColorKey(new Color(1f, 0.2f, 0.92f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.8f, 0.65f), new GradientAlphaKey(0f, 1f) });
            colour.color = gradient;

            ps.Play();
        }

        void BuildRing()
        {
            var uv = new Vector2[vertices.Length];
            var triangles = new int[Segments * (Rings.Length - 1) * 6];
            int k = 0;
            for (int s = 0; s <= Segments; s++)
                for (int r = 0; r < Rings.Length; r++)
                {
                    int v = s * Rings.Length + r;
                    uv[v] = new Vector2(s / (float)Segments, Rings[r]);
                    if (s == Segments || r == Rings.Length - 1) continue;
                    int next = v + Rings.Length;
                    triangles[k++] = v; triangles[k++] = v + 1; triangles[k++] = next + 1;
                    triangles[k++] = v; triangles[k++] = next + 1; triangles[k++] = next;
                }
            ringMesh = new Mesh { name = "Aura Ring" };
            ringMesh.vertices = vertices; ringMesh.uv = uv; ringMesh.triangles = triangles;
            ringMesh.MarkDynamic();
            ringMaterial = new Material(Resources.Load<Shader>("CombatGodsAuraRing"));

            var go = new GameObject("Ground Ring");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = ringMesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = ringMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ring = go.transform;
        }

        void BuildLight()
        {
            var go = new GameObject("Aura Light");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0, 0.7f, -0.8f); // behind, so the helmet doesn't get a hot spot
            glow = go.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(0.66f, 0.1f, 1f);
            glow.range = radius;
            glow.shadows = LightShadows.None;
        }

        void LateUpdate()
        {
            glow.intensity = 5f + Mathf.Sin(Time.time * 3.2f) * 1.6f;

            // The ring stays level in world space (the shader does the turning) and is draped over the ground.
            ring.rotation = Quaternion.identity;
            if ((transform.position - builtAt).sqrMagnitude > 0.01f) Drape();
        }

        void Drape()
        {
            builtAt = transform.position;
            var centre = transform.position;
            for (int s = 0; s <= Segments; s++)
            {
                float angle = s / (float)Segments * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                for (int r = 0; r < Rings.Length; r++)
                {
                    var flat = centre + dir * radius * Rings[r];
                    vertices[s * Rings.Length + r] = ring.InverseTransformPoint(new Vector3(flat.x, GroundHeight(flat, centre.y) + 0.06f, flat.z));
                }
            }
            ringMesh.vertices = vertices;
            ringMesh.RecalculateBounds();
        }

        // Highest solid surface near the knight's height, ignoring characters so they don't dent the ring.
        float GroundHeight(Vector3 point, float fallback)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(point.x, fallback + 2f, point.z), Vector3.down, hits, 5f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
                if (!hits[i].collider.GetComponentInParent<Health>()) best = Mathf.Max(best, hits[i].point.y);
            return float.IsNegativeInfinity(best) ? fallback : best;
        }

        void OnDestroy()
        {
            if (ringMesh) Destroy(ringMesh);
            if (shardMesh) Destroy(shardMesh);
            if (ringMaterial) Destroy(ringMaterial);
            if (shardMaterial) Destroy(shardMaterial);
        }
    }
}
