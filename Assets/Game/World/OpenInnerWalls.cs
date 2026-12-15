using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Switches off the invisible walls inside the map, so ground that looks walkable is walkable.
    /// The walls on the outer edge stay. The list (scene|path of each wall) is in Resources/InnerWalls.txt;
    /// it is applied at run time, so no scene file changes and deleting this file brings the walls back.
    /// </summary>
    internal sealed class OpenInnerWalls : MonoBehaviour
    {
        private readonly List<string[]> waiting = new List<string[]>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            var host = new GameObject("Open Inner Walls");
            DontDestroyOnLoad(host);
            host.AddComponent<OpenInnerWalls>();
        }

        private IEnumerator Start()
        {
            var list = Resources.Load<TextAsset>("InnerWalls");
            if (!list) yield break;
            var walls = new List<string[]>();
            foreach (var line in list.text.Split('\n'))
                if (line.Contains("|")) walls.Add(line.Trim().Split('|'));

            // Scenes arrive one by one and some walls are built by scripts, so keep looking.
            // Play Again reloads them, which is why this never stops.
            var wait = new WaitForSecondsRealtime(1f);
            while (true)
            {
                foreach (var wall in walls)
                {
                    var found = Find(SceneManager.GetSceneByName(wall[0]), wall[1]);
                    if (found && found.TryGetComponent(out Collider collider) && collider.enabled)
                        collider.enabled = false;
                }
                yield return wait;
            }
        }

        // Each step is "name#n": the n-th child (or root) with that name.
        private static Transform Find(Scene scene, string path)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            Transform current = null;
            var roots = scene.GetRootGameObjects();
            foreach (var step in path.Split('/'))
            {
                int mark = step.LastIndexOf('#');
                string name = step.Substring(0, mark);
                int skip = int.Parse(step.Substring(mark + 1));
                Transform next = null;
                int count = current ? current.childCount : roots.Length;
                for (int i = 0; i < count && !next; i++)
                {
                    var child = current ? current.GetChild(i) : roots[i].transform;
                    if (child.name == name && skip-- == 0) next = child;
                }
                if (!next) return null;
                current = next;
            }
            return current;
        }
    }
}
