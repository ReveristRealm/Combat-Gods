using System;
using UnityEngine;

namespace CombatGods
{
    /// <summary>
    /// The enemies offered by the arena's "Spawn Enemy" menu. The asset lives in Assets/Game/UI/Resources;
    /// add an entry there to offer another enemy.
    /// </summary>
    [CreateAssetMenu(menuName = "Combat Gods/Arena Roster", fileName = "ArenaRoster")]
    public class ArenaRoster : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string label;
            public EnemyBrain prefab;
        }

        public Entry[] enemies = new Entry[0];
    }
}
