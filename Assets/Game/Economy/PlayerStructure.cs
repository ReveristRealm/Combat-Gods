using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// Put this on a player building (bunkhouse, barricade...) that has a collider. Enemies can then target it,
    /// and the Chest Monster steals resources when it hits it.
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class PlayerStructure : MonoBehaviour
    {
        public static readonly List<PlayerStructure> All = new List<PlayerStructure>();

        public Health Health { get; private set; }

        void Awake() { Health = GetComponent<Health>(); }
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }
    }
}
