using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Slides pale streaks down a waterfall along a line of points and churns the foam at
    /// the bottom. Visual only. Points and streaks are in this object's local space.
    /// </summary>
    public sealed class WaterfallFlow : MonoBehaviour
    {
        [SerializeField] private Vector3[] path;
        [SerializeField] private Transform streaks;
        [SerializeField] private Transform foam;
        [Tooltip("Per streak: how far along the path it starts.")]
        [SerializeField] private float[] startDistance;
        [Tooltip("Per streak: its sideways place across the water.")]
        [SerializeField] private float[] sideOffset;
        [SerializeField] private float speed = 5f;
        [SerializeField] private float foamBobHeight = 0.12f;

        private Vector3[] foamHome;
        private Vector3[] foamScale;
        private float length;
        private bool ready;

        private void Awake()
        {
            if (path == null || path.Length < 2 || !streaks || startDistance == null || sideOffset == null
                || startDistance.Length != streaks.childCount || sideOffset.Length != streaks.childCount)
                return;

            for (int i = 1; i < path.Length; i++)
                length += Vector3.Distance(path[i - 1], path[i]);

            ready = true;

            if (!foam)
                return;

            foamHome = new Vector3[foam.childCount];
            foamScale = new Vector3[foam.childCount];
            for (int i = 0; i < foamHome.Length; i++)
            {
                foamHome[i] = foam.GetChild(i).localPosition;
                foamScale[i] = foam.GetChild(i).localScale;
            }
        }

        private void Update()
        {
            if (!ready)
                return;

            for (int i = 0; i < startDistance.Length; i++)
            {
                float along = Mathf.Repeat(startDistance[i] + Time.time * speed, length);
                for (int p = 1; p < path.Length; p++)
                {
                    float segment = Vector3.Distance(path[p - 1], path[p]);
                    if (along > segment && p < path.Length - 1)
                    {
                        along -= segment;
                        continue;
                    }

                    Transform streak = streaks.GetChild(i);
                    Vector3 direction = (path[p] - path[p - 1]).normalized;
                    streak.localPosition = Vector3.Lerp(path[p - 1], path[p], along / segment)
                        + Vector3.right * sideOffset[i] + Vector3.Cross(direction, Vector3.right).normalized * 0.06f;
                    streak.localRotation = Quaternion.LookRotation(direction, Vector3.up);
                    break;
                }
            }

            if (foamHome == null)
                return;

            for (int i = 0; i < foamHome.Length; i++)
            {
                float wave = Mathf.Sin(Time.time * (5f + i % 4) + i * 1.9f);
                Transform bubble = foam.GetChild(i);
                bubble.localPosition = foamHome[i] + Vector3.up * (Mathf.Max(0f, wave) * foamBobHeight);
                bubble.localScale = foamScale[i] * (1f + 0.25f * wave);
            }
        }
    }
}
