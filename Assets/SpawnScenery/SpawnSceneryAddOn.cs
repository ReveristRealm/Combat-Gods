using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Adds the scenery behind the spawn point without editing the Mossgate scene: when
    /// MossgateShrine loads, the SpawnScenery scene is loaded beside it. Its only walls and
    /// colliders are around the walk to the spring pool (see SpawnPathOpening).
    /// Remove SpawnScenery from the build scene list to play Mossgate without it.
    /// </summary>
    public static class SpawnSceneryAddOn
    {
        private const string BaseScene = "MossgateShrine";
        private const string AddOnScene = "SpawnScenery";

        private static bool requested;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLoader()
        {
            requested = false;
            SceneManager.sceneLoaded -= LoadWithMossgate;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook() => SceneManager.sceneLoaded += LoadWithMossgate;

        // This project enters Play Mode without reloading the open scene, so no loaded event
        // fires for it. Check the scenes that are already open as well.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CheckOpenScenes()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded)
                    LoadWithMossgate(scene, LoadSceneMode.Additive);
            }
        }

        private static void LoadWithMossgate(Scene scene, LoadSceneMode mode)
        {
            // A single-mode load throws away any add-on that was open.
            if (mode == LoadSceneMode.Single)
                requested = false;

            if (scene.name == AddOnScene)
                requested = false;

            if (scene.name != BaseScene || requested || SceneManager.GetSceneByName(AddOnScene).isLoaded)
                return;

            if (Application.CanStreamedLevelBeLoaded(AddOnScene))
            {
                requested = true;
                SceneManager.LoadSceneAsync(AddOnScene, LoadSceneMode.Additive);
            }
        }
    }
}
