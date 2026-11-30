using System;
using UnityEngine;

namespace CombatGods
{
    /// <summary>On death, bursts physical resource pieces out of the enemy before its body is removed.</summary>
    [RequireComponent(typeof(Health))]
    public class LootDropAbility : MonoBehaviour
    {
        [Serializable]
        public struct Drop
        {
            public LootPiece prefab;
            public int count;
        }

        public Drop[] drops = new Drop[0];
        public float upwardSpeed = 4.5f;
        public float outwardSpeed = 2.5f;

        Health health;

        void Awake() { health = GetComponent<Health>(); }
        void OnEnable() { health.Died += Explode; }
        void OnDisable() { health.Died -= Explode; }

        void Explode()
        {
            var centre = transform.position + Vector3.up * 0.8f;
            foreach (var drop in drops)
                for (int i = 0; i < drop.count; i++)
                {
                    if (!drop.prefab) continue;
                    var piece = Instantiate(drop.prefab, centre + UnityEngine.Random.insideUnitSphere * 0.25f, UnityEngine.Random.rotation);
                    var body = piece.GetComponent<Rigidbody>();
                    var side = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(0.4f, 1f) * outwardSpeed;
                    body.linearVelocity = new Vector3(side.x, upwardSpeed * UnityEngine.Random.Range(0.7f, 1.15f), side.y);
                    body.angularVelocity = UnityEngine.Random.insideUnitSphere * 9f;
                }
        }
    }
}
