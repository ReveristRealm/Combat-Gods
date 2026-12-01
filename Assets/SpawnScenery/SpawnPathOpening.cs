using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Opens the way from spawn to the spring pool without editing the Mossgate scene.
    /// This object holds the replacement walls, so Mossgate's south wall is switched off only
    /// while those walls are loaded.
    /// </summary>
    public sealed class SpawnPathOpening : MonoBehaviour
    {
        private const string BaseScene = "MossgateShrine";
        private const string BoundariesRoot = "Level Boundaries";

        [Tooltip("Name of the Mossgate wall that the walls under this object replace.")]
        [SerializeField] private string replacedWall = "Perimeter 1";

        private void Start()
        {
            Scene mossgate = SceneManager.GetSceneByName(BaseScene);
            if (!mossgate.isLoaded)
                return;

            foreach (GameObject root in mossgate.GetRootGameObjects())
            {
                if (root.name != BoundariesRoot)
                    continue;

                Transform wall = root.transform.Find(replacedWall);
                if (wall)
                {
                    wall.gameObject.SetActive(false);
                    return;
                }
            }

            Debug.LogWarning($"Spawn path: '{replacedWall}' was not found, so the pool stays closed off.", this);
        }
    }
}
