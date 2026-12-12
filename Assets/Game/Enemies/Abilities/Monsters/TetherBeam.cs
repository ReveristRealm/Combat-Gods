using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>A wobbling energy line between two points (Soul Siphon).</summary>
    public class TetherBeam : MonoBehaviour
    {
        public Transform from, to;
        public Vector3 fromOffset, toOffset = Vector3.up;
        LineRenderer line;
        const int Points = 18;

        void Awake()
        {
            line = GetComponent<LineRenderer>();
            if (line) line.positionCount = Points;
        }

        void LateUpdate()
        {
            if (!from || !to || !line) { Destroy(gameObject); return; }
            var a = from.position + fromOffset; var b = to.position + toOffset;
            var side = Vector3.Cross(Vector3.up, (b - a).normalized);
            for (int i = 0; i < Points; i++)
            {
                float t = i / (Points - 1f);
                float wob = Mathf.Sin(t * Mathf.PI) * 0.35f * Mathf.Sin(Time.time * 9f + t * 11f);
                line.SetPosition(i, Vector3.Lerp(a, b, t) + side * wob + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.4f);
            }
            line.widthMultiplier = 0.85f + 0.3f * Mathf.Sin(Time.time * 12f);
        }
    }
}
