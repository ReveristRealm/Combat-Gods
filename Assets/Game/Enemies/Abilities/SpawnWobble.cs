using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Makes a newly split slime hop out from where its parent was, stretching in the air and squashing on
    /// landing. Only the visible model moves; the NavMesh agent stays where it is. Removes itself when done.
    /// </summary>
    public class SpawnWobble : MonoBehaviour
    {
        public float duration = 0.7f, hopHeight = 0.9f;
        Transform model;
        Vector3 baseScale, basePosition, startOffset;
        float age;

        public static void Begin(Transform owner, Vector3 fromWorld, float seconds = 0.7f, float hop = 0.9f)
        {
            var animator = owner.GetComponentInChildren<Animator>();
            if (!animator || animator.transform == owner) return;
            var wobble = owner.gameObject.AddComponent<SpawnWobble>();
            wobble.duration = seconds; wobble.hopHeight = hop;
            wobble.model = animator.transform;
            wobble.baseScale = wobble.model.localScale;
            wobble.basePosition = wobble.model.localPosition;
            var offset = owner.InverseTransformPoint(fromWorld); offset.y = 0;
            wobble.startOffset = offset;
            wobble.Apply(0);
        }

        void LateUpdate()
        {
            age += Time.deltaTime;
            Apply(Mathf.Clamp01(age / duration));
            if (age >= duration) Destroy(this);
        }

        void Apply(float t)
        {
            const float airTime = 0.55f; // share of the effect spent flying
            float y;   // vertical stretch; width compensates so the volume looks constant
            Vector3 position = basePosition;
            if (t < airTime)
            {
                float a = t / airTime;
                position += startOffset * (1 - a) + Vector3.up * Mathf.Sin(a * Mathf.PI) * hopHeight;
                y = 1f + 0.4f * Mathf.Sin(a * Mathf.PI);
            }
            else
            {
                float a = (t - airTime) / (1 - airTime);
                y = 1f - 0.45f * Mathf.Sin(a * Mathf.PI * 3f) * (1 - a); // land, squash, jiggle, settle
            }
            float side = 1f / Mathf.Sqrt(Mathf.Max(0.2f, y));
            float grow = Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(t * 3f));
            model.localPosition = position;
            model.localScale = Vector3.Scale(baseScale, new Vector3(side, y, side)) * grow;
        }

        void OnDestroy()
        {
            if (!model) return;
            model.localPosition = basePosition; model.localScale = baseScale;
        }
    }
}
