using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// The look of the Dreadnought Snap. While it winds up, molten fissures crawl across the ground to show the
    /// danger cone, stones lift out of it and a pair of huge stone jaws takes shape in front of the Turtle.
    /// On the strike the jaws lunge and slam shut, throwing rubble, dust and sparks.
    /// The ability drives it: Charge every frame of the wind-up, Lunge during the strike, then Snap.
    /// </summary>
    public class TurtleBiteVfx : MonoBehaviour
    {
        const float JawHeight = 0.75f, OpenAngle = 52f;

        Transform owner;
        float reach, coneAngle;
        Transform jaws, upper, lower;
        GroundCracks cracks;
        GroundShape rim;
        ParticleSystem embers, chips;
        Light glow;
        float chipTimer, shutAge = -1f;
        Vector3 direction = Vector3.forward;
        readonly List<Object> owned = new List<Object>();
        static Material toothMaterial, gumMaterial;

        public static TurtleBiteVfx Begin(Transform owner, float reach, float coneAngle)
        {
            var go = new GameObject("Bite Effect");
            var v = go.AddComponent<TurtleBiteVfx>();
            v.owner = owner; v.reach = reach; v.coneAngle = coneAngle;
            v.cracks = GroundCracks.Create(go.transform, reach, coneAngle);
            // Only a thin bright rim marks the far edge, so the floor stays readable.
            v.rim = GroundShape.Create("Bite Rim", true, new Color(1f, 0.25f, 0f, 0f),
                new Color(1f, 0.3f, 0f, 0.15f), new Color(1f, 0.72f, 0.2f, 0.95f), new Color(1f, 0.4f, 0f, 0f));
            v.rim.arc = coneAngle;
            v.BuildJaws();
            v.embers = AbilityVfx.GatheringEmbers(go.transform);
            v.chips = AbilityVfx.RubbleSystem("Rising Stones", -0.12f);
            var light = new GameObject("Maw Light").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.type = LightType.Point; light.color = new Color(1f, 0.45f, 0.08f);
            light.range = 5f; light.intensity = 0f; light.shadows = LightShadows.None;
            v.glow = light;
            return v;
        }

        /// <param name="k">0 at the start of the wind-up, 1 as it strikes.</param>
        public void Charge(float k, Vector3 forward, float time)
        {
            direction = forward;
            var origin = owner.position;
            cracks.Show(origin, forward, Mathf.Clamp01(k * 1.35f), 0.55f + 0.45f * k + 0.2f * Mathf.Sin(time * (10f + 30f * k)) * k);
            rim.heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            rim.Set(origin, reach - 0.28f, reach + 0.08f, Mathf.Clamp01(k * 2f), 0f, 0.1f);

            // The jaws grow out of nothing and gape wider as the bite nears.
            float grow = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.3f, 0.85f, k));
            float shake = k > 0.75f ? Mathf.Sin(time * 60f) * 0.035f : 0f;
            Place(1.25f - 0.15f * k, grow * (1f + shake));
            Open(Mathf.Lerp(20f, OpenAngle, grow) + shake * 60f);

            var mouth = origin + forward * 1.1f + Vector3.up * JawHeight;
            embers.transform.position = mouth;
            glow.transform.position = mouth + forward * 0.3f;
            glow.intensity = 6f * k * k;

            // Stones lift out of the ground inside the danger area.
            chipTimer -= Time.deltaTime;
            while (chipTimer <= 0 && k > 0.15f)
            {
                chipTimer += Mathf.Lerp(0.07f, 0.022f, k);
                var at = RandomInCone(0.8f, reach);
                chips.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Vector3.up * 0.08f, velocity = Vector3.up * Random.Range(0.25f, 1.1f),
                    startSize = Random.Range(0.06f, 0.17f), startLifetime = Random.Range(0.35f, 0.7f),
                    startColor = Random.value < 0.3f ? new Color(1f, 0.45f, 0.05f) : new Color(0.22f, 0.17f, 0.2f),
                }, 1);
            }
        }

        /// <summary>The jaws shoot forward, still open. k goes 0 to 1 over the strike.</summary>
        public void Lunge(float k)
        {
            Place(Mathf.Lerp(1.1f, reach - 0.95f, k * k), 1f + 0.3f * k);
            Open(Mathf.Lerp(OpenAngle, OpenAngle + 8f, k));
        }

        /// <summary>Jaws slam shut: debris everywhere, then the effect plays itself out.</summary>
        public void Snap()
        {
            shutAge = 0;
            Open(-4f);
            Place(reach - 0.95f, 1.35f);
            Destroy(rim.gameObject);
            embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var bite = jaws.position;
            AbilityVfx.BiteImpact(bite, Quaternion.LookRotation(direction));
            for (int i = 0; i < 46; i++)
            {
                var at = RandomInCone(0.9f, reach);
                var away = (at - owner.position).normalized;
                chips.Emit(new ParticleSystem.EmitParams
                {
                    position = at + Vector3.up * 0.1f,
                    velocity = away * Random.Range(0.5f, 3f) + Vector3.up * Random.Range(2f, 5.5f),
                    startSize = Random.Range(0.1f, 0.3f), startLifetime = Random.Range(0.5f, 1f),
                    startColor = Random.value < 0.25f ? new Color(1f, 0.45f, 0.05f) : new Color(0.2f, 0.16f, 0.19f),
                }, 1);
            }
            var gravity = chips.main; gravity.gravityModifier = 1.5f;
            glow.transform.position = bite;
        }

        void Update()
        {
            if (shutAge < 0) return;
            shutAge += Time.deltaTime;
            // A hard squash as the teeth meet, a short hold, then the jaws burst into pieces.
            float squash = 1f + 0.22f * Mathf.Exp(-shutAge * 18f) * Mathf.Cos(shutAge * 55f);
            jaws.localScale = new Vector3(1.35f * squash, 1.35f / squash, 1.35f * squash);
            if (shutAge > 0.24f && jaws.gameObject.activeSelf)
            {
                jaws.gameObject.SetActive(false);
                AbilityVfx.Magma(jaws.position, 36);
                AbilityVfx.Sparks(jaws.position, new Color(1f, 0.85f, 0.45f), 26);
            }
            glow.intensity = Mathf.Max(0, 12f * (1f - shutAge * 2.5f));
            cracks.Fade(Mathf.Clamp01(1.4f - shutAge * 1.4f));
            if (shutAge > 1.15f) Destroy(gameObject);
        }

        Vector3 RandomInCone(float near, float far)
        {
            float angle = Random.Range(-coneAngle * 0.48f, coneAngle * 0.48f);
            var at = owner.position + Quaternion.Euler(0, angle, 0) * direction * Random.Range(near, far);
            at.y = AbilityTargets.GroundHeight(at, owner.position.y);
            return at;
        }

        void Place(float forward, float size)
        {
            jaws.SetPositionAndRotation(owner.position + direction * forward + Vector3.up * JawHeight, Quaternion.LookRotation(direction));
            jaws.localScale = Vector3.one * Mathf.Max(0.001f, size);
        }

        void Open(float angle)
        {
            upper.localRotation = Quaternion.Euler(-angle, 0, 0);
            lower.localRotation = Quaternion.Euler(angle * 0.7f, 0, 0);
        }

        // ------------------------------------------------------------ the jaws
        void BuildJaws()
        {
            if (!gumMaterial) gumMaterial = Resources.Load<Material>("TurtleJaw");
            if (!toothMaterial)
            {
                toothMaterial = AbilityVfx.NewGlow(false, 1.35f, 1f);
                toothMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
            var segment = LowPoly.Sphere(0, 0.5f);
            var fang = Fang();
            owned.Add(segment); owned.Add(fang);
            jaws = new GameObject("Jaws").transform;
            jaws.SetParent(transform, false);
            upper = Half("Upper Jaw", segment, fang, -1f);
            lower = Half("Lower Jaw", segment, fang, 1f);
            jaws.localScale = Vector3.one * 0.001f;
        }

        /// <summary>A horseshoe of stone blocks with teeth. toothDirection is -1 for teeth pointing down.</summary>
        Transform Half(string name, Mesh segment, Mesh fang, float toothDirection)
        {
            var hinge = new GameObject(name).transform;
            hinge.SetParent(jaws, false);
            hinge.localPosition = new Vector3(0, 0, -0.55f); // both halves swing from the back
            const int count = 11;
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f), angle = Mathf.Lerp(-105f, 105f, t);
                var around = Quaternion.Euler(0, angle, 0) * Vector3.forward;
                var at = new Vector3(around.x * 0.72f, -toothDirection * 0.09f, 0.55f + around.z * 0.72f);
                float middle = Mathf.Sin(t * Mathf.PI);
                Part(hinge, "Jaw Stone", segment, gumMaterial, at, Quaternion.LookRotation(around) * Quaternion.Euler(0, 0, i * 23f),
                    new Vector3(0.34f, 0.22f + 0.1f * middle, 0.26f + 0.08f * middle));
                // Two big canines either side of the front, smaller teeth elsewhere.
                bool canine = i == 3 || i == 7;
                float length = canine ? 0.55f : Mathf.Lerp(0.16f, 0.3f, middle);
                var lean = Quaternion.LookRotation(around) * Quaternion.Euler(toothDirection > 0 ? 8f : 172f, 0, 0);
                Part(hinge, "Fang", fang, toothMaterial, at + new Vector3(0, toothDirection * 0.07f, 0), lean,
                    new Vector3(canine ? 0.2f : 0.13f, length, canine ? 0.2f : 0.13f));
            }
            return hinge;
        }

        static void Part(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Quaternion rotation, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position; go.transform.localRotation = rotation; go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            if (material == toothMaterial) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Four-sided tooth, one unit long, hot orange at the root and pale at the point.</summary>
        static Mesh Fang()
        {
            var corners = new[] { new Vector3(0.5f, 0, 0), new Vector3(0, 0, 0.5f), new Vector3(-0.5f, 0, 0), new Vector3(0, 0, -0.5f) };
            var tip = new Vector3(0, 1f, 0.12f);
            var root = new Color(1f, 0.28f, 0.01f).linear; var point = new Color(1f, 0.93f, 0.7f).linear;
            var v = new Vector3[12]; var c = new Color[12]; var t = new int[12];
            for (int i = 0; i < 4; i++)
            {
                v[i * 3] = corners[i]; v[i * 3 + 1] = tip; v[i * 3 + 2] = corners[(i + 1) % 4];
                c[i * 3] = root; c[i * 3 + 1] = point; c[i * 3 + 2] = root;
            }
            for (int i = 0; i < 12; i++) t[i] = i;
            var mesh = new Mesh { name = "Fang" };
            mesh.vertices = v; mesh.colors = c; mesh.triangles = t;
            mesh.RecalculateNormals();
            return mesh;
        }

        void OnDestroy()
        {
            if (rim) Destroy(rim.gameObject);
            if (chips) { var main = chips.main; main.loop = false; chips.Stop(true, ParticleSystemStopBehavior.StopEmitting); Destroy(chips.gameObject, 1.2f); }
            foreach (var o in owned) if (o) Destroy(o);
        }
    }

    /// <summary>Jagged molten fissures that spread over the ground inside a cone.</summary>
    public class GroundCracks : MonoBehaviour
    {
        const int Branches = 9, Points = 9;

        float reach, cone;
        Mesh mesh;
        Material material;
        readonly Vector3[] vertices = new Vector3[Branches * Points * 3];
        readonly Color[] colors = new Color[Branches * Points * 3];
        readonly float[] jitter = new float[Branches * Points];
        Vector3 builtOrigin, builtForward;

        public static GroundCracks Create(Transform parent, float reach, float cone)
        {
            var go = new GameObject("Molten Cracks");
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<GroundCracks>();
            c.reach = reach; c.cone = cone;
            for (int i = 0; i < c.jitter.Length; i++) c.jitter[i] = Random.Range(-1f, 1f);
            var triangles = new List<int>();
            for (int b = 0; b < Branches; b++)
                for (int p = 0; p < Points - 1; p++)
                {
                    int v = (b * Points + p) * 3, n = v + 3;
                    triangles.AddRange(new[] { v, n, n + 1, v, n + 1, v + 1, v + 1, n + 1, n + 2, v + 1, n + 2, v + 2 });
                }
            c.mesh = new Mesh { name = "Cracks" };
            c.mesh.vertices = c.vertices; c.mesh.triangles = triangles.ToArray(); c.mesh.MarkDynamic();
            c.material = AbilityVfx.NewGlow(false, 2.2f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = c.mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = c.material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return c;
        }

        /// <param name="spread">How far the cracks have crawled out, 0 to 1.</param>
        public void Show(Vector3 origin, Vector3 forward, float spread, float brightness)
        {
            if ((origin - builtOrigin).sqrMagnitude > 0.0025f || Vector3.Angle(forward, builtForward) > 1.5f) Shape(origin, forward);
            for (int b = 0; b < Branches; b++)
                for (int p = 0; p < Points; p++)
                {
                    float t = p / (Points - 1f);
                    float shown = Mathf.Clamp01((spread * 1.12f - t) * 8f);
                    var hot = Color.Lerp(new Color(1f, 0.82f, 0.3f), new Color(1f, 0.2f, 0f), t).linear;
                    var edge = new Color(0.5f, 0.03f, 0f).linear;
                    hot.a = shown * Mathf.Clamp01(brightness); edge.a = hot.a * 0.15f;
                    int v = (b * Points + p) * 3;
                    colors[v] = edge; colors[v + 1] = hot; colors[v + 2] = edge;
                }
            mesh.colors = colors;
        }

        public void Fade(float alpha)
        {
            for (int i = 0; i < colors.Length; i++)
                colors[i].a = (i % 3 == 1 ? 1f : 0.15f) * alpha;
            mesh.colors = colors;
        }

        void Shape(Vector3 origin, Vector3 forward)
        {
            builtOrigin = origin; builtForward = forward;
            transform.SetPositionAndRotation(origin, Quaternion.identity);
            for (int b = 0; b < Branches; b++)
            {
                // The outermost two follow the cone's sides, showing exactly where it is safe.
                bool side = b == 0 || b == Branches - 1;
                float angle = Mathf.Lerp(-cone * 0.5f, cone * 0.5f, b / (Branches - 1f));
                float length = side || b % 2 == 0 ? reach : reach * 0.72f;
                var previous = origin;
                for (int p = 0; p < Points; p++)
                {
                    float t = p / (Points - 1f);
                    float wander = p == 0 ? 0 : jitter[b * Points + p] * (side ? 2.5f : 9f);
                    var dir = Quaternion.Euler(0, angle + wander, 0) * forward;
                    var at = origin + dir * Mathf.Lerp(0.75f, length, t);
                    at.y = AbilityTargets.GroundHeight(at, origin.y) + 0.07f;
                    var along = p == 0 ? dir : (at - previous).normalized;
                    var across = Vector3.Cross(Vector3.up, along).normalized;
                    float width = Mathf.Lerp(side ? 0.13f : 0.17f, 0.015f, t) * (1f + 0.45f * jitter[(b * Points + p + 3) % jitter.Length]);
                    int v = (b * Points + p) * 3;
                    vertices[v] = at - across * width - origin;
                    vertices[v + 1] = at - origin + Vector3.up * 0.01f;
                    vertices[v + 2] = at + across * width - origin;
                    previous = at;
                }
            }
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }
    }
}
