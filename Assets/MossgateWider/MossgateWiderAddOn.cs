using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CombatGods
{
    /// <summary>
    /// Widens the Mossgate spawn meadow without editing the Mossgate scene. When Mossgate loads,
    /// this loads the MossgateWider scene beside it. It builds new side walls further out, places
    /// Meadow pack groves and props on the new ground, and only then switches off the old side
    /// walls. If any old wall is missing, Mossgate stays as it was. The shrine courtyard, the
    /// mountain pass and the spring path are not touched. Remove MossgateWider from the build
    /// scene list and the game plays as before.
    ///
    /// Positions are Mossgate's own (Mossgate is never moved).
    /// </summary>
    public sealed class MossgateWiderAddOn : MonoBehaviour
    {
        [Serializable]
        public sealed class WallRun
        {
            public string name;
            [Tooltip("Corner points on the ground, x and z. One wall per pair.")]
            public Vector2[] points;
        }

        [Serializable]
        public sealed class Dressing
        {
            public GameObject prefab;
            [Tooltip("x and z. The height is found from the terrain.")]
            public Vector2 position;
            public float yaw;
            public float scale = 1f;
        }

        [Tooltip("Children of Mossgate's 'Level Boundaries' switched off once the new walls stand.")]
        [SerializeField] private string[] replacedWalls;
        [SerializeField] private WallRun[] walls;
        [SerializeField] private Dressing[] dressing;

        [Header("Wall shape, matching Mossgate's Level Boundaries")]
        [SerializeField] private float wallHeight = 21f;
        [SerializeField] private float wallThickness = 0.8f;
        [SerializeField] private float wallCentreY = 6.5f;

        private const string BaseScene = "MossgateShrine";
        private const string AddOnScene = "MossgateWider";
        private const string BoundariesRoot = "Level Boundaries";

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

        private IEnumerator Start()
        {
            yield return null;

            Scene mossgate = SceneManager.GetSceneByName(BaseScene);
            Transform boundaries = mossgate.isLoaded ? FindRoot(mossgate, BoundariesRoot) : null;
            if (!boundaries)
            {
                Debug.LogWarning("Mossgate wider: Mossgate's Level Boundaries were not found, so the meadow stays as it was.", this);
                yield break;
            }

            var oldWalls = new GameObject[replacedWalls?.Length ?? 0];
            for (int i = 0; i < oldWalls.Length; i++)
            {
                Transform wall = boundaries.Find(replacedWalls[i]);
                if (!wall)
                {
                    Debug.LogWarning($"Mossgate wider: '{replacedWalls[i]}' was not found, so the meadow stays as it was.", this);
                    yield break;
                }

                oldWalls[i] = wall.gameObject;
            }

            BuildWalls();
            Physics.SyncTransforms();
            PlaceDressing();

            // New walls first, old walls off last, so there is never an open edge.
            foreach (GameObject wall in oldWalls)
                wall.SetActive(false);

            Physics.SyncTransforms();
        }

        private void BuildWalls()
        {
            if (walls == null)
                return;

            var parent = new GameObject("Wider Meadow Walls").transform;
            parent.SetParent(transform, false);

            foreach (WallRun run in walls)
            {
                if (run.points == null)
                    continue;

                for (int i = 1; i < run.points.Length; i++)
                {
                    Vector2 a = run.points[i - 1];
                    Vector2 b = run.points[i];
                    Vector2 along = b - a;
                    if (along.sqrMagnitude < 0.0001f)
                        continue;

                    var wall = new GameObject($"{run.name} {i}");
                    wall.transform.SetParent(parent, false);
                    Vector2 middle = (a + b) * 0.5f;
                    wall.transform.position = new Vector3(middle.x, wallCentreY, middle.y);
                    wall.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(along.x, along.y) * Mathf.Rad2Deg, 0f);

                    // A little longer than the run, so neighbouring pieces overlap at the corners.
                    var box = wall.AddComponent<BoxCollider>();
                    box.size = new Vector3(wallThickness, wallHeight, along.magnitude + wallThickness);
                }
            }
        }

        private void PlaceDressing()
        {
            if (dressing == null)
                return;

            var parent = new GameObject("Wider Meadow Dressing").transform;
            parent.SetParent(transform, false);

            foreach (Dressing item in dressing)
            {
                if (!item.prefab)
                    continue;

                var spot = new Vector3(item.position.x, 0f, item.position.y);
                if (!TryFindGround(spot, out float groundY))
                {
                    Debug.LogWarning($"Mossgate wider: no ground under {item.prefab.name} at {item.position}, so it was left out.", this);
                    continue;
                }

                spot.y = groundY;
                GameObject placed = Instantiate(item.prefab, spot, Quaternion.Euler(0f, item.yaw, 0f), parent);
                placed.transform.localScale = item.prefab.transform.localScale * item.scale;
            }
        }

        // Only terrain counts as ground, so trees, rocks and walls are never stood on.
        private static bool TryFindGround(Vector3 spot, out float groundY)
        {
            groundY = 0f;
            float best = float.NegativeInfinity;
            RaycastHit[] hits = Physics.RaycastAll(spot + Vector3.up * 200f, Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider is TerrainCollider && hit.point.y > best)
                    best = hit.point.y;
            }

            if (float.IsNegativeInfinity(best))
                return false;

            groundY = best;
            return true;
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

#if UNITY_EDITOR
        // Draws the new walls and dressing spots in the Scene view, beside Mossgate.
        private void OnDrawGizmos()
        {
            if (Application.isPlaying)
                return;

            Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
            if (walls != null)
            {
                foreach (WallRun run in walls)
                {
                    if (run.points == null)
                        continue;

                    for (int i = 1; i < run.points.Length; i++)
                    {
                        Vector3 a = new Vector3(run.points[i - 1].x, 6f, run.points[i - 1].y);
                        Vector3 b = new Vector3(run.points[i].x, 6f, run.points[i].y);
                        Gizmos.DrawLine(a, b);
                        Gizmos.DrawLine(a + Vector3.up * 4f, b + Vector3.up * 4f);
                    }
                }
            }

            Gizmos.color = new Color(0.3f, 0.8f, 0.3f, 0.9f);
            if (dressing != null)
            {
                foreach (Dressing item in dressing)
                    Gizmos.DrawWireSphere(new Vector3(item.position.x, 6f, item.position.y), 0.6f);
            }
        }
#endif
    }
}
