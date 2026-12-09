using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// The head of a stream: water spills out of a gap in the rocks, falls into the stream and
    /// throws up spray. Builds the falling sheet mesh and the spray when the game starts, so the
    /// only scene work is placing this object (and Meadow rocks around it) at the stream's upstream end.
    /// Local space: the water leaves the lip at the origin, travels along +X and lands
    /// <see cref="dropHeight"/> lower. Use Falls Water (CombatGods/Stylized Water) for the sheet:
    /// it turns white and runs downhill on its own because the sheet is steep.
    /// </summary>
    [ExecuteAlways]
    public sealed class WaterSpringSource : MonoBehaviour
    {
        [SerializeField] private Material waterMaterial;
        [SerializeField] private Material sprayMaterial;
        [SerializeField] private float width = 1.6f;
        [SerializeField] private float dropHeight = 1.4f;
        [Tooltip("How far out the water travels while it falls.")]
        [SerializeField] private float throwDistance = 0.7f;
        [SerializeField] private int segments = 10;
        [SerializeField] private float sprayRate = 22f;

        private const string SheetName = "Spring Spill (generated)";
        private const string SprayName = "Spring Spray (generated)";

        private Mesh mesh;

        private void OnEnable()
        {
            Build();
        }

#if UNITY_EDITOR
        // Adding child objects is not allowed inside OnValidate itself, so rebuild just after it.
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && isActiveAndEnabled)
                    Build();
            };
        }
#endif

        private void OnDisable()
        {
            if (mesh != null)
            {
                if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
                mesh = null;
            }
        }

        private void Build()
        {
            Transform sheet = FindOrMake(SheetName);
            if (!sheet.TryGetComponent(out MeshFilter filter)) filter = sheet.gameObject.AddComponent<MeshFilter>();
            if (!sheet.TryGetComponent(out MeshRenderer sheetRenderer)) sheetRenderer = sheet.gameObject.AddComponent<MeshRenderer>();
            sheetRenderer.sharedMaterial = waterMaterial;
            sheetRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (mesh == null)
                mesh = new Mesh { name = "Spring Spill", hideFlags = HideFlags.DontSave };
            BuildSheet(mesh);
            filter.sharedMesh = mesh;

            BuildSpray(FindOrMake(SprayName));
        }

        private Transform FindOrMake(string childName)
        {
            Transform child = transform.Find(childName);
            if (child == null)
            {
                child = new GameObject(childName).transform;
                child.SetParent(transform, false);
                child.gameObject.hideFlags = HideFlags.DontSave;
            }
            return child;
        }

        // A ribbon that leaves the lip almost flat and bends over into a steep fall (a parabola).
        private void BuildSheet(Mesh target)
        {
            int rows = Mathf.Max(2, segments) + 1;
            var vertices = new Vector3[rows * 2];
            var normals = new Vector3[rows * 2];
            var triangles = new int[(rows - 1) * 6];
            float half = width * 0.5f;

            for (int i = 0; i < rows; i++)
            {
                float s = i / (float)(rows - 1);
                // Narrow a little as it falls, like a real spill.
                float w = half * Mathf.Lerp(1f, 0.8f, s);
                Vector3 centre = PathPoint(s);
                Vector3 tangent = (PathPoint(Mathf.Min(1f, s + 0.01f)) - PathPoint(Mathf.Max(0f, s - 0.01f))).normalized;
                Vector3 normal = Vector3.Cross(Vector3.forward, tangent).normalized;
                if (normal.y < 0f) normal = -normal;
                normal = (normal + Vector3.right * 0.25f).normalized; // lean towards the viewer side of the fall

                vertices[i * 2] = centre + Vector3.forward * w;
                vertices[i * 2 + 1] = centre - Vector3.forward * w;
                normals[i * 2] = normal;
                normals[i * 2 + 1] = normal;
            }

            for (int i = 0; i < rows - 1; i++)
            {
                int a = i * 2;
                int t = i * 6;
                triangles[t] = a; triangles[t + 1] = a + 2; triangles[t + 2] = a + 1;
                triangles[t + 3] = a + 1; triangles[t + 4] = a + 2; triangles[t + 5] = a + 3;
            }

            target.Clear();
            target.vertices = vertices;
            target.normals = normals;
            target.triangles = triangles;
            target.RecalculateBounds();
        }

        private Vector3 PathPoint(float s)
        {
            return new Vector3(throwDistance * s, -dropHeight * s * s, 0f);
        }

        private void BuildSpray(Transform spray)
        {
            spray.localPosition = PathPoint(1f) + Vector3.up * 0.05f;
            spray.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            if (!spray.TryGetComponent(out ParticleSystem ps)) ps = spray.gameObject.AddComponent<ParticleSystem>();
            var psRenderer = spray.GetComponent<ParticleSystemRenderer>();
            psRenderer.sharedMaterial = sprayMaterial;
            psRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.startColor = new Color(1f, 1f, 1f, 0.55f);
            main.gravityModifier = 0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;

            var emission = ps.emission;
            emission.rateOverTime = sprayRate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 35f;
            shape.radius = width * 0.35f;

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.6f, 0.15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.4f));

            if (!ps.isPlaying)
                ps.Play();
        }
    }
}
