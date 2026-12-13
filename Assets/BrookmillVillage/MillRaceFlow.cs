using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Moves the ripples along the water under the mill wheel and churns the foam where
    /// the paddles hit it. Visual only. Water flows along local X in the direction of
    /// flowSpeed; give WaterwheelSpin the same sign so the bottom of the wheel moves with it.
    /// </summary>
    public sealed class MillRaceFlow : MonoBehaviour
    {
        [SerializeField] private Transform ripples;
        [SerializeField] private Transform foam;
        [SerializeField] private float flowSpeed = 1.1f;
        [SerializeField] private float halfLength = 3.5f;
        [SerializeField] private float foamBobHeight = 0.05f;

        /// <summary>0 stills the water, 1 is full flow. MillLever eases this.</summary>
        public float SpeedScale { get; set; } = 1f;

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
                    position.x += flowSpeed * SpeedScale * Time.deltaTime;
                    if (position.x > halfLength)
                        position.x -= halfLength * 2f;
                    else if (position.x < -halfLength)
                        position.x += halfLength * 2f;
                    ripple.localPosition = position;
                }
            }

            if (foamPositions == null)
                return;

            for (int i = 0; i < foamPositions.Length; i++)
            {
                float wave = Mathf.Sin(Time.time * (5f + i % 3) + i * 1.7f);
                Transform bubble = foam.GetChild(i);
                bubble.localPosition = foamPositions[i] + Vector3.up * (Mathf.Max(0f, wave) * foamBobHeight * SpeedScale);
                // Foam shrinks away as the wheel stops churning it.
                bubble.localScale = foamScales[i] * ((1f + 0.3f * wave) * SpeedScale);
            }
        }
    }
}
