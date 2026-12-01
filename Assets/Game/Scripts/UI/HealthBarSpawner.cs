using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    public class HealthBarSpawner : MonoBehaviour
    {
        public GameObject barPrefab;
        public Vector3 offset = new Vector3(0, 2.2f, 0);

        readonly HashSet<Health> done = new();

        void Start()
        {
            InvokeRepeating(nameof(Scan), 0f, 1f);
        }

        void Scan()
        {
            var player = FindAnyObjectByType<ExplorerPlayer>();

            foreach (var h in FindObjectsByType<Health>())
            {
                if (done.Contains(h) || h.IsDead)
                    continue;

                if (player && h.gameObject == player.gameObject)
                    continue;

                var bar = Instantiate(barPrefab, h.transform);
                bar.transform.localPosition = offset;

                var ui = bar.GetComponentInChildren<HealthBarUI>();
                ui.target = h;

                done.Add(h);
            }
        }
    }
}