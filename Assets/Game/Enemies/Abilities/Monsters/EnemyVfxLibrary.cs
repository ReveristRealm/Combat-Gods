using System.Collections.Generic;
using UnityEngine;

namespace CombatGods
{
    /// <summary>Names every generated VFX prefab. Abilities look prefabs up here, so swapping an effect is one drag in the Inspector.</summary>
    [CreateAssetMenu(menuName = "Combat Gods/Enemy VFX Library", fileName = "EnemyVfxLibrary")]
    public class EnemyVfxLibrary : ScriptableObject
    {
        [System.Serializable] public class Entry { public string name; public GameObject prefab; }
        public List<Entry> entries = new List<Entry>();

        static EnemyVfxLibrary instance;
        static Dictionary<string, GameObject> map;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; map = null; }

        public static GameObject Get(string key)
        {
            if (!instance) { instance = Resources.Load<EnemyVfxLibrary>("EnemyVfxLibrary"); map = null; }
            if (!instance) return null;
            if (map == null) { map = new Dictionary<string, GameObject>(); foreach (var e in instance.entries) if (e.prefab) map[e.name] = e.prefab; }
            map.TryGetValue(key, out var prefab);
            return prefab;
        }
    }
}
