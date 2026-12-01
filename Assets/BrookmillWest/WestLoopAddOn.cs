using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Adds the open area west of Brookmill without editing the existing scene files.
    /// When Brookmill loads, this loads the BrookmillWest scene beside it. While the game runs
    /// the invisible west wall is switched off, the few west-edge rocks standing in the two
    /// openings are hidden, and one mountain and one tree that overlap the new ground are moved
    /// farther west. Nothing is deleted. Remove BrookmillWest from the build scene list and the
    /// village plays as before.
    /// </summary>
    public sealed class WestLoopAddOn : MonoBehaviour
    {
        // Saved switched off in this scene and switched on, in this order, once everything is in
        // place. Navigation data stays where it was added, and enemies treat the spot where they
        // wake up as their post, so neither may start before the scene has moved.
        [SerializeField] private GameObject[] activateAfterPlacement;

        private const string VillageScene = "BrookmillVillage";
        private const string AddOnScene = "BrookmillWest";
        private const string BackdropScene = "MossgateShrine";

        // Where the village terrain sits when Brookmill has not been moved.
        private static readonly Vector3 VillageTerrainPosition = new Vector3(-27f, -4f, -24f);

        // West-edge rocks that stand in the openings, as positions in an unmoved village.
        private const float WestRockX = -14.4f;
        private static readonly float[] OpeningRockZ = { -16f, -9.8f, 9f, 15.3f };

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
            Transform westEdge = boundaries ? boundaries.Find("West Edge") : null;
            if (!terrain || !westEdge)
            {
                Debug.LogWarning("West loop: Brookmill's terrain or West Edge was not found, so the village stays closed.", this);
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

            // This scene's own walls close the outer edges of the new area.
            westEdge.gameObject.SetActive(false);
            HideRocksInOpenings(village, offset);
            MoveOverlappingBackdrop();
            Physics.SyncTransforms();

            foreach (GameObject item in activateAfterPlacement)
            {
                if (item)
                    item.SetActive(true);
            }
        }

        private static void HideRocksInOpenings(Scene village, Vector3 offset)
        {
            Transform dressing = FindRoot(village, "River Valley Dressing");
            if (!dressing)
                return;

            foreach (Transform rock in dressing)
            {
                Vector3 local = rock.position - offset;
                if (rock.name != "Valley Rock" || Mathf.Abs(local.x - WestRockX) > 1f)
                    continue;

                foreach (float z in OpeningRockZ)
                {
                    if (Mathf.Abs(local.z - z) < 1f)
                        rock.gameObject.SetActive(false);
                }
            }
        }

        // Absent when Brookmill is opened on its own.
        private static void MoveOverlappingBackdrop()
        {
            Scene mossgate = SceneManager.GetSceneByName(BackdropScene);
            Transform backdrop = mossgate.isLoaded ? FindRoot(mossgate, "Distant Mountain Backdrop") : null;
            if (!backdrop)
                return;

            Move(backdrop, "Stylized Mountain Inner 9", new Vector3(-30f, 0f, 0f));
            Move(backdrop, "Horizon Tree 13", new Vector3(-22f, 0f, 0f));
        }

        private static void Move(Transform parent, string childName, Vector3 by)
        {
            Transform child = parent.Find(childName);
            if (child)
                child.position += by;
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
