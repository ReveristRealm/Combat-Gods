using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Moves the ripples along the water under the mill wheel and churns the foam where
    /// the paddles hit it. Visual only. Water flows along local +X, the same way the
    /// bottom of the wheel moves when WaterwheelSpin has a positive speed.
    /// </summary>
    public sealed class MillRaceFlow : MonoBehaviour
    {
        [SerializeField] private Transform ripples;
        [SerializeField] private Transform foam;
        [SerializeField] private float flowSpeed = 1.1f;
        [SerializeField] private float halfLength = 3.5f;
        [SerializeField] private float foamBobHeight = 0.05f;

        private Vector3[] foamPositions;
        private Vector3[] foamScales;

        private void Awake()
        {
            if (!foam)
                return;

            foamPositions = new Vector3[foam.childCount];
            foamScales = new Vector3[foam.childCount];
            for (int i = 0; i < foam.childCount; i++)
            {
                foamPositions[i] = foam.GetChild(i).localPosition;
                foamScales[i] = foam.GetChild(i).localScale;
            }
        }

        private void Update()
        {
            if (ripples)
            {
                foreach (Transform ripple in ripples)
                {
                    Vector3 position = ripple.localPosition;
                    position.x += flowSpeed * Time.deltaTime;
                    if (position.x > halfLength)
                        position.x -= halfLength * 2f;
                    ripple.localPosition = position;
                }
            }

            if (foamPositions == null)
                return;

            for (int i = 0; i < foamPositions.Length; i++)
            {
                float wave = Mathf.Sin(Time.time * (5f + i % 3) + i * 1.7f);
                Transform bubble = foam.GetChild(i);
                bubble.localPosition = foamPositions[i] + Vector3.up * (Mathf.Max(0f, wave) * foamBobHeight);
                bubble.localScale = foamScales[i] * (1f + 0.3f * wave);
            }
        }
    }
}
