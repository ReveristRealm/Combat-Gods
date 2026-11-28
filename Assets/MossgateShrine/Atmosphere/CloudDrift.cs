using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CombatGods
{
    /// <summary>
    /// Spawns faceted low-poly 3D cloud clusters matching the distant mountain style,
    /// animates gentle orbital drift and vertical bobbing, and exposes the cloud material
    /// so DayNightAtmosphere can drive sunlit, shade, and sunset rim colors.
    /// </summary>
    public sealed class CloudDrift : MonoBehaviour
    {
        [SerializeField] private float orbitSpeed = 0.6f;
        [SerializeField] private Material cloudMaterial;
        [SerializeField] private int cloudCount = 16;

        private struct CloudAnim
        {
            public Transform transform;
            public Vector3 baseLocalPos;
            public Vector3 baseScale;
            public float phase;
            public float bobAmp;
            public float bobSpeed;
        }

        private readonly List<CloudAnim> clouds = new List<CloudAnim>();
        private Material runtimeMaterial;
        private Mesh puffMesh;

        public Material CloudMaterial => runtimeMaterial ? runtimeMaterial : cloudMaterial;

        private void Awake()
        {
            if (cloudMaterial)
            {
                runtimeMaterial = new Material(cloudMaterial);
            }
            else
            {
                var shader = Shader.Find("CombatGods/StylizedCloud")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Unlit/Color");
                runtimeMaterial = new Material(shader);
            }

            puffMesh = CreateFacetedCloudPuffMesh();

            for (int i = 0; i < cloudCount; i++)
            {
                float angle = (i / (float)cloudCount) * Mathf.PI * 2f + (i % 2) * 0.16f;
                float dist = 78f + (i % 3) * 19f;
                float height = 31f + (i % 4) * 5.2f;
                Vector3 center = new Vector3(Mathf.Cos(angle) * dist, height, 35f + Mathf.Sin(angle) * dist);

                var cluster = new GameObject("Cloud_" + i);
                cluster.transform.SetParent(transform, false);
                cluster.transform.position = center;
                cluster.transform.rotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);

                int puffs = 3 + (i % 2);
                for (int p = 0; p < puffs; p++)
                {
                    var puff = new GameObject("Puff_" + p);
                    puff.transform.SetParent(cluster.transform, false);
                    float offsetX = (p - (puffs - 1) * 0.5f) * 4.1f;
                    float offsetY = (p == 1 || p == 2 && puffs == 4) ? 1.05f : -0.1f;
                    float offsetZ = (p % 2 == 0 ? 0.6f : -0.7f);
                    puff.transform.localPosition = new Vector3(offsetX, offsetY, offsetZ);
                    puff.transform.localRotation = Quaternion.Euler((p * 17f) % 25f - 12f, (i * 29f + p * 43f) % 360f, 0f);

                    float s = (p == 1) ? 1.35f : (p == 0 || p == puffs - 1 ? 0.92f : 1.15f);
                    puff.transform.localScale = new Vector3(6.6f * s, 2.9f * s, 4.4f * s);

                    var mf = puff.AddComponent<MeshFilter>();
                    mf.sharedMesh = puffMesh;
                    var mr = puff.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = runtimeMaterial;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }

                clouds.Add(new CloudAnim
                {
                    transform = cluster.transform,
                    baseLocalPos = cluster.transform.localPosition,
                    baseScale = Vector3.one,
                    phase = i * 0.73f,
                    bobAmp = 0.55f + (i % 3) * 0.22f,
                    bobSpeed = 0.42f + (i % 4) * 0.08f
                });
            }
        }

        private void Update()
        {
            transform.Rotate(Vector3.up, orbitSpeed * Time.deltaTime, Space.World);

            float t = Time.time;
            for (int i = 0; i < clouds.Count; i++)
            {
                var c = clouds[i];
                if (!c.transform) continue;
                float wave = Mathf.Sin(t * c.bobSpeed + c.phase);
                c.transform.localPosition = c.baseLocalPos + new Vector3(0f, wave * c.bobAmp, 0f);
                float breathe = 1f + Mathf.Cos(t * (c.bobSpeed * 0.7f) + c.phase) * 0.025f;
                c.transform.localScale = c.baseScale * breathe;
            }
        }

        private void OnDestroy()
        {
            if (runtimeMaterial) Destroy(runtimeMaterial);
            if (puffMesh) Destroy(puffMesh);
        }

        /// <summary>
        /// Builds a flat-shaded subdivided icosahedron with slightly flattened base
        /// to match the faceted low-poly mountain silhouette.
        /// </summary>
        private static Mesh CreateFacetedCloudPuffMesh()
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            var baseVerts = new List<Vector3>
            {
                new Vector3(-1,  t,  0).normalized, new Vector3( 1,  t,  0).normalized,
                new Vector3(-1, -t,  0).normalized, new Vector3( 1, -t,  0).normalized,
                new Vector3( 0, -1,  t).normalized, new Vector3( 0,  1,  t).normalized,
                new Vector3( 0, -1, -t).normalized, new Vector3( 0,  1, -t).normalized,
                new Vector3( t,  0, -1).normalized, new Vector3( t,  0,  1).normalized,
                new Vector3(-t,  0, -1).normalized, new Vector3(-t,  0,  1).normalized
            };

            int[] baseTris =
            {
                0,11,5,  0,5,1,   0,1,7,   0,7,10,  0,10,11,
                1,5,9,   5,11,4,  11,10,2, 10,7,6,  7,1,8,
                3,9,4,   3,4,2,   3,2,6,   3,6,8,   3,8,9,
                4,9,5,   2,4,11,  6,2,10,  8,6,7,   9,8,1
            };

            var midCache = new Dictionary<long, int>();
            int GetMid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) + b : ((long)b << 32) + a;
                if (midCache.TryGetValue(key, out int idx)) return idx;
                Vector3 m = ((baseVerts[a] + baseVerts[b]) * 0.5f).normalized;
                idx = baseVerts.Count;
                baseVerts.Add(m);
                midCache[key] = idx;
                return idx;
            }

            // One subdivision gives 80 crisp low-poly facets
            var subTris = new List<int>(baseTris.Length * 4);
            for (int i = 0; i < baseTris.Length; i += 3)
            {
                int v0 = baseTris[i], v1 = baseTris[i + 1], v2 = baseTris[i + 2];
                int a = GetMid(v0, v1), b = GetMid(v1, v2), c = GetMid(v2, v0);
                subTris.Add(v0); subTris.Add(a); subTris.Add(c);
                subTris.Add(v1); subTris.Add(b); subTris.Add(a);
                subTris.Add(v2); subTris.Add(c); subTris.Add(b);
                subTris.Add(a);  subTris.Add(b); subTris.Add(c);
            }

            // Slightly flatten bottom & add subtle organic variation per vertex
            for (int i = 0; i < baseVerts.Count; i++)
            {
                Vector3 v = baseVerts[i];
                if (v.y < 0f) v.y *= 0.62f;
                float n = Mathf.Sin(v.x * 5.3f + v.z * 3.7f) * 0.06f;
                baseVerts[i] = v * (1f + n);
            }

            // Unweld vertices so every triangle gets a crisp flat facet normal
            var flatVerts = new Vector3[subTris.Count];
            var flatTris = new int[subTris.Count];
            for (int i = 0; i < subTris.Count; i++)
            {
                flatVerts[i] = baseVerts[subTris[i]];
                flatTris[i] = i;
            }

            var mesh = new Mesh { name = "StylizedFacetedCloudPuff" };
            mesh.vertices = flatVerts;
            mesh.triangles = flatTris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
