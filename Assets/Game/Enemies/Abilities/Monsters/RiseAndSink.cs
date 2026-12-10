using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>A stone spike that bursts up from the ground, holds, then sinks away.</summary>
    public class RiseAndSink : MonoBehaviour
    {
        public float rise = 0.18f, hold = 1.3f, sink = 0.7f, height = 1.6f;
        float age; Vector3 baseScale, basePos;

        void Start() { baseScale = transform.localScale; basePos = transform.position; Apply(0); }
        void Update()
        {
            age += Time.deltaTime;
            if (age > rise + hold + sink) { Destroy(gameObject); return; }
            Apply(age);
        }
        void Apply(float t)
        {
            float k = t < rise ? Mathf.SmoothStep(0, 1, t / rise)
                : t < rise + hold ? 1f
                : 1f - Mathf.SmoothStep(0, 1, (t - rise - hold) / sink);
            transform.position = basePos + Vector3.down * height * (1f - k);
            transform.localScale = new Vector3(baseScale.x, baseScale.y * Mathf.Max(0.05f, k * 0.5f + 0.5f), baseScale.z);
        }
    }
}
