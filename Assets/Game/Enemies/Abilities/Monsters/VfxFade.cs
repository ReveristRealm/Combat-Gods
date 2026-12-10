using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    // ================================================================== Small helpers

    /// <summary>Fades and grows a flat quad (scorch marks, slashes, shockwave rings) and removes it.</summary>
    public class VfxFade : MonoBehaviour
    {
        public float life = 1.5f, grow = 1f, startAlpha = 1f;
        public bool useScale = true;
        Renderer r;
        MaterialPropertyBlock block;
        Color tint;
        float age;
        Vector3 baseScale;
        string colorProperty = "_BaseColor";

        void Start()
        {
            r = GetComponentInChildren<Renderer>();
            block = new MaterialPropertyBlock();
            baseScale = transform.localScale;   // read here, after the spawner has sized it
            if (r && !r.sharedMaterial.HasProperty(colorProperty)) colorProperty = "_Color";
            if (r && r.sharedMaterial.HasProperty(colorProperty)) tint = r.sharedMaterial.GetColor(colorProperty);
            Apply(0);
        }

        void Update()
        {
            if (block == null) return;
            age += Time.deltaTime;
            if (age >= life) { Destroy(gameObject); return; }
            Apply(age / life);
        }

        void Apply(float t)
        {
            if (useScale) transform.localScale = baseScale * Mathf.Lerp(0.15f, grow, 1f - (1f - t) * (1f - t));
            if (!r) return;
            float a = startAlpha * (1f - t * t);
            r.GetPropertyBlock(block);
            block.SetColor(colorProperty, new Color(tint.r, tint.g, tint.b, tint.a * a));
            r.SetPropertyBlock(block);
        }
    }
}
