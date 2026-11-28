using UnityEngine;

namespace CombatGods
{
    public sealed class CloudDrift : MonoBehaviour
    {
        [SerializeField] private float orbitSpeed = 0.6f;

        private void Awake()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            var cloudMat = new Material(shader);
            cloudMat.color = new Color(0.98f, 0.97f, 0.94f, 1f);

            int cloudCount = 14;
            for (int i = 0; i < cloudCount; i++)
            {
                float angle = (i / (float)cloudCount) * Mathf.PI * 2f + (i % 2) * 0.15f;
                float dist = 95f + (i % 3) * 22f;
                float height = 34f + (i % 4) * 5f;
                Vector3 center = new Vector3(Mathf.Cos(angle) * dist, height, 35f + Mathf.Sin(angle) * dist);

                var cluster = new GameObject("Cloud_" + i);
                cluster.transform.SetParent(transform, false);
                cluster.transform.position = center;
                cluster.transform.rotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg, 0f);

                for (int p = 0; p < 3; p++)
                {
                    var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    puff.name = "Puff_" + p;
                    puff.transform.SetParent(cluster.transform, false);
                    puff.transform.localPosition = new Vector3((p - 1) * 4.2f, p == 1 ? 1.1f : 0f, (p % 2) * 1.2f);
                    float s = p == 1 ? 1.35f : 0.95f;
                    puff.transform.localScale = new Vector3(6.8f * s, 3.0f * s, 4.4f * s);
                    Destroy(puff.GetComponent<Collider>());
                    puff.GetComponent<Renderer>().sharedMaterial = cloudMat;
                }
            }
        }

        private void Update()
        {
            transform.Rotate(Vector3.up, orbitSpeed * Time.deltaTime, Space.World);
        }
    }
}
