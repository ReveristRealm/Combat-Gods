using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Adds the loop east of Brookmill without editing the existing scene files.
    /// When Brookmill loads, this loads the BrookmillEast scene beside it. All village and
    /// mountain scenery stays where it is. The only change while the game runs is that the
    /// invisible east wall is swapped for one with gaps at the two crossings. Remove
    /// BrookmillEast from the build scene list and the village plays as before.
    /// </summary>
    public sealed class EastLoopAddOn : MonoBehaviour
    {
        // Saved switched off and switched on, in this order, once the scene is in place:
        // navigation data stays where it was added, and an enemy takes the spot where it
        // wakes up as its post.
        [SerializeField] private GameObject[] activateAfterPlacement;

        private const string VillageScene = "BrookmillVillage";
        private const string AddOnScene = "BrookmillEast";

        // Where the village terrain sits when Brookmill has not been moved.
        private static readonly Vector3 VillageTerrainPosition = new Vector3(-27f, -4f, -24f);

        private static bool requested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLoader()
        {
            requested = false;
            SceneManager.sceneLoaded -= LoadWithVillage;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() => SceneManager.sceneLoaded += LoadWithVillage;

        // This project enters Play Mode without reloading the open scene, so no loaded event
        // fires for it. Check the scenes that are already open as well.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CheckOpenScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded)
                    LoadWithVillage(scene, LoadSceneMode.Additive);
            }
        }

        private static void LoadWithVillage(Scene scene, LoadSceneMode mode)
        {
            // A single-mode load throws away any add-on that was open.
            if (mode == LoadSceneMode.Single)
                requested = false;

            if (scene.name == AddOnScene)
                requested = false;

            if (scene.name != VillageScene || requested || SceneManager.GetSceneByName(AddOnScene).isLoaded)
                return;

            if (Application.CanStreamedLevelBeLoaded(AddOnScene))
            {
                requested = true;
                SceneManager.LoadSceneAsync(AddOnScene, LoadSceneMode.Additive);
            }
        }

        private IEnumerator Start()
        {
            // Wait a frame so ShrinePassage has finished moving the village into place.
            yield return null;

            Scene village = SceneManager.GetSceneByName(VillageScene);
            Transform terrain = village.isLoaded ? FindRoot(village, "Brookmill Terrain") : null;
            Transform boundaries = village.isLoaded ? FindRoot(village, "Brookmill Boundaries") : null;
            Transform eastEdge = boundaries ? boundaries.Find("East Edge") : null;
            if (!terrain || !eastEdge)
            {
                Debug.LogWarning("East loop: Brookmill's terrain or East Edge was not found, so the village stays closed.", this);
                yield break;
            }

            Vector3 offset = terrain.position - VillageTerrainPosition;
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                root.transform.position += offset;
                foreach (TerrainCollider terrainCollider in root.GetComponentsInChildren<TerrainCollider>(true))
                {
                    terrainCollider.enabled = false;
                    terrainCollider.enabled = true;
                }
            }

            // This scene's own walls replace the single invisible east wall and leave two
            // gaps where its wooden crossings are. Nothing visible in the village changes.
            eastEdge.gameObject.SetActive(false);
            Physics.SyncTransforms();

            if (activateAfterPlacement == null)
                yield break;
            foreach (GameObject item in activateAfterPlacement)
            {
                if (item)
                    item.SetActive(true);
            }
        }

        private static Transform FindRoot(Scene scene, string rootName)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == rootName)
                    return root.transform;
            }

            return null;
        }
    }
}
