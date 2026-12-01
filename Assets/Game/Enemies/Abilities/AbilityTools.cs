using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>Shared helpers for abilities that hit or move the player's side.</summary>
    public static class AbilityTargets
    {
        /// <summary>Living player, player dummies and player structures within a flat radius.</summary>
        public static List<Health> Within(Vector3 centre, float radius)
        {
            var found = new List<Health>();
            var player = Object.FindAnyObjectByType<ExplorerPlayer>();
            if (player) Consider(player.GetComponent<Health>(), centre, radius, found);
            foreach (var dummy in TrainingDummy.All)
                if (dummy.isPlayerDummy) Consider(dummy.Health, centre, radius, found);
            foreach (var structure in PlayerStructure.All) Consider(structure.Health, centre, radius, found);
            return found;
        }

        static void Consider(Health h, Vector3 centre, float radius, List<Health> found)
        {
            if (h && !h.IsDead && FlatDistance(centre, h.transform.position) <= radius) found.Add(h);
        }

        public static float FlatDistance(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }

        /// <summary>Drags or knocks something sideways, respecting walls for the player. Buildings don't move.</summary>
        public static void Shove(Health victim, Vector3 offset)
        {
            if (!victim || victim.GetComponent<PlayerStructure>()) return;
            if (victim.TryGetComponent<CharacterController>(out var controller))
            {
                if (controller.enabled) controller.Move(offset);
            }
            else victim.transform.position += offset;
        }

        static readonly RaycastHit[] hits = new RaycastHit[12];

        /// <summary>Height of the solid ground under a point, ignoring characters.</summary>
        public static float GroundHeight(Vector3 point, float fallback)
        {
            int count = Physics.RaycastNonAlloc(new Vector3(point.x, fallback + 2f, point.z), Vector3.down, hits, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
                if (!hits[i].collider.GetComponentInParent<Health>()) best = Mathf.Max(best, hits[i].point.y);
            return float.IsNegativeInfinity(best) ? fallback : best;
        }
    }

    /// <summary>A straight strip draped over the ground, for line warnings and line hazards.</summary>
    public class GroundStrip : MonoBehaviour
    {
        const int Steps = 28;
        readonly Vector3[] vertices = new Vector3[(Steps + 1) * 4];
        readonly Color[] colors = new Color[(Steps + 1) * 4];
        Color edge, fill;
        Mesh mesh;
        Material material;

        public static GroundStrip Create(string name, Color fillColor, Color edgeColor, bool additive = false)
        {
            var go = new GameObject(name);
            var strip = go.AddComponent<GroundStrip>();
            strip.fill = fillColor.linear; strip.edge = edgeColor.linear;
            var triangles = new int[Steps * 18];
            int k = 0;
            for (int s = 0; s < Steps; s++)
                for (int c = 0; c < 3; c++)
                {
                    int v = s * 4 + c, next = v + 4;
                    triangles[k++] = v; triangles[k++] = next; triangles[k++] = next + 1;
                    triangles[k++] = v; triangles[k++] = next + 1; triangles[k++] = v + 1;
                }
            strip.mesh = new Mesh { name = name };
            strip.mesh.vertices = strip.vertices; strip.mesh.triangles = triangles;
            strip.mesh.MarkDynamic();
            strip.material = AbilityVfx.NewGlow(additive, 1.15f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = strip.mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = strip.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return strip;
        }

        public void Set(Vector3 start, Vector3 direction, float length, float width, float alpha = 1f)
        {
            transform.position = start;
            var side = Vector3.Cross(Vector3.up, direction).normalized * width * 0.5f;
            float height = start.y;
            for (int s = 0; s <= Steps; s++)
            {
                float t = s / (float)Steps;
                var centre = start + direction * length * t;
                height = AbilityTargets.GroundHeight(centre, height); // follow slopes along the line
                for (int c = 0; c < 4; c++)
                {
                    float across = c == 0 ? -1f : c == 1 ? -0.62f : c == 2 ? 0.62f : 1f;
                    var p = centre + side * across;
                    p.y = height + 0.08f;
                    vertices[s * 4 + c] = p - start;
                    var color = c == 0 || c == 3 ? edge : fill;
                    color.a *= alpha * (s == 0 || s == Steps ? 0.2f : 1f);
                    colors[s * 4 + c] = color;
                }
            }
            mesh.vertices = vertices; mesh.colors = colors;
            mesh.RecalculateBounds();
        }

        /// <summary>Is the point inside a strip with these dimensions?</summary>
        public static bool Contains(Vector3 point, Vector3 start, Vector3 direction, float length, float width)
        {
            var d = point - start; d.y = 0;
            float along = Vector3.Dot(d, direction);
            return along >= -0.2f && along <= length && (d - direction * along).magnitude <= width * 0.5f;
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }
    }

    /// <summary>
    /// A flat ring or disc draped over the ground, used for warning markers, puddles and shockwaves.
    /// Call Set whenever its size or position changes.
    /// </summary>
    public class GroundShape : MonoBehaviour
    {
        const int Segments = 56, Loops = 4;

        readonly Vector3[] vertices = new Vector3[(Segments + 1) * Loops];
        readonly Color[] colors = new Color[(Segments + 1) * Loops];
        Color[] loopColors;
        Mesh mesh;
        Material material;

        /// <summary>Four colours from the inner edge to the outer edge.</summary>
        public static GroundShape Create(string name, bool additive, Color inner, Color innerMid, Color outerMid, Color outer)
        {
            var go = new GameObject(name);
            var shape = go.AddComponent<GroundShape>();
            shape.loopColors = new[] { inner.linear, innerMid.linear, outerMid.linear, outer.linear };
            var triangles = new int[Segments * (Loops - 1) * 6];
            int k = 0;
            for (int s = 0; s < Segments; s++)
                for (int r = 0; r < Loops - 1; r++)
                {
                    int v = s * Loops + r, next = v + Loops;
                    triangles[k++] = v; triangles[k++] = v + 1; triangles[k++] = next + 1;
                    triangles[k++] = v; triangles[k++] = next + 1; triangles[k++] = next;
                }
            shape.mesh = new Mesh { name = name };
            shape.mesh.vertices = shape.vertices; shape.mesh.triangles = triangles;
            shape.mesh.MarkDynamic();
            shape.material = AbilityVfx.NewGlow(additive, 1.15f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = shape.mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = shape.material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return shape;
        }

        /// <summary>Degrees covered (360 = full circle) and the compass angle the middle of it points to.</summary>
        public float arc = 360f, heading;

        /// <param name="ragged">0 = a clean circle; higher gives an uneven, liquid edge.</param>
        public void Set(Vector3 centre, float inner, float outer, float alpha = 1f, float ragged = 0f, float lift = 0.07f)
        {
            transform.position = centre;
            for (int s = 0; s <= Segments; s++)
            {
                float angle = arc >= 359f ? (s % Segments) / (float)Segments * Mathf.PI * 2f
                    : (heading - arc * 0.5f + arc * s / Segments) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle));
                float edge = 1f + ragged * (Mathf.Sin(angle * 3f + 1f) * 0.6f + Mathf.Sin(angle * 7f) * 0.4f);
                for (int r = 0; r < Loops; r++)
                {
                    float t = r == 0 ? 0f : r == 1 ? 0.3f : r == 2 ? 0.78f : 1f;
                    var p = centre + dir * Mathf.Lerp(inner, outer, t) * edge;
                    p.y = AbilityTargets.GroundHeight(p, centre.y) + lift;
                    vertices[s * Loops + r] = p - centre;
                    var c = loopColors[r]; c.a *= alpha;
                    colors[s * Loops + r] = c;
                }
            }
            mesh.vertices = vertices; mesh.colors = colors;
            mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }
    }
}
