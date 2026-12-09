using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Gentle life for things on and in the lake: a moored boat rocks, lily pads bob, reeds sway.
    /// Each piece starts at a different point so nothing moves in step.
    /// </summary>
    public sealed class LakeDrift : MonoBehaviour
    {
        [SerializeField] private float bobHeight = 0.03f;
        [SerializeField] private float bobSpeed = 0.9f;
        [SerializeField] private float rollDegrees = 1.5f;
        [SerializeField] private float pitchDegrees = 0.8f;
        [SerializeField] private float swaySpeed = 0.7f;

        private Vector3 basePosition;
        private Quaternion baseRotation;
        private float phase;

        private void Start()
        {
            basePosition = transform.localPosition;
            baseRotation = transform.localRotation;
            Vector3 p = transform.position;
            phase = Mathf.Repeat(p.x * 0.37f + p.z * 0.61f, Mathf.PI * 2f);
        }

        private void Update()
        {
            float t = Time.time;
            transform.localPosition = basePosition + Vector3.up * (Mathf.Sin(t * bobSpeed + phase) * bobHeight);
            float roll = Mathf.Sin(t * swaySpeed + phase * 1.3f) * rollDegrees;
            float pitch = Mathf.Sin(t * swaySpeed * 0.8f + phase * 0.7f) * pitchDegrees;
            transform.localRotation = baseRotation * Quaternion.Euler(pitch, 0f, roll);
        }
    }
}
