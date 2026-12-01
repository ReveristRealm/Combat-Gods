using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>Small flat-faced meshes built in code: spheres, jagged rocks and wire shells.</summary>
    public static class LowPoly
    {
        static List<Vector3> Triangles(int subdivisions)
        {
            const float t = 1.618034f;
            var p = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] faces = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var list = new List<Vector3>();
            foreach (var i in faces) list.Add(p[i].normalized);
            for (int s = 0; s < subdivisions; s++)
            {
                var next = new List<Vector3>();
                for (int i = 0; i < list.Count; i += 3)
                {
                    Vector3 a = list[i], b = list[i + 1], c = list[i + 2];
                    Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
                    next.AddRange(new[] { a, ab, ca, ab, b, bc, ca, bc, c, ab, bc, ca });
                }
                list = next;
            }
            return list;
        }

        static Mesh Flat(string name, List<Vector3> vertices, Color? colour = null)
        {
            var triangles = new int[vertices.Count];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.triangles = triangles;
            mesh.SetUVs(2, vertices); // rest position, used by the cracked-armor shader
            if (colour.HasValue)
            {
                var colours = new Color[vertices.Count];
                for (int i = 0; i < colours.Length; i++) colours[i] = colour.Value;
                mesh.colors = colours;
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh Sphere(int subdivisions, float radius, Color? colour = null)
        {
            var v = Triangles(subdivisions);
            for (int i = 0; i < v.Count; i++) v[i] *= radius;
            return Flat("LowPoly Sphere", v, colour);
        }

        /// <summary>An uneven boulder, base near the origin, about one unit tall.</summary>
        public static Mesh Rock(int seed)
        {
            var v = Triangles(1);
            for (int i = 0; i < v.Count; i++)
            {
                var d = v[i];
                // The same corner always gets the same push, so faces stay joined.
                float n = Mathf.Repeat(Mathf.Sin(Vector3.Dot(d, new Vector3(12.9f, 78.2f, 37.7f)) + seed * 3.1f) * 43758.5f, 1f);
                float r = Mathf.Lerp(0.32f, 0.62f, n);
                var p = d * r;
                p.y = p.y * (d.y > 0 ? 1.55f : 0.7f) + 0.28f;
                v[i] = p;
            }
            return Flat("LowPoly Rock", v);
        }

        /// <summary>Thin glowing bars along every edge of a low-poly sphere.</summary>
        public static Mesh Wire(int subdivisions, float radius, float thickness, Color colour)
        {
            var tri = Triangles(subdivisions);
            var v = new List<Vector3>();
            var done = new HashSet<string>();
            for (int i = 0; i < tri.Count; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    Vector3 a = tri[i + e] * radius, b = tri[i + (e + 1) % 3] * radius;
                    var m = (a + b) * 0.5f;
                    if (!done.Add(m.ToString("F3"))) continue;
                    var side = Vector3.Cross(b - a, m).normalized * thickness * 0.5f;
                    v.AddRange(new[] { a - side, a + side, b + side, a - side, b + side, b - side });
                }
            return Flat("LowPoly Wire", v, colour);
        }
    }
}
