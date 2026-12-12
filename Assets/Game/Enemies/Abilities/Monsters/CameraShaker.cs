using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace CombatGods
{
    /// <summary>Adds screen shake on top of the player's camera (applied after its own camera update).</summary>
    [DefaultExecutionOrder(1000)]
    public class CameraShaker : MonoBehaviour
    {
        static CameraShaker instance;
        float trauma;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        public static CameraShaker Find()
        {
            if (instance) return instance;
            var player = Object.FindAnyObjectByType<ExplorerPlayer>();
            var cam = player && player.viewCamera ? player.viewCamera : Camera.main;
            if (!cam) return null;
            instance = cam.GetComponent<CameraShaker>();
            if (!instance) instance = cam.gameObject.AddComponent<CameraShaker>();
            return instance;
        }

        public void Add(float amount) { trauma = Mathf.Clamp01(trauma + amount); }

        void LateUpdate()
        {
            if (trauma <= 0f) return;
            float s = trauma * trauma;
            transform.position += Random.insideUnitSphere * 0.32f * s;
            transform.rotation *= Quaternion.Euler(Random.Range(-1f, 1f) * 1.3f * s, Random.Range(-1f, 1f) * 1.3f * s, Random.Range(-1f, 1f) * 0.8f * s);
            trauma = Mathf.Max(0f, trauma - Time.unscaledDeltaTime * 1.7f);
        }
    }
}
