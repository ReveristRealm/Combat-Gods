using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    public sealed class BrookWaterFlow : MonoBehaviour
    {
        [SerializeField] private float rippleSpeed = 1.35f;
        [SerializeField] private float surfaceScrollSpeed = 0.22f;
        [SerializeField] private float halfSpanX = 25f;

        private readonly List<Transform> ripples = new List<Transform>();
        private readonly List<float> rippleBaseY = new List<float>();
        private readonly List<float> rippleBaseScaleX = new List<float>();

        private Material brookMat;
        private Texture2D flowTex;
        private float uvOffset;

        private void Awake()
        {
            foreach (Transform ch in transform)
            {
                if (ch.name.Contains("Ripple"))
                {
                    ripples.Add(ch);
                    rippleBaseY.Add(ch.localPosition.y);
                    rippleBaseScaleX.Add(ch.localScale.x);
                }
                else if (ch.name == "Blue Brook")
                {
                    var r = ch.GetComponent<Renderer>();
                    if (r != null)
                        brookMat = r.material;
                }
            }

            // The stylized water shader scrolls its own ripples; the old flow texture is only for URP Lit.
            if (brookMat != null && !brookMat.HasProperty("_BaseMap"))
                brookMat = null;

            if (brookMat != null)
            {
                flowTex = CreateStylizedFlowTexture();
                brookMat.SetTexture("_BaseMap", flowTex);
                brookMat.SetTextureScale("_BaseMap", new Vector2(12f, 2f));
                if (brookMat.HasProperty("_Smoothness"))
                    brookMat.SetFloat("_Smoothness", 0.35f);
            }
        }

        private void OnDestroy()
        {
            if (flowTex != null)
                Destroy(flowTex);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float t = Time.time;

            if (brookMat != null)
            {
                uvOffset = Mathf.Repeat(uvOffset - surfaceScrollSpeed * dt, 1f);
                brookMat.SetTextureOffset("_BaseMap", new Vector2(uvOffset, 0f));
            }

            float span = halfSpanX * 2f;
            for (int i = 0; i < ripples.Count; i++)
            {
                Transform rp = ripples[i];
                Vector3 lp = rp.localPosition;
                lp.x += rippleSpeed * dt;
                if (lp.x > halfSpanX)
                    lp.x -= span;
                else if (lp.x < -halfSpanX)
                    lp.x += span;

                lp.y = rippleBaseY[i] + Mathf.Sin(t * 2.4f + i * 0.9f) * 0.008f;
                rp.localPosition = lp;

                Vector3 ls = rp.localScale;
                ls.x = rippleBaseScaleX[i] * (0.9f + 0.2f * Mathf.Sin(t * 1.8f + i * 1.3f));
                rp.localScale = ls;
            }
        }

        private static Texture2D CreateStylizedFlowTexture()
        {
            const int w = 64;
            const int h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            for (int y = 0; y < h; y++)
            {
                float v = y / (float)h;
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)w;
                    float wave = Mathf.Sin((u * 2f + Mathf.Sin(v * Mathf.PI * 4f) * 0.15f) * Mathf.PI * 2f);
                    float band = Mathf.Sin(v * Mathf.PI * 6f + wave * 0.8f);
                    float brightness = 0.92f + 0.08f * band;
                    tex.SetPixel(x, y, new Color(brightness, brightness, 1f, 1f));
                }
            }
            tex.Apply();
            return tex;
        }
    }
}
