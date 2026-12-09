using UnityEngine;

namespace CombatGods
{
    /// <summary>Gentle bob, sway and light pulse so a herb reads as a pickup. Visual only.</summary>
    public class HerbGlow : MonoBehaviour
    {
        [SerializeField] private Light glowLight;
        [SerializeField] private float bobHeight = 0.12f;
        [SerializeField] private float bobSpeed = 1.6f;
        [SerializeField] private float swayDegrees = 6f;
        [SerializeField] private float lightBase = 1.6f;

        private Vector3 startPos;
        private Quaternion startRot;
        private float phase;

        private void Awake()
        {
            startPos = transform.localPosition;
            startRot = transform.localRotation;
            phase = Random.value * 6.28f;
        }

        private void Update()
        {
            float t = Time.time * bobSpeed + phase;
            transform.localPosition = startPos + Vector3.up * (Mathf.Sin(t) * bobHeight);
            transform.localRotation = startRot * Quaternion.Euler(Mathf.Sin(t * 0.7f) * swayDegrees, 0f, Mathf.Cos(t * 0.9f) * swayDegrees);
            if (glowLight != null) glowLight.intensity = lightBase * (0.8f + 0.2f * Mathf.Sin(t * 1.3f));
        }
    }
}
