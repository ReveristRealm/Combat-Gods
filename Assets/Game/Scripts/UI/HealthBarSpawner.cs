using UnityEngine;

namespace CombatGods
{
    public class HealthBarSpawner : MonoBehaviour
    {
        public GameObject barPrefab;
        public Vector3 offset = new Vector3(0, 2.2f, 0);

        void OnEnable()
        {
            InvokeRepeating(nameof(Scan), 0f, 0.25f);
        }

        void OnDisable()
        {
            CancelInvoke(nameof(Scan));
        }

        void Scan()
        {
            if (!barPrefab)
                return;

            foreach (var health in FindObjectsByType<Health>())
            {
                if (health.IsDead || health.GetComponent<TrainingDummy>())
                    continue;

                // Preserve the player's authored bar and do not duplicate bars
                // when arena enemies spawn or more than one spawner is active.
                var ui = health.GetComponentInChildren<HealthBarUI>(true);
                if (!ui)
                {
                    var bar = Instantiate(barPrefab, health.transform, false);
                    bar.transform.localPosition = offset;
                    ui = bar.GetComponentInChildren<HealthBarUI>(true);

                    if (!ui)
                    {
                        Debug.LogError("Floating health bar prefab is missing HealthBarUI.", this);
                        Destroy(bar);
                        CancelInvoke(nameof(Scan));
                        return;
                    }
                }

                if (!ui.target)
                    ui.target = health;
            }
        }
    }
}
