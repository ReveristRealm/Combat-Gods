using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Dims a light quickly then removes the object when its lifetime is over.</summary>
    public class LightPulse : MonoBehaviour
    {
        public float peak = 4f, life = 0.6f;
        Light l; float age;
        void Awake() { l = GetComponent<Light>(); }
        void Update()
        {
            age += Time.deltaTime;
            if (l) l.intensity = peak * Mathf.Clamp01(1f - age / life);
        }
    }
}
